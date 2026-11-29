using Assets.Scripts.Collisions;
using Assets.Scripts.Enemies.Constants;
using Assets.Scripts.Extensions;
using Assets.Scripts.LayerMasks;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Assets.Scripts.Enemies.Base
{
    [RequireComponent(typeof(Enemy))]
    public class EnemyCollisionsController : MonoBehaviour, ICollisionsController
    {
        [SerializeField] private float _collisionCheckDelay = 0.05f;
        [SerializeField] private float _collisionRadius = 1f;

        private readonly Collider[] _overlapBuffer = new Collider[32];

        private Enemy _enemy;
        private List<Collider> _colliders;

        public event EventHandler<CollisionEventArgs> OnCollisionWithPlayer;

        private void Awake()
        {
            _enemy = GetComponent<Enemy>();
            SetAllColliders();
        }

        private void OnEnable()
        {
            InvokeRepeating(nameof(HandleCollisionsCheck), 0f, _collisionCheckDelay);
        }

        private void OnDisable()
        {
            CancelInvoke(nameof(HandleCollisionsCheck));
        }

        private void OnDrawGizmos()
        {
            new Debug().DrawCircle(transform.position, _collisionRadius, EnemyCombatConstants.CIRCLE_DEBUG_SEGMENTS, Color.yellow);
        }

        private void SetAllColliders()
        {
            _colliders = new List<Collider>();
            foreach (Collider collider in GetComponentsInChildren<Collider>())
            {
                if (collider.isTrigger)
                {
                    _colliders.Add(collider);
                }
            }
        }

        private void HandleCollisionsCheck()
        {
            if (_enemy != null && _enemy.IsMaterializing)
            {
                return;
            }

            int hitCount = Physics.OverlapSphereNonAlloc(
                transform.position,
                _collisionRadius,
                _overlapBuffer,
                EntityLayers.PlayerAndAllies,
                QueryTriggerInteraction.Collide);

            for (int i = 0; i < hitCount; i++)
            {
                Collider collider = _overlapBuffer[i];
                _overlapBuffer[i] = null;
                if (collider != null && !_colliders.Contains(collider))
                {
                    OnCollisionWithPlayer?.Invoke(this, new CollisionEventArgs(collider));
                }
            }
        }
    }
}
