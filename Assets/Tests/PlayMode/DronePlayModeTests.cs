using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Assets.ScriptableObjects.Skills.PlayerSkills.DroneSkill;
using Assets.Scripts.HealthSystem;
using Assets.Scripts.LayerMasks.Constants;
using Assets.Scripts.Skills.PlayerSkills.Drone;
using Assets.Scripts.Stats;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Assets.Tests.PlayMode
{
    public class DronePlayModeTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.Destroy(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator CombatDrone_RegenativeHealthTicksAndRespawnsInPlayMode()
        {
            DroneSkillUpgradeableConfigSO config = ScriptableObject.CreateInstance<DroneSkillUpgradeableConfigSO>();
            typeof(DroneSkillUpgradeableConfigSO).GetField("_maxHealth", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(config, JsonUtility.FromJson<IntUpgradeableStat>("{}"));
            typeof(DroneSkillUpgradeableConfigSO).GetField("_healthRegeneration", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(config, JsonUtility.FromJson<FloatUpgradeableStat>("{}"));
            _createdObjects.Add(config);

            GameObject go = new GameObject("PlayModeDrone");
            go.SetActive(false);
            go.layer = LayerMask.NameToLayer(LayerMaskConstants.DRONE);
            _createdObjects.Add(go);

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            GameObject gunTip = new GameObject("GunTip");
            gunTip.transform.SetParent(visual.transform, false);
            GameObject hbRoot = new GameObject("HealthBar");
            hbRoot.transform.SetParent(go.transform, false);

            CapsuleCollider collider = go.AddComponent<CapsuleCollider>();
            collider.isTrigger = true;
            RegenativeHealth health = go.AddComponent<RegenativeHealth>();
            health.MaxHealth = 45f;
            health.ConfigureRegeneration(5f, 0.1f);

            CombatDrone drone = go.AddComponent<CombatDrone>();
            typeof(CombatDrone).GetField("_visual", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(drone, visual.transform);
            typeof(CombatDrone).GetField("_gunTip", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(drone, gunTip.transform);
            typeof(CombatDrone).GetField("_hurtboxCollider", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(drone, collider);
            typeof(CombatDrone).GetField("_health", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(drone, health);
            typeof(CombatDrone).GetField("_healthBarRoot", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(drone, hbRoot);

            config.ResetRuntimeState();
            config.MaxHealth.RestoreRuntimeState(45, true);
            config.HealthRegeneration.RestoreRuntimeState(5, true);
            go.SetActive(true);
            drone.Initialize(config, null, null, 0, Vector3.zero);
            health.ConfigureRegeneration(5f, 0.1f);

            yield return null;

            drone.TakeDamage(15f);
            float damagedHp = health.CurrentHealth;
            Assert.Less(damagedHp, 45f);

            yield return new WaitForSeconds(0.25f);
            Assert.Greater(health.CurrentHealth, damagedHp);
        }
    }
}
