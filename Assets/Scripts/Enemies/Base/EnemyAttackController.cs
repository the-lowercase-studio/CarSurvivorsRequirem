using Assets.Scripts.Collisions;
using Assets.Scripts.Enemies.Constants;
using Assets.Scripts.Extensions;
using Assets.Scripts.LayerMasks;
using Assets.Scripts.StatusEffects;
using System;
using UnityEngine;

namespace Assets.Scripts.Enemies.Base
{
    [RequireComponent(typeof(Enemy))]
    public class EnemyAttackController : MonoBehaviour
    {
        [SerializeField, Range(0, 360)] private float _attackArcAngle = 60f;
        [SerializeField] private float _attackRange = 1f;

        private readonly Collider[] _attackRangeBuffer = new Collider[16];

        private Enemy _enemy;
        private IAttackAnimationPlayer _attackAnimationPlayer;
        private Collider _currentAttackedTarget;

        private void Awake()
        {
            _enemy = GetComponent<Enemy>();
            _attackAnimationPlayer = _enemy.EnemyAnimator;
        }

        private void OnEnable()
        {
            _enemy.CollisionsController.OnCollisionWithPlayer += EnemyCollisions_OnCollisionWithPlayer;
            _attackAnimationPlayer.OnAttackHitFrame += AttackAnimationPlayer_OnAttackHitFrame;
        }

        private void OnDisable()
        {
            _enemy.CollisionsController.OnCollisionWithPlayer -= EnemyCollisions_OnCollisionWithPlayer;
            _attackAnimationPlayer.OnAttackHitFrame -= AttackAnimationPlayer_OnAttackHitFrame;
            _currentAttackedTarget = null;
        }

        private void EnemyCollisions_OnCollisionWithPlayer(object sender, CollisionEventArgs e)
        {
            if (_enemy.IsFrozen || _enemy.IsMaterializing || _attackAnimationPlayer.IsPlayingAttackAnimation || e.Collider == null)
            {
                return;
            }

            if (CanAttackTarget(e.Collider))
            {
                _currentAttackedTarget = e.Collider;
                _enemy.EnemyAnimator.PlayAttackAnimation();
            }
        }

        private void AttackAnimationPlayer_OnAttackHitFrame(object sender, EventArgs e)
        {
            DamageCurrentlyAttackedTarget();
        }

        private void DamageCurrentlyAttackedTarget()
        {
            if (!_enemy.IsMaterializing
                && CanAttackTarget(_currentAttackedTarget)
                && (_currentAttackedTarget.TryGetComponent(out IDamageable damageable)
                    || (_damageableFromParent(_currentAttackedTarget, out damageable))))
            {
                damageable.TakeDamage(_enemy.Config.Damage);
            }

            _currentAttackedTarget = null;
        }

        private static bool _damageableFromParent(Collider target, out IDamageable damageable)
        {
            damageable = target.GetComponentInParent<IDamageable>();
            return damageable != null;
        }

        private bool CanAttackTarget(Collider target)
        {
            if (target == null || !target.enabled)
            {
                return false;
            }

            if (!IsTargetAuthorizedForAttack(target))
            {
                return false;
            }

            Collider attackedTarget = GetAttackedColliderIfInRange(target);

            if (attackedTarget == target)
            {
                Vector3 toTarget = target.ClosestPoint(transform.position) - transform.position;
                toTarget.y = 0f;

                if (toTarget.sqrMagnitude < 0.001f)
                {
                    return true;
                }

                float angleToTarget = Vector3.Angle(transform.forward, toTarget);
                if (angleToTarget <= _attackArcAngle * 0.5f)
                {
                    float distanceToTarget = toTarget.magnitude;

                    Ray ray = new Ray(transform.position, toTarget.normalized);
                    if (Physics.Raycast(ray, out RaycastHit rayHit, distanceToTarget, TerrainLayers.All, QueryTriggerInteraction.Ignore)
                        && rayHit.collider != target)
                    {
                        return false;
                    }

                    return true;
                }
            }

            return false;
        }

        private bool IsTargetAuthorizedForAttack(Collider target)
        {
            int targetMask = 1 << target.gameObject.layer;
            if ((targetMask & EntityLayers.Player.value) != 0)
            {
                return true;
            }

            if (_enemy.Config != null && _enemy.Config.IsMovingByCrawling)
            {
                return false;
            }

            return _enemy.AggroDroneTarget != null
                && _enemy.AggroDroneTarget.IsTargetable
                && target == _enemy.AggroDroneTarget.HurtboxCollider;
        }

        private Collider GetAttackedColliderIfInRange(Collider target)
        {
            int hitCount = Physics.OverlapSphereNonAlloc(
                transform.position,
                _attackRange,
                _attackRangeBuffer,
                1 << target.gameObject.layer,
                QueryTriggerInteraction.Collide);

            for (int i = 0; i < hitCount; i++)
            {
                Collider candidate = _attackRangeBuffer[i];
                _attackRangeBuffer[i] = null;
                if (candidate == target)
                {
                    return target;
                }
            }

            return null;
        }

        private void OnDrawGizmos()
        {
            new Debug().DrawArc(
                transform.position,
                transform.forward,
                _attackArcAngle,
                _attackRange,
                EnemyCombatConstants.ARC_DEBUG_SEGMENTS,
                Color.red);
        }
    }
}
