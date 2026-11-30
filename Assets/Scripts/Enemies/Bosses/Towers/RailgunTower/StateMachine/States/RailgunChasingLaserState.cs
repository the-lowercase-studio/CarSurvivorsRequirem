using System;
using System.Collections.Generic;
using Assets.Scripts.Enemies.Bosses.Towers.RailgunTower.Constants;
using Assets.Scripts.LayerMasks;
using Assets.Scripts.StatusEffects;
using UnityEngine;

namespace Assets.Scripts.Enemies.Bosses.Towers.RailgunTower.StateMachine.States
{
    public class RailgunChasingLaserState : IRailgunTowerState
    {
        private enum Phase
        {
            LockOn,
            Chasing
        }

        private readonly IRailgunTowerBoss _boss;
        private readonly HashSet<IDamageable> _tickHitTargets = new HashSet<IDamageable>();
        private readonly Collider[] _overlapBuffer = new Collider[RailgunTowerConstants.OVERLAP_BUFFER_SIZE];

        private Phase _phase;
        private Vector3 _chaseCenter;
        private float _radius;
        private float _chaseDuration;
        private float _tickInterval;
        private float _tickDamage;
        private float _lockOnTimer;
        private float _chaseElapsed;
        private double _nextTickIndex;
        private bool _isActive;
        private bool _isTransitioningToCooldown;
        private bool _isHoldingOnPlayerCenter;

        public RailgunChasingLaserState(IRailgunTowerBoss boss)
        {
            _boss = boss;
        }

        public void Enter()
        {
            _tickHitTargets.Clear();
            _isActive = true;
            _isTransitioningToCooldown = false;
            _isHoldingOnPlayerCenter = false;
            _phase = Phase.LockOn;
            bool isEnraged = _boss.IsEnraged;
            _radius = isEnraged ? _boss.Config.Attack2EnrageRadius : _boss.Config.Attack2NormalRadius;
            _chaseDuration = isEnraged && _boss.Config.Attack2EnrageChaseDuration > 0f
                ? _boss.Config.Attack2EnrageChaseDuration
                : _boss.Config.Attack2ChaseDuration;
            _tickInterval = isEnraged && _boss.Config.Attack2EnrageDamageTickInterval > 0f
                ? _boss.Config.Attack2EnrageDamageTickInterval
                : _boss.Config.Attack2DamageTickInterval;
            _tickDamage = isEnraged && _boss.Config.Attack2EnrageTickDamage > 0f
                ? _boss.Config.Attack2EnrageTickDamage
                : _boss.Config.Attack2TickDamage;
            _lockOnTimer = _boss.Config.Attack2LockOnDelay;
            _chaseElapsed = 0f;
            _nextTickIndex = 0;

            _chaseCenter = ClampToArena(GetPlayerXZ(), Mathf.Max(1f, _boss.Config.ArenaRadius - _radius * 0.5f));

            _boss.ChaseAnchor.position = _chaseCenter;
            _boss.ReusableChaseIndicator.ShowAttachedWarning(_boss.ChaseAnchor, _radius);
            _boss.SnapTurretAim(_chaseCenter);
            _boss.ChaseBeamLine.enabled = false;
            _boss.PlayAudioOneShot(RailgunTowerConstants.SFX_RAILGUN_CHARGE);
        }

        public void Exit()
        {
            _isActive = false;
            if (_boss.ChaseBeamLine != null)
            {
                _boss.ChaseBeamLine.enabled = false;
            }

            if (!_isTransitioningToCooldown && _boss.ReusableChaseIndicator != null)
            {
                _boss.ReusableChaseIndicator.HideReusable();
            }

            _isTransitioningToCooldown = false;
            _isHoldingOnPlayerCenter = false;
            _tickHitTargets.Clear();
        }

        public void Update()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return;
            }

            if (_phase == Phase.LockOn)
            {
                _lockOnTimer -= deltaTime;
                _boss.SnapTurretAim(_chaseCenter);
                if (_lockOnTimer <= 0f)
                {
                    BeginChase();
                    ApplyDueTick();
                }
                return;
            }

            float chaseStep = Mathf.Min(deltaTime, Mathf.Max(0f, _chaseDuration - _chaseElapsed));
            _chaseElapsed = Mathf.Min(_chaseElapsed + deltaTime, _chaseDuration);

            Vector3 playerXZ = GetPlayerXZ();
            if (_isHoldingOnPlayerCenter && !IsPlayerInsideChaseCircle())
            {
                _isHoldingOnPlayerCenter = false;
            }

