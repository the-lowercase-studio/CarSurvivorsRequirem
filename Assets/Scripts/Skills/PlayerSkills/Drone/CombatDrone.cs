using System;
using System.Collections.Generic;
using Assets.ScriptableObjects.Skills.PlayerSkills.DroneSkill;
using Assets.Scripts.Audio;
using Assets.Scripts.Effects;
using Assets.Scripts.Enemies.Base;
using Assets.Scripts.HealthSystem;
using Assets.Scripts.LayerMasks;
using Assets.Scripts.LayerMasks.Constants;
using Assets.Scripts.Skills.PlayerSkills.Drone.Constants;
using Assets.Scripts.StatusEffects;
using Assets.Scripts.VFX;
using UnityEngine;

namespace Assets.Scripts.Skills.PlayerSkills.Drone
{
    public interface IDroneAggroTarget
    {
        bool IsTargetable { get; }
        Vector3 WorldPosition { get; }
        Collider HurtboxCollider { get; }
        IDamageable Damageable { get; }
    }

    public enum DroneState
    {
        IdleAtAnchor,
        ReturningToAnchor,
        ApproachingTarget,
        OrbitingAndFiring,
        Respawning
    }

    public class CombatDrone : MonoBehaviour, IDroneAggroTarget, IDamageable, IHealthy
    {
        [Header("Required Mechanical References")]
        [Tooltip("Root visual transform rotated toward targets and animated with hover bobbing.")]
        [SerializeField] private Transform _visual;
        [Tooltip("Muzzle tip transform oriented along the minigun barrel forward (+Z) axis.")]
        [SerializeField] private Transform _gunTip;
        [Tooltip("Trigger capsule hurtbox on the Drone physics layer.")]
        [SerializeField] private Collider _hurtboxCollider;
        [Tooltip("RegenativeHealth component on the drone root.")]
        [SerializeField] private RegenativeHealth _health;
        [Tooltip("World-space HealthBar canvas root positioned below the drone.")]
        [SerializeField] private GameObject _healthBarRoot;

        [Header("Optional Presentation & Sensory References")]
        [Tooltip("Optional FaceMainCameraDirection component on the world-space health bar.")]
        [SerializeField] private FaceMainCameraDirection _faceMainCameraDirection;
        [Tooltip("Optional muzzle flash VFX player.")]
        [SerializeField] private VFXPlayer _muzzleFlashVFXPlayer;
        [Tooltip("Optional audio player for Shoot and Death sound keys.")]
        [SerializeField] private AudioClipPlayer _audioClipPlayer;
        [Tooltip("Optional ballistic tracer particle system.")]
        [SerializeField] private ParticleSystem _tracerParticleSystem;
        [Tooltip("Optional impact sparks particle system.")]
        [SerializeField] private ParticleSystem _impactParticleSystem;

        private readonly HashSet<Enemy> _aggroedEnemies = new HashSet<Enemy>();
        private readonly List<Enemy> _aggroCleanupBuffer = new List<Enemy>(32);

        private DroneSkillUpgradeableConfigSO _config;
        private IExplosionVfxPool _explosionVfxPool;
        private VFXPlayConfig _muzzleVfxConfig;
        private DroneTargetInfo _currentTarget;
        private DroneState _state = DroneState.IdleAtAnchor;
        private Vector3 _anchorOffset;
        private Vector3 _visualBaseLocalPosition;
        private float _shotTimer;
        private float _respawnTimer;
        private float _postKillRetargetTimer;
        private float _orbitAngle;
        private float _orbitDirection = 1f;
        private float _orbitFlipCooldownTimer;
        private float _hoverBobTime;
        private float _yawVelocity;
        private bool _isInitialized;
        private bool _isShutDown;

        public IHealth Health
        {
            get { return _health; }
        }

        public bool IsTargetable
        {
            get
            {
                return _isInitialized
                    && !_isShutDown
                    && _state != DroneState.Respawning
                    && gameObject.activeInHierarchy
                    && _health != null
                    && _health.IsAlive()
                    && _hurtboxCollider != null
                    && _hurtboxCollider.enabled;
            }
        }

        public Vector3 WorldPosition
        {
            get { return transform.position; }
        }

        public Collider HurtboxCollider
        {
            get { return _hurtboxCollider; }
        }

        public IDamageable Damageable
        {
            get { return this; }
        }

