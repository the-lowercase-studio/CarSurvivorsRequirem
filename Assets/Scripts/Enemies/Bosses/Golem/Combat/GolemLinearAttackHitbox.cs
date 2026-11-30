using Assets.Scripts.PowerUps.Freeze;
using System;
using System.Collections.Generic;
using DG.Tweening;
using Assets.Scripts.LayerMasks;
using Assets.Scripts.StatusEffects;
using UnityEngine;

namespace Assets.Scripts.Enemies.Bosses.Golem.Combat
{
    public interface IGolemLinearAttackHitbox
    {
        bool IsActive { get; }
        void Activate(Vector3 origin, Vector3 direction, float width, float height, float depth, float verticalOffset, float maxDistance, float speed, float damage, Action onComplete = null);
        void Deactivate();
    }

    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public class GolemLinearAttackHitbox : MonoBehaviour, IGolemLinearAttackHitbox
    {
        [SerializeField] private BoxCollider _boxCollider;
        [SerializeField] private Rigidbody _rigidbody;

        private readonly HashSet<Collider> _hitColliders = new HashSet<Collider>();
        private readonly Collider[] _overlapBuffer = new Collider[16];
        private Transform _initialParent;
        private Sequence _activeSequence;
        private float _damage;
        private Vector3 _previousPosition;
        private bool _isReturning;
        private bool _isActive;

        public bool IsActive
        {
            get
            {
                return _isActive;
            }
        }

        private void Awake()
        {
            _initialParent = transform.parent;
            _boxCollider = GetComponent<BoxCollider>();
            _rigidbody = GetComponent<Rigidbody>();
            _boxCollider.isTrigger = true;
            _boxCollider.enabled = false;
            _rigidbody.isKinematic = true;
        }

        private void OnDisable()
        {
            KillActiveSequence();
            _isActive = false;
            _hitColliders.Clear();
            if (_boxCollider != null)
            {
                _boxCollider.enabled = false;
            }
        }

        private void OnDestroy()
        {
            KillActiveSequence();
            _isActive = false;
            _hitColliders.Clear();
        }

        public void Activate(
            Vector3 origin,
            Vector3 direction,
            float width,
            float height,
            float depth,
            float verticalOffset,
            float maxDistance,
            float speed,
            float damage,
            Action onComplete = null)
        {
            Deactivate();

            _damage = damage;
            _previousPosition = origin;
            _isReturning = false;
            _isActive = true;
            _hitColliders.Clear();

            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = transform.forward;
            }
            direction.Normalize();

            if (_initialParent == null)
            {
                _initialParent = transform.parent;
            }

            transform.SetParent(null);
            transform.position = origin;
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

            if (_boxCollider != null)
            {
                _boxCollider.size = new Vector3(width, height, depth);
                _boxCollider.center = new Vector3(0f, verticalOffset, 0f);
                _boxCollider.enabled = true;
            }

            gameObject.SetActive(true);

            Vector3 targetPosition = origin + direction * maxDistance;
            float travelTime = maxDistance / Mathf.Max(speed, 0.1f);
            float returnTime = travelTime * 0.8f;
            float totalTime = travelTime + returnTime;

            _activeSequence = DOTween.Sequence().AsFreezable();
            _activeSequence.Append(DOVirtual.Float(0f, totalTime, totalTime, elapsed =>
                AdvanceTravel(origin, targetPosition, travelTime, returnTime, elapsed)).SetEase(Ease.Linear));
            _activeSequence.OnComplete(() =>
            {
                Deactivate();
                onComplete?.Invoke();
            });
            MoveAndSweep(origin);
        }

        public void Deactivate()
        {
            _isActive = false;
            KillActiveSequence();

            if (_boxCollider != null)
            {
                _boxCollider.enabled = false;
            }

            if (_initialParent != null && transform != null && transform.parent != _initialParent)
            {
                if (gameObject.activeInHierarchy && _initialParent.gameObject.activeInHierarchy)
                {
                    transform.SetParent(_initialParent);
                    transform.localPosition = Vector3.zero;
                    transform.localRotation = Quaternion.identity;
                }
            }

            _hitColliders.Clear();
        }

        private void KillActiveSequence()
        {
            if (_activeSequence != null && _activeSequence.IsActive())
            {
                _activeSequence.Kill();
            }
            _activeSequence = null;
        }

        private void AdvanceTravel(Vector3 origin, Vector3 target, float travelTime, float returnTime, float elapsed)
        {
            if (elapsed < travelTime)
            {
                float remaining = 1f - elapsed / travelTime;
                MoveAndSweep(Vector3.Lerp(origin, target, 1f - remaining * remaining));
                return;
            }

            if (!_isReturning)
            {
                // A long tween step can cross both legs; finish the outbound sweep before clearing hits.
                Sequence sequence = _activeSequence;
                MoveAndSweep(target);
                if (sequence != _activeSequence)
                {
                    return;
                }

                _isReturning = true;
                _hitColliders.Clear();
                if (elapsed == travelTime)
                {
                    return;
                }
            }

            float returnProgress = returnTime > 0f ? (elapsed - travelTime) / returnTime : 1f;
            MoveAndSweep(Vector3.Lerp(target, origin, returnProgress * returnProgress));
        }

        private void MoveAndSweep(Vector3 position)
        {
            if (!_isActive || _boxCollider == null)
            {
                return;
            }

            Sequence sequence = _activeSequence;
            Vector3 travel = position - _previousPosition;
            _previousPosition = position;
            transform.position = position;
            Vector3 center = transform.TransformPoint(_boxCollider.center) - travel * 0.5f;
            Vector3 halfExtents = _boxCollider.size * 0.5f;
            halfExtents.z += travel.magnitude * 0.5f;

            int hitCount = Physics.OverlapBoxNonAlloc(center, halfExtents, _overlapBuffer, transform.rotation, EntityLayers.PlayerAndAllies, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = _overlapBuffer[i];
                _overlapBuffer[i] = null;
                if (hit != null && _hitColliders.Add(hit))
                {
                    EntityManipulationHelper.Damage(hit, _damage);
                    if (sequence != _activeSequence)
                    {
                        Array.Clear(_overlapBuffer, i + 1, hitCount - i - 1);
                        return;
                    }
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isActive || other == null)
            {
                return;
            }

            if (((1 << other.gameObject.layer) & EntityLayers.PlayerAndAllies) == 0)
            {
                return;
            }

            if (_hitColliders.Contains(other))
            {
                return;
            }

            _hitColliders.Add(other);
            EntityManipulationHelper.Damage(other, _damage);
        }
    }
}
