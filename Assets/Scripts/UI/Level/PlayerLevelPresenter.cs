using Assets.Scripts.LevelSystem;
using Assets.Scripts.UI.Constants;
using Assets.Scripts.Player;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Assets.Scripts.Common.EventArgs;
using Reflex.Attributes;

namespace Assets.Scripts.UI.Level
{
    public interface IPlayerLevelPresenter
    {
        event EventHandler<ValueEventArgs<LevelData>> OnExpSliderVisualEndValueReached;
        void FastForward();
    }

    public class PlayerLevelPresenter : MonoBehaviour, IPlayerLevelPresenter
    {
        [Inject] private readonly IPlayerManager _playerManager = null;

        [SerializeField] private TextMeshProUGUI _levelText;
        [SerializeField] private Slider _expSlider;

        public event EventHandler<ValueEventArgs<LevelData>> OnExpSliderVisualEndValueReached;


        private ILevelController _playerLevelController;

        private LevelData _currentlyVisibleLevelData;
        private readonly Queue<LevelData> _expVisualQueue = new();
        private LevelData? _lastQueuedExpUpdate;

        private Coroutine _expIncreaseCoroutine;
        private Coroutine _levelUpCoroutine;

        private void Start()
        {
            _playerLevelController = _playerManager.LevelController;

            _currentlyVisibleLevelData = _playerLevelController.LevelData;
            _expSlider.maxValue = _currentlyVisibleLevelData.MaxExp;
            _expSlider.value = _currentlyVisibleLevelData.Exp;
            UpdateLevelText();

            _playerLevelController.OnExpChange += LevelController_OnExpChange;
            _playerLevelController.OnLvlUp += LevelController_OnLvlChange;

            InvokeRepeating(nameof(HandleTweensAnimations), 0, UIConstants.DELAY_BETWEEN_TWEENS_ANIMATION_CHECK);
        }

        private void OnDestroy()
        {
            if (_playerLevelController != null)
            {
                _playerLevelController.OnExpChange -= LevelController_OnExpChange;
                _playerLevelController.OnLvlUp -= LevelController_OnLvlChange;
            }
        }

        private void LevelController_OnExpChange(object sender, ValueEventArgs<LevelData> e)
        {
            _lastQueuedExpUpdate = e.Value;
        }

        private void LevelController_OnLvlChange(object sender, ValueEventArgs<LevelData> e)
        {
            _expVisualQueue.Enqueue(e.Value);
        }

        private void HandleTweensAnimations()
        {
            if (_expVisualQueue.Count > 0 && !IsPlayingLevelUpCoroutine())
            {
                KillExpIncreaseCoroutineIfPlaying();
                PlayLevelUpCoroutine();
            }
            else if (!IsPlayingLevelUpCoroutine() && _lastQueuedExpUpdate?.Lvl == _currentlyVisibleLevelData.Lvl)
            {
                KillExpIncreaseCoroutineIfPlaying();
                PlayLastExpIncreaseCoroutine();
            }
        }

        private bool IsPlayingLevelUpCoroutine()
        {
            return _levelUpCoroutine != null;
        }

        private void KillExpIncreaseCoroutineIfPlaying()
        {
            if (_expIncreaseCoroutine != null)
            {
                StopCoroutine(_expIncreaseCoroutine);
                _expIncreaseCoroutine = null;
            }
        }

        private void PlayLevelUpCoroutine()
        {
            float startExp = _expSlider.value;
            float endExp = _currentlyVisibleLevelData.MaxExp;

            if (Mathf.Approximately(startExp, endExp))
            {
                HandleLevelUpTransition();
                return;
            }

            _levelUpCoroutine = StartCoroutine(AnimateSliderExpGainCoroutine(
                startExp, endExp, CalculateSliderExpGainAnimSpeed(), () =>
                {
                    _levelUpCoroutine = null;
                    HandleLevelUpTransition();
                }));
        }

        private void HandleLevelUpTransition()
        {
            LevelData nextLevelData = _expVisualQueue.Dequeue();
            _currentlyVisibleLevelData = nextLevelData;

            _expSlider.value = 0;
            _expSlider.maxValue = _currentlyVisibleLevelData.MaxExp;

            UpdateLevelText();

            OnExpSliderVisualEndValueReached?.Invoke(this, new ValueEventArgs<LevelData>(nextLevelData));

            if (_expVisualQueue.Count > 0)
            {
                PlayLevelUpCoroutine();
            }
            else
            {
                KillExpIncreaseCoroutineIfPlaying();
                if (_lastQueuedExpUpdate?.Lvl == _currentlyVisibleLevelData.Lvl)
                {
                    PlayLastExpIncreaseCoroutine();
                }
                else if (_currentlyVisibleLevelData.Exp > 0)
                {
                    _expIncreaseCoroutine = StartCoroutine(AnimateSliderExpGainCoroutine(
                        0, _currentlyVisibleLevelData.Exp, UIConstants.BASE_EXP_INCREASE_ANIM_SPEED, null));
                }
            }
        }

        private void PlayLastExpIncreaseCoroutine()
        {
            LevelData levelData = _lastQueuedExpUpdate.Value;
            _lastQueuedExpUpdate = null;
            _currentlyVisibleLevelData = levelData;
            _expIncreaseCoroutine = StartCoroutine(AnimateSliderExpGainCoroutine(
                _expSlider.value, levelData.Exp, UIConstants.BASE_EXP_INCREASE_ANIM_SPEED, null));
        }

        private IEnumerator AnimateSliderExpGainCoroutine(float from, float to, float duration, Action onComplete)
        {
            float elapsed = 0f;
            float startValue = from;
            float endValue = to;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                _expSlider.value = Mathf.Lerp(startValue, endValue, EaseUtils.EaseOutQuad(t));
                yield return null;
            }

            _expSlider.value = endValue;

            onComplete?.Invoke();
        }

        private float CalculateSliderExpGainAnimSpeed()
        {
            return Mathf.Min(UIConstants.FASTEST_EXP_INCREASE_ANIM_SPEED,
                UIConstants.BASE_EXP_INCREASE_ANIM_SPEED / Mathf.Max(1, _expVisualQueue.Count));
        }

        public void FastForward()
        {
            KillExpIncreaseCoroutineIfPlaying();
            if (_levelUpCoroutine != null)
            {
                StopCoroutine(_levelUpCoroutine);
                _levelUpCoroutine = null;
            }

            while (_expVisualQueue.Count > 0)
            {
                _currentlyVisibleLevelData = _expVisualQueue.Dequeue();
                OnExpSliderVisualEndValueReached?.Invoke(this, new ValueEventArgs<LevelData>(_currentlyVisibleLevelData));
            }

            if (_playerLevelController != null)
            {
                _currentlyVisibleLevelData = _playerLevelController.LevelData;
            }

            _lastQueuedExpUpdate = null;

            _expSlider.maxValue = _currentlyVisibleLevelData.MaxExp;
            _expSlider.value = _currentlyVisibleLevelData.Exp;
            UpdateLevelText();
        }

        private void UpdateLevelText()
        {
            _levelText.text = _currentlyVisibleLevelData.Lvl.ToString();
        }
    }
}
