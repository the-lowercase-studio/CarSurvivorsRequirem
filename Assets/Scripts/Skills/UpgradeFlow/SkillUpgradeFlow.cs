using Assets.ScriptableObjects.Player.Skills;
using Assets.Scripts.Extensions;
using Assets.Scripts.Skills.Constants;
using Assets.Scripts.Stats;
using System;
using System.Collections.Generic;

namespace Assets.Scripts.Skills.UpgradeFlow
{
    public interface ISkillUpgradeFlow
    {
        event EventHandler OnRequestQueued;
        bool QueueRandomNewSkillRequest(ISkillsRegistry skillsRegistry);
        void QueueRandomSkillUpgradeRequest(ISkillsRegistry skillsRegistry);
        void QueueLevelReward(ISkillsRegistry skillsRegistry, byte level, bool prefersNewSkill);
        void SetVisibleLevel(byte level);
        bool TryGetNextRequest(ISkillsRegistry skillsRegistry, out SkillUpgradeRequest request);
        SkillRewardCarryover CapturePendingRewards(SkillUpgradeRequest? activeRequest);
        SkillUpgradeRequest? RestorePendingRewards(ISkillsRegistry skillsRegistry, SkillRewardCarryover rewards);
    }

    public class SkillUpgradeFlow : ISkillUpgradeFlow
    {
        public event EventHandler OnRequestQueued;

        private readonly List<(SkillUpgradeRequestType Type, byte Level)> _queuedRequests = new();
        private int _pendingNewSkillChoicesCount;
        private byte _visibleLevel;

        public bool QueueRandomNewSkillRequest(ISkillsRegistry skillsRegistry)
        {
            return TryQueueNewSkillRequest(skillsRegistry, 0);
        }

        public void QueueRandomSkillUpgradeRequest(ISkillsRegistry skillsRegistry)
        {
            Enqueue(SkillUpgradeRequestType.UpgradeSkill, 0);
            OnRequestQueued?.Invoke(this, EventArgs.Empty);
        }

