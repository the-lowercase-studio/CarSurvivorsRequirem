using System;
using System.Collections.Generic;
using Assets.Scripts.Audio;
using Assets.Scripts.Enemies;
using Assets.Scripts.Enemies.Base;
using Assets.Scripts.Extensions;
using Assets.Scripts.HealthSystem;
using Assets.Scripts.LayerMasks;
using Assets.Scripts.Player;
using Assets.Scripts.Player.Car;
using Assets.Scripts.PowerUps.Config;
using Assets.Scripts.PowerUps.Constants;
using Assets.Scripts.PowerUps.Freeze;
using Assets.Scripts.StatusEffects;
using Reflex.Attributes;
using UnityEngine;

namespace Assets.Scripts.PowerUps.FireTails
{
    public interface IFireTailsService
    {
        bool IsActive { get; }
        float RemainingSeconds { get; }
    }

    public class FireTailsService : MonoBehaviour, IFireTailsService
    {
        private readonly struct FireHazardNode
        {
            public Vector3 Position { get; }
            public double ExpireCombatTime { get; }

            public FireHazardNode(Vector3 position, double expireCombatTime)
            {
                Position = position;
                ExpireCombatTime = expireCombatTime;
            }
        }

        private readonly struct TireTrack
        {
            public Vector3 Candidate { get; }
            public double SampleTime { get; }
            public float SpacingRemainder { get; }
            public bool HasSample { get; }

            public TireTrack(Vector3 candidate, double sampleTime, float spacingRemainder)
            {
                Candidate = candidate;
                SampleTime = sampleTime;
                SpacingRemainder = spacingRemainder;
                HasSample = true;
            }
        }

        private readonly struct BurnSchedule
        {
            public double NextTickTime { get; }
            public int LastObservedScan { get; }

            public BurnSchedule(double nextTickTime, int lastObservedScan)
            {
                NextTickTime = nextTickTime;
                LastObservedScan = lastObservedScan;
            }
        }

        [Inject] private readonly ICollectibleDropNotifier _collectibleDropNotifier = null;
        [Inject] private readonly IPlayerManager _playerManager = null;
        [Inject] private readonly ITimeFreezeState _timeFreezeState = null;

        [SerializeField, Tooltip("Configuration asset defining Fire Tails duration, hazard lifetime, DoT, slow, and query interval parameters.")]
        private FireTailsConfigSO _config;

        [SerializeField, Tooltip("Optional audio player for Fire Tails activation, ignition, and expiration SFX.")]
        private AudioClipPlayer _audioClipPlayer;

        private readonly PowerUpTimer _timer = new PowerUpTimer();
        private readonly FireHazardNode[] _hazardNodes = new FireHazardNode[FireTailsConstants.MAX_HAZARD_NODES];
        private int _activeHazardNodeCount;
        private readonly TireTrack[] _tireTracks = new TireTrack[FireTailsConstants.REAR_TIRE_TRACK_COUNT];
        private readonly Vector3[] _segmentGroundPoints = new Vector3[FireTailsConstants.MAX_TRACK_PROBES_PER_STEP];
        private readonly Collider[] _overlapBuffer = new Collider[FireTailsConstants.OVERLAP_COLLIDER_BUFFER_SIZE];
        private readonly HashSet<IDamageable> _touchedDamageablesThisScan = new HashSet<IDamageable>();
        private readonly Dictionary<IDamageable, Vector3> _hitPositionByTargetThisScan = new Dictionary<IDamageable, Vector3>(FireTailsConstants.TARGET_TRACKING_INITIAL_CAPACITY);
        private readonly Dictionary<IDamageable, BurnSchedule> _burnSchedules = new Dictionary<IDamageable, BurnSchedule>(FireTailsConstants.TARGET_TRACKING_INITIAL_CAPACITY);
        private readonly List<IDamageable> _staleTargetsScratch = new List<IDamageable>(FireTailsConstants.TARGET_TRACKING_INITIAL_CAPACITY);
        private readonly HashSet<IMovementController> _slowedMoversThisScan = new HashSet<IMovementController>();
        private readonly List<IMovementController> _slowedMoversPreviousScan = new List<IMovementController>(FireTailsConstants.TARGET_TRACKING_INITIAL_CAPACITY);
        private double _combatClock;
        private double _nextOverlapScanCombatTime;
        private int _combatLifetime;
        private int _scanIndex;
        private bool _wasDriftingWithFireTails;
        private bool _hasStarted;

