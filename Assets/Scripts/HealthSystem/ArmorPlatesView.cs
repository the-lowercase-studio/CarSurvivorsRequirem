using System;
using Assets.Scripts.HealthSystem.Constants;
using Assets.Scripts.PowerUps.Config;
using Assets.Scripts.PowerUps.Constants;
using DG.Tweening;
using UnityEngine;

namespace Assets.Scripts.HealthSystem
{
    public class ArmorPlatesView : MonoBehaviour
    {
        [SerializeField, Tooltip("Authored armor socket views ordered from screen left to right.")]
        private ArmorPlateItemView[] _plateViews;

        private Tween _shakeTween;

        private void Awake()
        {
            if (_plateViews == null || _plateViews.Length != ArmorConstants.MAX_ARMOR_LEVEL)
            {
                throw new InvalidOperationException($"ArmorPlatesView requires exactly {ArmorConstants.MAX_ARMOR_LEVEL} authored ArmorPlateItemView elements.");
            }

            for (int i = 0; i < _plateViews.Length; i++)
            {
                if (_plateViews[i] == null)
                {
                    throw new InvalidOperationException($"ArmorPlatesView plate view at index {i} is unassigned.");
                }

                if (Array.IndexOf(_plateViews, _plateViews[i]) != i)
                {
                    throw new InvalidOperationException($"ArmorPlatesView plate view at index {i} is assigned more than once.");
                }
            }
        }

        private void OnDisable()
        {
            KillShakeTween();
        }

        private void OnDestroy()
        {
            KillShakeTween();
        }

        public void Initialize(ArmorConfigSO config)
        {
            for (int i = 0; i < _plateViews.Length; i++)
            {
                _plateViews[i].Initialize(config.GetPlateCapacity(i), config.PlateColor);
            }
        }

        public void UpdatePlates(int currentLevel, float[] plateHealth)
        {
            for (int i = 0; i < _plateViews.Length; i++)
            {
                _plateViews[i].SetHealth(i < currentLevel ? plateHealth[i] : 0f);
            }
        }

        public void PlayDamageShake()
        {
            KillShakeTween();

            _shakeTween = transform.DOShakePosition(
                HealthConstants.HEALTH_BAR_SHAKE_DURATION,
                HealthConstants.HEALTH_BAR_SHAKE_STRENGTH,
                HealthConstants.HEALTH_BAR_SHAKE_VIBRATO,
                HealthConstants.HEALTH_BAR_SHAKE_RANDOMNESS,
                HealthConstants.HEALTH_BAR_SHAKE_SNAPPING,
                HealthConstants.HEALTH_BAR_SHAKE_FADE_OUT,
                ShakeRandomnessMode.Harmonic);
        }

        private void KillShakeTween()
        {
            if (_shakeTween != null && _shakeTween.IsActive())
            {
                _shakeTween.Kill(complete: true);
            }

            _shakeTween = null;
        }
    }
}
