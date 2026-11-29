using System;
using System.Collections.Generic;
using System.Reflection;
using Assets.Scripts.Enemies.Base;
using Assets.Scripts.HealthSystem;
using Assets.Scripts.Skills.PlayerSkills.Drone;
using Assets.Scripts.StatusEffects;
using NUnit.Framework;
using UnityEngine;

namespace Assets.Scripts.Editor.Tests
{
    public class EnemyDroneAggroTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        private sealed class FakeDroneAggroTarget : IDroneAggroTarget
        {
            public bool IsTargetable { get; set; } = true;
            public Vector3 WorldPosition { get; set; }
            public Collider HurtboxCollider { get; set; }
            public IDamageable Damageable { get; set; }
        }

        [TearDown]
        public void TearDown()
        {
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
        public void AssignDroneAggro_StandingEnemyAcceptsAndClearsOnRelease()
        {
            Enemy enemy = CreateEnemy(isCrawling: false);
            FakeDroneAggroTarget target = new FakeDroneAggroTarget();

            bool assigned = enemy.AssignDroneAggro(target);

            Assert.IsTrue(assigned);
            Assert.AreSame(target, enemy.AggroDroneTarget);

            enemy.ClearDroneAggro(target);
            Assert.IsNull(enemy.AggroDroneTarget);
        }

        [Test]
        public void AssignDroneAggro_CrawlingEnemyRejectsDroneTarget()
        {
            Enemy crawlingEnemy = CreateEnemy(isCrawling: true);
            FakeDroneAggroTarget target = new FakeDroneAggroTarget();

            bool assigned = crawlingEnemy.AssignDroneAggro(target);

            Assert.IsFalse(assigned);
            Assert.IsNull(crawlingEnemy.AggroDroneTarget);
        }

        [Test]
        public void ClearDroneAggro_WithDifferentExpectedTarget_DoesNotClearCurrentTarget()
        {
            Enemy enemy = CreateEnemy(isCrawling: false);
            FakeDroneAggroTarget targetA = new FakeDroneAggroTarget();
            FakeDroneAggroTarget targetB = new FakeDroneAggroTarget();

            enemy.AssignDroneAggro(targetA);
            enemy.ClearDroneAggro(targetB);

            Assert.AreSame(targetA, enemy.AggroDroneTarget);
        }

        private Enemy CreateEnemy(bool isCrawling)
        {
            GameObject go = new GameObject("TestAggroEnemy");
            _createdObjects.Add(go);

            Health health = go.AddComponent<Health>();
            health.MaxHealth = 50f;
            InvokeLifecycleMethod(health, "OnEnable");

            EnemyConfigSO cfg = ScriptableObject.CreateInstance<EnemyConfigSO>();
            cfg.MaxHealth = 50f;
            cfg.IsMovingByCrawling = isCrawling;
            _createdObjects.Add(cfg);

            Enemy enemy = go.AddComponent<Enemy>();
            SetPrivateField(typeof(Enemy), enemy, "<Config>k__BackingField", cfg);
            SetPrivateField(typeof(Enemy), enemy, "<Health>k__BackingField", health);
            return enemy;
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
