using System;
using System.Collections.Generic;
using Assets.Scripts.Enemies;
using Assets.Scripts.Enemies.Base;
using Assets.Scripts.GameFlow;
using Assets.Scripts.Navigation.GridSystem;
using Assets.Scripts.ReflexDI;
using Assets.Scripts.Spawners.Enemies.Constants;
using Assets.Scripts.Spawners.Swarm;
using Assets.Scripts.Waves;
using Reflex.Attributes;
using Reflex.Core;
using UnityEngine;
using UnityEngine.Pool;

namespace Assets.Scripts.Spawners.Enemies.Elites
{
    public sealed class EliteEnemySpawner : MonoBehaviour
    {
        [Inject] private readonly IStandardWaveSource _waveSource = null;
        [Inject] private readonly ISwarmPhaseProvider _swarmPhase = null;
        [Inject] private readonly IStandardWavePlacement _placement = null;
        [Inject] private readonly IEliteSpawnDirector _director = null;
        [Inject] private readonly EliteSpawnConfigSO _config = null;
        [Inject] private readonly IRunSessionService _runSession = null;
        [Inject] private readonly Camera _camera = null;
        [Inject] private readonly Container _container = null;

        private ObjectPool<Enemy>[] _pools;
        private List<(Enemy Enemy, ObjectPool<Enemy> Pool)> _checkouts;
        private List<Cell> _candidates;
        private Transform _stagingParent;
        private EventHandler _releaseHandler;
        private bool _isInitialized;

        private void OnEnable()
        {
            if (_isInitialized)
            {
                _waveSource.OnStandardWaveSpawned += HandleStandardWave;
            }
        }

        private void Start()
        {
            IReadOnlyList<EnemySpawnInfo> roster = _runSession.ProgressionConfig.GetNextEliteRoster(_runSession.CurrentTierIndex);
            for (int i = 0; i < roster.Count; i++)
            {
                Enemy prefab = roster[i].EnemyPrefab;
                if (prefab.EliteCrown == null || prefab.EliteCrown.gameObject.activeSelf
                    || prefab.EliteCrown.transform.parent != prefab.transform || !prefab.EliteCrown.enabled
                    || !prefab.EliteCrown.TryGetComponent<SpriteRenderer>(out var crownSprite) || crownSprite.sprite == null
                    || !prefab.TryGetComponent<EnemyDropHandler>(out var drops) || !drops.enabled)
                {
                    throw new InvalidOperationException($"Elite source entry {i} ('{prefab.name}') requires an inactive crown and enabled drop handler.");
                }
            }

            if (_placement.EnemiesParent == null || !_placement.EnemiesParent.gameObject.activeInHierarchy)
            {
                throw new InvalidOperationException("Elite pre-warm requires the active standard Enemies holder.");
            }

            _checkouts = new List<(Enemy, ObjectPool<Enemy>)>(roster.Count * EliteSpawnConstants.INSTANCES_PER_ENTRY);
            _candidates = new List<Cell>(_placement.CandidateCapacity);
            _releaseHandler = HandleEnemyRelease;
            _stagingParent = ReflexPrefabInstantiator.CreateInactiveStagingParent(nameof(EliteEnemySpawner));
            _stagingParent.SetParent(transform, false);
            _pools = new ObjectPool<Enemy>[roster.Count];
            Enemy[] warmup = new Enemy[EliteSpawnConstants.INSTANCES_PER_ENTRY];
            for (int i = 0; i < roster.Count; i++)
            {
                ObjectPool<Enemy> pool = CreatePool(roster[i]);
                _pools[i] = pool;
                for (int j = 0; j < warmup.Length; j++)
                {
                    warmup[j] = pool.Get();
                }
                for (int j = 0; j < warmup.Length; j++)
                {
                    pool.Release(warmup[j]);
                }
            }

            _isInitialized = true;
            _waveSource.OnStandardWaveSpawned += HandleStandardWave;
        }

        private void OnDisable()
        {
            if (!_isInitialized)
            {
                return;
            }

            _waveSource.OnStandardWaveSpawned -= HandleStandardWave;
            while (_checkouts.Count > 0)
            {
                ReleaseAt(_checkouts.Count - 1);
            }
        }

        private void OnDestroy()
        {
            if (_pools != null)
            {
                foreach (ObjectPool<Enemy> pool in _pools)
                {
                    pool?.Dispose();
                }
            }

            if (_stagingParent != null)
            {
                Destroy(_stagingParent.gameObject);
            }
        }

