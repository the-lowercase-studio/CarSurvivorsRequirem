using System.Collections.Generic;
using Assets.Scripts.HealthSystem;
using Assets.Scripts.StatusEffects;
using UnityEngine;

namespace Assets.Scripts.Enemies.Bosses
{
    public interface IBossCombatTarget : IBossHUDSource, IDamageable
    {
        Transform Transform { get; }
    }

    public interface IBossAttackPointsProvider
    {
        void CollectAttackPointColliders(List<Collider> destination);
    }
}
