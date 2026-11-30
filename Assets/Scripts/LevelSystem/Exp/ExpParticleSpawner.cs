using System;
using System.Collections.Generic;
using Assets.Scripts.LevelSystem.Constants;
using Assets.Scripts.ReflexDI;
using Assets.Scripts.Spawners.WorldSpace;
using Assets.Scripts.Utils;
using Reflex.Attributes;
using Reflex.Core;
using UnityEngine;
using UnityEngine.Pool;

namespace Assets.Scripts.LevelSystem.Exp
{
    public class ExpParticleSpawner : MonoBehaviour, IInWorldSpaceSpawner<ExpParticleSpawner, float>
    {
        public struct ExpParticleSpawnData
        {
            public Vector3 Pos;
            public float Exp;

            public ExpParticleSpawnData(Vector3 pos, float exp)
            {
                Pos = pos;
                Exp = exp;
            }
        }

        [Serializable]
        private struct ExpTresholdDevider
        {
            [SerializeField] private float _treshold;
            [SerializeField] private float _divider;

            public float Treshold
            {
                get
                {
                    return _treshold;
                }
            }

            public float Divider
            {
                get
                {
                    return _divider;
                }
            }
        }

        [Inject] private readonly Container _container = null;

        [SerializeField] private Transform _expParticlesParent;
        [SerializeField] private float _particlesYOffset;
        [SerializeField] private ExpParticle _expParticlePrefab;
        [SerializeField] private ExpTresholdDevider[] _expTresholdDeviders;
        [SerializeField, Range(0, 30f)] private float _spawningCircleRadius;

        private readonly Queue<ExpParticleSpawnData> _queuedExpSpawns = new();
        private readonly HashSet<ExpParticle> _activeParticles = new();
        private IObjectPool<ExpParticle> _expParticlePool;
        private Transform _injectionStagingParent;

        public event EventHandler OnSpawnedEntityReleased;

        public uint CurrentlySpawnedObjectsCount { get; private set; }

        private void Awake()
        {
            if (_expParticlePrefab == null)
            {
                Debug.LogError($"[{nameof(ExpParticleSpawner)}] ExpParticlePrefab is not assigned on '{name}'!");
            }

            if (_expTresholdDeviders == null || _expTresholdDeviders.Length == 0)
            {
                Debug.LogError($"[{nameof(ExpParticleSpawner)}] ExpTresholdDeviders is empty on '{name}'!");
            }

            _injectionStagingParent = ReflexPrefabInstantiator.CreateInactiveStagingParent(nameof(ExpParticleSpawner));

            _expParticlePool = new ObjectPool<ExpParticle>(
                createFunc: () => ReflexPrefabInstantiator.InstantiateInjectedObject(
                    _expParticlePrefab,
                    transform,
                    _container,
                    _injectionStagingParent),
                actionOnGet: OnGet,
                actionOnRelease: OnRelease,
                actionOnDestroy: DestroyParticle,
                defaultCapacity: 20,
                maxSize: 100
            );
        }

        private void OnEnable()
        {
            InvokeRepeating(
                nameof(SpawnParticlesBasedOnExpAmount),
                LevelConstants.CHECK_QUEUED_EXP_SPAWNS_DELAY,
                LevelConstants.CHECK_QUEUED_EXP_SPAWNS_DELAY
            );
        }

        private void OnDisable()
        {
            CancelInvoke(nameof(SpawnParticlesBasedOnExpAmount));
        }

        private void OnDestroy()
        {
            foreach (ExpParticle particle in _activeParticles)
            {
                if (particle != null)
                {
                    OnRelease(particle);
                    DestroyParticle(particle);
                }
            }

            _activeParticles.Clear();
            CurrentlySpawnedObjectsCount = 0;
            _expParticlePool?.Clear();
            _queuedExpSpawns.Clear();

            if (_injectionStagingParent != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_injectionStagingParent.gameObject);
                }
                else
                {
                    DestroyImmediate(_injectionStagingParent.gameObject);
                }

