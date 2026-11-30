using System;
using Assets.Scripts.HealthSystem.Constants;
using UnityEngine;

namespace Assets.Scripts.HealthSystem
{
    public interface IRegenativeHealth : IHealth
    {
        float MaxRegenerationAmount { get; }
        float CurrentRegenerationAmount { get; }
        float CurrentRegenerationDelay { get; }
        float StartRegenerationDelay { get; }
    }

    [Serializable]
    public class RegenativeHealth : Health, IRegenativeHealth
    {
        [field: SerializeField] public float MaxRegenerationAmount { get; private set; }
        [field: SerializeField] public float StartRegenerationDelay { get; private set; }

        public float CurrentRegenerationAmount { get; private set; }
        public float CurrentRegenerationDelay { get; private set; }

        protected override void OnEnable()
        {
            base.OnEnable();

            CurrentRegenerationAmount = MaxRegenerationAmount;
            CurrentRegenerationDelay = StartRegenerationDelay;
        }

        private void Update()
        {
            AdvanceRegeneration(Time.deltaTime);
        }

        public void AdvanceRegeneration(float deltaTime)
        {
            if (deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            {
                return;
            }

            if (CanRegenerate())
            {
                RegenerationProcess(deltaTime);
            }
        }

        public void ConfigureRegeneration(float maxRegenerationAmount, float startRegenerationDelay)
        {
            if (float.IsNaN(maxRegenerationAmount) || float.IsInfinity(maxRegenerationAmount) || maxRegenerationAmount < 0f)
            {
                return;
            }

            if (float.IsNaN(startRegenerationDelay) || float.IsInfinity(startRegenerationDelay) || startRegenerationDelay < 0f)
            {
                return;
            }

            MaxRegenerationAmount = maxRegenerationAmount;
            StartRegenerationDelay = startRegenerationDelay;
            CurrentRegenerationAmount = maxRegenerationAmount;

            if (CurrentRegenerationDelay <= 0f)
            {
                CurrentRegenerationDelay = startRegenerationDelay;
            }
            else if (CurrentRegenerationDelay > startRegenerationDelay)
            {
                CurrentRegenerationDelay = startRegenerationDelay;
            }
        }

        public override void ResetToFullHealth()
        {
            CurrentRegenerationAmount = MaxRegenerationAmount;
            CurrentRegenerationDelay = StartRegenerationDelay;
            base.ResetToFullHealth();
        }

        private void RegenerationProcess(float deltaTime)
        {
            CurrentRegenerationDelay -= deltaTime;
            for (int tick = 0; tick < HealthConstants.MAX_REGENERATION_TICKS_PER_UPDATE && CurrentRegenerationDelay <= 0f; tick++)
            {
                float remainingDelay = CurrentRegenerationDelay;
                IncreaseHealth(MaxRegenerationAmount);
                if (!isActiveAndEnabled || CurrentRegenerationDelay != remainingDelay)
                {
                    return;
                }

                CurrentRegenerationDelay = StartRegenerationDelay;
                if (!CanRegenerate())
                {
                    return;
                }

                CurrentRegenerationDelay += remainingDelay;
            }

            if (CurrentRegenerationDelay <= 0f)
            {
                CurrentRegenerationDelay = StartRegenerationDelay + CurrentRegenerationDelay % StartRegenerationDelay;
            }
        }

        private bool CanRegenerate()
        {
            return isActiveAndEnabled && CurrentHealth > 0f && CurrentHealth < MaxHealth
                && MaxRegenerationAmount > 0f && float.IsFinite(MaxRegenerationAmount)
                && StartRegenerationDelay > 0f && float.IsFinite(StartRegenerationDelay);
        }
    }
}

