using System.Collections.Generic;
using Assets.Scripts.Settings;
using Assets.Scripts.Settings.Resolution;
using Reflex.Attributes;
using TMPro;
using UnityEngine;

namespace Assets.Scripts.UI.Settings
{
    public class ResolutionOption : MonoBehaviour, IOptionComponent<int>
    {
        [Inject] private readonly ISetting<ResolutionSetting, SerializableResolution> _resolutionSetting = null;

        [SerializeField] private TMP_Dropdown _resolutionDropdown;

        private IReadOnlyList<SerializableResolution> _availableResolutions;

        private void OnEnable()
        {
            LoadComponent();
            _resolutionDropdown.onValueChanged.AddListener(PerformValueChange);
        }

        private void OnDisable()
        {
            _resolutionDropdown.onValueChanged.RemoveListener(PerformValueChange);
        }

        public void LoadComponent()
        {
            _availableResolutions = ScreenSerializableResolutionHelper.GetAvailableResolutions();
            SetDropdownOptions();

            SerializableResolution current = _resolutionSetting.GetValueOrStoredDefault();
            int targetIndex = ScreenSerializableResolutionHelper.FindResolutionIndex(_availableResolutions, current);
            _resolutionDropdown.SetValueWithoutNotify(Mathf.Max(0, targetIndex));
        }

        public void PerformValueChange(int value)
        {
            if (value >= 0 && value < _availableResolutions.Count)
            {
                _resolutionSetting.SaveValue(_availableResolutions[value]);
                _resolutionSetting.Load();
            }
        }

        private void SetDropdownOptions()
        {
            _resolutionDropdown.ClearOptions();

            List<string> options = new List<string>();
            foreach (SerializableResolution r in _availableResolutions)
            {
                options.Add($"{r.Width} x {r.Height}");
            }

            _resolutionDropdown.AddOptions(options);
        }
    }
}
