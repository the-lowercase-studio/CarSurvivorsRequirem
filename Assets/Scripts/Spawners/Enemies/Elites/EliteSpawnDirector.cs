using System;
using Assets.Scripts.Spawners.Enemies.Constants;

namespace Assets.Scripts.Spawners.Enemies.Elites
{
    public interface IEliteSpawnDirector
    {
        (int EntryIndex, int Attempts) Evaluate(int waveNumber, int swarmRosterIndex, int nextRosterCount, int livingEliteCount);
    }

    public sealed class EliteSpawnDirector : IEliteSpawnDirector
    {
        private readonly EliteSpawnConfigSO _config;
        private readonly Random _random = new();

        public EliteSpawnDirector(EliteSpawnConfigSO config)
        {
            _config = config;
        }

        public (int EntryIndex, int Attempts) Evaluate(int waveNumber, int swarmRosterIndex, int nextRosterCount, int livingEliteCount)
        {
            int cap = Math.Min(EliteSpawnConstants.MAX_LIVE_CAP,
                EliteSpawnConstants.MIN_LIVE_CAP + (waveNumber - 1) / _config.WavesPerCapIncrease);
            int freeSlots = Math.Max(0, cap - livingEliteCount);
            int entryIndex = Math.Min(swarmRosterIndex, nextRosterCount - 1);
            int attempts = 0;
            for (int i = 0; i < freeSlots; i++)
            {
                if (_random.NextDouble() < _config.PerSlotSpawnChance)
                {
                    attempts++;
                }
            }

            return (entryIndex, attempts);
        }
    }
}