        public bool IsActive
        {
            get
            {
                return _timer.IsRunning;
            }
        }

        public float RemainingSeconds
        {
            get
            {
                return _timer.Remaining;
            }
        }

        private void Awake()
        {
            if (_config == null)
            {
                throw new InvalidOperationException("FireTailsService requires an authored FireTailsConfigSO.");
            }

            _config.ValidateConfiguration();
        }

        private void OnEnable()
        {
            if (_timeFreezeState != null)
            {
                _timeFreezeState.OnFrozenChanged += HandleFrozenChanged;
            }

            if (_hasStarted)
            {
                if (_timeFreezeState != null)
                {
                    HandleFrozenChanged(_timeFreezeState.IsFrozen);
                }

                SubscribeToPlayerEvents();
            }
        }

        private void Start()
        {
            _playerManager?.CarVfxEffectsController?.ConfigureFireTailsTimings(_config.HazardLifetimeSeconds, _config.TrailFadeOutDuration);
            if (_timeFreezeState != null)
            {
                HandleFrozenChanged(_timeFreezeState.IsFrozen);
            }

            _hasStarted = true;
            SubscribeToPlayerEvents();
        }

        private void Update()
        {
            if (_playerManager != null && _playerManager.Health != null && !_playerManager.Health.IsAlive())
            {
                DeactivateAndClearAllImmediate();
                return;
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f || (_timeFreezeState != null && _timeFreezeState.IsFrozen))
            {
                return;
            }

            double stepStartTime = _combatClock;
            _combatClock += deltaTime;
            if (_timer.IsRunning)
            {
                float emissionTime = Mathf.Min(deltaTime, _timer.Remaining);
                UpdateDriftHazardEmission(stepStartTime + emissionTime, emissionTime / deltaTime);
                if (_timer.Tick(deltaTime))
                {
                    EndActiveEmission();
                }
            }

            if (_activeHazardNodeCount > 0 || _slowedMoversPreviousScan.Count > 0 || _burnSchedules.Count > 0)
            {
                int i = 0;
                while (i < _activeHazardNodeCount)
                {
                    if (_combatClock >= _hazardNodes[i].ExpireCombatTime)
                    {
                        _activeHazardNodeCount--;
                        _hazardNodes[i] = _hazardNodes[_activeHazardNodeCount];
                    }
                    else
                    {
                        i++;
                    }
                }

                if (_combatClock >= _nextOverlapScanCombatTime || (_activeHazardNodeCount == 0 && _slowedMoversPreviousScan.Count > 0))
                {
                    if (_combatClock >= _nextOverlapScanCombatTime)
                    {
                        _nextOverlapScanCombatTime = AdvanceDeadline(_nextOverlapScanCombatTime, _config.OverlapCheckIntervalSeconds);
                    }
                    EvaluateHazardCombatOverlaps();
                }
            }
        }

        private void OnDisable()
        {
            if (_timeFreezeState != null)
            {
                _timeFreezeState.OnFrozenChanged -= HandleFrozenChanged;
            }
            if (_collectibleDropNotifier != null)
            {
                _collectibleDropNotifier.OnPowerUpCollected -= HandlePowerUpCollected;
            }

            if (_playerManager != null && _playerManager.Health != null)
            {
                _playerManager.Health.OnNoHealth -= HandlePlayerNoHealth;
            }

            DeactivateAndClearAllImmediate();
        }

