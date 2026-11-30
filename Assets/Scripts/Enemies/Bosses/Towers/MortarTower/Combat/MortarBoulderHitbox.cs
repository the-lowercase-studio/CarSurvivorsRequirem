using Assets.Scripts.PowerUps.Freeze;
using System;
using System.Collections.Generic;
using DG.Tweening;
using Assets.Scripts.Audio;
using Assets.Scripts.LayerMasks;
using Assets.Scripts.StatusEffects;
using Assets.Scripts.VFX;
using UnityEngine;

namespace Assets.Scripts.Enemies.Bosses.Towers.MortarTower.Combat
{
    public interface IMortarBoulderHitbox
    {
        bool IsRolling { get; }
        void Roll(Vector3 startPos, Vector3 endPos, float speed, float damage, Action onComplete);
        void Stop();
    }

    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public class MortarBoulderHitbox : MonoBehaviour, IMortarBoulderHitbox
    {
        [Tooltip("Trigger box collider defining the rolling boulder's damage volume.")]
        [SerializeField] private BoxCollider _boxCollider;
        [Tooltip("Kinematic rigidbody attached to support trigger events.")]
        [SerializeField] private Rigidbody _rigidbody;
        [Tooltip("Visual model transformed with procedural rolling rotation.")]
        [SerializeField] private Transform _visualModel;
        [Tooltip("Audio player for rolling or impact sounds.")]
        [SerializeField] private AudioClipPlayer _audioClipPlayer;
        [Tooltip("VFX player triggered when colliding with the player car.")]
        [SerializeField] private VFXPlayer _hitVfxPlayer;

        private readonly HashSet<Collider> _hitColliders = new HashSet<Collider>();
        private readonly Collider[] _overlapBuffer = new Collider[16];
        private readonly RaycastHit[] _sweepBuffer = new RaycastHit[16];
        private Sequence _rollSequence;
        private Tween _rotationTween;
        private Vector3 _previousCenter;
        private float _damage;
        private bool _isRolling;

        public bool IsRolling
        {
            get
            {
                return _isRolling;
            }
        }

        private void Awake()
        {
            _boxCollider = GetComponent<BoxCollider>();
            _rigidbody = GetComponent<Rigidbody>();
            _boxCollider.isTrigger = true;
            _boxCollider.enabled = false;
            _rigidbody.isKinematic = true;
        }

        private void OnDisable()
        {
            Stop();
        }

        private void OnDestroy()
        {
            Stop();
        }

        public void Roll(Vector3 startPos, Vector3 endPos, float speed, float damage, Action onComplete)
        {
            Stop();

            _damage = damage;
            _isRolling = true;
            _hitColliders.Clear();

            Vector3 direction = endPos - startPos;
            direction.y = 0f;
            float distance = direction.magnitude;

            if (distance < 0.1f)
            {
                Stop();
                onComplete?.Invoke();
                return;
            }

            direction.Normalize();

            transform.position = startPos;
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

            if (_boxCollider != null)
            {
                _boxCollider.enabled = true;
            }

            gameObject.SetActive(true);
            _previousCenter = transform.TransformPoint(_boxCollider.center);

            float duration = distance / Mathf.Max(speed, 0.1f);

            Sequence sequence = DOTween.Sequence().AsFreezable();
            _rollSequence = sequence;
            sequence.Append(transform.DOMove(endPos, duration).SetEase(Ease.Linear).OnUpdate(CheckOverlap));
            sequence.OnComplete(() =>
            {
                CheckOverlap();
                if (_rollSequence == sequence)
                {
                    Stop();
                    onComplete?.Invoke();
                }
            });

            if (_visualModel != null)
            {
                _rotationTween = _visualModel.DORotate(new Vector3(360f, 0f, 0f), 0.5f, RotateMode.LocalAxisAdd)
                    .SetLoops(-1, LoopType.Incremental)
                    .SetEase(Ease.Linear);
            }

            CheckOverlap();
        }

        public void Stop()
        {
            _isRolling = false;
            _previousCenter = default;

            if (_rollSequence != null && _rollSequence.IsActive())
            {
                _rollSequence.Kill();
            }
            _rollSequence = null;

            if (_rotationTween != null && _rotationTween.IsActive())
            {
                _rotationTween.Kill();
            }
            _rotationTween = null;

            if (_boxCollider != null)
            {
                _boxCollider.enabled = false;
            }

            _hitColliders.Clear();
            gameObject.SetActive(false);
        }

        private void CheckOverlap()
        {
            if (!_isRolling || _boxCollider == null)
            {
                return;
            }

            Vector3 center = transform.TransformPoint(_boxCollider.center);
            Vector3 halfExtents = Vector3.Scale(_boxCollider.size * 0.5f, transform.lossyScale);
            Vector3 displacement = center - _previousCenter;
            float distance = displacement.magnitude;
            Vector3 previousCenter = _previousCenter;
            _previousCenter = center;

            Sequence sequence = _rollSequence;
            // The route can change elevation; cast along its actual segment rather than expanding the horizontal box.
            if (distance > 0f)
            {
                int sweepCount = Physics.BoxCastNonAlloc(previousCenter, halfExtents, displacement / distance, _sweepBuffer,
                    transform.rotation, distance, EntityLayers.PlayerAndAllies, QueryTriggerInteraction.Collide);
                for (int i = 0; i < sweepCount; i++)
                {
                    Collider hit = _sweepBuffer[i].collider;
                    _sweepBuffer[i] = default;
                    DamageOnce(hit);
                    if (sequence != _rollSequence)
                    {
                        Array.Clear(_sweepBuffer, i + 1, sweepCount - i - 1);
                        return;
                    }
                }
            }
            int hitCount = Physics.OverlapBoxNonAlloc(center, halfExtents, _overlapBuffer, transform.rotation, EntityLayers.PlayerAndAllies, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = _overlapBuffer[i];
                _overlapBuffer[i] = null;
                DamageOnce(hit);
                if (sequence != _rollSequence)
                {
                    Array.Clear(_overlapBuffer, i + 1, hitCount - i - 1);
                    return;
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isRolling || other == null)
            {
                return;
            }

            if (((1 << other.gameObject.layer) & EntityLayers.PlayerAndAllies) == 0)
            {
                return;
            }

            DamageOnce(other);
        }

        private void DamageOnce(Collider target)
        {
            if (target == null || !_hitColliders.Add(target))
            {
                return;
            }

            Sequence sequence = _rollSequence;
            EntityManipulationHelper.Damage(target, _damage);

            if (_rollSequence == sequence && _hitVfxPlayer != null)
            {
                _hitVfxPlayer.Play(new VFXPlayConfig());
            }
        }
    }
}
