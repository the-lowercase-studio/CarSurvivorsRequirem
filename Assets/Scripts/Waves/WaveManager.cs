using System;
using Assets.Scripts.GameFlow;
using Assets.Scripts.GameFlow.Config;
using Assets.Scripts.PowerUps.Freeze;
using Assets.Scripts.Spawners.Enemies;
using Reflex.Attributes;
using UnityEngine;

namespace Assets.Scripts.Waves
{
    public interface IWaveFreezer
    {
        bool IsFrozen { get; set; }
    }

    public interface IStandardWaveSource
    {
        event Action<int> OnStandardWaveSpawned;
    }

    public class WaveManager : MonoBehaviour, IWaveFreezer, IStandardWaveSource
    {
        [Inject] private readonly IEnemyWaveSpawner _enemiesSpawner = null;
        [Inject] private readonly ITimeFreezeState _timeFreezeState = null;
        [Inject] private readonly IRunSessionService _runSessionService = null;

        [SerializeField] private WaveConfig _config;

        private float _currentSpawnWaveDelay;
        private float _effectiveWaveDelay;
        private float _effectiveGrowthMultiplier;
        private ushort _maxEnemiesInWave;
        private ushort _maxEnemiesInWaveCap = ushort.MaxValue;
        private bool _hasStartedWave;
        private bool _isWaitingToRetry;
        private int _dispatchedWaveCount;

        public bool IsFrozen { get; set; }
        public event Action<int> OnStandardWaveSpawned;

        private void Start()
        {
            float firstWaveDelay = _config != null ? _config.FirstWaveDelay : 1f;
            float baseWaveDelay = _config != null ? _config.StartSpawnWaveDelay : 8f;
            ushort baseInitialMax = _config != null ? _config.InitialMaxEnemiesInWave : (ushort)4;
            float baseGrowthMultiplier = _config != null ? _config.MaxEnemiesInWaveMultiplier : 1.2f;

            TierEnemySpawningConfig tierSpawning = _runSessionService?.ActiveTierConfig?.EnemySpawning;
            if (tierSpawning != null)
            {
                _effectiveWaveDelay = Mathf.Max(0.1f, baseWaveDelay * tierSpawning.WaveDelayMultiplier);
                _effectiveGrowthMultiplier = Mathf.Max(0.1f, baseGrowthMultiplier * tierSpawning.WaveGrowthMultiplier);
                _maxEnemiesInWaveCap = (ushort)Mathf.Max(1, tierSpawning.MaxEnemiesInWaveCap);
                int scaledInitial = Mathf.RoundToInt(baseInitialMax * tierSpawning.WaveInitialCountMultiplier);
                _maxEnemiesInWave = (ushort)Mathf.Clamp(scaledInitial, 1, _maxEnemiesInWaveCap);
            }
            else
            {
                _effectiveWaveDelay = Mathf.Max(0.1f, baseWaveDelay);
                _effectiveGrowthMultiplier = Mathf.Max(0.1f, baseGrowthMultiplier);
                _maxEnemiesInWaveCap = ushort.MaxValue;
                _maxEnemiesInWave = (ushort)Mathf.Clamp(baseInitialMax, 1, _maxEnemiesInWaveCap);
            }

            _currentSpawnWaveDelay = firstWaveDelay;
        }

        private void Update()
        {
            AdvanceWaves(Time.deltaTime);
        }

        public void AdvanceWaves(float deltaTime)
        {
            if (deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            {
                return;
            }

            if (IsFrozen || (_timeFreezeState != null && _timeFreezeState.IsFrozen))
            {
                return;
            }

            WavesProcess(deltaTime);
        }

        private void WavesProcess(float deltaTime)
        {
            bool canStartOnClear = _hasStartedWave && !_isWaitingToRetry
                && _enemiesSpawner.CurrentlySpawnedObjectsCount == 0;
            if (!canStartOnClear && _currentSpawnWaveDelay > 0f)
            {
                _currentSpawnWaveDelay -= deltaTime;
                if (_currentSpawnWaveDelay > 0f)
                {
                    return;
                }
            }

            // Excess time may shift the next timed wave, but cannot queue another spawn.
            float overshoot = canStartOnClear ? 0f : -_currentSpawnWaveDelay % _effectiveWaveDelay;
            _currentSpawnWaveDelay = _effectiveWaveDelay - overshoot;
            _isWaitingToRetry = _enemiesSpawner.SpawnWave(_maxEnemiesInWave) == 0;
            if (_isWaitingToRetry)
            {
                _currentSpawnWaveDelay = _effectiveWaveDelay;
            }
            else
            {
                _hasStartedWave = true;
                float maxEnemiesInWave = _maxEnemiesInWave * _effectiveGrowthMultiplier;
                _maxEnemiesInWave = maxEnemiesInWave < _maxEnemiesInWaveCap
                    ? (ushort)Mathf.Max(1, Mathf.RoundToInt(maxEnemiesInWave))
                    : _maxEnemiesInWaveCap;
            }

            // Elite rolls follow dispatch attempts, even when the regular batch places nothing.
            int dispatchedWave = ++_dispatchedWaveCount;
            OnStandardWaveSpawned?.Invoke(dispatchedWave);
        }
    }
}