        private void SubscribeToPlayerEvents()
        {
            if (_collectibleDropNotifier != null)
            {
                _collectibleDropNotifier.OnPowerUpCollected += HandlePowerUpCollected;
            }

            if (_playerManager != null && _playerManager.Health != null)
            {
                _playerManager.Health.OnNoHealth += HandlePlayerNoHealth;
            }
        }

        private void HandleFrozenChanged(bool isFrozen)
        {
            if (isFrozen)
            {
                Array.Clear(_tireTracks, 0, _tireTracks.Length);
            }
            _playerManager?.CarVfxEffectsController?.SetFireTailsFrozen(isFrozen);
        }

        private void HandlePowerUpCollected(PowerUpType powerUpType)
        {
            if (!isActiveAndEnabled || powerUpType != PowerUpType.FireTails)
            {
                return;
            }

            _timer.Start(_config.DurationSeconds);
            Array.Clear(_tireTracks, 0, _tireTracks.Length);

            _playerManager?.CarVfxEffectsController?.SetFireTailsActive(true);
            _audioClipPlayer?.PlayOneShot(PowerUpConstants.SFX_FIRE_TAILS_START);
        }

        private void HandlePlayerNoHealth(object sender, EventArgs e)
        {
            DeactivateAndClearAllImmediate();
        }

        private void EndActiveEmission()
        {
            _wasDriftingWithFireTails = false;
            Array.Clear(_tireTracks, 0, _tireTracks.Length);
            _playerManager?.CarVfxEffectsController?.SetFireTailsActive(false);
            _audioClipPlayer?.PlayOneShot(PowerUpConstants.SFX_FIRE_TAILS_EXPIRE);
        }

        private void DeactivateAndClearAllImmediate()
        {
            _timer.Stop();
            _combatLifetime++;
            _wasDriftingWithFireTails = false;
            Array.Clear(_tireTracks, 0, _tireTracks.Length);

            _playerManager?.CarVfxEffectsController?.SetFireTailsActive(false);

            for (int i = 0; i < _slowedMoversPreviousScan.Count; i++)
            {
                IMovementController mover = _slowedMoversPreviousScan[i];
                if (mover != null)
                {
                    mover.SetMovementSpeedMultiplier(FireTailsConstants.NORMAL_SPEED_MULTIPLIER);
                }
            }

            _slowedMoversPreviousScan.Clear();
            _slowedMoversThisScan.Clear();
            _touchedDamageablesThisScan.Clear();
            _hitPositionByTargetThisScan.Clear();
            _burnSchedules.Clear();
            _activeHazardNodeCount = 0;
            _nextOverlapScanCombatTime = _combatClock;
        }

        private void UpdateDriftHazardEmission(double sampleTime, float stepFraction)
        {
            if (_playerManager == null)
            {
                return;
            }

            ICarController car = _playerManager.CarController;
            ICarVfxEffectsController carVfx = _playerManager.CarVfxEffectsController;

            if (car == null || carVfx == null || !car.IsGrounded || !car.IsDrifting)
            {
                Array.Clear(_tireTracks, 0, _tireTracks.Length);
                _wasDriftingWithFireTails = false;
                return;
            }

            if (!_wasDriftingWithFireTails)
            {
                _wasDriftingWithFireTails = true;
                _audioClipPlayer?.PlayOneShot(PowerUpConstants.SFX_FIRE_TAILS_IGNITE);
            }

            int tracksToSample = Mathf.Min(FireTailsConstants.REAR_TIRE_TRACK_COUNT, carVfx.RearDriftEmitterCount);
            for (int trackIndex = 0; trackIndex < tracksToSample; trackIndex++)
            {
                ref TireTrack track = ref _tireTracks[trackIndex];
                if (!carVfx.TryGetRearDriftEmitterWorldCandidate(trackIndex, out Vector3 candidate))
                {
                    track = default;
                    continue;
                }

                // At expiration only the active fraction of the observed segment can emit.
                if (stepFraction < 1f)
                {
                    if (!track.HasSample)
                    {
                        continue;
                    }
                    candidate = Vector3.Lerp(track.Candidate, candidate, stepFraction);
                }

                if (!car.TryGetTireGroundContact(candidate, out RaycastHit groundHit))
                {
                    track = default;
                    continue;
                }

                float remainder = 0f;
                if (!track.HasSample || !TryEmitTrackSegment(car, in track, candidate, sampleTime, out remainder))
                {
                    AddHazardNode(groundHit.point, sampleTime);
                }

                track = new TireTrack(candidate, sampleTime, remainder);
            }
        }