        public bool CanAcquireTarget
        {
            get
            {
                return _isInitialized
                    && !_isShutDown
                    && _state != DroneState.Respawning
                    && _postKillRetargetTimer <= 0f
                    && _health != null
                    && _health.IsAlive();
            }
        }

        public float OrbitAngle
        {
            get { return _orbitAngle; }
        }

        public DroneTargetInfo CurrentTarget
        {
            get { return _currentTarget; }
        }

        public DroneState State
        {
            get { return _state; }
        }

        public Vector3 GunTipPosition
        {
            get { return _gunTip != null ? _gunTip.position : transform.position; }
        }

        public event Action<CombatDrone> OnDroneDestroyed;

        private void Awake()
        {
            ValidateReferences();
            _visualBaseLocalPosition = _visual.localPosition;
            _muzzleVfxConfig = new VFXPlayConfig();
        }

        private void OnDisable()
        {
            ClearAggroedEnemies();

            if (_health != null)
            {
                _health.OnNoHealth -= HandleNoHealth;
            }
        }

        public void ValidateReferences()
        {
            if (_visual == null || _gunTip == null || _hurtboxCollider == null || _health == null || _healthBarRoot == null)
            {
                throw new InvalidOperationException($"{nameof(CombatDrone)} on '{name}' requires _visual, _gunTip, _hurtboxCollider, _health, and _healthBarRoot.");
            }

            int droneLayer = LayerMask.NameToLayer(LayerMaskConstants.DRONE);
            if (droneLayer >= 0 && gameObject.layer != droneLayer)
            {
                throw new InvalidOperationException($"{nameof(CombatDrone)} on '{name}' must be on physics layer '{LayerMaskConstants.DRONE}'.");
            }
        }

        public void Initialize(
            DroneSkillUpgradeableConfigSO config,
            IExplosionVfxPool explosionVfxPool,
            Camera mainCamera,
            int slotIndex,
            Vector3 initialPlayerPosition)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            ValidateReferences();
            _config = config;
            _explosionVfxPool = explosionVfxPool;
            _isShutDown = false;
            _isInitialized = true;

            if (_faceMainCameraDirection != null && mainCamera != null)
            {
                _faceMainCameraDirection.Initialize(mainCamera);
            }

            _anchorOffset = GenerateAnchorOffset(slotIndex, _config.AnchorInnerRadius, _config.AnchorOuterRadius);
            _orbitAngle = (slotIndex * 120f) * Mathf.Deg2Rad;
            _orbitDirection = 1f;
            _orbitFlipCooldownTimer = 0f;
            _hoverBobTime = slotIndex * 1.3f;
            _shotTimer = 0f;
            _respawnTimer = 0f;
            _postKillRetargetTimer = 0f;
            _yawVelocity = 0f;

            ApplyStatsFromConfig(resetHealthToFull: true);
            transform.position = ResolveClearHoverPosition(GetDesiredAnchorPosition(initialPlayerPosition), initialPlayerPosition);
            SetOperationalVisualsActive(true);
            _state = DroneState.IdleAtAnchor;

            _health.OnNoHealth -= HandleNoHealth;
            _health.OnNoHealth += HandleNoHealth;
        }

        public void SyncStatsFromConfig()
        {
            if (!_isInitialized || _config == null)
            {
                return;
            }

            ApplyStatsFromConfig(resetHealthToFull: false);
        }

        public void SetFormationOrbitAngle(float orbitAngleRadians)
        {
            _orbitAngle = orbitAngleRadians;
        }

        public void SetTarget(DroneTargetInfo target)
        {
            if (!target.IsValid)
            {
                ClearTarget();
                return;
            }

            bool isNewTarget = !_currentTarget.IsSameTarget(in target);
            _currentTarget = target;
            _postKillRetargetTimer = 0f;

            if (isNewTarget)
            {
                Vector3 targetCenter = target.GetTargetWorldPosition();
                Vector3 offsetFromTarget = transform.position - targetCenter;
                if ((offsetFromTarget.x * offsetFromTarget.x + offsetFromTarget.z * offsetFromTarget.z) > 0.0001f)
                {
                    _orbitAngle = Mathf.Atan2(offsetFromTarget.z, offsetFromTarget.x);
                }
            }

            if (_state != DroneState.Respawning)
            {
                float distSqr = GetHorizontalSqrDistance(transform.position, target.GetTargetWorldPosition());
                float effectiveAttackRadius = target.GetHorizontalRadius() + _config.DroneAttackRadius;
                float attackRadiusSqr = effectiveAttackRadius * effectiveAttackRadius;
                _state = distSqr <= attackRadiusSqr ? DroneState.OrbitingAndFiring : DroneState.ApproachingTarget;
            }
        }

