using DG.Tweening;
using UnityEngine;

namespace Assets.Scripts.Effects
{
    public class ScaleToAnimationOnEnable : MonoBehaviour
    {
        [SerializeField] private Vector3 _startScale = Vector3.one;
        [SerializeField] private Vector3 _endScale = Vector3.one;
        [SerializeField] private float _scalingDuration = 0.3f;
        private Tween _scaleTween;

        private void OnEnable()
        {
            transform.localScale = _startScale;
            _scaleTween = transform.DOScale(_endScale, _scalingDuration).SetUpdate(true).OnKill(() =>
            {
                _scaleTween = null;
            });
        }

        private void OnDisable()
        {
            _scaleTween?.Kill();
            _scaleTween = null;
        }
    }
}
