using System;
using System.Collections.Generic;
using Assets.Scripts.Enemies.Base;
using Assets.Scripts.Enemies.Bosses;
using Assets.Scripts.HealthSystem;
using Assets.Scripts.LayerMasks;
using Assets.Scripts.Skills.PlayerSkills.Drone.Constants;
using Assets.Scripts.Spawners.Enemies;
using Assets.Scripts.StatusEffects;
using UnityEngine;

namespace Assets.Scripts.Skills.PlayerSkills.Drone
{
    public readonly struct DroneTargetInfo
    {
        public bool IsValid { get; }
        public bool IsBoss { get; }
        public IBossCombatTarget Boss { get; }
        public Enemy Enemy { get; }
        public IDamageable Damageable { get; }
        public IHealth Health { get; }
        public Transform Transform { get; }
        public Collider Collider { get; }

        public DroneTargetInfo(IBossCombatTarget boss)
        {
            IsValid = boss != null;
            IsBoss = true;
            Boss = boss;
            Enemy = null;
            Damageable = boss;
            Health = boss != null ? boss.Health : null;
            Transform = boss != null ? boss.Transform : null;
            Collider = Transform != null ? Transform.GetComponentInChildren<Collider>() : null;
        }

        public DroneTargetInfo(IBossCombatTarget boss, Collider attackPointCollider)
        {
            IsValid = boss != null && attackPointCollider != null;
            IsBoss = true;
            Boss = boss;
            Enemy = null;
            Damageable = boss;
            Health = boss != null ? boss.Health : null;
            Transform = boss != null ? boss.Transform : null;
            Collider = attackPointCollider;
        }

        public DroneTargetInfo(Enemy enemy, Collider collider)
        {
            IsValid = enemy != null;
            IsBoss = false;
            Boss = null;
            Enemy = enemy;
            Damageable = enemy;
            Health = enemy != null ? enemy.Health : null;
            Transform = enemy != null ? enemy.transform : null;
            Collider = collider;
        }

        public Vector3 GetTargetWorldPosition()
        {
            if (Collider != null && Collider.enabled && Collider.gameObject.activeInHierarchy)
            {
                return GetColliderWorldCenter(Collider);
            }

            if (Transform != null)
            {
                return Transform.position;
            }

            return Vector3.zero;
        }

        public Vector3 GetAimPoint()
        {
            if (Collider != null && Collider.enabled)
            {
                return GetColliderWorldCenter(Collider);
            }

            if (Transform != null)
            {
                return Transform.position + Vector3.up * DroneConstants.DEFAULT_AIM_HEIGHT_OFFSET;
            }

            return Vector3.zero;
        }

        public float GetHorizontalRadius()
        {
            if (Collider == null || !Collider.enabled)
            {
                return 0f;
            }

            Vector3 lossyScale = Collider.transform.lossyScale;
            if (Collider is BoxCollider box)
            {
                float halfX = Mathf.Abs(box.size.x * lossyScale.x) * 0.5f;
                float halfZ = Mathf.Abs(box.size.z * lossyScale.z) * 0.5f;
                return Mathf.Sqrt(halfX * halfX + halfZ * halfZ);
            }

            if (Collider is CapsuleCollider capsule)
            {
                return capsule.radius * Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.z));
            }

