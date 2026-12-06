# Drone Skill Documentation

## Purpose

DroneSkill deploys up to three autonomous combat drones. It owns deployment, restored upgrades, targeting and formation, flight, firing, and the drone death and respawn cycle. SkillsRegistry owns player skill discovery and tier carryover. Enemies own aggro and attack eligibility. Bosses own their health, hitboxes, and player targeting.

## Reading Map

- Runtime
  - Assets/Scripts/Skills/PlayerSkills/Drone/DroneSkill.cs
  - Assets/Scripts/Skills/PlayerSkills/Drone/CombatDrone.cs
  - Assets/Scripts/Skills/PlayerSkills/Drone/DroneTargetCoordinator.cs
  - Assets/Scripts/Skills/PlayerSkills/Drone/Constants/DroneConstants.cs
- Authored configuration and wiring
  - Assets/ScriptableObjects/Skills/PlayerSkills/DroneSkill/DroneSkillUpgradeableConfigSO.cs
  - Assets/ScriptableObjects/Skills/PlayerSkills/DroneSkill/DroneSkillUpgradeableConfig.asset
  - Assets/ScriptableObjects/Skills/PlayerSkills/DroneSkill/DroneSkillInfo.asset
  - Assets/Prefabs/Skills/Drone/Drone.prefab
  - Assets/Audio/MainMixer.mixer
  - Assets/Prefabs/Player/Player.prefab
  - Assets/Prefabs/Skills/SkillsVisualRenderer.prefab
  - ProjectSettings/TagManager.asset
- In the inspected drone prefab, the AudioSource outputs to MainMixer's master group and all Shoot and Death clip variants have pitch 1. Runtime audibility still needs a mixer and drone playback check.
- System boundaries
  - .agents/context/game-systems/skills-system.md
  - .agents/context/game-systems/enemies-system.md
  - .agents/context/game-systems/health-system.md
  - .agents/context/game-systems/collisions-and-physics-system.md
  - .agents/context/game-systems/navigation-system.md
  - .agents/context/game-systems/golem-boss-system.md
  - .agents/context/game-systems/tower-boss-system.md

## Architecture and Data Flow

