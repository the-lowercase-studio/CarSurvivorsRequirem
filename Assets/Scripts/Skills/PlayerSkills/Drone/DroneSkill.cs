using System;
using System.Collections.Generic;
using Assets.ScriptableObjects.Skills;
using Assets.ScriptableObjects.Skills.PlayerSkills.DroneSkill;
using Assets.Scripts.Enemies.Bosses;
using Assets.Scripts.Player;
using Assets.Scripts.ReflexDI;
using Assets.Scripts.Skills.PlayerSkills.Drone.Constants;
using Assets.Scripts.Spawners.Enemies;
using Assets.Scripts.VFX;
using Reflex.Attributes;
using UnityEngine;

namespace Assets.Scripts.Skills.PlayerSkills.Drone
{
    public class DroneSkill : UpgradeableSkill<DroneSkillUpgradeableConfigSO>
    {
        [Inject] private readonly IPlayerManager _playerManager = null;
        [Inject] private readonly IActiveEnemiesProvider _activeEnemiesProvider = null;
        [Inject] private readonly IBossEncounterService _bossEncounterService = null;
        [Inject] private readonly IExplosionVfxPool _explosionVfxPool = null;
        [Inject] private readonly Camera _mainCamera = null;
        [Inject] private readonly Reflex.Core.Container _container = null;

        [field: SerializeField] public override SkillInfoSO SkillInfo { get; protected set; }
        [SerializeField] private DroneSkillUpgradeableConfigSO _skillConfig;
        [SerializeField] private CombatDrone _dronePrefab;

        private readonly List<CombatDrone> _spawnedDrones = new List<CombatDrone>(DroneConstants.MAX_DRONES);
        private readonly DroneTargetCoordinator _targetCoordinator = new DroneTargetCoordinator();

        private Transform _injectionStagingParent;
        private float _targetEvalTimer;
        private bool _isSkillInitialized;
        private bool _isPlayerDead;

        protected override DroneSkillUpgradeableConfigSO _config
        {
            get { return _skillConfig; }
            set { _skillConfig = value; }
        }

        private void Awake()
        {
            _injectionStagingParent = ReflexPrefabInstantiator.CreateInactiveStagingParent(nameof(DroneSkill));
        }

        private void Update()
        {
            if (!_isSkillInitialized || _isPlayerDead)
            {
                return;
            }

            if (_playerManager != null && _playerManager.Health != null && !_playerManager.Health.IsAlive())
            {
                HandlePlayerDied();
                return;
            }

            StepDrones(Time.deltaTime);
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();

            for (int i = 0; i < _spawnedDrones.Count; i++)
            {
                if (_spawnedDrones[i] != null)
                {
                    _spawnedDrones[i].Shutdown();
                    Destroy(_spawnedDrones[i].gameObject);
                }
            }

            _spawnedDrones.Clear();

            if (_injectionStagingParent != null)
            {
                Destroy(_injectionStagingParent.gameObject);
                _injectionStagingParent = null;
            }
        }

        public override void Initialize()
        {
            if (_skillConfig == null)
            {
                throw new InvalidOperationException($"{nameof(DroneSkill)} requires {nameof(DroneSkillUpgradeableConfigSO)} assigned.");
            }

            if (_dronePrefab == null)
            {
                throw new InvalidOperationException($"{nameof(DroneSkill)} requires a {nameof(CombatDrone)} prefab assigned.");
            }

            base.Initialize();

            if (_isSkillInitialized)
            {
                return;
            }

            _isSkillInitialized = true;
            _isPlayerDead = false;
            _targetEvalTimer = 0f;

            SubscribeEvents();
            SyncDroneCount();
        }