                _injectionStagingParent = null;
            }
        }

        public void Spawn(Vector3 pos, float expValue, int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                _queuedExpSpawns.Enqueue(new ExpParticleSpawnData(pos, expValue));
            }
        }

        /// <summary>
        /// Drains all queued exp spawn requests immediately.
        /// </summary>
        public void DrainQueuedSpawns()
        {
            SpawnParticlesBasedOnExpAmount();
        }

        private void OnGet(ExpParticle expParticle)
        {
            expParticle.OnGet();
            expParticle.OnExpReachedTarget += ExpParticle_OnExpReachedTarget;
            expParticle.OnCanBeReleased += ExpParticle_OnRelease;
            _activeParticles.Add(expParticle);
            CurrentlySpawnedObjectsCount++;
            expParticle.gameObject.SetActive(true);
        }

        private void OnRelease(ExpParticle expParticle)
        {
            expParticle.OnExpReachedTarget -= ExpParticle_OnExpReachedTarget;
            expParticle.OnCanBeReleased -= ExpParticle_OnRelease;
            expParticle.OnRelease();
            expParticle.gameObject.SetActive(false);
        }

        private static void DestroyParticle(ExpParticle expParticle)
        {
            if (expParticle == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(expParticle.gameObject);
            }
            else
            {
                DestroyImmediate(expParticle.gameObject);
            }
        }

        private void ExpParticle_OnRelease(object sender, EventArgs args)
        {
            if (sender is ExpParticle expParticle && _activeParticles.Remove(expParticle))
            {
                CurrentlySpawnedObjectsCount--;
                _expParticlePool.Release(expParticle);
                OnSpawnedEntityReleased?.Invoke(this, EventArgs.Empty);
            }
        }

        private void SpawnParticlesBasedOnExpAmount()
        {
            if (_queuedExpSpawns.Count == 0)
            {
                return;
            }

            while (_queuedExpSpawns.Count > 0)
            {
                ExpParticleSpawnData expParticleSpawnData = _queuedExpSpawns.Dequeue();
                float exp = expParticleSpawnData.Exp;
                Vector3 sphereCenterPos = expParticleSpawnData.Pos;

                ExpTresholdDevider expTresholdDevider = GetMatchingTresholdDivider(exp);

                float expPart = exp / expTresholdDevider.Divider;
                for (int i = 0; i < expTresholdDevider.Divider; i++)
                {
                    SpawnExpParticleOnRandomPointInSphere(expPart, sphereCenterPos);
                }
            }
        }

        private ExpTresholdDevider GetMatchingTresholdDivider(float exp)
        {
            for (int i = _expTresholdDeviders.Length - 1; i >= 0; i--)
            {
                if (_expTresholdDeviders[i].Treshold <= exp)
                {
                    return _expTresholdDeviders[i];
                }
            }

            return _expTresholdDeviders[0];
        }

        private void SpawnExpParticleOnRandomPointInSphere(float exp, Vector3 sphereCenterPos)
        {
            Vector3 randomPos = RandomUtility.GetRandomPointInSphere(sphereCenterPos, _spawningCircleRadius);
            randomPos.y = _particlesYOffset;

            ExpParticle expParticle = _expParticlePool.Get();
            expParticle.transform.SetParent(_expParticlesParent, false);
            expParticle.transform.position = randomPos;
            expParticle.transform.rotation = Quaternion.identity;
            expParticle.SetSizeAndMaterialBasedOnExpAmount(exp);
        }

        private void ExpParticle_OnExpReachedTarget(object sender, EventArgs e)
        {
            if (sender is ExpParticle expParticle)
            {
                expParticle.OnExpReachedTarget -= ExpParticle_OnExpReachedTarget;
                expParticle.CollectExp();
            }
        }
    }
}