        public void QueueLevelReward(ISkillsRegistry skillsRegistry, byte level, bool prefersNewSkill)
        {
            if (!prefersNewSkill || !TryQueueNewSkillRequest(skillsRegistry, level))
            {
                Enqueue(SkillUpgradeRequestType.UpgradeSkill, level);
                OnRequestQueued?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetVisibleLevel(byte level)
        {
            _visibleLevel = level;
        }

        private bool TryQueueNewSkillRequest(ISkillsRegistry skillsRegistry, byte level)
        {
            if (skillsRegistry.InitializedSkillsCount + _pendingNewSkillChoicesCount >= SkillConstants.MAX_ACTIVE_SKILLS)
            {
                return false;
            }

            IReadOnlyList<ISkillBase> uninitializedSkills = skillsRegistry.GetUninitializedSkills();
            if (uninitializedSkills == null || uninitializedSkills.Count == 0)
            {
                return false;
            }

            Enqueue(SkillUpgradeRequestType.NewSkillChoice, level);
            OnRequestQueued?.Invoke(this, EventArgs.Empty);

            return true;
        }

        private void Enqueue(SkillUpgradeRequestType type, byte level)
        {
            if (type == SkillUpgradeRequestType.NewSkillChoice)
            {
                _pendingNewSkillChoicesCount++;
            }

            _queuedRequests.Add((type, level));
        }

        public bool TryGetNextRequest(ISkillsRegistry skillsRegistry, out SkillUpgradeRequest request)
        {
            for (int index = 0; index < _queuedRequests.Count;)
            {
                var nextRequest = _queuedRequests[index];
                if (nextRequest.Level > _visibleLevel)
                {
                    index++;
                    continue;
                }

                _queuedRequests.RemoveAt(index);

                if (nextRequest.Type == SkillUpgradeRequestType.NewSkillChoice)
                {
                    _pendingNewSkillChoicesCount--;

                    if (skillsRegistry.InitializedSkillsCount < SkillConstants.MAX_ACTIVE_SKILLS)
                    {
                        IReadOnlyList<ISkillBase> uninitializedSkills = skillsRegistry.GetUninitializedSkills();
                        if (uninitializedSkills != null && uninitializedSkills.Count > 0)
                        {
                            var candidates = new List<ISkillBase>(uninitializedSkills);
                            candidates.ShuffleInPlace();

                            int choiceCount = Math.Min(candidates.Count, SkillConstants.NEW_SKILL_CHOICE_COUNT);
                            var selectedChoices = new List<ISkillBase>(choiceCount);
                            for (int i = 0; i < choiceCount; i++)
                            {
                                selectedChoices.Add(candidates[i]);
                            }

                            request = SkillUpgradeRequest.ForNewSkillChoice(selectedChoices);
                            return true;
                        }
                    }
                }

                IUpgradeableSkill upgradeableSkill = RandomUpgradeableSkillFinder.Find(GetUpgradeableSkillCandidates(skillsRegistry));
                if (upgradeableSkill != null && upgradeableSkill.CanBeUpgraded())
                {
                    request = SkillUpgradeRequest.ForUpgradeSkill(upgradeableSkill, CreateUpgradeOptions(upgradeableSkill));
                    return true;
                }
            }

            request = default;
            return false;
        }

        public SkillRewardCarryover CapturePendingRewards(SkillUpgradeRequest? activeRequest)
        {
            if (!activeRequest.HasValue && _queuedRequests.Count == 0)
            {
                return null;
            }

            var queuedRewards = new SkillUpgradeRequestType[_queuedRequests.Count];
            int index = 0;
            foreach (var queuedRequest in _queuedRequests)
            {
                queuedRewards[index++] = queuedRequest.Type;
            }

            string[] offeredSkillNames = null;
            string upgradedSkillName = null;
            (string StatName, float Value)[] offeredUpgrades = null;
            if (activeRequest is SkillUpgradeRequest request)
            {
                if (request.RequestType == SkillUpgradeRequestType.NewSkillChoice)
                {
                    offeredSkillNames = new string[request.SkillChoices.Count];
                    for (int i = 0; i < offeredSkillNames.Length; i++)
                    {
                        offeredSkillNames[i] = SkillsRegistry.GetSkillName(request.SkillChoices[i]);
                    }
                }
                else
                {
                    upgradedSkillName = SkillsRegistry.GetSkillName(request.UpgradeableSkill);
                    offeredUpgrades = new (string, float)[request.UpgradeOptions.Count];
                    for (int i = 0; i < offeredUpgrades.Length; i++)
                    {
                        SkillUpgradeOption option = request.UpgradeOptions[i];
                        offeredUpgrades[i] = (option.StatName, option.UpgradeValue);
                    }
                }
            }

            return new SkillRewardCarryover(queuedRewards, offeredSkillNames, upgradedSkillName, offeredUpgrades);
        }

        public SkillUpgradeRequest? RestorePendingRewards(ISkillsRegistry skillsRegistry, SkillRewardCarryover rewards)
        {
            SkillUpgradeRequest? restoredOffer = RestoreOffer(skillsRegistry, rewards);
            var newlyEarnedRewards = _queuedRequests.ToArray();
            _queuedRequests.Clear();
            _pendingNewSkillChoicesCount = 0;

            if (!restoredOffer.HasValue && (rewards.OfferedSkillNames != null || rewards.OfferedUpgrades != null))
            {
                Enqueue(rewards.OfferedSkillNames != null
                    ? SkillUpgradeRequestType.NewSkillChoice
                    : SkillUpgradeRequestType.UpgradeSkill, 0);
            }

            foreach (SkillUpgradeRequestType type in rewards.QueuedRewards)
            {
                Enqueue(type, 0);
            }

            foreach (var newlyEarnedReward in newlyEarnedRewards)
            {
                Enqueue(newlyEarnedReward.Type, newlyEarnedReward.Level);
            }

            return restoredOffer;
        }

        private static SkillUpgradeRequest? RestoreOffer(ISkillsRegistry skillsRegistry, SkillRewardCarryover rewards)
        {
            if (rewards.OfferedSkillNames != null && skillsRegistry.InitializedSkillsCount < SkillConstants.MAX_ACTIVE_SKILLS)
            {
                var choices = new List<ISkillBase>(rewards.OfferedSkillNames.Length);
                IReadOnlyList<ISkillBase> candidates = skillsRegistry.GetUninitializedSkills();
                foreach (string skillName in rewards.OfferedSkillNames)
                {
                    ISkillBase skill = FindSkill(candidates, skillName);
                    if (skill != null)
                    {
                        choices.Add(skill);
                    }
                }

                return choices.Count > 0 ? SkillUpgradeRequest.ForNewSkillChoice(choices) : null;
            }

            if (rewards.OfferedUpgrades != null
                && FindSkill(skillsRegistry.GetInitializedSkills(), rewards.UpgradedSkillName) is IUpgradeableSkill upgradeableSkill)
            {
                var options = new List<SkillUpgradeOption>(rewards.OfferedUpgrades.Length);
                var stats = upgradeableSkill.Config.GetUpgradeableStatsThatCanBeUpgraded();
                foreach (var upgrade in rewards.OfferedUpgrades)
                {
                    foreach (var stat in stats)
                    {
                        if (string.Equals(stat.Name, upgrade.StatName, StringComparison.Ordinal))
                        {
                            options.Add(CreateUpgradeOption(stat, upgrade.Value));
                            break;
                        }
                    }
                }

                return options.Count > 0 ? SkillUpgradeRequest.ForUpgradeSkill(upgradeableSkill, options) : null;
            }

            return null;
        }

        private static ISkillBase FindSkill(IReadOnlyList<ISkillBase> skills, string skillName)
        {
            foreach (ISkillBase skill in skills)
            {
                if (skill?.SkillInfo != null && string.Equals(SkillsRegistry.GetSkillName(skill), skillName, StringComparison.Ordinal))
                {
                    return skill;
                }
            }

            return null;
        }

        private static IEnumerable<IUpgradeableSkill> GetUpgradeableSkillCandidates(ISkillsRegistry skillsRegistry)
        {
            var candidates = new List<IUpgradeableSkill>();
            IReadOnlyList<ISkillBase> skills = skillsRegistry.Skills;

            if (skills != null)
            {
                for (int i = 0; i < skills.Count; i++)
                {
                    if (skills[i] is IUpgradeableSkill upgradeableSkill && upgradeableSkill.IsInitialized())
                    {
                        candidates.Add(upgradeableSkill);
                    }
                }
            }

            return candidates;
        }

        private static IReadOnlyList<SkillUpgradeOption> CreateUpgradeOptions(IUpgradeableSkill upgradeableSkill)
        {
            List<SkillUpgradeOption> options = new();

            foreach (var nameUpgradeableStatPair in upgradeableSkill.Config.GetUpgradeableStatsThatCanBeUpgraded())
            {
                IUpgradeableStat upgradeableStat = nameUpgradeableStatPair.UpgradeableStat;
                float upgradeValue = upgradeableStat.AlwaysUseMinValueForUpgrade
                    ? upgradeableStat.UpgradeRangeMin
                    : upgradeableStat.GetUpgradeValueBasedOnUpdateRange();

                options.Add(CreateUpgradeOption(nameUpgradeableStatPair, upgradeValue));
            }

            options.ShuffleInPlace();
            int count = Math.Min(options.Count, SkillConstants.MAX_SKILL_UPGRADE_OPTIONS);
            SkillUpgradeOption[] result = new SkillUpgradeOption[count];
            for (int i = 0; i < count; i++)
            {
                result[i] = options[i];
            }

            return result;
        }

        private static SkillUpgradeOption CreateUpgradeOption(NameUpgradableStatPair stat, float upgradeValue)
        {
            IUpgradeableStat upgradeableStat = stat.UpgradeableStat;
            string changeInfo = upgradeableStat.IsSubstractModeOn ? "Decrease" : "Increase";
            string displayName = stat.Name.PascalCaseToWords();
            string statUnit = upgradeableStat.Unit.ToDisplayString();
            float statValue = upgradeableStat.Unit == StatsUnits.Percentage
                ? upgradeableStat.GetWhatPercentOfValueIsUpgradeValue(upgradeValue)
                : upgradeValue;
            SkillUpgradeRarity rarity = stat.RarityOverride ?? SkillUpgradeRarityCalculator.Calculate(upgradeableStat, upgradeValue);

            return new SkillUpgradeOption(
                $"{changeInfo} <b>{displayName}</b> by <Color=#F8D61C>{statValue}{statUnit}</Color>",
                () => upgradeableStat.Upgrade(upgradeValue),
                rarity,
                upgradeableStat.Icon,
                stat.Name,
                upgradeValue);
        }
    }
}

