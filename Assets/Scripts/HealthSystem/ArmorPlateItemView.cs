using System;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.HealthSystem
{
    [RequireComponent(typeof(Slider))]
    public class ArmorPlateItemView : MonoBehaviour
    {
        [SerializeField, Tooltip("The Slider fill image tinted with the armor color.")]
        private Image _fillImage;

        private Slider _slider;

        public void Initialize(float capacity, Color color)
        {
            _slider = GetComponent<Slider>();
            if (_fillImage == null || _slider.fillRect != _fillImage.rectTransform)
            {
                throw new InvalidOperationException($"{name} requires an assigned Slider fill image.");
            }

            _slider.maxValue = capacity;
            _fillImage.color = color;
            SetHealth(0f);
        }

        public void SetHealth(float currentHealth)
        {
            _slider.SetValueWithoutNotify(currentHealth);
        }
    }
}
