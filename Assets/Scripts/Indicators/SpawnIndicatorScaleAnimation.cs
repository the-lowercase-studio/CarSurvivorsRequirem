using System;
using Assets.Scripts.VFX;
using UnityEngine;

namespace Assets.Scripts.Indicators
{
    public class SpawnIndicatorScaleAnimation : MonoBehaviour, IVFXPostFinishHandler
    {
        private enum AnimationPhase
        {
            Growing,
            Holding,
            Shrinking,
            Completed
        }

        [Header("Grow In")]
        [Tooltip("Duration in seconds for the indicator to grow from zero to its authored final scale.")]
        [Min(0f)]
        [SerializeField] private float _growDuration = 0.2f;

        [Header("Hold Pulse")]
        [Tooltip("Peak scale multiplier applied relative to the authored final scale while waiting for enemy materialization.")]
        [Min(1f)]
        [SerializeField] private float _pulseScaleMultiplier = 1.06f;

        [Tooltip("Duration in seconds of a half-cycle (grow or shrink) of the hold-phase pulse.")]
        [Min(0f)]
        [SerializeField] private float _pulseIterationDuration = 1f;

        [Header("Quick Shrink")]
        [Tooltip("Duration in seconds for the indicator to shrink to zero after enemy materialization completes.")]
        [Min(0f)]
        [SerializeField] private float _shrinkDuration = 0.15f;

        private Vector3 _targetScale = Vector3.one;
        private Vector3 _shrinkStartScale = Vector3.one;
        private AnimationPhase _phase = AnimationPhase.Growing;
        private float _phaseElapsed;
        private Action _onPostFinishCompleted;
        private bool _hasCapturedTargetScale;

        private void Awake()
        {
            CaptureTargetScaleIfNeeded();
        }

        private void OnEnable()
        {
            CaptureTargetScaleIfNeeded();
            _onPostFinishCompleted = null;
            _phaseElapsed = 0f;

            if (_growDuration > 0f)
            {
                _phase = AnimationPhase.Growing;
                transform.localScale = Vector3.zero;
            }
            else
            {
                _phase = AnimationPhase.Holding;
                transform.localScale = _targetScale;
            }
        }

        private void Update()
        {
            switch (_phase)
            {
                case AnimationPhase.Growing:
                {
                    UpdateGrowing();
                    break;
                }
                case AnimationPhase.Holding:
                {
                    UpdateHolding();
                    break;
                }
                case AnimationPhase.Shrinking:
                {
                    UpdateShrinking();
                    break;
                }
            }
        }

        private void OnDisable()
        {
            _onPostFinishCompleted = null;
            if (_hasCapturedTargetScale)
            {
                transform.localScale = _targetScale;
            }
        }

        public void BeginPostFinish(Action onCompleted)
        {
            if (_phase == AnimationPhase.Completed)
            {
                onCompleted?.Invoke();
                return;
            }

            if (_phase == AnimationPhase.Shrinking)
            {
                if (onCompleted != null)
                {
                    _onPostFinishCompleted += onCompleted;
                }
                return;
            }

            _onPostFinishCompleted = onCompleted;

            if (_shrinkDuration <= 0f || !isActiveAndEnabled)
            {
                CompleteShrink();
                return;
            }

            _shrinkStartScale = transform.localScale;
            _phaseElapsed = 0f;
            _phase = AnimationPhase.Shrinking;
        }

        private void CaptureTargetScaleIfNeeded()
        {
            if (_hasCapturedTargetScale)
            {
                return;
            }

            _targetScale = transform.localScale;
            _hasCapturedTargetScale = true;
        }

        private void UpdateGrowing()
        {
            if (_growDuration <= 0f)
            {
                TransitionToHolding();
                return;
            }

            _phaseElapsed += Time.deltaTime;
            float normalized = Mathf.Clamp01(_phaseElapsed / _growDuration);
            float eased = 1f - ((1f - normalized) * (1f - normalized));
            transform.localScale = Vector3.LerpUnclamped(Vector3.zero, _targetScale, eased);

            if (normalized >= 1f)
            {
                TransitionToHolding();
            }
        }

        private void TransitionToHolding()
        {
            _phase = AnimationPhase.Holding;
            _phaseElapsed = 0f;
            transform.localScale = _targetScale;
        }

        private void UpdateHolding()
        {
            if (_pulseIterationDuration <= 0f || Mathf.Approximately(_pulseScaleMultiplier, 1f))
            {
                transform.localScale = _targetScale;
                return;
            }

            _phaseElapsed += Time.deltaTime;
            float wave = (Mathf.Sin((_phaseElapsed * Mathf.PI / _pulseIterationDuration) - (Mathf.PI * 0.5f)) + 1f) * 0.5f;
            transform.localScale = Vector3.Lerp(_targetScale, _targetScale * _pulseScaleMultiplier, wave);
        }

        private void UpdateShrinking()
        {
            if (_shrinkDuration <= 0f)
            {
                CompleteShrink();
                return;
            }

            _phaseElapsed += Time.deltaTime;
            float normalized = Mathf.Clamp01(_phaseElapsed / _shrinkDuration);
            float eased = normalized * normalized;
            transform.localScale = Vector3.LerpUnclamped(_shrinkStartScale, Vector3.zero, eased);

            if (normalized >= 1f)
            {
                CompleteShrink();
            }
        }

        private void CompleteShrink()
        {
            transform.localScale = Vector3.zero;
            _phase = AnimationPhase.Completed;

            Action callback = _onPostFinishCompleted;
            _onPostFinishCompleted = null;
            callback?.Invoke();
        }
    }
}