1. SkillsRegistry discovers DroneSkill as a direct child on Player.prefab. The config clones five runtime stats via ResetRuntimeState and lists them in the same order through AppendStatsForDisplay. Tier carryover restores these properties before DroneSkill.Initialize reads the drone count and health stats.
2. DroneSkill uses ReflexPrefabInstantiator with a reusable inactive staging parent to spawn each drone at the scene root. CombatDrone.Initialize receives the config, shared explosion pool, main camera, slot, and player position. The slot selects one of three anchor sectors. The drone samples a random offset within that sector with 15 degrees of padding at each edge and keeps the offset independent of car yaw.
3. DroneSkill.StepDrones evaluates targets on the first positive scaled step and every TARGET_EVALUATION_INTERVAL (0.1 s) thereafter, before stepping individual drones. Overdue updates resolve current targets once and keep the interval phase. DroneTargetCoordinator collects active enemies and engaged bosses into reusable buffers, validates existing locks, assigns new targets, and updates formations. A visible in-range engaged boss can take priority over a retained regular enemy. Dead, inactive, and materializing targets are excluded as applicable.
4. Candidate selection uses an XZ radius centered on the player and a TerrainLayers.All linecast from GunTip. Candidates within each category are ranked by fewest assigned drones, then by highest DangerLevel for regular enemies, then by nearest XZ distance to the drone. Retained locks are checked against the radius on evaluation ticks. Regular enemy acquisition measures from the enemy origin, while retention uses its target center. A retained lock can survive obstructed line of sight. Every shot performs its own TerrainLayers.All raycast. Both queries ignore triggers.
5. DroneTargetInfo uses transformed local centers for box, capsule, and sphere colliders, with bounds as a fallback for other collider shapes. A boss exposing IBossAttackPointsProvider can contribute separate collider targets. Railgun Tower supplies its active, enabled leg colliders. The default is one target per boss. Each boss point shares the boss's health and damage receiver. The coordinator rebalances drones if a visible in-range boss point has at least two fewer assignments, and groups drones on the same enemy or boss collider. It uses a leader's orbit angle for even spacing and chooses the smaller combined angular travel when placing two followers.
6. CombatDrone transitions among IdleAtAnchor, ReturningToAnchor, ApproachingTarget, OrbitingAndFiring, and Respawning. An unassigned drone hovers at its current XZ while inside PlayerDetectionRadius, and once it starts returning, it follows its clear anchor until arrival. Catch-up speed switches based on distance to the anchor exceeding AnchorOuterRadius. In combat, the drone steers toward its perimeter slot in polar coordinates. Effective attack and orbit radii add the target's estimated horizontal radius to configured clearances. Large angular gaps can use approach speed even when in firing range. Yaw uses ROTATION_SMOOTH_TIME (0.15 s) with RotationSpeed as its cap.
7. Once ready, CombatDrone checks the current target and line of sight. A successful shot arms the next countdown using the current ShotDelay (at least 0.01 s). A cooldown upgrade leaves an armed countdown in place and takes effect at the next successful shot. A deadline crossed while orbiting can carry the step's overshoot into the next interval. If line of sight blocks a due attempt, the timer stays ready without banking extra shots. A step never replays shots from missed slots. The shot applies live Damage immediately and passes the aim point to IPositionalDamageable when supported. Tracer visuals travel at the authored speed, emit from 0.2 m onward, and live for at most 0.5 s. Optional muzzle flash, six impact sparks, and Shoot audio accompany the shot. A hit can assign a surviving non-crawling enemy to this drone through IDroneAggroTarget, which exposes targetability, world position, hurtbox, and damage receiver.
8. NumberOfDrones upgrades deploy additional drones. MaxHealth and HealthRegeneration upgrades update deployed drones through Health.UpdateMaxHealth with delta adjustment and RegenativeHealth.ConfigureRegeneration. A living drone gains the increase in max HP without losing its existing damage deficit. OnNoHealth clears tracked aggro, plays pooled explosion VFX and Death audio, disables the model, hurtbox, and health bar, then raises OnDroneDestroyed. After RespawnCooldown, the instance resets to full at its anchor with current stats. Player death shuts down drones and clears targeting, aggro, and particles. Skill destruction unsubscribes events and destroys drone instances and the staging parent.

## Rules and Invariants

- Keep Visual, GunTip, the capsule hurtbox, RegenativeHealth, and the health bar root assigned on Drone.prefab. Visual contains the drone model and hanging minigun and bobs locally with 0.08 m amplitude. Keep the trigger hurtbox on Drone (layer 19). The optional FaceMainCameraDirection child receives the camera explicitly from CombatDrone.Initialize. The WorldUI canvas uses HealthBar with shake on damage and a 1.5 x 0.134 rect at uniform scale 0.65. Keep player armor plate views on the player health bar.
- Movement uses a downward TerrainLayers.Walkable probe for hover height. CombatDrone sweeps a separate capsule at the hover height against TerrainLayers.Impassable and checks destination overlap, with QueryTriggerInteraction.Ignore. The capsule offsets are -0.37 m and -0.25 m from the root with radius 0.48 m and a 0.08 m sweep buffer. Its lower edge sits about 0.40 m above flat ground at the default hover height, accounting for the hanging minigun. Keep this envelope aligned with the model when changing either.
- Approach, orbit, and anchor return use capsule sweeps with a wall slide or tangent step. A blocked combat orbit can reverse direction and realign its angle with a 0.25 s reversal cooldown. Spawn, respawn, and return resolve blocked anchor positions toward the player-side fallback. Arrival checks overlap before snapping to the anchor. Ground navigation and drone flight share terrain layers. Drone flight queries physical clearance above the ground independently of grid costs.
- Use the authored config asset for balance. DroneConstants holds code defaults and movement, VFX, and timing limits. Current authored values are 15 m detection, 7.5 m firing clearance, 3.5 m orbit clearance, 2.5 to 4 m anchors, 1.25 m hover, 13 m/s transit, 22 m/s return catch-up, 3.8 m/s orbit, 540 degrees/s yaw cap, 10 s respawn, 1 s regeneration interval, 0.25 s post-kill retarget delay, and 70 m/s tracer speed.