        public void ClearTarget()
        {
            _currentTarget = default;
            if (_state != DroneState.Respawning)
            {
                _state = DroneState.IdleAtAnchor;
            }
        }

        public void Shutdown()
        {
            _isShutDown = true;
            _currentTarget = default;
            _postKillRetargetTimer = 0f;
            _yawVelocity = 0f;
            ClearAggroedEnemies();
            SetOperationalVisualsActive(false);

            if (_tracerParticleSystem != null)
            {
                _tracerParticleSystem.Clear();
            }

            if (_impactParticleSystem != null)
            {
                _impactParticleSystem.Clear();
            }
        }

        public void StepDrone(float scaledDeltaTime, Vector3 playerPosition)
        {
            if (!_isInitialized || _isShutDown || scaledDeltaTime <= 0f || !float.IsFinite(scaledDeltaTime))
            {
                return;
            }

            if (_state == DroneState.Respawning)
            {
                _respawnTimer -= scaledDeltaTime;
                if (_respawnTimer <= 0f)
                {
                    RespawnAtAnchor(playerPosition);
                }

                return;
            }

            float shotOvershoot = _shotTimer > 0f && _state == DroneState.OrbitingAndFiring
                ? Mathf.Max(0f, scaledDeltaTime - _shotTimer)
                : 0f;
            _shotTimer = Mathf.Max(0f, _shotTimer - scaledDeltaTime);
            _postKillRetargetTimer = Mathf.Max(0f, _postKillRetargetTimer - scaledDeltaTime);
            _orbitFlipCooldownTimer = Mathf.Max(0f, _orbitFlipCooldownTimer - scaledDeltaTime);
            UpdateHoverBobbing(scaledDeltaTime);

            if (!_currentTarget.IsValid)
            {
                if (_postKillRetargetTimer > 0f)
                {
                    _state = DroneState.IdleAtAnchor;
                    _yawVelocity = 0f;
                    return;
                }

                StepIdleOrReturnToAnchor(scaledDeltaTime, playerPosition);
                return;
            }

            if (!_currentTarget.IsTargetAliveAndActive())
            {
                bool targetWasKilled = _currentTarget.Health != null && !_currentTarget.Health.IsAlive();
                ClearTarget();
                if (targetWasKilled && _config != null && _config.PostKillRetargetDelay > 0f)
                {
                    _postKillRetargetTimer = _config.PostKillRetargetDelay;
                    _state = DroneState.IdleAtAnchor;
                    _yawVelocity = 0f;
                    return;
                }

                StepIdleOrReturnToAnchor(scaledDeltaTime, playerPosition);
                return;
            }

            Vector3 targetCenter = _currentTarget.GetTargetWorldPosition();
            float targetHorizontalRadius = _currentTarget.GetHorizontalRadius();
            float effectiveAttackRadius = targetHorizontalRadius + _config.DroneAttackRadius;
            float effectiveOrbitRadius = Mathf.Max(DroneConstants.MIN_TARGET_ORBIT_RADIUS, targetHorizontalRadius + _config.CombatOrbitRadius);
            float horizontalDistSqr = GetHorizontalSqrDistance(transform.position, targetCenter);
            float attackRadiusSqr = effectiveAttackRadius * effectiveAttackRadius;

            if (horizontalDistSqr > attackRadiusSqr)
            {
                _state = DroneState.ApproachingTarget;
                StepApproachingTarget(scaledDeltaTime, targetCenter, effectiveOrbitRadius);
            }
            else
            {
                _state = DroneState.OrbitingAndFiring;
                StepOrbitingAndFiring(scaledDeltaTime, targetCenter, effectiveOrbitRadius, shotOvershoot);
            }
        }

        public void TakeDamage(float damage)
        {
            if (!IsTargetable || damage <= 0f)
            {
                return;
            }

            _health.DecreaseHealth(damage);
        }

        public void TakeFullHpDamage()
        {
            if (!IsTargetable)
            {
                return;
            }

            _health.DecreaseHealth(_health.CurrentHealth);
        }

