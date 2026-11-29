using System;
using System.Collections.Generic;
using System.Reflection;
using Assets.ScriptableObjects.Player.Skills;
using Assets.ScriptableObjects.Skills.PlayerSkills.DroneSkill;
using Assets.Scripts.Enemies.Base;
using Assets.Scripts.Enemies.Bosses;
using Assets.Scripts.HealthSystem;
using Assets.Scripts.LayerMasks.Constants;
using Assets.Scripts.Skills.PlayerSkills.Drone;
using Assets.Scripts.Skills.PlayerSkills.Drone.Constants;
using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Assets.Scripts.Editor.Tests
{
    public class DroneCombatAndTargetingTests
    {
        private const string DRONE_CONFIG_ASSET_PATH = "Assets/ScriptableObjects/Skills/PlayerSkills/DroneSkill/DroneSkillUpgradeableConfig.asset";
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        private sealed class FakeBossTarget : IBossCombatTarget
        {
            public Transform Transform { get; set; }
            public IHealth Health { get; set; }
            public BossHealthBarKind HealthBarKind { get; set; } = BossHealthBarKind.Golem;
            public float EnrageHealthPercent { get; set; } = 0.5f;
            public bool IsEnraged { get; set; }
            public bool IsActive { get; set; } = true;
            public event Action OnPresentationChanged;

            public void TakeDamage(float damage)
            {
                Health?.DecreaseHealth(damage);
                OnPresentationChanged?.Invoke();
            }

            public void TakeFullHpDamage()
            {
                if (Health != null)
                {
                    Health.DecreaseHealth(Health.MaxHealth);
                }
            }
        }

        private sealed class FakeMultiPartBossTarget : IBossCombatTarget, IBossAttackPointsProvider
        {
            private readonly List<Collider> _attackColliders = new List<Collider>();

            public Transform Transform { get; set; }
            public IHealth Health { get; set; }
            public BossHealthBarKind HealthBarKind { get; set; } = BossHealthBarKind.Tower;
            public float EnrageHealthPercent { get; set; } = 0.5f;
            public bool IsEnraged { get; set; }
            public bool IsActive { get; set; } = true;
            public event Action OnPresentationChanged;

            public void AddAttackCollider(Collider collider)
            {
                if (collider != null)
                {
                    _attackColliders.Add(collider);
                }
            }

            public void CollectAttackPointColliders(List<Collider> destination)
            {
                for (int i = 0; i < _attackColliders.Count; i++)
                {
                    Collider col = _attackColliders[i];
                    if (col != null && col.enabled && col.gameObject.activeInHierarchy)
                    {
                        destination.Add(col);
                    }
                }
            }

            public void TakeDamage(float damage)
            {
                Health?.DecreaseHealth(damage);
                OnPresentationChanged?.Invoke();
            }

            public void TakeFullHpDamage()
            {
                if (Health != null)
                {
                    Health.DecreaseHealth(Health.MaxHealth);
                }
            }
        }

        [TearDown]
        public void TearDown()
        {
            DOTween.KillAll();
            DOTween.Clear(true);

            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void TargetCoordinator_PrioritizesBossOverDangerLevelAndNearestEnemy()
        {
            DroneSkillUpgradeableConfigSO config = CreateRuntimeConfig();
            CombatDrone drone = CreateDrone(config, new Vector3(0f, 1.25f, 0f));

            Enemy lowDangerNear = CreateEnemy(new Vector3(2f, 0f, 0f), dangerLevel: 1);
            Enemy highDangerFar = CreateEnemy(new Vector3(8f, 0f, 0f), dangerLevel: 3);
            FakeBossTarget boss = CreateBoss(new Vector3(12f, 0f, 0f));

            DroneTargetCoordinator coordinator = new DroneTargetCoordinator();
            List<CombatDrone> drones = new List<CombatDrone> { drone };
            List<Enemy> enemies = new List<Enemy> { lowDangerNear, highDangerFar };
            List<IBossCombatTarget> bosses = new List<IBossCombatTarget>();

            // Without boss: picks highest DangerLevel
            coordinator.ResolveTargets(drones, Vector3.zero, 15f, enemies, bosses, AlwaysClearLoS);
            Assert.IsTrue(drone.CurrentTarget.IsValid);
            Assert.IsFalse(drone.CurrentTarget.IsBoss);
            Assert.AreSame(highDangerFar, drone.CurrentTarget.Enemy);

            // With engaged boss in range: overrides regular enemy lock
            bosses.Add(boss);
            coordinator.ResolveTargets(drones, Vector3.zero, 15f, enemies, bosses, AlwaysClearLoS);
            Assert.IsTrue(drone.CurrentTarget.IsValid);
            Assert.IsTrue(drone.CurrentTarget.IsBoss);
            Assert.AreSame(boss, drone.CurrentTarget.Boss);
        }

        [Test]
        public void TargetCoordinator_ReservesUniqueEnemiesAcrossMultipleDronesAndExcludesMaterializing()
        {
            DroneSkillUpgradeableConfigSO config = CreateRuntimeConfig();
            CombatDrone drone1 = CreateDrone(config, new Vector3(0f, 1.25f, 0f), slotIndex: 0);
            CombatDrone drone2 = CreateDrone(config, new Vector3(1f, 1.25f, 0f), slotIndex: 1);

            Enemy enemy1 = CreateEnemy(new Vector3(3f, 0f, 0f), dangerLevel: 2);
            Enemy enemy2 = CreateEnemy(new Vector3(5f, 0f, 0f), dangerLevel: 2);
            Enemy materializingEnemy = CreateEnemy(new Vector3(2f, 0f, 0f), dangerLevel: 5, isMaterializing: true);

            DroneTargetCoordinator coordinator = new DroneTargetCoordinator();
            List<CombatDrone> drones = new List<CombatDrone> { drone1, drone2 };
            List<Enemy> enemies = new List<Enemy> { enemy1, enemy2, materializingEnemy };
            List<IBossCombatTarget> bosses = new List<IBossCombatTarget>();

            coordinator.ResolveTargets(drones, Vector3.zero, 15f, enemies, bosses, AlwaysClearLoS);

            Assert.IsTrue(drone1.CurrentTarget.IsValid);
            Assert.IsTrue(drone2.CurrentTarget.IsValid);
            Assert.AreNotSame(drone1.CurrentTarget.Enemy, drone2.CurrentTarget.Enemy);
            Assert.AreNotSame(materializingEnemy, drone1.CurrentTarget.Enemy);
            Assert.AreNotSame(materializingEnemy, drone2.CurrentTarget.Enemy);
        }

        [Test]
        public void TargetCoordinator_BreaksLockImmediatelyWhenTargetExitsPlayerDetectionRadius()
        {
            DroneSkillUpgradeableConfigSO config = CreateRuntimeConfig();
            CombatDrone drone = CreateDrone(config, new Vector3(0f, 1.25f, 0f));
            Enemy enemy = CreateEnemy(new Vector3(5f, 0f, 0f), dangerLevel: 1);

            DroneTargetCoordinator coordinator = new DroneTargetCoordinator();
            List<CombatDrone> drones = new List<CombatDrone> { drone };
            List<Enemy> enemies = new List<Enemy> { enemy };
            List<IBossCombatTarget> bosses = new List<IBossCombatTarget>();

            coordinator.ResolveTargets(drones, Vector3.zero, 15f, enemies, bosses, AlwaysClearLoS);
            Assert.IsTrue(drone.CurrentTarget.IsValid);

            // Move enemy outside 15m player detection radius (drone itself remains inside player area)
            enemy.transform.position = new Vector3(16f, 0f, 0f);
            coordinator.ResolveTargets(drones, Vector3.zero, 15f, enemies, bosses, AlwaysClearLoS);
            Assert.IsFalse(drone.CurrentTarget.IsValid);
            Assert.AreEqual(DroneState.IdleAtAnchor, drone.State);
        }

        [Test]
        public void CombatDrone_ReturnSpeedAndOrbitCombatAndRespawnWorkDeterministically()
        {
            DroneSkillUpgradeableConfigSO config = CreateRuntimeConfig();
            CombatDrone drone = CreateDrone(config, new Vector3(0f, 1.25f, 0f));

            // ReturningToAnchor moves at high speed without firing
            drone.transform.position = new Vector3(20f, 1.25f, 0f);
            drone.ClearTarget();
            drone.StepDrone(0.25f, Vector3.zero);
            Assert.AreEqual(DroneState.ReturningToAnchor, drone.State);

            // ApproachingTarget outside 7.5m attack radius -> OrbitingAndFiring inside 7.5m
            FakeBossTarget boss = CreateBoss(new Vector3(10f, 0f, 0f));
            drone.transform.position = new Vector3(1f, 1.25f, 0f);
            drone.SetTarget(new DroneTargetInfo(boss));
            Assert.AreEqual(DroneState.ApproachingTarget, drone.State);

            drone.transform.position = new Vector3(5f, 1.25f, 0f);
            float initialTargetHp = boss.Health.CurrentHealth;
            drone.StepDrone(0.1f, Vector3.zero);
            Assert.AreEqual(DroneState.OrbitingAndFiring, drone.State);
            Assert.Less(boss.Health.CurrentHealth, initialTargetHp);

            // Death triggers Respawning for 10s, then respawns with full health
            drone.TakeFullHpDamage();
            Assert.AreEqual(DroneState.Respawning, drone.State);
            Assert.IsFalse(drone.IsTargetable);

            drone.StepDrone(5f, Vector3.zero);
            Assert.AreEqual(DroneState.Respawning, drone.State);

            drone.StepDrone(5.1f, Vector3.zero);
            Assert.AreEqual(DroneState.IdleAtAnchor, drone.State);
            Assert.IsTrue(drone.IsTargetable);
            Assert.AreEqual(config.MaxHealth.Value, drone.Health.CurrentHealth, 0.001f);
        }

        [Test]
        public void DroneConfig_AppendStatsAndTierCarryoverRestoreFiveStats()
        {
            DroneSkillUpgradeableConfigSO asset = AssetDatabase.LoadAssetAtPath<DroneSkillUpgradeableConfigSO>(DRONE_CONFIG_ASSET_PATH);
            Assert.IsNotNull(asset, $"Expected config asset at '{DRONE_CONFIG_ASSET_PATH}'.");

            DroneSkillUpgradeableConfigSO runtime = UnityEngine.Object.Instantiate(asset);
            _createdObjects.Add(runtime);
            runtime.ResetRuntimeState();

            List<NameUpgradableStatPair> displayStats = new List<NameUpgradableStatPair>();
            runtime.AppendStatsForDisplay(displayStats);

            Assert.AreEqual(5, displayStats.Count);
            Assert.AreEqual(nameof(DroneSkillUpgradeableConfigSO.NumberOfDrones), displayStats[0].Name);
            Assert.AreEqual(nameof(DroneSkillUpgradeableConfigSO.Damage), displayStats[1].Name);
            Assert.AreEqual(nameof(DroneSkillUpgradeableConfigSO.ShotDelay), displayStats[2].Name);
            Assert.AreEqual(nameof(DroneSkillUpgradeableConfigSO.MaxHealth), displayStats[3].Name);
            Assert.AreEqual(nameof(DroneSkillUpgradeableConfigSO.HealthRegeneration), displayStats[4].Name);

            runtime.NumberOfDrones.RestoreRuntimeState(3, false);
            runtime.MaxHealth.RestoreRuntimeState(150, true);
            Assert.AreEqual(3, runtime.NumberOfDrones.Value);
            Assert.IsFalse(runtime.NumberOfDrones.CanBeUpgraded);
            Assert.AreEqual(150, runtime.MaxHealth.Value);
        }

        [Test]
        public void TargetCoordinator_MultiPartBossTreatsEachBaseAsSeparateTargetAndDistributesDrones()
        {
            DroneSkillUpgradeableConfigSO config = CreateRuntimeConfig();
            CombatDrone drone0 = CreateDrone(config, new Vector3(-2f, 1.25f, -5f), slotIndex: 0);
            CombatDrone drone1 = CreateDrone(config, new Vector3(2f, 1.25f, -5f), slotIndex: 1);
            CombatDrone drone2 = CreateDrone(config, new Vector3(-4f, 1.25f, -5f), slotIndex: 2);

            GameObject bossRoot = new GameObject("RailgunTowerMock");
            bossRoot.transform.position = Vector3.zero;
            _createdObjects.Add(bossRoot);

            Health bossHealth = bossRoot.AddComponent<Health>();
            bossHealth.MaxHealth = 2000f;
            InvokeLifecycleMethod(bossHealth, "OnEnable");

            GameObject leftLegGo = new GameObject("LegCollider_Left");
            leftLegGo.transform.SetParent(bossRoot.transform, false);
            BoxCollider leftLeg = leftLegGo.AddComponent<BoxCollider>();
            leftLeg.center = new Vector3(-6f, 2.5f, 0f);
            leftLeg.size = new Vector3(3f, 5f, 3f);

            GameObject rightLegGo = new GameObject("LegCollider_Right");
            rightLegGo.transform.SetParent(bossRoot.transform, false);
            BoxCollider rightLeg = rightLegGo.AddComponent<BoxCollider>();
            rightLeg.center = new Vector3(6f, 2.5f, 0f);
            rightLeg.size = new Vector3(3f, 5f, 3f);

            FakeMultiPartBossTarget railgunBoss = new FakeMultiPartBossTarget
            {
                Transform = bossRoot.transform,
                Health = bossHealth
            };
            railgunBoss.AddAttackCollider(leftLeg);
            railgunBoss.AddAttackCollider(rightLeg);

            DroneTargetCoordinator coordinator = new DroneTargetCoordinator();
            List<CombatDrone> drones = new List<CombatDrone> { drone0, drone1, drone2 };
            List<Enemy> enemies = new List<Enemy>();
            List<IBossCombatTarget> bosses = new List<IBossCombatTarget> { railgunBoss };

            coordinator.ResolveTargets(drones, Vector3.zero, 15f, enemies, bosses, AlwaysClearLoS);

            int leftCount = 0;
            int rightCount = 0;
            List<CombatDrone> leftDrones = new List<CombatDrone>();
            for (int i = 0; i < drones.Count; i++)
            {
                CombatDrone d = drones[i];
                Assert.IsTrue(d.CurrentTarget.IsValid);
                Assert.IsTrue(d.CurrentTarget.IsBoss);

                if (ReferenceEquals(d.CurrentTarget.Collider, leftLeg))
                {
                    leftCount++;
                    leftDrones.Add(d);
                    Assert.AreEqual(-6f, d.CurrentTarget.GetTargetWorldPosition().x, 0.01f);
                }
                else if (ReferenceEquals(d.CurrentTarget.Collider, rightLeg))
                {
                    rightCount++;
                    Assert.AreEqual(6f, d.CurrentTarget.GetTargetWorldPosition().x, 0.01f);
                }
            }

            Assert.AreEqual(2, leftCount);
            Assert.AreEqual(1, rightCount);

            float angleDelta = Mathf.Abs(Mathf.DeltaAngle(
                leftDrones[0].OrbitAngle * Mathf.Rad2Deg,
                leftDrones[1].OrbitAngle * Mathf.Rad2Deg));
            Assert.AreEqual(180f, angleDelta, 1f);
        }

        [Test]
        public void TargetCoordinator_ThreeDronesOnSingleBossSpread120DegreesAndApproachDistinctOrbitPositions()
        {
            DroneSkillUpgradeableConfigSO config = CreateRuntimeConfig();
            CombatDrone drone0 = CreateDrone(config, new Vector3(0f, 1.25f, -12f), slotIndex: 0);
            CombatDrone drone1 = CreateDrone(config, new Vector3(0.2f, 1.25f, -12f), slotIndex: 1);
            CombatDrone drone2 = CreateDrone(config, new Vector3(-0.2f, 1.25f, -12f), slotIndex: 2);

            GameObject bossGo = new GameObject("GolemBossMock");
            bossGo.transform.position = Vector3.zero;
            _createdObjects.Add(bossGo);
            CapsuleCollider bossCol = bossGo.AddComponent<CapsuleCollider>();
            bossCol.radius = 1f;
            Health bossHealth = bossGo.AddComponent<Health>();
            bossHealth.MaxHealth = 5000f;
            InvokeLifecycleMethod(bossHealth, "OnEnable");

            FakeBossTarget boss = new FakeBossTarget
            {
                Transform = bossGo.transform,
                Health = bossHealth
            };

            DroneTargetCoordinator coordinator = new DroneTargetCoordinator();
            List<CombatDrone> drones = new List<CombatDrone> { drone0, drone1, drone2 };
            coordinator.ResolveTargets(drones, Vector3.zero, 15f, new List<Enemy>(), new List<IBossCombatTarget> { boss }, AlwaysClearLoS);

            float a0 = drone0.OrbitAngle * Mathf.Rad2Deg;
            float a1 = drone1.OrbitAngle * Mathf.Rad2Deg;
            float a2 = drone2.OrbitAngle * Mathf.Rad2Deg;

            Assert.AreEqual(120f, Mathf.Abs(Mathf.DeltaAngle(a0, a1)), 1f);
            Assert.AreEqual(120f, Mathf.Abs(Mathf.DeltaAngle(a1, a2)), 1f);
            Assert.AreEqual(120f, Mathf.Abs(Mathf.DeltaAngle(a2, a0)), 1f);

            // Step multiple frames until orbiting; confirm drones settle outside collider radius and stay separated.
            for (int step = 0; step < 30; step++)
            {
                for (int i = 0; i < drones.Count; i++)
                {
                    drones[i].StepDrone(0.1f, Vector3.zero);
                }

                coordinator.ResolveTargets(drones, Vector3.zero, 15f, new List<Enemy>(), new List<IBossCombatTarget> { boss }, AlwaysClearLoS);
            }

            float minPairDistance = float.MaxValue;
            for (int i = 0; i < drones.Count; i++)
            {
                float radiusFromCenter = new Vector2(drones[i].transform.position.x, drones[i].transform.position.z).magnitude;
                Assert.GreaterOrEqual(radiusFromCenter, config.CombatOrbitRadius, "Drone should hover outside boss collider.");

                for (int j = i + 1; j < drones.Count; j++)
                {
                    float pairDist = Vector3.Distance(drones[i].transform.position, drones[j].transform.position);
                    if (pairDist < minPairDistance)
                    {
                        minPairDistance = pairDist;
                    }
                }
            }

            Assert.Greater(minPairDistance, 4f, "Three drones around boss should stay widely separated instead of stacking.");
        }

        [Test]
        public void CombatDrone_PostKillRetargetDelayPreventsInstantSnapToNextEnemy()
        {
            DroneSkillUpgradeableConfigSO config = CreateRuntimeConfig();
            CombatDrone drone = CreateDrone(config, new Vector3(4f, 1.25f, 0f), slotIndex: 0);

            Enemy firstEnemy = CreateEnemy(new Vector3(0f, 0f, 0f), dangerLevel: 2);
            Enemy secondEnemy = CreateEnemy(new Vector3(8f, 0f, 0f), dangerLevel: 1);

            DroneTargetCoordinator coordinator = new DroneTargetCoordinator();
            List<CombatDrone> drones = new List<CombatDrone> { drone };
            List<Enemy> enemies = new List<Enemy> { firstEnemy, secondEnemy };
            List<IBossCombatTarget> bosses = new List<IBossCombatTarget>();

            coordinator.ResolveTargets(drones, Vector3.zero, 15f, enemies, bosses, AlwaysClearLoS);
            Assert.AreSame(firstEnemy, drone.CurrentTarget.Enemy);

            // Kill the active target and step a short frame.
            firstEnemy.TakeFullHpDamage();
            drone.StepDrone(0.05f, Vector3.zero);

            Assert.IsFalse(drone.CurrentTarget.IsValid);
            Assert.IsFalse(drone.CanAcquireTarget, "Drone should pause briefly after a kill before acquiring the next target.");

            coordinator.ResolveTargets(drones, Vector3.zero, 15f, enemies, bosses, AlwaysClearLoS);
            Assert.IsFalse(drone.CurrentTarget.IsValid);

            // Advance past PostKillRetargetDelay (0.25s) and verify retargeting succeeds.
            drone.StepDrone(0.25f, Vector3.zero);
            Assert.IsTrue(drone.CanAcquireTarget);

            coordinator.ResolveTargets(drones, Vector3.zero, 15f, enemies, bosses, AlwaysClearLoS);
            Assert.IsTrue(drone.CurrentTarget.IsValid);
            Assert.AreSame(secondEnemy, drone.CurrentTarget.Enemy);
        }

        [Test]
        public void CombatDrone_StaysInPlaceAfterKillInsidePlayerAreaAndReturnsOnlyWhenOutsideRadius()
        {
            DroneSkillUpgradeableConfigSO config = CreateRuntimeConfig();
            CombatDrone drone = CreateDrone(config, new Vector3(9f, 1.25f, 0f), slotIndex: 0);

            Enemy enemy = CreateEnemy(new Vector3(9f, 0f, 0f), dangerLevel: 1);
            DroneTargetCoordinator coordinator = new DroneTargetCoordinator();
            List<CombatDrone> drones = new List<CombatDrone> { drone };
            List<Enemy> enemies = new List<Enemy> { enemy };
            List<IBossCombatTarget> bosses = new List<IBossCombatTarget>();

            coordinator.ResolveTargets(drones, Vector3.zero, config.PlayerDetectionRadius, enemies, bosses, AlwaysClearLoS);
            Assert.AreSame(enemy, drone.CurrentTarget.Enemy);

            // Kill enemy while drone is well inside PlayerDetectionRadius (9m <= 15m)
            enemy.TakeFullHpDamage();
            for (int i = 0; i < 20; i++)
            {
                drone.StepDrone(0.1f, Vector3.zero);
            }

            float distFromOriginAfterKill = new Vector2(drone.transform.position.x, drone.transform.position.z).magnitude;
            Assert.AreEqual(DroneState.IdleAtAnchor, drone.State);
            Assert.Greater(distFromOriginAfterKill, 6f, "Drone inside PlayerDetectionRadius should hover in place instead of returning to car anchor after a kill.");

            // Move player away so drone exceeds PlayerDetectionRadius (> 15m)
            Vector3 movedPlayerPos = new Vector3(-12f, 0f, 0f);
            drone.StepDrone(0.1f, movedPlayerPos);
            Assert.AreEqual(DroneState.ReturningToAnchor, drone.State);

            for (int i = 0; i < 40; i++)
            {
                drone.StepDrone(0.1f, movedPlayerPos);
            }

            Assert.AreEqual(DroneState.IdleAtAnchor, drone.State);
            float distToNewPlayerPos = new Vector2(drone.transform.position.x - movedPlayerPos.x, drone.transform.position.z - movedPlayerPos.z).magnitude;
            Assert.LessOrEqual(distToNewPlayerPos, config.AnchorOuterRadius + 0.1f, "Drone should return to its anchor around the player after exiting PlayerDetectionRadius.");
        }

        private DroneSkillUpgradeableConfigSO CreateRuntimeConfig()
        {
            DroneSkillUpgradeableConfigSO asset = AssetDatabase.LoadAssetAtPath<DroneSkillUpgradeableConfigSO>(DRONE_CONFIG_ASSET_PATH);
            DroneSkillUpgradeableConfigSO runtime = UnityEngine.Object.Instantiate(asset);
            _createdObjects.Add(runtime);
            runtime.ResetRuntimeState();
            return runtime;
        }

        private CombatDrone CreateDrone(DroneSkillUpgradeableConfigSO config, Vector3 pos, int slotIndex = 0)
        {
            GameObject go = new GameObject($"TestDrone_{slotIndex}");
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

            CombatDrone drone = go.AddComponent<CombatDrone>();
            SetPrivateField(typeof(CombatDrone), drone, "_visual", visual.transform);
            SetPrivateField(typeof(CombatDrone), drone, "_gunTip", gunTip.transform);
            SetPrivateField(typeof(CombatDrone), drone, "_hurtboxCollider", collider);
            SetPrivateField(typeof(CombatDrone), drone, "_health", health);
            SetPrivateField(typeof(CombatDrone), drone, "_healthBarRoot", hbRoot);

            drone.Initialize(config, null, null, slotIndex, pos);
            InvokeLifecycleMethod(health, "OnEnable");
            drone.transform.position = pos;
            return drone;
        }

        private Enemy CreateEnemy(Vector3 pos, byte dangerLevel, bool isMaterializing = false)
        {
            GameObject go = new GameObject("TestEnemy");
            go.transform.position = pos;
            _createdObjects.Add(go);

            CapsuleCollider col = go.AddComponent<CapsuleCollider>();
            Health health = go.AddComponent<Health>();
            health.MaxHealth = 100f;
            InvokeLifecycleMethod(health, "OnEnable");

            EnemyConfigSO cfg = ScriptableObject.CreateInstance<EnemyConfigSO>();
            cfg.MaxHealth = 100f;
            cfg.DangerLevel = dangerLevel;
            _createdObjects.Add(cfg);

            Enemy enemy = go.AddComponent<Enemy>();
            SetPrivateField(typeof(Enemy), enemy, "<Config>k__BackingField", cfg);
            SetPrivateField(typeof(Enemy), enemy, "<Health>k__BackingField", health);
            SetPrivateField(typeof(Enemy), enemy, "<IsMaterializing>k__BackingField", isMaterializing);
            SetPrivateField(typeof(Enemy), enemy, "_collider", col);

            return enemy;
        }

        private FakeBossTarget CreateBoss(Vector3 pos)
        {
            GameObject go = new GameObject("TestBoss");
            go.transform.position = pos;
            _createdObjects.Add(go);

            Health health = go.AddComponent<Health>();
            health.MaxHealth = 500f;
            InvokeLifecycleMethod(health, "OnEnable");

            return new FakeBossTarget
            {
                Transform = go.transform,
                Health = health
            };
        }

        private static bool AlwaysClearLoS(Vector3 from, Vector3 to)
        {
            return true;
        }

        private static void SetPrivateField(Type ownerType, object target, string fieldName, object value)
        {
            FieldInfo field = ownerType.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            field.SetValue(target, value);
        }

        private static void InvokeLifecycleMethod(object target, string methodName)
        {
            Type type = target.GetType();
            while (type != null)
            {
                MethodInfo method = type.GetMethod(
                    methodName,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

                if (method != null)
                {
                    Action callback = (Action)Delegate.CreateDelegate(typeof(Action), target, method);
                    callback();
                    return;
                }

                type = type.BaseType;
            }
        }
    }
}