        private bool TryEmitTrackSegment(ICarController car, in TireTrack track, Vector3 candidate, double sampleTime, out float remainder)
        {
            remainder = 0f;
            float spacing = _config.SpawnIntervalDistance;
            float distance = Vector3.Distance(track.Candidate, candidate);
            float probeSpacing = Mathf.Min(spacing, FireTailsConstants.GROUND_CONTINUITY_PROBE_SPACING);
            if (!float.IsFinite(distance) || distance > _segmentGroundPoints.Length * probeSpacing)
            {
                return false;
            }
            if (distance == 0f)
            {
                remainder = track.SpacingRemainder;
                return true;
            }

            int groundIntervals = Mathf.CeilToInt(distance / probeSpacing);
            int emissionCount = Mathf.FloorToInt((track.SpacingRemainder + distance) / spacing);
            if (groundIntervals - 1 + emissionCount > _segmentGroundPoints.Length)
            {
                return false;
            }

            // Validate the whole segment before creating any nodes along it.
            for (int i = 1; i < groundIntervals; i++)
            {
                Vector3 groundSample = Vector3.Lerp(track.Candidate, candidate, (float)i / groundIntervals);
                if (!car.TryGetTireGroundContact(groundSample, out _))
                {
                    return false;
                }
            }

            float nextDistance = spacing - track.SpacingRemainder;
            for (int i = 0; i < emissionCount; i++)
            {
                Vector3 emissionSample = Vector3.Lerp(track.Candidate, candidate, (nextDistance + i * spacing) / distance);
                if (!car.TryGetTireGroundContact(emissionSample, out RaycastHit hit))
                {
                    return false;
                }
                _segmentGroundPoints[i] = hit.point;
            }

            for (int i = 0; i < emissionCount; i++)
            {
                float fraction = Mathf.Clamp01((nextDistance + i * spacing) / distance);
                double emissionTime = track.SampleTime + (sampleTime - track.SampleTime) * fraction;
                AddHazardNode(_segmentGroundPoints[i], emissionTime);
            }

            remainder = Mathf.Clamp(track.SpacingRemainder + distance - emissionCount * spacing, 0f, spacing);
            return true;
        }

        private double AdvanceDeadline(double deadline, float interval)
        {
            return _combatClock + (interval - (_combatClock - deadline) % interval);
        }

        private void AddHazardNode(Vector3 position, double emissionTime)
        {
            if (_activeHazardNodeCount == 0)
            {
                _nextOverlapScanCombatTime = _combatClock;
            }

            FireHazardNode node = new FireHazardNode(
                position + Vector3.up * FireTailsConstants.GROUND_SURFACE_OFFSET,
                emissionTime + _config.HazardLifetimeSeconds);

            if (_activeHazardNodeCount < FireTailsConstants.MAX_HAZARD_NODES)
            {
                _hazardNodes[_activeHazardNodeCount++] = node;
            }
            else
            {
                int oldestIndex = 0;
                double oldestExpiry = _hazardNodes[0].ExpireCombatTime;
                for (int i = 1; i < FireTailsConstants.MAX_HAZARD_NODES; i++)
                {
                    if (_hazardNodes[i].ExpireCombatTime < oldestExpiry)
                    {
                        oldestExpiry = _hazardNodes[i].ExpireCombatTime;
                        oldestIndex = i;
                    }
                }

                _hazardNodes[oldestIndex] = node;
            }
        }

