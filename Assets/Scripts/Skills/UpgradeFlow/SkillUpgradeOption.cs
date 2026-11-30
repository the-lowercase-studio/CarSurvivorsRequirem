using System;
using UnityEngine;

namespace Assets.Scripts.Skills.UpgradeFlow
{
    public readonly struct SkillUpgradeOption
    {
        public SkillUpgradeOption(string text, Action apply, SkillUpgradeRarity rarity, Sprite icon = null)
            : this(text, apply, rarity, icon, null, 0f)
        {
        }

        internal SkillUpgradeOption(string text, Action apply, SkillUpgradeRarity rarity, Sprite icon, string statName, float upgradeValue)
        {
            Text = text;
            Apply = apply;
            Rarity = rarity;
            Icon = icon;
            StatName = statName;
            UpgradeValue = upgradeValue;
        }

        public string Text { get; }
        public Action Apply { get; }
        public SkillUpgradeRarity Rarity { get; }
        public Sprite Icon { get; }
        internal string StatName { get; }
        internal float UpgradeValue { get; }
    }
}
