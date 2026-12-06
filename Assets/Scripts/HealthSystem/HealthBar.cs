using System;
using Assets.Scripts.HealthSystem.Constants;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.HealthSystem
{
    [RequireComponent(typeof(Slider))]
    public class HealthBar : MonoBehaviour
    {
        [SerializeField] private Gradient _gradient;
        [SerializeField] private Health _health;
        [SerializeField] private Image _fillImage;
        [SerializeField] private bool _shakeOnHealthDecrease;
        [SerializeField, Tooltip("Optional icon tinted by base health, independently of the shield fill override.")]
        private Image _iconImage;
        [SerializeField, Tooltip("Optional frame tinted by base health, independently of the shield fill override.")]
        private Image _frameImage;

        private Slider _slider;
        private Tween _shakeTween;
        private bool _hasColorOverride;
        private Color _overrideColor;
        private float _overrideBlend;

        private void Awake()
        {
            _slider = GetComponent<Slider>();
        }

        private void OnEnable()
        {
            SyncHealthDisplay();
            _health.OnHealthChanged += UpdateSlider_OnHealthChanged;

            if (_shakeOnHealthDecrease)
            {
                _health.OnHealthDecreased += Health_OnHealthDecreased;
            }
        }

        private void OnDisable()
        {
            _health.OnHealthChanged -= UpdateSlider_OnHealthChanged;

            if (_shakeOnHealthDecrease)
            {
                _health.OnHealthDecreased -= Health_OnHealthDecreased;
            }

            ClearColorOverride();
            _shakeTween?.Kill(complete: true);
            _shakeTween = null;
        }

        private void OnDestroy()
        {
            ClearColorOverride();
            _shakeTween?.Kill(complete: true);
            _shakeTween = null;
        }

        private void UpdateSlider_OnHealthChanged(object sender, EventArgs e)
        {
            SyncHealthDisplay();
        }

        public void SetColorOverride(Color color, float blend)
        {
            _hasColorOverride = true;
            _overrideColor = color;
            _overrideBlend = Mathf.Clamp01(blend);
            ApplyFillColor();
        }

        public void ClearColorOverride()
        {
            _hasColorOverride = false;
            _overrideBlend = 0f;
            ApplyFillColor();
        }

        private void SyncHealthDisplay()
        {
            _slider.maxValue = _health.MaxHealth;
            _slider.value = _health.CurrentHealth;
            ApplyFillColor();
        }

        private void ApplyFillColor()
        {
            if (_fillImage == null || _gradient == null || _health == null || _health.MaxHealth <= 0f)
            {
                return;
            }

            Color gradientColor = _gradient.Evaluate(Mathf.Clamp01(_health.CurrentHealth / _health.MaxHealth));
            if (_iconImage != null)
            {
                _iconImage.color = gradientColor;
            }

            if (_frameImage != null)
            {
                _frameImage.color = gradientColor;
            }

            _fillImage.color = _hasColorOverride
                ? Color.Lerp(gradientColor, _overrideColor, _overrideBlend)
                : gradientColor;
        }

        private void Health_OnHealthDecreased(object sender, EventArgs e)
        {
            if (_shakeTween != null && _shakeTween.IsActive())
            {
                _shakeTween.Complete();
                _shakeTween.Kill();
            }

            _shakeTween = transform.DOShakePosition(
                HealthConstants.HEALTH_BAR_SHAKE_DURATION,
                HealthConstants.HEALTH_BAR_SHAKE_STRENGTH,
                HealthConstants.HEALTH_BAR_SHAKE_VIBRATO,
                HealthConstants.HEALTH_BAR_SHAKE_RANDOMNESS,
                HealthConstants.HEALTH_BAR_SHAKE_SNAPPING,
                HealthConstants.HEALTH_BAR_SHAKE_FADE_OUT,
                ShakeRandomnessMode.Harmonic);
        }
    }
}