        private void ApplyStatsFromConfig(bool resetHealthToFull)
        {
            if (resetHealthToFull)
            {
                _health.MaxHealth = _config.MaxHealth.Value;
                _health.ResetToFullHealth();
            }
            else
            {
                _health.UpdateMaxHealth(_config.MaxHealth.Value, adjustCurrentByDelta: true);
            }

            _health.ConfigureRegeneration(_config.HealthRegeneration.Value, _config.RegenerationInterval);
        }

        private void StepIdleOrReturnToAnchor(float scaledDeltaTime, Vector3 playerPosition)
        {
            if (_state != DroneState.ReturningToAnchor)
            {
                float playerAreaRadiusSqr = _config.PlayerDetectionRadius * _config.PlayerDetectionRadius;
                float horizontalPlayerDistSqr = GetHorizontalSqrDistance(transform.position, playerPosition);
                if (horizontalPlayerDistSqr <= playerAreaRadiusSqr)
                {
                    _state = DroneState.IdleAtAnchor;
                    _yawVelocity = 0f;
                    transform.position = GetHoverAdjustedPosition(transform.position);
                    return;
                }
            }

            StepReturningToAnchor(scaledDeltaTime, playerPosition);
        }

        private void StepReturningToAnchor(float scaledDeltaTime, Vector3 playerPosition)
        {
            Vector3 desiredPosition = ResolveClearHoverPosition(GetDesiredAnchorPosition(playerPosition), playerPosition);
            Vector3 toAnchor = desiredPosition - transform.position;
            float sqrDist = toAnchor.sqrMagnitude;

            if (sqrDist <= DroneConstants.ARRIVAL_DISTANCE_SQR)
            {
                if (!IsBlockedAtPosition(desiredPosition))
                {
                    transform.position = desiredPosition;
                }

                _state = DroneState.IdleAtAnchor;
                return;
            }

            _state = DroneState.ReturningToAnchor;
            float catchupThresholdSqr = _config.AnchorOuterRadius * _config.AnchorOuterRadius;
            float returnSpeed = sqrDist > catchupThresholdSqr ? _config.ReturnCatchupSpeed : _config.FlightSpeed;
            Vector3 stepTarget = Vector3.MoveTowards(transform.position, desiredPosition, returnSpeed * scaledDeltaTime);
            MoveStepWithObstacleAvoidance(stepTarget);
            RotateTowardDirection(new Vector3(toAnchor.x, 0f, toAnchor.z), scaledDeltaTime);
        }

        private void StepApproachingTarget(float scaledDeltaTime, Vector3 targetCenter, float effectiveOrbitRadius)
        {
            StepAlongOrbitPerimeter(targetCenter, effectiveOrbitRadius, _config.FlightSpeed, scaledDeltaTime, reverseOrbitOnBlock: false);
            RotateTowardPosition(targetCenter, scaledDeltaTime);
        }

        private void StepOrbitingAndFiring(float scaledDeltaTime, Vector3 targetCenter, float effectiveOrbitRadius, float shotOvershoot)
        {
            float angularSpeed = _config.CombatOrbitSpeed / effectiveOrbitRadius;
            _orbitAngle += _orbitDirection * angularSpeed * scaledDeltaTime;

            Vector3 horizontalOffset = new Vector3(transform.position.x - targetCenter.x, 0f, transform.position.z - targetCenter.z);
            float currentAngleDeg = horizontalOffset.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(horizontalOffset.z, horizontalOffset.x) * Mathf.Rad2Deg
                : _orbitAngle * Mathf.Rad2Deg;
            float angleDeltaDeg = Mathf.Abs(Mathf.DeltaAngle(currentAngleDeg, _orbitAngle * Mathf.Rad2Deg));
            float moveSpeed = angleDeltaDeg > 15f ? _config.FlightSpeed : _config.CombatOrbitSpeed;

            StepAlongOrbitPerimeter(targetCenter, effectiveOrbitRadius, moveSpeed, scaledDeltaTime, reverseOrbitOnBlock: true);
            RotateTowardPosition(targetCenter, scaledDeltaTime);

            if (_shotTimer <= 0f)
            {
                TryFireAtCurrentTarget(shotOvershoot);
            }
        }

