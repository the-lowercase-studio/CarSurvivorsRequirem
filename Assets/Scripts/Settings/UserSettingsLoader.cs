using System.Collections.Generic;
using Reflex.Attributes;
using UnityEngine;

namespace Assets.Scripts.Settings
{
    public sealed class UserSettingsLoader : MonoBehaviour
    {
        [Inject] private readonly IEnumerable<ISettingLoader> _settingLoaders = null;

        public void Awake()
        {
            foreach (ISettingLoader settingLoader in _settingLoaders)
            {
                if (settingLoader is not AudioVolumeSetting)
                {
                    settingLoader.Load();
                }
            }
        }

        private void Start()
        {
            // Unity permits setting exposed mixer parameters from Start onward.
            foreach (ISettingLoader settingLoader in _settingLoaders)
            {
                if (settingLoader is AudioVolumeSetting)
                {
                    settingLoader.Load();
                }
            }
        }
    }
}