            if (!_isHoldingOnPlayerCenter)
            {
                float speedRatio = _boss.IsEnraged ? _boss.Config.Attack2EnrageSpeedRatio : _boss.Config.Attack2NormalSpeedRatio;
                float chaseSpeed = _boss.PlayerMaxForwardSpeed * speedRatio;

                _chaseCenter = Vector3.MoveTowards(_chaseCenter, playerXZ, chaseSpeed * chaseStep);
                _chaseCenter = ClampToArena(_chaseCenter, _boss.Config.ArenaRadius);

                if ((playerXZ - _chaseCenter).sqrMagnitude <= RailgunTowerConstants.CHASE_CENTER_HOLD_DISTANCE_SQR)
                {
                    _isHoldingOnPlayerCenter = true;
                }
            }

            _boss.ChaseAnchor.position = _chaseCenter;
            _boss.ReusableChaseIndicator.SynchronizeAttachedPosition();
            _boss.SnapTurretAim(_chaseCenter);
            UpdateChaseBeamLine();

            ApplyDueTick();

            if (_isActive && _chaseElapsed >= _chaseDuration)
            {
                _isTransitioningToCooldown = true;
                _boss.ChaseBeamLine.enabled = false;
                _boss.ReusableChaseIndicator.ContractAndHideReusable(null);
                _boss.ChangeState(_boss.CooldownState);
            }
        }

        public void FixedUpdate()
        {
        }

        private void BeginChase()
        {
            _phase = Phase.Chasing;
            _chaseElapsed = 0f;
            _isHoldingOnPlayerCenter = false;

            _boss.ChaseBeamLine.enabled = true;
            _boss.ChaseBeamLine.positionCount = 2;
            UpdateChaseBeamLine();
            _boss.PlayFireFeedback(RailgunTowerConstants.SFX_RAILGUN_CHASE_BEAM);
        }

        private void UpdateChaseBeamLine()
        {
            _boss.ChaseBeamLine.SetPosition(0, _boss.MuzzlePosition);
            _boss.ChaseBeamLine.SetPosition(1, _chaseCenter + Vector3.up * RailgunTowerConstants.BEAM_GROUND_Y_OFFSET);
        }

        private void ApplyDueTick()
        {
            // A nonpositive interval has no cadence; retain only the initial tick.
            bool hasPeriodicTicks = float.IsFinite(_tickInterval) && _tickInterval > 0f;
            if (!_isActive || (_nextTickIndex > 0 && (!hasPeriodicTicks || (float)(_nextTickIndex * _tickInterval) > _chaseElapsed)))
            {
                return;
            }

            _nextTickIndex++;
            if (hasPeriodicTicks)
            {
                _nextTickIndex = Math.Max(_nextTickIndex, Math.Floor((double)_chaseElapsed / _tickInterval) + 1);
                if ((float)(_nextTickIndex * _tickInterval) <= _chaseElapsed)
                {
                    _nextTickIndex++;
                }
            }

            ApplyTickDamage();
        }

        private void ApplyTickDamage()
        {
            _tickHitTargets.Clear();

            int hitCount = Physics.OverlapSphereNonAlloc(
                _chaseCenter,
                _radius,
                _overlapBuffer,
                EntityLayers.PlayerAndAllies,
                QueryTriggerInteraction.Collide
            );

            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = _overlapBuffer[i];
                _overlapBuffer[i] = null;

                if (hit == null || !hit.enabled)
                {
                    continue;
                }

                if (hit.TryGetComponent(out IDamageable damageable) || (damageable = hit.GetComponentInParent<IDamageable>()) != null)
                {
                    if (_tickHitTargets.Add(damageable))
                    {
                        damageable.TakeDamage(_tickDamage);
                    }
                }
            }
        }

        private bool IsPlayerInsideChaseCircle()
        {
            int hitCount = Physics.OverlapSphereNonAlloc(
                _chaseCenter,
                _radius,
                _overlapBuffer,
                EntityLayers.Player,
                QueryTriggerInteraction.Collide
            );

            bool isInside = false;
            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = _overlapBuffer[i];
                _overlapBuffer[i] = null;

                if (hit != null && hit.enabled)
                {
                    isInside = true;
                }
            }

            return isInside;
        }

        private Vector3 GetPlayerXZ()
        {
            Vector3 playerPos = _boss.PlayerPosition;
            return new Vector3(playerPos.x, 0f, playerPos.z);
        }

        private Vector3 ClampToArena(Vector3 worldXZ, float maxRadius)
        {
            Vector3 towerPos = _boss.Transform.position;
            Vector3 towerXZ = new Vector3(towerPos.x, 0f, towerPos.z);
            Vector3 offset = worldXZ - towerXZ;
            offset.y = 0f;

            if (offset.sqrMagnitude > maxRadius * maxRadius)
            {
                offset = offset.normalized * maxRadius;
            }

            return towerXZ + offset;
        }
    }
}
