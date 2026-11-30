using System.Collections.Generic;
using Assets.Scripts.Settings.Constants;
using Assets.Scripts.Storage;
using UnityEngine;

namespace Assets.Scripts.Settings.Resolution
{
    public class ResolutionSetting : ISetting<ResolutionSetting, SerializableResolution>
    {
        public SerializableResolution DefaultValue
        {
            get
            {
                IReadOnlyList<SerializableResolution> available = ScreenSerializableResolutionHelper.GetAvailableResolutions();
                return available.Count > 0 ? available[0] : default;
            }
        }

        private readonly ISetting<FullScreenSetting, FullScreenMode> _fullScreenSetting;

        public ResolutionSetting(ISetting<FullScreenSetting, FullScreenMode> fullScreenSetting)
        {
            _fullScreenSetting = fullScreenSetting;
        }

        public string GetKey()
        {
            return SettingsConstants.RESOLUTION_KEY;
        }

        public SerializableResolution GetValueOrStoredDefault()
        {
            if (AppStorage.TryGetValue(GetKey(), out SerializableResolution storedResolution))
            {
                return storedResolution;
            }

            return DefaultValue;
        }

        public void SaveValue(SerializableResolution value)
        {
            AppStorage.SetValue(GetKey(), value);
        }

        public void Load()
        {
            IReadOnlyList<SerializableResolution> available = ScreenSerializableResolutionHelper.GetAvailableResolutions();
            if (available.Count == 0)
            {
                return;
            }

            int preferredIndex = ScreenSerializableResolutionHelper.FindResolutionIndex(available, GetValueOrStoredDefault());
            ScreenSerializableResolutionHelper.SetResolution(
                available[Mathf.Max(0, preferredIndex)],
                _fullScreenSetting.GetValueOrStoredDefault()
            );
        }
    }
}

