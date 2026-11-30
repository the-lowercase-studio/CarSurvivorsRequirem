using System;
using System.Collections.Generic;
using UnityEngine;

namespace Assets.Scripts.Settings.Resolution
{
    public static class ScreenSerializableResolutionHelper
    {
        public static IReadOnlyList<SerializableResolution> GetAvailableResolutions()
        {
            UnityEngine.Resolution[] supported = Screen.resolutions;
            UnityEngine.Resolution current = Screen.currentResolution;
            double currentRefreshRate = current.refreshRateRatio.value;
            var preferredModes = new List<SerializableResolution>();
            var indexByDimensions = new Dictionary<Vector2Int, int>();

            for (int i = supported.Length - 1; i >= 0; i--)
            {
                UnityEngine.Resolution candidate = supported[i];
                var dimensions = new Vector2Int(candidate.width, candidate.height);
                if (!indexByDimensions.TryGetValue(dimensions, out int index))
                {
                    indexByDimensions.Add(dimensions, preferredModes.Count);
                    preferredModes.Add(SerializableResolution.FromUnityResolution(candidate));
                    continue;
                }

                SerializableResolution previous = preferredModes[index];
                double previousRate = (double)previous.RefreshRateNumerator / previous.RefreshRateDenominator;
                double candidateRate = candidate.refreshRateRatio.value;
                if (previousRate != currentRefreshRate
                    && (candidateRate == currentRefreshRate || candidateRate > previousRate))
                {
                    preferredModes[index] = SerializableResolution.FromUnityResolution(candidate);
                }
            }

            if (preferredModes.Count == 0 && current.width > 0 && current.height > 0)
            {
                preferredModes.Add(SerializableResolution.FromUnityResolution(current));
            }

            return preferredModes;
        }

        public static int FindResolutionIndex(IReadOnlyList<SerializableResolution> available, SerializableResolution saved)
        {
            for (int i = 0; i < available.Count; i++)
            {
                if (available[i].Width == saved.Width && available[i].Height == saved.Height)
                {
                    return i;
                }
            }

            return -1;
        }

        public static void SetResolution(SerializableResolution resolution, FullScreenMode fullScreen)
        {
            if (resolution.Equals(default(SerializableResolution)))
            {
                throw new ArgumentException("Invalid resolution provided.");
            }

            Screen.SetResolution(resolution.Width, resolution.Height, fullScreen, new RefreshRate()
            {
                numerator = resolution.RefreshRateNumerator,
                denominator = resolution.RefreshRateDenominator
            });
        }
    }
}