            if (Collider is SphereCollider sphere)
            {
                float maxScale = Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Max(Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)));
                return sphere.radius * maxScale;
            }

            Vector3 extents = Collider.bounds.extents;
            return Mathf.Max(extents.x, extents.z);
        }

        private static Vector3 GetColliderWorldCenter(Collider collider)
        {
            if (collider is BoxCollider box)
            {
                return box.transform.TransformPoint(box.center);
            }

            if (collider is CapsuleCollider capsule)
            {
                return capsule.transform.TransformPoint(capsule.center);
            }

            if (collider is SphereCollider sphere)
            {
                return sphere.transform.TransformPoint(sphere.center);
            }

            return collider.bounds.center;
        }

        public bool IsSameTarget(in DroneTargetInfo other)
        {
            if (!IsValid || !other.IsValid || IsBoss != other.IsBoss)
            {
                return false;
            }

            if (IsBoss)
            {
                return ReferenceEquals(Boss, other.Boss) && ReferenceEquals(Collider, other.Collider);
            }

            return ReferenceEquals(Enemy, other.Enemy);
        }

        public bool IsTargetAliveAndActive()
        {
            if (!IsValid || Transform == null || !Transform.gameObject.activeInHierarchy)
            {
                return false;
            }

            if (Health == null || !Health.IsAlive())
            {
                return false;
            }

            if (IsBoss && Collider != null && (!Collider.enabled || !Collider.gameObject.activeInHierarchy))
            {
                return false;
            }

            if (!IsBoss && (Enemy == null || !Enemy.isActiveAndEnabled || Enemy.IsMaterializing))
            {
                return false;
            }

            return true;
        }
    }

    public sealed class DroneTargetCoordinator
    {
        private readonly List<Enemy> _enemiesBuffer = new List<Enemy>(256);
        private readonly List<IBossCombatTarget> _bossesBuffer = new List<IBossCombatTarget>(8);
        private readonly List<Collider> _attackPointsBuffer = new List<Collider>(8);
        private readonly List<DroneTargetInfo> _bossCandidates = new List<DroneTargetInfo>(16);
        private readonly List<int> _bossCandidateCounts = new List<int>(16);
        private readonly List<Enemy> _enemyCandidates = new List<Enemy>(256);
        private readonly List<int> _enemyCandidateCounts = new List<int>(256);
        private readonly List<bool> _retainedBossTargetFlags = new List<bool>(DroneConstants.MAX_DRONES);
        private readonly List<DroneTargetGroup> _formationGroups = new List<DroneTargetGroup>(DroneConstants.MAX_DRONES);

        private sealed class DroneTargetGroup
        {
            public DroneTargetInfo Target { get; set; }
            public readonly List<CombatDrone> Drones = new List<CombatDrone>(DroneConstants.MAX_DRONES);
            public readonly List<bool> WasPreLocked = new List<bool>(DroneConstants.MAX_DRONES);
        }

        public void ResolveTargets(
            IReadOnlyList<CombatDrone> drones,
            Vector3 playerPosition,
            float detectionRadius,
            IActiveEnemiesProvider enemiesProvider,
            IBossEncounterService bossEncounterService)
        {
            if (drones == null || drones.Count == 0)
            {
                return;
            }

            _enemiesBuffer.Clear();
            _bossesBuffer.Clear();

            if (enemiesProvider != null)
            {
                enemiesProvider.CopyActiveEnemies(_enemiesBuffer);
            }

            if (bossEncounterService != null)
            {
                bossEncounterService.CollectEngagedBosses(_bossesBuffer);
            }

            ResolveTargets(drones, playerPosition, detectionRadius, _enemiesBuffer, _bossesBuffer, HasUnobstructedLineOfSight);
        }

        public void ResolveTargets(
            IReadOnlyList<CombatDrone> drones,
            Vector3 playerPosition,
            float detectionRadius,
            IReadOnlyList<Enemy> enemies,
            IReadOnlyList<IBossCombatTarget> bosses,
            Func<Vector3, Vector3, bool> lineOfSightChecker)
        {
            if (drones == null || drones.Count == 0)
            {
                return;
            }

            float detectionRadiusSqr = detectionRadius * detectionRadius;
            BuildBossCandidates(bosses);
            BuildEnemyCandidates(enemies);
            EnsureFlagCapacity(drones.Count);

            // Pass 1: Validate existing locks, enforce hard cutoff, and count retained targets.
            for (int i = 0; i < drones.Count; i++)
            {
                _retainedBossTargetFlags[i] = false;
                CombatDrone drone = drones[i];
                if (drone == null || !drone.CanAcquireTarget)
                {
                    continue;
                }

                DroneTargetInfo current = drone.CurrentTarget;
                if (!current.IsValid)
                {
                    continue;
                }

                if (!current.IsTargetAliveAndActive() || !IsWithinHorizontalRadius(current.GetTargetWorldPosition(), playerPosition, detectionRadiusSqr))
                {
                    drone.ClearTarget();
                    continue;
                }

                // Priority 1 override: if an engaged boss target is inside detection radius with LoS, switch off regular mobs.
                if (!current.IsBoss && TryFindBestBossCandidate(drone.GunTipPosition, drone.transform.position, playerPosition, detectionRadiusSqr, lineOfSightChecker, out int bossCandidateIndex))
                {
                    drone.SetTarget(_bossCandidates[bossCandidateIndex]);
                    _bossCandidateCounts[bossCandidateIndex]++;
                    continue;
                }

                if (current.IsBoss)
                {
                    _retainedBossTargetFlags[i] = true;
                    IncrementBossCandidateCount(in current);
                }
                else if (current.Enemy != null)
                {
                    IncrementEnemyCandidateCount(current.Enemy);
                }
            }

            // Pass 1.5: Rebalance excess drones across multi-part boss attack points when an open attack point is in range.
            RebalanceExcessBossTargets(drones, playerPosition, detectionRadiusSqr, lineOfSightChecker);

            // Pass 2: Assign best available target to drones without a target, balancing across unoccupied targets first.
            for (int i = 0; i < drones.Count; i++)
            {
                CombatDrone drone = drones[i];
                if (drone == null || !drone.CanAcquireTarget || drone.CurrentTarget.IsValid)
                {
                    continue;
                }

                if (TryFindBestBossCandidate(drone.GunTipPosition, drone.transform.position, playerPosition, detectionRadiusSqr, lineOfSightChecker, out int bossCandidateIndex))
                {
                    drone.SetTarget(_bossCandidates[bossCandidateIndex]);
                    _bossCandidateCounts[bossCandidateIndex]++;
                    continue;
                }

                if (TryFindBestEnemy(drone.GunTipPosition, drone.transform.position, playerPosition, detectionRadiusSqr, lineOfSightChecker, out int enemyCandidateIndex, out DroneTargetInfo enemyTarget))
                {
                    drone.SetTarget(enemyTarget);
                    _enemyCandidateCounts[enemyCandidateIndex]++;
                }
            }

            // Pass 3: Assign non-overlapping orbit formation angles for drones sharing a target.
            AssignFormationSlots(drones);
        }

        private void BuildBossCandidates(IReadOnlyList<IBossCombatTarget> bosses)
        {
            _bossCandidates.Clear();
            _bossCandidateCounts.Clear();

            if (bosses == null || bosses.Count == 0)
            {
                return;
            }

            for (int i = 0; i < bosses.Count; i++)
            {
                IBossCombatTarget boss = bosses[i];
                if (boss == null || boss.Transform == null || !boss.Transform.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (boss.Health == null || !boss.Health.IsAlive())
                {
                    continue;
                }

                if (boss is IBossAttackPointsProvider provider)
                {
                    _attackPointsBuffer.Clear();
                    provider.CollectAttackPointColliders(_attackPointsBuffer);

                    if (_attackPointsBuffer.Count > 0)
                    {
                        for (int j = 0; j < _attackPointsBuffer.Count; j++)
                        {
                            Collider attackCollider = _attackPointsBuffer[j];
                            if (attackCollider != null && attackCollider.enabled && attackCollider.gameObject.activeInHierarchy)
                            {
                                _bossCandidates.Add(new DroneTargetInfo(boss, attackCollider));
                                _bossCandidateCounts.Add(0);
                            }
                        }

                        continue;
                    }
                }

                _bossCandidates.Add(new DroneTargetInfo(boss));
                _bossCandidateCounts.Add(0);
            }
        }

        private void BuildEnemyCandidates(IReadOnlyList<Enemy> enemies)
        {
            _enemyCandidates.Clear();
            _enemyCandidateCounts.Clear();

            if (enemies == null || enemies.Count == 0)
            {
                return;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy enemy = enemies[i];
                if (enemy == null || !enemy.isActiveAndEnabled || enemy.Health == null || !enemy.Health.IsAlive() || enemy.IsMaterializing)
                {
                    continue;
                }

                _enemyCandidates.Add(enemy);
                _enemyCandidateCounts.Add(0);
            }
        }

        private void EnsureFlagCapacity(int droneCount)
        {
            while (_retainedBossTargetFlags.Count < droneCount)
            {
                _retainedBossTargetFlags.Add(false);
            }
        }

        private int FindBossCandidateIndex(in DroneTargetInfo target)
        {
            for (int i = 0; i < _bossCandidates.Count; i++)
            {
                if (_bossCandidates[i].IsSameTarget(in target))
                {
                    return i;
                }
            }

            return -1;
        }

        private void IncrementBossCandidateCount(in DroneTargetInfo target)
        {
            int index = FindBossCandidateIndex(in target);
            if (index >= 0)
            {
                _bossCandidateCounts[index]++;
            }
        }

        private void IncrementEnemyCandidateCount(Enemy enemy)
        {
            for (int i = 0; i < _enemyCandidates.Count; i++)
            {
                if (ReferenceEquals(_enemyCandidates[i], enemy))
                {
                    _enemyCandidateCounts[i]++;
                    return;
                }
            }
        }

        private void RebalanceExcessBossTargets(
            IReadOnlyList<CombatDrone> drones,
            Vector3 playerPosition,
            float detectionRadiusSqr,
            Func<Vector3, Vector3, bool> lineOfSightChecker)
        {
            if (_bossCandidates.Count <= 1)
            {
                return;
            }

            for (int i = 0; i < drones.Count; i++)
            {
                CombatDrone drone = drones[i];
                if (drone == null || !drone.CanAcquireTarget || !drone.CurrentTarget.IsValid || !drone.CurrentTarget.IsBoss)
                {
                    continue;
                }

                DroneTargetInfo current = drone.CurrentTarget;
                int currentIdx = FindBossCandidateIndex(in current);
                if (currentIdx < 0 || _bossCandidateCounts[currentIdx] < 2)
                {
                    continue;
                }

                if (!TryFindBestBossCandidate(drone.GunTipPosition, drone.transform.position, playerPosition, detectionRadiusSqr, lineOfSightChecker, out int bestIdx))
                {
                    continue;
                }

                if (bestIdx != currentIdx && _bossCandidateCounts[currentIdx] - _bossCandidateCounts[bestIdx] >= 2)
                {
                    _bossCandidateCounts[currentIdx]--;
                    _bossCandidateCounts[bestIdx]++;
                    drone.SetTarget(_bossCandidates[bestIdx]);
                    _retainedBossTargetFlags[i] = false;
                }
            }
        }

        private bool TryFindBestBossCandidate(
            Vector3 gunTipPosition,
            Vector3 dronePosition,
            Vector3 playerPosition,
            float detectionRadiusSqr,
            Func<Vector3, Vector3, bool> lineOfSightChecker,
            out int bestIndex)
        {
            bestIndex = -1;
            int bestAssignedCount = int.MaxValue;
            float bestDistanceSqr = float.MaxValue;

            for (int i = 0; i < _bossCandidates.Count; i++)
            {
                DroneTargetInfo candidate = _bossCandidates[i];
                Vector3 candidatePosition = candidate.GetTargetWorldPosition();
                if (!IsWithinHorizontalRadius(candidatePosition, playerPosition, detectionRadiusSqr))
                {
                    continue;
                }

                if (lineOfSightChecker != null && !lineOfSightChecker(gunTipPosition, candidate.GetAimPoint()))
                {
                    continue;
                }

                int assignedCount = _bossCandidateCounts[i];
                float distSqr = GetHorizontalSqrDistance(dronePosition, candidatePosition);
                bool isBetter = bestIndex < 0
                    || assignedCount < bestAssignedCount
                    || (assignedCount == bestAssignedCount && distSqr < bestDistanceSqr);

                if (isBetter)
                {
                    bestIndex = i;
                    bestAssignedCount = assignedCount;
                    bestDistanceSqr = distSqr;
                }
            }

            return bestIndex >= 0;
        }

        private bool TryFindBestEnemy(
            Vector3 gunTipPosition,
            Vector3 dronePosition,
            Vector3 playerPosition,
            float detectionRadiusSqr,
            Func<Vector3, Vector3, bool> lineOfSightChecker,
            out int bestIndex,
            out DroneTargetInfo result)
        {
            bestIndex = -1;
            result = default;
            if (_enemyCandidates.Count == 0)
            {
                return false;
            }

            int bestAssignedCount = int.MaxValue;
            byte bestDangerLevel = 0;
            float bestDistanceSqr = float.MaxValue;
            Collider bestCollider = null;

            for (int i = 0; i < _enemyCandidates.Count; i++)
            {
                Enemy enemy = _enemyCandidates[i];
                Vector3 enemyPosition = enemy.transform.position;
                if (!IsWithinHorizontalRadius(enemyPosition, playerPosition, detectionRadiusSqr))
                {
                    continue;
                }

                Collider enemyCollider = enemy.GetComponent<Collider>();
                DroneTargetInfo candidate = new DroneTargetInfo(enemy, enemyCollider);
                Vector3 aimPoint = candidate.GetAimPoint();

                if (lineOfSightChecker != null && !lineOfSightChecker(gunTipPosition, aimPoint))
                {
                    continue;
                }

                int assignedCount = _enemyCandidateCounts[i];
                byte dangerLevel = enemy.Config != null ? enemy.Config.DangerLevel : (byte)0;
                float distSqr = GetHorizontalSqrDistance(dronePosition, enemyPosition);

                bool isBetter = bestIndex < 0
                    || assignedCount < bestAssignedCount
                    || (assignedCount == bestAssignedCount && (dangerLevel > bestDangerLevel || (dangerLevel == bestDangerLevel && distSqr < bestDistanceSqr)));

                if (isBetter)
                {
                    bestIndex = i;
                    bestAssignedCount = assignedCount;
                    bestDangerLevel = dangerLevel;
                    bestDistanceSqr = distSqr;
                    bestCollider = enemyCollider;
                }
            }

            if (bestIndex < 0)
            {
                return false;
            }

            result = new DroneTargetInfo(_enemyCandidates[bestIndex], bestCollider);
            return true;
        }

        private void AssignFormationSlots(IReadOnlyList<CombatDrone> drones)
        {
            for (int i = 0; i < _formationGroups.Count; i++)
            {
                _formationGroups[i].Drones.Clear();
                _formationGroups[i].WasPreLocked.Clear();
            }

            int activeGroupCount = 0;
            for (int i = 0; i < drones.Count; i++)
            {
                CombatDrone drone = drones[i];
                if (drone == null || !drone.CanAcquireTarget || !drone.CurrentTarget.IsValid)
                {
                    continue;
                }

                DroneTargetInfo target = drone.CurrentTarget;
                DroneTargetGroup group = null;
                for (int g = 0; g < activeGroupCount; g++)
                {
                    if (_formationGroups[g].Target.IsSameTarget(in target))
                    {
                        group = _formationGroups[g];
                        break;
                    }
                }

                if (group == null)
                {
                    if (activeGroupCount < _formationGroups.Count)
                    {
                        group = _formationGroups[activeGroupCount];
                    }
                    else
                    {
                        group = new DroneTargetGroup();
                        _formationGroups.Add(group);
                    }

                    group.Target = target;
                    activeGroupCount++;
                }

                group.Drones.Add(drone);
                group.WasPreLocked.Add(_retainedBossTargetFlags[i] || drone.State == DroneState.OrbitingAndFiring);
            }

            for (int g = 0; g < activeGroupCount; g++)
            {
                DroneTargetGroup group = _formationGroups[g];
                int count = group.Drones.Count;
                if (count <= 1)
                {
                    continue;
                }

                int leaderListIndex = 0;
                for (int i = 0; i < count; i++)
                {
                    if (group.WasPreLocked[i])
                    {
                        leaderListIndex = i;
                        break;
                    }
                }

                CombatDrone leader = group.Drones[leaderListIndex];
                float baseAngle = leader.OrbitAngle;
                Vector3 targetCenter = group.Target.GetTargetWorldPosition();
                float stepAngle = (Mathf.PI * 2f) / count;

                if (count == 2)
                {
                    CombatDrone other = group.Drones[1 - leaderListIndex];
                    other.SetFormationOrbitAngle(baseAngle + Mathf.PI);
                    continue;
                }

                if (count == 3)
                {
                    int idxA = (leaderListIndex + 1) % 3;
                    int idxB = (leaderListIndex + 2) % 3;
                    CombatDrone droneA = group.Drones[idxA];
                    CombatDrone droneB = group.Drones[idxB];

                    float curAngleA = GetPolarAngleRadians(droneA.transform.position, targetCenter);
                    float curAngleB = GetPolarAngleRadians(droneB.transform.position, targetCenter);
                    float slot1Angle = baseAngle + stepAngle;
                    float slot2Angle = baseAngle + stepAngle * 2f;

                    float directCost = GetAbsAngleDeltaRadians(curAngleA, slot1Angle) + GetAbsAngleDeltaRadians(curAngleB, slot2Angle);
                    float swappedCost = GetAbsAngleDeltaRadians(curAngleA, slot2Angle) + GetAbsAngleDeltaRadians(curAngleB, slot1Angle);

                    if (directCost <= swappedCost)
                    {
                        droneA.SetFormationOrbitAngle(slot1Angle);
                        droneB.SetFormationOrbitAngle(slot2Angle);
                    }
                    else
                    {
                        droneA.SetFormationOrbitAngle(slot2Angle);
                        droneB.SetFormationOrbitAngle(slot1Angle);
                    }

                    continue;
                }

                int slotOffset = 1;
                for (int i = 0; i < count; i++)
                {
                    if (i == leaderListIndex)
                    {
                        continue;
                    }

                    group.Drones[i].SetFormationOrbitAngle(baseAngle + stepAngle * slotOffset);
                    slotOffset++;
                }
            }
        }

        private static float GetPolarAngleRadians(Vector3 position, Vector3 center)
        {
            Vector3 delta = position - center;
            if ((delta.x * delta.x + delta.z * delta.z) <= 0.0001f)
            {
                return 0f;
            }

            return Mathf.Atan2(delta.z, delta.x);
        }

        private static float GetAbsAngleDeltaRadians(float fromRad, float toRad)
        {
            return Mathf.Abs(Mathf.DeltaAngle(fromRad * Mathf.Rad2Deg, toRad * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
        }

        private static bool HasUnobstructedLineOfSight(Vector3 from, Vector3 to)
        {
            return !Physics.Linecast(from, to, TerrainLayers.All, QueryTriggerInteraction.Ignore);
        }

        private static bool IsWithinHorizontalRadius(Vector3 a, Vector3 b, float radiusSqr)
        {
            return GetHorizontalSqrDistance(a, b) <= radiusSqr;
        }

        private static float GetHorizontalSqrDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }
    }
}
