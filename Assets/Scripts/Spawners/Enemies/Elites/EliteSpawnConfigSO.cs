using System;
using System.Collections.Generic;
using Assets.Scripts.Enemies;
using Assets.Scripts.Pooling;
using Assets.Scripts.Skills.ObjectsImpactingSkills.Crate;
using UnityEngine;

namespace Assets.Scripts.Spawners.Enemies.Elites
{
    [CreateAssetMenu(fileName = "EliteSpawnConfig", menuName = "ScriptableObjects/Enemies/Elite Spawn Config")]
    public sealed class EliteSpawnConfigSO : ScriptableObject
    {
        [SerializeField, Min(1), Tooltip("Standard waves between increases in the live elite cap.")]
        private int _wavesPerCapIncrease = 6;

        [SerializeField, Range(0f, 1f), Tooltip("Independent chance to attempt a spawn for each free elite slot.")]
        private float _perSlotSpawnChance = 0.25f;

        [SerializeField, Tooltip("Collectibles rolled independently on eligible elite deaths.")]
        private CollectibleDropEntry[] _dropEntries;

        public int WavesPerCapIncrease => _wavesPerCapIncrease;
        public float PerSlotSpawnChance => _perSlotSpawnChance;
        public IReadOnlyList<CollectibleDropEntry> DropEntries => _dropEntries;

        public void ValidateConfiguration()
        {
            if (_wavesPerCapIncrease <= 0 || !float.IsFinite(_perSlotSpawnChance)
                || _perSlotSpawnChance < 0f || _perSlotSpawnChance > 1f)
            {
                throw new InvalidOperationException($"'{name}' requires a positive wave step and a slot chance in [0, 1].");
            }

            if (_dropEntries == null || _dropEntries.Length == 0)
            {
                throw new InvalidOperationException($"'{name}' requires an elite drop table.");
            }

            for (int i = 0; i < _dropEntries.Length; i++)
            {
                CollectibleDropEntry entry = _dropEntries[i];
                if (entry.Prefab == null || !entry.Prefab.TryGetComponent<ICollectible>(out _)
                    || !entry.Prefab.TryGetComponent<IPoolable>(out _) || !float.IsFinite(entry.YOffset)
                    || !float.IsFinite(entry.DropChancePercent) || entry.DropChancePercent < 0f
                    || entry.DropChancePercent > 100f)
                {
                    throw new InvalidOperationException($"'{name}' has an invalid elite drop at entry {i}.");
                }
            }
        }
    }
}