        public void StepDrones(float scaledDeltaTime)
        {
            if (!_isSkillInitialized || _isPlayerDead || scaledDeltaTime <= 0f || !float.IsFinite(scaledDeltaTime))
            {
                return;
            }

            Vector3 playerPosition = GetPlayerPosition();

            if (_targetEvalTimer > 0f)
            {
                _targetEvalTimer -= scaledDeltaTime;
            }
            if (_targetEvalTimer <= 0f)
            {
                float interval = DroneConstants.TARGET_EVALUATION_INTERVAL;
                _targetEvalTimer = interval + _targetEvalTimer % interval;
                _targetCoordinator.ResolveTargets(
                    _spawnedDrones,
                    playerPosition,
                    _skillConfig.PlayerDetectionRadius,
                    _activeEnemiesProvider,
                    _bossEncounterService);
            }

            for (int i = 0; i < _spawnedDrones.Count; i++)
            {
                CombatDrone drone = _spawnedDrones[i];
                if (drone != null)
                {
                    drone.StepDrone(scaledDeltaTime, playerPosition);
                }
            }
        }

        private void SubscribeEvents()
        {
            if (_skillConfig.NumberOfDrones != null)
            {
                _skillConfig.NumberOfDrones.OnUpgrade += HandleNumberOfDronesUpgraded;
            }

            if (_skillConfig.MaxHealth != null)
            {
                _skillConfig.MaxHealth.OnUpgrade += HandleDroneHealthStatsUpgraded;
            }

            if (_skillConfig.HealthRegeneration != null)
            {
                _skillConfig.HealthRegeneration.OnUpgrade += HandleDroneHealthStatsUpgraded;
            }

            if (_playerManager != null && _playerManager.Health != null)
            {
                _playerManager.Health.OnNoHealth += HandlePlayerNoHealth;
            }
        }

        private void UnsubscribeEvents()
        {
            if (_skillConfig != null)
            {
                if (_skillConfig.NumberOfDrones != null)
                {
                    _skillConfig.NumberOfDrones.OnUpgrade -= HandleNumberOfDronesUpgraded;
                }

                if (_skillConfig.MaxHealth != null)
                {
                    _skillConfig.MaxHealth.OnUpgrade -= HandleDroneHealthStatsUpgraded;
                }

                if (_skillConfig.HealthRegeneration != null)
                {
                    _skillConfig.HealthRegeneration.OnUpgrade -= HandleDroneHealthStatsUpgraded;
                }
            }

            if (_playerManager != null && _playerManager.Health != null)
            {
                _playerManager.Health.OnNoHealth -= HandlePlayerNoHealth;
            }
        }

        private void SyncDroneCount()
        {
            int desiredCount = Mathf.Clamp(_skillConfig.NumberOfDrones.Value, 0, DroneConstants.MAX_DRONES);
            Vector3 playerPosition = GetPlayerPosition();

            while (_spawnedDrones.Count < desiredCount)
            {
                int slotIndex = _spawnedDrones.Count;
                CombatDrone drone = ReflexPrefabInstantiator.InstantiateInjectedObject(
                    _dronePrefab,
                    playerPosition,
                    Quaternion.identity,
                    null,
                    _container,
                    _injectionStagingParent);

                drone.Initialize(_skillConfig, _explosionVfxPool, _mainCamera, slotIndex, playerPosition);
                _spawnedDrones.Add(drone);
            }
        }

        private void HandleNumberOfDronesUpgraded(object sender, EventArgs e)
        {
            if (!_isSkillInitialized || _isPlayerDead)
            {
                return;
            }

            SyncDroneCount();
        }

        private void HandleDroneHealthStatsUpgraded(object sender, EventArgs e)
        {
            for (int i = 0; i < _spawnedDrones.Count; i++)
            {
                if (_spawnedDrones[i] != null)
                {
                    _spawnedDrones[i].SyncStatsFromConfig();
                }
            }
        }

        private void HandlePlayerNoHealth(object sender, EventArgs e)
        {
            HandlePlayerDied();
        }

        private void HandlePlayerDied()
        {
            if (_isPlayerDead)
            {
                return;
            }

            _isPlayerDead = true;
            for (int i = 0; i < _spawnedDrones.Count; i++)
            {
                if (_spawnedDrones[i] != null)
                {
                    _spawnedDrones[i].Shutdown();
                }
            }
        }

        private Vector3 GetPlayerPosition()
        {
            if (_playerManager != null && _playerManager.GameObject != null)
            {
                return _playerManager.GameObject.transform.position;
            }

            return transform.position;
        }
    }
}