        public void AppendActiveEnemies(List<Enemy> buffer)
        {
            if (!_isInitialized)
            {
                return;
            }

            foreach (var checkout in _checkouts)
            {
                if (IsActiveCheckout(checkout.Enemy))
                {
                    buffer.Add(checkout.Enemy);
                }
            }
        }

        private ObjectPool<Enemy> CreatePool(EnemySpawnInfo entry)
        {
            EnemyConfigSO baseConfig = entry.ConfigOverride != null ? entry.ConfigOverride : entry.EnemyPrefab.Config;
            Action<Enemy> setBaseConfig = enemy =>
            {
                enemy.SetBaseConfig(baseConfig);
            };
            return new ObjectPool<Enemy>(
                createFunc: () =>
                {
                    Enemy enemy = ReflexPrefabInstantiator.InstantiateInjectedObject(
                        entry.EnemyPrefab, _placement.EnemiesParent, _container, _stagingParent, setBaseConfig);
                    enemy.gameObject.SetActive(true);
                    enemy.gameObject.SetActive(false);
                    return enemy;
                },
                actionOnDestroy: enemy =>
                {
                    if (enemy != null)
                    {
                        Destroy(enemy.gameObject);
                    }
                },
                defaultCapacity: EliteSpawnConstants.INSTANCES_PER_ENTRY,
                maxSize: EliteSpawnConstants.INSTANCES_PER_ENTRY);
        }

        private static bool IsActiveCheckout(Enemy enemy)
        {
            return enemy != null && enemy.isActiveAndEnabled && enemy.IsEliteCheckoutActive;
        }

        private int ReconcileAndCountLiving()
        {
            int living = 0;
            for (int i = _checkouts.Count - 1; i >= 0; i--)
            {
                Enemy enemy = _checkouts[i].Enemy;
                if (!IsActiveCheckout(enemy))
                {
                    ReleaseAt(i);
                }
                else if (enemy.Health.IsAlive())
                {
                    living++;
                }
            }
            return living;
        }

        private bool TryCheckout(ObjectPool<Enemy> pool, Vector3 position)
        {
            Enemy enemy = pool.Get();
            if (enemy == null)
            {
                return false;
            }

            _checkouts.Add((enemy, pool));
            enemy.OnCanBeReleased += _releaseHandler;
            enemy.transform.SetPositionAndRotation(position, Quaternion.identity);
            enemy.OnGet();
            enemy.ConfigureEliteCheckout(_camera, _config.DropEntries);
            enemy.gameObject.SetActive(true);
            enemy.MovementController.ResetAfterRelocation();
            return true;
        }

        private void ReleaseAt(int index)
        {
            (Enemy enemy, ObjectPool<Enemy> pool) = _checkouts[index];
            _checkouts.RemoveAt(index);
            if (enemy == null)
            {
                return;
            }

            enemy.OnCanBeReleased -= _releaseHandler;
            enemy.OnRelease();
            enemy.gameObject.SetActive(false);
            pool.Release(enemy);
        }

        private void HandleEnemyRelease(object sender, EventArgs e)
        {
            for (int i = _checkouts.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(_checkouts[i].Enemy, sender))
                {
                    ReleaseAt(i);
                    return;
                }
            }
        }

        private void HandleStandardWave(int waveNumber)
        {
            int living = ReconcileAndCountLiving();
            (int entryIndex, int attempts) = _director.Evaluate(waveNumber, _swarmPhase.SwarmRosterIndex, _pools.Length, living);
            ObjectPool<Enemy> pool = _pools[entryIndex];
            // ObjectPool.maxSize limits retention; Get would create a new enemy if the pool is empty.
            if (attempts <= 0 || pool.CountInactive == 0)
            {
                return;
            }

            // The scene disables automatic physics transform sync. Include the just-dispatched regular batch.
            Physics.SyncTransforms();
            _placement.CollectCandidates(attempts, _candidates);

            bool needsSync = false;
            for (int i = 0; i < _candidates.Count && attempts > 0 && pool.CountInactive > 0; i++)
            {
                if (needsSync)
                {
                    Physics.SyncTransforms();
                    needsSync = false;
                }
                if (_placement.TryGetPlacement(_candidates[i], out Vector3 position) && TryCheckout(pool, position))
                {
                    attempts--;
                    needsSync = true;
                }
            }
        }
    }
}