| Runtime stat | Authored progression |
| --- | --- |
| NumberOfDrones | 1 to 3, +1 per upgrade, UltraRare |
| Damage | Starts at 5, +2 to +4, uncapped |
| ShotDelay | 0.25 s down to 0.08 s, subtracts 0.03 to 0.05 s |
| MaxHealth | 45 to 245 HP, +35 to +55 HP |
| HealthRegeneration | 1.5 to 10 HP per tick, +1.5 to +2.5 HP |

## Extension Points

- Adjust behavior and progression in DroneSkillUpgradeableConfig.asset. Preserve the runtime property names used by skill snapshots and authored preview name Drone used by both stations in SkillsVisualRenderer.prefab.
- Implement IBossAttackPointsProvider in Assets/Scripts/Enemies/Bosses/IBossCombatTarget.cs for bosses with multiple physical aim points. The provider appends colliders to the caller's list. Keep each point associated with the shared IBossCombatTarget.
- Targeted C# compilation uses dotnet build CarSurvivors.Runtime.csproj -p:BuildProjectReferences=false.
- Existing EditMode coverage under the test execution policy in AGENTS.md
  - Assets/Scripts/Editor/Tests/DroneCombatAndTargetingTests.cs covers targeting, formation, retargeting, combat, and tier restore.
  - Assets/Scripts/Editor/Tests/EnemyDroneAggroTests.cs covers standing and crawling eligibility and aggro cleanup.
  - Assets/Scripts/Editor/Tests/SkillAssetsIntegrityTests.cs checks registry and prefab wiring, including the drone health bar.
- Existing PlayMode coverage for regeneration and respawn is in Assets/Tests/PlayMode/DronePlayModeTests.cs.
- Manual checks in Assets/Scenes/RuinedBloodCity.unity include both unlock previews, camera-facing health bar and damage shake, tracers, muzzle flash, sparks and audio, pacing and spacing with two or three drones, targeting both Railgun Tower legs, and clearance over low curbs with wall slide and orbit reversal near taller obstacles.
- Capped-player checks remain pending: compare target evaluations and successful shots at fixed upgrade levels with steady eligibility, blocked and restored line of sight, and a hitch. Drone movement remains render-stepped; compare the same route if obstacle clearance, targeting, or firing diverges.

## Integration Notes

- Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs supplies IPlayerManager, IActiveEnemiesProvider (bound to GameplayActiveEnemiesProvider, combining standard and elite enemies), IBossEncounterService, IExplosionVfxPool, and Camera. DroneSkill uses those scene bindings and the Reflex container. CombatDrone is owned by the skill.
- Assets/Scripts/LayerMasks/EntityLayers.cs exposes Drone and PlayerAndAllies. Melee authorization checks the current aggro drone and boss area hits can include drone hurtboxes. Boss primary targeting, pickups, and portal entry use the player car. Golem stomp includes Drone hurtboxes in its impact query and resolves each damage owner once.
- Drone flight and firing use scaled time. The enemy freeze state is consulted by enemy movement and attack systems. Drone shots can still damage eligible frozen enemies.

## Known Risks and Open Questions

- The post-kill delay starts when CombatDrone.StepDrone observes a dead current target. The drone holds position and pauses target acquisition during the delay. A coordinator evaluation can clear or replace that target earlier in the frame, bypassing the delay.
- Anchor placement can fall back to the blocked candidate when both the desired position and the player-side hover position are blocked. Test near walls and on changes in ground elevation in Play Mode.
- Formation angles are refreshed on coordination ticks. Individual orbit reversal and obstacle slides can temporarily change actual spacing.
- DroneSkillInfo.asset uses MINIGUN_ICON from Assets/Imported/Images/UI/Skills/SkillPick/SKILLS_ICONS.png. MaxHealth and HealthRegeneration use SIZE and COOLDOWN from Assets/Imported/Images/UI/Upgrades/SkillUpgradeIcons.png pending dedicated artwork.
