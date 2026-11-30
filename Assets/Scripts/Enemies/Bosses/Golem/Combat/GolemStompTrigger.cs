using System.Collections.Generic;
using Assets.Scripts.LayerMasks;
using Assets.Scripts.StatusEffects;
using UnityEngine;

namespace Assets.Scripts.Enemies.Bosses.Golem.Combat
{
    public class GolemStompTrigger : MonoBehaviour
    {
        [SerializeField] private Collider _stompCollider;

        private readonly HashSet<IDamageable> _damagedOwners = new();

        public Collider StompCollider
        {
            get
            {
                return _stompCollider;
            }
        }

        public bool HasPlayerInside
        {
            get
            {
                return QueryOverlaps().Length > 0;
            }
        }

        public IReadOnlyCollection<Collider> OverlappingPlayers
        {
            get
            {
                return QueryOverlaps();
            }
        }

        private void Awake()
        {
            _stompCollider.isTrigger = true;
        }

        public void ApplyStompDamage(float damage)
        {
            Collider[] hits = QueryOverlaps();
            try
            {
                foreach (Collider hit in hits)
                {
                    if (EntityManipulationHelper.TryGetDamageable(hit, out IDamageable damageable) &&
                        _damagedOwners.Add(damageable))
                    {
                        EntityManipulationHelper.Damage(damageable, damage, hit.bounds.center);
                    }
                }
            }
            finally
            {
                _damagedOwners.Clear();
            }
        }

        private Collider[] QueryOverlaps()
        {
            if (!_stompCollider.enabled || !_stompCollider.gameObject.activeInHierarchy)
            {
                return System.Array.Empty<Collider>();
            }

            Physics.SyncTransforms();

            if (_stompCollider is BoxCollider box)
            {
                Transform boxTransform = box.transform;
                Vector3 scale = boxTransform.lossyScale;
                Vector3 extents = Vector3.Scale(box.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) * 0.5f;
                return Physics.OverlapBox(boxTransform.TransformPoint(box.center), extents, boxTransform.rotation,
                    EntityLayers.PlayerAndAllies, QueryTriggerInteraction.Collide);
            }

            Bounds bounds = _stompCollider.bounds;
            return Physics.OverlapBox(bounds.center, bounds.extents, Quaternion.identity,
                EntityLayers.PlayerAndAllies, QueryTriggerInteraction.Collide);
        }
    }
}