        private void EvaluateHazardCombatOverlaps()
        {
            int combatLifetime = _combatLifetime;
            int previousScan = _scanIndex++;
            _touchedDamageablesThisScan.Clear();
            _hitPositionByTargetThisScan.Clear();
            _slowedMoversThisScan.Clear();

            for (int i = 0; i < _activeHazardNodeCount; i++)
            {
                int hitCount = Physics.OverlapSphereNonAlloc(
                    _hazardNodes[i].Position,
                    _config.HazardRadius,
                    _overlapBuffer,
                    EntityLayers.Enemies,
                    QueryTriggerInteraction.Collide);

                for (int h = 0; h < hitCount; h++)
                {
                    Collider col = _overlapBuffer[h];
                    if (col == null || !col.enabled)
                    {
                        continue;
                    }

                    IDamageable damageable;
                    if (!col.TryGetComponent(out damageable))
                    {
                        damageable = col.GetComponentInParent<IDamageable>();
                    }

                    if (damageable != null)
                    {
                        _touchedDamageablesThisScan.Add(damageable);
                        if (damageable is IPositionalDamageable)
                        {
                            _hitPositionByTargetThisScan[damageable] = col.ClosestPoint(_hazardNodes[i].Position);
                        }
                    }

                    if (EntityLayers.Enemy.ContainsLayer(col.gameObject.layer))
                    {
                        IMovementController mover;
                        if (!col.TryGetComponent(out mover))
                        {
                            mover = col.GetComponentInParent<IMovementController>();
                        }

                        if (mover != null && _slowedMoversThisScan.Add(mover))
                        {
                            mover.SetMovementSpeedMultiplier(_config.SlowFactor);
                        }
                    }
                }
            }

            for (int i = 0; i < _slowedMoversPreviousScan.Count; i++)
            {
                IMovementController mover = _slowedMoversPreviousScan[i];
                if (mover != null && !_slowedMoversThisScan.Contains(mover))
                {
                    mover.SetMovementSpeedMultiplier(FireTailsConstants.NORMAL_SPEED_MULTIPLIER);
                }
            }

            _slowedMoversPreviousScan.Clear();
            foreach (IMovementController mover in _slowedMoversThisScan)
            {
                _slowedMoversPreviousScan.Add(mover);
            }

            foreach (IDamageable target in _touchedDamageablesThisScan)
            {
                if (target is UnityEngine.Object unityObj && unityObj == null)
                {
                    continue;
                }

                bool hasSchedule = _burnSchedules.TryGetValue(target, out BurnSchedule schedule);
                bool isDue = !hasSchedule || _combatClock >= schedule.NextTickTime;
                double nextTickTime = schedule.NextTickTime;
                if (isDue)
                {
                    nextTickTime = hasSchedule && schedule.LastObservedScan == previousScan
                        ? AdvanceDeadline(schedule.NextTickTime, _config.TickIntervalSeconds)
                        : _combatClock + _config.TickIntervalSeconds;
                }
                _burnSchedules[target] = new BurnSchedule(nextTickTime, _scanIndex);

                if (isDue)
                {
                    if (target is IPositionalDamageable positionalTarget
                        && _hitPositionByTargetThisScan.TryGetValue(target, out Vector3 hitPosition))
                    {
                        positionalTarget.TakeDamage(_config.DamagePerTick, hitPosition);
                    }
                    else
                    {
                        target.TakeDamage(_config.DamagePerTick);
                    }

                    if (combatLifetime != _combatLifetime)
                    {
                        return;
                    }
                }
            }

            _staleTargetsScratch.Clear();
            foreach (KeyValuePair<IDamageable, BurnSchedule> kvp in _burnSchedules)
            {
                IDamageable target = kvp.Key;
                if (target is UnityEngine.Object unityObj && unityObj == null)
                {
                    _staleTargetsScratch.Add(target);
                }
                else if (_combatClock >= kvp.Value.NextTickTime && !_touchedDamageablesThisScan.Contains(target))
                {
                    _staleTargetsScratch.Add(target);
                }
            }

            for (int i = 0; i < _staleTargetsScratch.Count; i++)
            {
                _burnSchedules.Remove(_staleTargetsScratch[i]);
            }
        }
    }
}