        private void StepAlongOrbitPerimeter(
            Vector3 targetCenter,
            float effectiveOrbitRadius,
            float speed,
            float deltaTime,
            bool reverseOrbitOnBlock)
        {
            float dx = transform.position.x - targetCenter.x;
            float dz = transform.position.z - targetCenter.z;
            float currentRadius = Mathf.Sqrt(dx * dx + dz * dz);

            if (currentRadius <= 0.001f)
            {
                Vector3 directOffset = new Vector3(Mathf.Cos(_orbitAngle), 0f, Mathf.Sin(_orbitAngle)) * effectiveOrbitRadius;
                Vector3 stepTarget = Vector3.MoveTowards(transform.position, GetHoverAdjustedPosition(targetCenter + directOffset), speed * deltaTime);
                if (MoveStepWithObstacleAvoidance(stepTarget) && reverseOrbitOnBlock)
                {
                    TryReverseOrbitDirection(targetCenter);
                }

                return;
            }

            float currentAngleRad = Mathf.Atan2(dz, dx);
            float angleDiffRad = Mathf.DeltaAngle(currentAngleRad * Mathf.Rad2Deg, _orbitAngle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            float radialNeeded = effectiveOrbitRadius - currentRadius;
            float tangentialNeeded = angleDiffRad * Mathf.Max(currentRadius, effectiveOrbitRadius);
            float planarDistance = Mathf.Sqrt(radialNeeded * radialNeeded + tangentialNeeded * tangentialNeeded);

            float nextRadius = effectiveOrbitRadius;
            float nextAngleRad = _orbitAngle;
            if (planarDistance > 0.0001f)
            {
                float stepFraction = Mathf.Min(1f, (speed * deltaTime) / planarDistance);
                nextRadius = currentRadius + radialNeeded * stepFraction;
                nextAngleRad = currentAngleRad + angleDiffRad * stepFraction;
            }

            Vector3 desiredOffset = new Vector3(Mathf.Cos(nextAngleRad), 0f, Mathf.Sin(nextAngleRad)) * nextRadius;
            if (MoveStepWithObstacleAvoidance(targetCenter + desiredOffset) && reverseOrbitOnBlock)
            {
                TryReverseOrbitDirection(targetCenter);
            }
        }

        private void TryFireAtCurrentTarget(float shotOvershoot)
        {
            Vector3 gunTipPos = GunTipPosition;
            Vector3 aimPoint = _currentTarget.GetAimPoint();
            Vector3 toTarget = aimPoint - gunTipPos;
            float distance = toTarget.magnitude;

            if (distance <= 0.001f)
            {
                return;
            }

            Vector3 direction = toTarget / distance;
            if (Physics.Raycast(gunTipPos, direction, distance, TerrainLayers.All, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            float interval = Mathf.Max(0.01f, _config.ShotDelay.Value);
            _shotTimer = interval - shotOvershoot % interval;

            if (distance >= DroneConstants.MIN_TRACER_SPAWN_DISTANCE)
            {
                EmitTracer(gunTipPos, direction, distance);
            }

            if (_muzzleFlashVFXPlayer != null)
            {
                _muzzleFlashVFXPlayer.Play(_muzzleVfxConfig);
            }

            if (_audioClipPlayer != null)
            {
                _audioClipPlayer.PlayOneShot(DroneConstants.SHOOT_AUDIO_KEY);
            }

            EmitImpactSparks(aimPoint);

            int damage = _config.Damage.Value;
            if (_currentTarget.Damageable is IPositionalDamageable positionalTarget)
            {
                positionalTarget.TakeDamage(damage, aimPoint);
            }
            else if (_currentTarget.Damageable != null)
            {
                _currentTarget.Damageable.TakeDamage(damage);
            }

            if (!_currentTarget.IsBoss && _currentTarget.Enemy != null)
            {
                Enemy enemy = _currentTarget.Enemy;
                if (enemy.Config != null && !enemy.Config.IsMovingByCrawling && enemy.AssignDroneAggro(this))
                {
                    _aggroedEnemies.Add(enemy);
                }
            }
        }

        private void EmitTracer(Vector3 origin, Vector3 direction, float distance)
        {
            if (_tracerParticleSystem == null)
            {
                return;
            }

            if (!_tracerParticleSystem.isPlaying)
            {
                _tracerParticleSystem.Play();
            }

            float tracerSpeed = Mathf.Max(1f, _config.TracerSpeed);
            float lifetime = Mathf.Min(distance / tracerSpeed, DroneConstants.MAX_TRACER_LIFETIME);

            ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
            {
                position = origin,
                velocity = direction * tracerSpeed,
                startLifetime = lifetime,
                applyShapeToPosition = false
            };

            _tracerParticleSystem.Emit(emitParams, 1);
        }

        private void EmitImpactSparks(Vector3 impactPosition)
        {
            if (_impactParticleSystem == null)
            {
                return;
            }

            if (!_impactParticleSystem.isPlaying)
            {
                _impactParticleSystem.Play();
            }

            ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
            {
                position = impactPosition,
                applyShapeToPosition = true
            };

            _impactParticleSystem.Emit(emitParams, DroneConstants.DEFAULT_IMPACT_SPARK_COUNT);
        }

        private void HandleNoHealth(object sender, EventArgs e)
        {
            if (_state == DroneState.Respawning || _isShutDown)
            {
                return;
            }

            _state = DroneState.Respawning;
            _respawnTimer = _config != null ? _config.RespawnCooldown : DroneConstants.DEFAULT_RESPAWN_COOLDOWN;
            _postKillRetargetTimer = 0f;
            _currentTarget = default;
            ClearAggroedEnemies();

            if (_explosionVfxPool != null)
            {
                _explosionVfxPool.Play(transform.position, DroneConstants.DRONE_EXPLOSION_VFX_RADIUS);
            }

            if (_audioClipPlayer != null)
            {
                _audioClipPlayer.PlayOneShot(DroneConstants.DEATH_AUDIO_KEY);
            }

            SetOperationalVisualsActive(false);
            OnDroneDestroyed?.Invoke(this);
        }

        private void RespawnAtAnchor(Vector3 playerPosition)
        {
            if (_isShutDown || _config == null)
            {
                return;
            }

            transform.position = ResolveClearHoverPosition(GetDesiredAnchorPosition(playerPosition), playerPosition);
            ApplyStatsFromConfig(resetHealthToFull: true);
            _shotTimer = 0f;
            _orbitDirection = 1f;
            _orbitFlipCooldownTimer = 0f;
            _yawVelocity = 0f;
            SetOperationalVisualsActive(true);
            _state = DroneState.IdleAtAnchor;
        }

        private void SetOperationalVisualsActive(bool isActive)
        {
            if (_visual != null)
            {
                _visual.gameObject.SetActive(isActive);
                if (!isActive)
                {
                    _visual.localPosition = _visualBaseLocalPosition;
                }
            }

            if (_hurtboxCollider != null)
            {
                _hurtboxCollider.enabled = isActive;
            }

            if (_healthBarRoot != null)
            {
                _healthBarRoot.SetActive(isActive);
            }
        }

        private void ClearAggroedEnemies()
        {
            if (_aggroedEnemies.Count == 0)
            {
                return;
            }

            _aggroCleanupBuffer.Clear();
            foreach (Enemy enemy in _aggroedEnemies)
            {
                _aggroCleanupBuffer.Add(enemy);
            }

            for (int i = 0; i < _aggroCleanupBuffer.Count; i++)
            {
                Enemy enemy = _aggroCleanupBuffer[i];
                if (enemy != null)
                {
                    enemy.ClearDroneAggro(this);
                }
            }

            _aggroedEnemies.Clear();
            _aggroCleanupBuffer.Clear();
        }

        private void TryReverseOrbitDirection(Vector3 targetCenter)
        {
            if (_orbitFlipCooldownTimer > 0f)
            {
                return;
            }

            _orbitDirection = -_orbitDirection;
            _orbitFlipCooldownTimer = DroneConstants.ORBIT_DIRECTION_FLIP_COOLDOWN;

            float dx = transform.position.x - targetCenter.x;
            float dz = transform.position.z - targetCenter.z;
            if ((dx * dx + dz * dz) > 0.0001f)
            {
                _orbitAngle = Mathf.Atan2(dz, dx);
            }
        }

        private bool MoveStepWithObstacleAvoidance(Vector3 rawDestination)
        {
            Vector3 startPos = transform.position;
            Vector3 targetPos = GetHoverAdjustedPosition(rawDestination);
            Vector3 startXZ = new Vector3(startPos.x, 0f, startPos.z);
            Vector3 targetXZ = new Vector3(targetPos.x, 0f, targetPos.z);
            Vector3 deltaXZ = targetXZ - startXZ;
            float distance = deltaXZ.magnitude;

            if (distance <= 0.0001f)
            {
                if (!IsBlockedAtPosition(targetPos))
                {
                    transform.position = targetPos;
                }

                return false;
            }

            Vector3 direction = deltaXZ / distance;
            Vector3 sweepOrigin = new Vector3(startPos.x, targetPos.y, startPos.z);

            if (!SweepObstacleCapsule(sweepOrigin, direction, distance + DroneConstants.OBSTACLE_SAFETY_BUFFER, out RaycastHit hit))
            {
                if (!IsBlockedAtPosition(targetPos))
                {
                    transform.position = targetPos;
                    return false;
                }

                return true;
            }

            float safeAdvance = Mathf.Max(0f, hit.distance - DroneConstants.OBSTACLE_SAFETY_BUFFER);
            Vector3 intermediateXZ = startXZ + direction * Mathf.Min(distance, safeAdvance);
            Vector3 intermediatePos = GetHoverAdjustedPosition(intermediateXZ);
            float remainingDistance = Mathf.Max(0f, distance - safeAdvance);

            Vector3 hitNormalXZ = new Vector3(hit.normal.x, 0f, hit.normal.z);
            if (hitNormalXZ.sqrMagnitude <= 0.0001f)
            {
                hitNormalXZ = new Vector3(startPos.x - hit.point.x, 0f, startPos.z - hit.point.z);
            }

            Vector3 finalPos = intermediatePos;
            if (hitNormalXZ.sqrMagnitude > 0.0001f && remainingDistance > 0.001f)
            {
                hitNormalXZ.Normalize();
                Vector3 slideDelta = deltaXZ - Vector3.Dot(deltaXZ, hitNormalXZ) * hitNormalXZ;
                if (slideDelta.sqrMagnitude <= 0.0001f)
                {
                    Vector3 tangent = new Vector3(-hitNormalXZ.z, 0f, hitNormalXZ.x);
                    slideDelta = Vector3.Dot(tangent, transform.right) >= 0f ? tangent : -tangent;
                }

                Vector3 slideDir = slideDelta.normalized;
                float slideLength = Mathf.Min(remainingDistance, slideDelta.magnitude);
                if (slideLength > 0.001f)
                {
                    float slideAdvance = SweepObstacleCapsule(intermediatePos, slideDir, slideLength + DroneConstants.OBSTACLE_SAFETY_BUFFER, out RaycastHit slideHit)
                        ? Mathf.Max(0f, slideHit.distance - DroneConstants.OBSTACLE_SAFETY_BUFFER)
                        : slideLength;

                    Vector3 candidateFinalPos = GetHoverAdjustedPosition(intermediateXZ + slideDir * Mathf.Min(slideLength, slideAdvance));
                    if (!IsBlockedAtPosition(candidateFinalPos))
                    {
                        finalPos = candidateFinalPos;
                    }
                }
            }

            if (!IsBlockedAtPosition(finalPos))
            {
                transform.position = finalPos;
            }
            else if (!IsBlockedAtPosition(intermediatePos))
            {
                transform.position = intermediatePos;
            }

            return true;
        }

        private Vector3 ResolveClearHoverPosition(Vector3 candidatePosition, Vector3 fallbackReferencePosition)
        {
            if (!IsBlockedAtPosition(candidatePosition))
            {
                return candidatePosition;
            }

            Vector3 safeOrigin = GetHoverAdjustedPosition(fallbackReferencePosition);
            Vector3 toCandidateXZ = new Vector3(candidatePosition.x - safeOrigin.x, 0f, candidatePosition.z - safeOrigin.z);
            float distance = toCandidateXZ.magnitude;

            if (distance > 0.001f && !IsBlockedAtPosition(safeOrigin))
            {
                Vector3 direction = toCandidateXZ / distance;
                if (SweepObstacleCapsule(safeOrigin, direction, distance + DroneConstants.OBSTACLE_SAFETY_BUFFER, out RaycastHit hit))
                {
                    float safeDistance = Mathf.Max(0f, hit.distance - DroneConstants.OBSTACLE_SAFETY_BUFFER);
                    Vector3 safePos = GetHoverAdjustedPosition(new Vector3(safeOrigin.x, 0f, safeOrigin.z) + direction * safeDistance);
                    if (!IsBlockedAtPosition(safePos))
                    {
                        return safePos;
                    }
                }

                return safeOrigin;
            }

            return candidatePosition;
        }

        private static bool SweepObstacleCapsule(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit)
        {
            GetObstacleCapsuleEndpoints(origin, out Vector3 bottomCenter, out Vector3 topCenter);
            return Physics.CapsuleCast(
                bottomCenter,
                topCenter,
                DroneConstants.OBSTACLE_CHECK_RADIUS,
                direction,
                out hit,
                distance,
                TerrainLayers.Impassable,
                QueryTriggerInteraction.Ignore);
        }

        private static bool IsBlockedAtPosition(Vector3 position)
        {
            GetObstacleCapsuleEndpoints(position, out Vector3 bottomCenter, out Vector3 topCenter);
            return Physics.CheckCapsule(
                bottomCenter,
                topCenter,
                DroneConstants.OBSTACLE_CHECK_RADIUS,
                TerrainLayers.Impassable,
                QueryTriggerInteraction.Ignore);
        }

        private static void GetObstacleCapsuleEndpoints(Vector3 rootPosition, out Vector3 bottomCenter, out Vector3 topCenter)
        {
            bottomCenter = new Vector3(
                rootPosition.x,
                rootPosition.y + DroneConstants.OBSTACLE_CAPSULE_BOTTOM_CENTER_OFFSET_Y,
                rootPosition.z);
            topCenter = new Vector3(
                rootPosition.x,
                rootPosition.y + DroneConstants.OBSTACLE_CAPSULE_TOP_CENTER_OFFSET_Y,
                rootPosition.z);
        }

        private void RotateTowardPosition(Vector3 targetPosition, float deltaTime)
        {
            Vector3 direction = targetPosition - transform.position;
            direction.y = 0f;
            RotateTowardDirection(direction, deltaTime);
        }

        private void RotateTowardDirection(Vector3 horizontalDirection, float deltaTime)
        {
            if (horizontalDirection.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            float currentYaw = transform.eulerAngles.y;
            float targetYaw = Mathf.Atan2(horizontalDirection.x, horizontalDirection.z) * Mathf.Rad2Deg;
            float maxDegreesPerSecond = _config != null ? _config.RotationSpeed : DroneConstants.DEFAULT_ROTATION_SPEED;
            float smoothedYaw = Mathf.SmoothDampAngle(
                currentYaw,
                targetYaw,
                ref _yawVelocity,
                DroneConstants.ROTATION_SMOOTH_TIME,
                maxDegreesPerSecond,
                deltaTime);

            transform.rotation = Quaternion.Euler(0f, smoothedYaw, 0f);
        }

        private void UpdateHoverBobbing(float deltaTime)
        {
            if (_visual == null)
            {
                return;
            }

            _hoverBobTime += deltaTime;
            float yOffset = Mathf.Sin(_hoverBobTime * DroneConstants.HOVER_BOB_FREQUENCY) * DroneConstants.HOVER_BOB_AMPLITUDE;
            _visual.localPosition = _visualBaseLocalPosition + new Vector3(0f, yOffset, 0f);
        }

        private Vector3 GetDesiredAnchorPosition(Vector3 playerPosition)
        {
            return GetHoverAdjustedPosition(playerPosition + _anchorOffset);
        }

        private Vector3 GetHoverAdjustedPosition(Vector3 worldXZ)
        {
            float hoverHeight = _config != null ? _config.DroneHoverHeight : DroneConstants.DEFAULT_HOVER_HEIGHT;
            Vector3 probeOrigin = new Vector3(worldXZ.x, worldXZ.y + DroneConstants.GROUND_PROBE_HEIGHT_OFFSET, worldXZ.z);
            if (Physics.Raycast(probeOrigin, Vector3.down, out RaycastHit hit, DroneConstants.GROUND_PROBE_DISTANCE, TerrainLayers.Walkable, QueryTriggerInteraction.Ignore))
            {
                return new Vector3(worldXZ.x, hit.point.y + hoverHeight, worldXZ.z);
            }

            return new Vector3(worldXZ.x, hoverHeight, worldXZ.z);
        }

        private static Vector3 GenerateAnchorOffset(int slotIndex, float innerRadius, float outerRadius)
        {
            float sectorSize = 360f / DroneConstants.ANCHOR_SECTOR_COUNT;
            float minAngle = slotIndex * sectorSize + DroneConstants.ANCHOR_SECTOR_PADDING_DEGREES;
            float maxAngle = (slotIndex + 1) * sectorSize - DroneConstants.ANCHOR_SECTOR_PADDING_DEGREES;
            float angleRad = UnityEngine.Random.Range(minAngle, maxAngle) * Mathf.Deg2Rad;
            float radius = UnityEngine.Random.Range(innerRadius, Mathf.Max(innerRadius, outerRadius));

            return new Vector3(Mathf.Cos(angleRad) * radius, 0f, Mathf.Sin(angleRad) * radius);
        }

        private static float GetHorizontalSqrDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }
    }
}
