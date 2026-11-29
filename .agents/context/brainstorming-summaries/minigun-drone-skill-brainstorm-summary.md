# Brainstorm Brief: Minigun Drone Skill

Date: 2026-11-28

Label choices and values as confirmed, recommended, tentative, or unresolved. Existing behavior requires source evidence. Omit irrelevant sections and leave unknown parameters unresolved; template examples are not approved design values.

---

## 1. Context & Motivation

- Feature / Idea (confirmed): Add a new active player skill featuring up to 3 autonomous flying combat drones equipped with mounted miniguns. Once unlocked or spawned, each drone selects a random initial anchor offset around the player car using an inner minimum distance radius, patrols/returns there when idle, scans within a player-centered detection radius, locks onto an individual threat (`Boss during active encounter > highest EnemyConfigSO.DangerLevel > nearest to drone`), flies into its own drone attack radius, orbits the focused enemy while firing rapid continuous minigun tracer streams with impact particles, and takes damage (both from standing/barrel enemies that switch aggro to the attacking drone and from boss area-of-effect attacks), regenerating health continuously or respawning after a fixed cooldown if destroyed.
- Player-Facing Goal (confirmed): Provide an intelligent, high-agency autonomous escort skill that automatically prioritizes dangerous elite enemies and active bosses while weaving around the battlefield, drawing standing zombie and barrel enemy aggro away from the car at high risk to the drones' own health pools.
- Impacted Game Systems:
  - Player Skills & Stats:
    - Assets/Scripts/Skills/PlayerSkills/Drone/ (new concrete skill, drone entity controller, target coordinator, and constants folder)
    - Assets/ScriptableObjects/Skills/PlayerSkills/DroneSkill/ (new upgradeable stats config ScriptableObject and SkillInfoSO asset)
    - Assets/Scripts/Skills/SkillsRegistry.cs (existing child discovery, reset, initialization, and multi-tier snapshot restore)
    - Assets/Scripts/Skills/ItemsWithScriptableConfigsActivator.cs (existing item activation up to active count)
  - Enemies & Bosses (Aggro Switching & AoE Reach):
    - Assets/Scripts/Enemies/Base/Enemy.cs (existing EnemyConfigSO access including DangerLevel and IsMovingByCrawling, plus IsMaterializing check)
    - Assets/Scripts/Enemies/Base/EnemyMovementController.cs (requires drone target pursuit mode alongside existing FlowFieldMovementController pursuit and Impassable checks)
    - Assets/Scripts/Enemies/Base/EnemyCollisionsController.cs and Assets/Scripts/Enemies/Base/EnemyAttackController.cs (currently query EntityLayers.Player exclusively; standing enemies need controlled aggro targeting against an assigned drone)
    - Assets/Scripts/Enemies/Barrel/BarrelEnemyExplosionController.cs (currently binds exclusively to _playerBody and EntityLayers.Player; non-crawling barrel enemies focused by a drone need to approach and detonate on that drone)
    - Assets/Scripts/Enemies/Bosses/BossEncounterService.cs (existing IBossEncounterService.IsAnyBossActive and CollectEngagedBosses)
    - Boss AoE hitboxes currently querying EntityLayers.Player (GolemStompTrigger, GolemArmProjectile, GolemLinearAttackHitbox, GolemLeapSlamState, MortarShellProjectile, MortarBoulderHitbox, RailgunLinearWaveHitbox, RailgunChasingLaserState, RailgunExplosiveCrossBurstState, RailgunLaserSweepState)
  - Layer Masks & Health:
    - Assets/Scripts/LayerMasks/Constants/LayerMaskConstants.cs and Assets/Scripts/LayerMasks/EntityLayers.cs (separate ally/drone combat layer required so drones never trigger Player-only pickups/portals while receiving enemy and boss AoE hits)
    - Assets/Scripts/HealthSystem/RegenativeHealth.cs and Assets/Scripts/HealthSystem/HealthBar.cs (continuous drone regeneration and optional world-space HP display)
  - Spawners & Navigation:
    - Assets/Scripts/Spawners/Enemies/EnemiesSpawner.cs (existing IActiveEnemiesProvider.CopyActiveEnemies)
    - Assets/Scripts/Navigation/FlowFieldSystem/FlowFieldMovementController.cs (fallback target when enemy drops drone aggro)
  - DI, Prefabs & UI:
    - Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs (already binds IPlayerManager, IActiveEnemiesProvider, and IBossEncounterService; may bind optional drone registry/layer support if needed)
    - Assets/Scripts/UI/Skills/SkillsVisualPresenter.cs (dual 3D preview models matching SkillInfoSO.Name)
    - Assets/Scripts/UI/Skills/SkillsStatsPresenter.cs (displays up to SkillsStatsConstants.MAX_STATS_PER_SKILL = 7 rows per skill)
    - Assets/Prefabs/Player.prefab (direct child skill GameObject under SkillsRegistry and authored/pooled drone slots)

---

## 2. Explored Alternatives & Trade-Offs

### Option 1 (Confirmed / Selected): Dedicated `DroneSkill` + Autonomous World-Space `CombatDrone` Entities + Coordinated Lock-On & Precision Minigun Tracers
- Architecture Summary: `DroneSkill` inherits `UpgradeableSkill<DroneSkillUpgradeableConfigSO>`, injects `IPlayerManager`, `IActiveEnemiesProvider`, and `IBossEncounterService`, manages up to 3 `CombatDrone` units (via `ItemsWithScriptableConfigsActivator`), coordinates target reservations across drones, and drives each drone's world-space flight (anchor return vs intercept vs target orbiting) and rapid continuous minigun tracer fire with line-of-sight obstacle checks and particle impacts.
- Pros:
  - Fulfils full player fantasy: drones move independently in world space without whipping wildly during car drifts, fly out to intercept targets within `playerDetectionRadius`, orbit targets inside `droneAttackRadius`, and return to randomized inner-ring anchors around the car.
  - Supports clean zero-GC target coordination across 1-3 drones via preallocated buffers (`List<Enemy>`, `List<IBossCombatTarget>`) and explicit target reservation for "each on its own" combat.
  - Preserves existing `MinigunSkill` (`MinigunTurret` + `MinigunShotResolver`) untouched while reusing the same visual juice vocabulary (muzzle flash `VFXPlayer`, `"Shoot"` `AudioClipPlayer`, `ParticleSystem` bullet tracers and impact sparks, minus ground `RectangularTelegraphIndicator`).
  - Clean ScriptableObject separation via `DroneSkillUpgradeableConfigSO` with 5 focused upgradeable stats and fixed designer fields for radii and respawn cooldown.
- Cons / Risks:
  - Requires extending enemy aggro/targeting (`EnemyMovementController`, `EnemyCollisionsController`, `EnemyAttackController`, `BarrelEnemyExplosionController`) so standing enemies attacked by a drone switch focus onto that drone safely and revert cleanly on pool release, drone death, or target loss.
  - Requires introducing a dedicated ally/drone physics layer (separate from `Player`) and updating boss AoE overlap checks to include that layer.
  - Must account for car speeds up to `CarController.MaxForwardSpeed` (16 m/s) and `CarController.MaxOverallSpeed` (24 m/s during drift) so drones do not lag permanently behind the player.

### Option 2: Flying `MinigunTurret` Corridor Sweep (`MinigunShotResolver` BoxCast Reuse)
- Architecture Summary: Drones fly to targets and fire `MinigunShotResolver` rectangular corridors (`OverlapBoxNonAlloc` + `BoxCastNonAlloc` with `Piercing` and `BeamWidth`) instead of focused single-target shots.
- Pros:
  - Reuses `MinigunShotResolver` directly and supports multi-target line piercing behind the locked target.
- Cons / Risks (Rejected):
  - `MinigunShotResolver.ValidateGeometry` enforces strictly horizontal queries (`Mathf.Abs(direction.y) <= MinigunConstants.QUERY_DEPTH = 0.001f`), which risks firing over low-profile targets or requires tilting the physics corridor into 3D.
  - Contradicts the single-target intelligent focus identity of the drone skill and duplicates `MinigunSkill`'s niche while paying heavier `OverlapBox` + `BoxCast` costs at high minigun fire rates across 3 drones.

### Option 3 (Baseline / Minimal): Car-Parented Orbiting Turrets (No Free Flight or Enemy Aggro)
- Architecture Summary: Attach up to 3 hovering `Turret<T>` children directly to the player hierarchy on fixed orbits, aiming at highest `DangerLevel` / boss targets without leaving the car or drawing enemy aggro.
- Pros:
  - Minimal code footprint; zero flight pathing, leash, or enemy aggro changes.
- Cons / Risks (Rejected):
  - Fails core design goals: no per-drone randomized initial anchor return, no distinct player detection radius vs drone attack radius with target-orbiting flight, and no drone HP / standing-enemy aggro-pulling mechanic.

---

## 3. Unity & Architecture Considerations

- Data Authoring:
  - New ScriptableObject `DroneSkillUpgradeableConfigSO` inheriting `SkillUpgradeableStatsConfig` (using `DeepCopyUtility.DeepCopy` in `ResetRuntimeState()`, exposing `IUpgradeableStat` public properties, and enumerating stats in `AppendStatsForDisplay`, staying under `SkillsStatsConstants.MAX_STATS_PER_SKILL = 7`).
  - Existing `EnemyConfigSO` fields already provide the exact data needed without adding new enemy SO fields:
    - `DangerLevel` (`byte`, observed values: Tier 1 basic enemies 1-6, Tier 2 basic enemies 5-7) drives non-boss threat prioritization.
    - `IsMovingByCrawling` (`bool`, observed: `1` on crawling zombies, `0` on standing zombies and barrel enemies) determines whether an attacked enemy can physically reach and switch aggro to the drone.
  - Existing `SkillInfoSO` (`Name`, `Description`, `Icon`) defines card/HUD metadata; `Name` must exactly match preview GameObject names in `SkillsVisualPresenter`.
- Layer Masks, Navigation, Physics & Spatial Checks:
  - Dedicated Ally/Drone Layer (recommended): Do NOT place drones on `EntityLayers.Player`. Code inspection confirmed `EntityLayers.Player` is checked by `ExpParticle`, `SkillCrate`, `PowerUpCollectible`, `NextStagePortal`, and single-target boss aiming (`GolemBoss.PlayerPosition`, `TowerBossBase.PlayerPosition`). Adding a dedicated `Drone` (or `PlayerAlly`) layer in `LayerMaskConstants` / `EntityLayers` (plus a combined mask such as `EntityLayers.PlayerAndAllies`) ensures:
    - Pickups, portals, and boss targeting stay strictly locked on the player car.
    - Boss AoE hitboxes (`GolemStompTrigger`, `GolemArmProjectile`, `GolemLinearAttackHitbox`, `GolemLeapSlamState`, `MortarShellProjectile`, `MortarBoulderHitbox`, `RailgunLinearWaveHitbox`, `RailgunChasingLaserState`, `RailgunExplosiveCrossBurstState`, `RailgunLaserSweepState`) damage drones caught inside their impact volumes.
  - Drone Flight & Hover Height (confirmed concept, tentative numbers):
    - Drones operate in world-space (unparented at runtime or positioned via world coordinates outside car yaw rotation) so drifting/spinning the car does not sling drones violently in wide arcs.
    - Drone flight speed must exceed `CarController.MaxOverallSpeed` (`24f` m/s during/after drift) or combine car velocity compensation + catch-up speed so drones maintain formation and return reliably.
    - Drones hover at a standing-enemy engagement height where both drone minigun muzzles and drone hurtbox colliders sit within melee/explosion reach of standing enemies (`!IsMovingByCrawling`) and barrel enemies, while remaining physically unreachable to crawling enemies (`IsMovingByCrawling == true`).
  - Line of Sight & Obstacles (confirmed):
    - Drones respect existing wall/obstacle blocking during target validation and firing using `TerrainLayers.Impassable` / `TerrainLayers.All` ray/linecast checks (consistent with `LasergunTurret` / `MinigunShotResolver`).
    - Multi-elevation 3D obstacle height clearance (allowing drones to fly or shoot over low obstacles based on obstacle height) is explicitly deferred as a potential future system.
- Enemy Aggro & Pooling Lifecycle:
  - Currently, standard enemies follow a single shared `FlowFieldMovementController` directed at `_gridManager.DestinationCell` (the player), while `EnemyMovementController` has an internal `_isMovingToPositionUnrelatedToGrid` path.
  - Standing enemies (`!enemy.Config.IsMovingByCrawling`) struck by a drone need an explicit, reversible `Enemy` aggro target override (targeting the specific attacking drone rather than any nearby drone) with `TerrainLayers.Impassable` collision safety and instant fallback to standard `FlowFieldMovementController` player pursuit if the drone dies, becomes invalid, or breaks focus when the player leaves range, plus clean reset inside `Enemy.OnRelease()` / `EnemyMovementController.ResetAfterRelocation()`.
  - `BarrelEnemyExplosionController` (whose `BarrelEnemyConfig` has `IsMovingByCrawling = 0`) currently caches only `_playerBody` and `_playerDamageable` in `Start()`; it must be extended to allow priming/detonating against an assigned aggro drone collider/IDamageable (and cleanly reverting to player pursuit if aggro clears before detonation).
  - Swarm materializing enemies (`Enemy.IsMaterializing == true`) have disabled colliders and ignore damage; drone target acquisition must skip them until materialization completes.
- Indicators, VFX, Audio & World-Space HP:
  - Visual fire uses `ParticleSystem` ballistic tracers + impact spark bursts + muzzle flash `VFXPlayer` + `"Shoot"` `AudioClipPlayer` (matching `MinigunTurret` without `RectangularTelegraphIndicator`).
  - Each active drone includes `RegenativeHealth` (continuous fixed-interval health regeneration while alive, reusing Assets/Scripts/HealthSystem/RegenativeHealth.cs patterns, extended with runtime setter/sync support if `MaxHealth` or regeneration values upgrade) and an optional world-space `HealthBar` (Assets/Scripts/HealthSystem/HealthBar.cs).
  - Destroyed drones should play destruction VFX/SFX, deactivate/hide combat and collision cleanly during the fixed respawn cooldown, clear all enemy aggro pointing to them, and play respawn VFX/SFX when returning to their initial anchor position.
- Performance, Allocations & Time Freeze:
  - Zero-GC runtime target selection using preallocated `List<Enemy>` (via `IActiveEnemiesProvider.CopyActiveEnemies`), preallocated `List<IBossCombatTarget>` (via `IBossEncounterService.CollectEngagedBosses`), and non-allocating `Physics.Linecast` / `Raycast` checks.
  - Consistent with existing player skills (`MinigunSkill`, `LasergunSkill`, `SawSkill`, `LandmineSkill`), drones should operate in scaled `Time.deltaTime` (pausing when `Time.timeScale == 0` during modals/pause, while remaining active during `Freeze Timer` power-up windows).
- UI Presenters:
  - `PlayerSkillsHUDPresenter` and `SkillUpgradePresenter` work automatically through `ISkillsRegistry` / `IUpgradeableSkill`.
  - `SkillsVisualPresenter` requires matching 3D drone preview models in `_skillsVisuals` and `_secondarySkillsVisuals` with `GameObject.name == SkillInfoSO.Name`.
  - `SkillsStatsPresenter` displays the 5 upgradeable stats (within `SkillsStatsConstants.MAX_STATS_PER_SKILL = 7`).

---

## 4. Key Decisions & Detailed Specifications

### A. Target Acquisition, Priority & Reservation Loop
1. **Detection Scope & Hard Cutoff (confirmed):**
   - Only targets within `playerDetectionRadius` around the player car are eligible.
   - As soon as a drone's currently focused enemy moves outside `playerDetectionRadius` (e.g., player drives away), the drone immediately drops focus (Variant A hard cutoff), clears enemy aggro if applicable, and either acquires a new eligible target within `playerDetectionRadius` or returns to its initial anchor position.
2. **Target Eligibility & Lock-On Rules (confirmed):**
   - Skip inactive, dead (`!Health.IsAlive()`), or swarm-materializing (`Enemy.IsMaterializing`) enemies.
   - Respect obstacle line-of-sight blocking (`TerrainLayers.All` / `TerrainLayers.Impassable`) matching existing `LasergunSkill` / `MinigunSkill` rules.
   - Once a drone attacks a target, it locks onto that target until the target dies, becomes invalid, or leaves `playerDetectionRadius` (recommended: allow override only if a newly engaged boss becomes active while the drone was fighting regular mobs).
3. **Priority Hierarchy & Multi-Drone Coordination (confirmed — Variant A):**
   - **Priority 1 — Engaged Bosses:** When `IBossEncounterService.IsAnyBossActive` is true and an engaged boss (`IBossCombatTarget` from `CollectEngagedBosses`) is inside `playerDetectionRadius` and visible, bosses take priority over regular enemies. All active drones may focus the same active boss simultaneously.
   - **Priority 2 — Highest Spawn/Threat Tier (`EnemyConfigSO.DangerLevel`):** Among regular enemies inside `playerDetectionRadius`, pick the highest `DangerLevel` first.
   - **Priority 3 — Closest to Drone:** Break `DangerLevel` ties by minimum squared distance from the drone's position.
   - **Per-Drone Exclusive Focus ("each on its own"):** Among regular enemies, each drone reserves its locked enemy so other drones skip already-reserved enemies and pick the next highest-priority unreserved target (falling back to shared targeting only if fewer valid enemies exist in range than active drones).

### B. Spatial Radii, Flight States & Combat Behavior
1. **Initial Anchor Position (confirmed concept, tentative geometry):**
   - Upon unlocking/activating a drone (up to 3), each drone chooses a randomized initial anchor offset around the player based on an inner minimum distance radius (`anchorInnerRadius`, optionally bounded `[anchorInnerRadius, anchorOuterRadius]`).
   - Anchor positions follow the player's world position without rotating with car yaw (recommended so sharp drifts do not whip idle drones in wide circles) and should enforce angular/sector separation across slots 1-3 so drones do not spawn stacked on the same spot.
2. **State Machine Flow (recommended):**
   - **Idle / Returning:** No valid target inside `playerDetectionRadius` -> fly toward assigned world-space anchor offset around the player and hover smoothly once arrived.
   - **Approaching Target:** Valid target locked -> fly toward target until horizontal distance <= `droneAttackRadius` and LoS is clear.
   - **Orbiting & Firing:** Inside `droneAttackRadius` around the locked target -> orbit continuously around the target (confirmed) at drone hover height while aiming and firing continuous minigun tracer streams (using `IPositionalDamageable.TakeDamage(damage, hitPos)` when supported, such as `TowerBossBase`, or `IDamageable.TakeDamage` on `Enemy` / `GolemBoss`).
   - **Destroyed / Respawning:** Drone `RegenativeHealth` reaches `0` -> play destruction VFX/SFX, release aggro on any enemies targeting this drone, disable drone visuals/collider/combat for fixed `respawnCooldown`, then reactivate at full HP at its anchor position with respawn feedback.

### C. Enemy Aggro & Boss AoE Interaction
1. **Standing vs. Crawling Enemy Aggro (confirmed):**
   - When a drone damages/attacks a regular enemy whose `EnemyConfigSO.IsMovingByCrawling == false` (standing zombies and barrel enemies), that enemy switches aggro to focus on the attacking drone instead of the player.
   - Crawling enemies (`EnemyConfigSO.IsMovingByCrawling == true`) cannot physically reach the drone's hover height and continue focusing on the player car.
   - Bosses (`GolemBoss`, `MortarTowerBoss`, `RailgunTowerBoss`) always keep primary targeting on the player (`PlayerPosition`), never switching aggro to drones.
2. **Damage Taken by Drones (confirmed):**
   - Standing melee enemies (`EnemyAttackController`) and barrel bombers (`BarrelEnemyExplosionController`) damage the drone when reaching attack/detonation range around the drone's hover/XZ footprint.
   - Boss AoE attacks (Golem stomp, leap slam, linear fist, sky barrage arms; Mortar shells and boulders; Railgun laser sweeps, chasing laser, cross bursts, and linear waves) can hit and damage drones caught in the AoE volume via the new ally/drone layer mask.
   - Wait/re-aggro edge cases (tentative — confirm in spec): if an enemy loses its focused drone (drone destroyed or player drove out of range), the enemy immediately resumes FlowField pursuit of the player; enemy proximity override if colliding directly with the player car en route to a drone should also be defined in the spec.

### D. Upgradeable Stats & Fixed Designer Parameters
- **Upgradeable Stats (5 stats — confirmed selection, tentative numeric ranges):**
  1. `NumberOfDrones` (`IntUpgradeableStat`, `1 -> 3`, step `+1`, `AlwaysUseMinValueForUpgrade = true`, custom high rarity like `NumberOfTurrets`) — confirmed `1..3` cap.
  2. `Damage` (`IntUpgradeableStat`, `HasUnlimitedMaxValue = true`) — confirmed.
  3. `ShotDelay` (`FloatUpgradeableStat`, `IsSubstractModeOn = true`, `StatsUnits.Seconds`, rapid fire cadence) — confirmed.
  4. `MaxHealth` (`FloatUpgradeableStat` or `IntUpgradeableStat`) — confirmed.
  5. `HealthRegeneration` (`FloatUpgradeableStat`, constant regeneration rate/amount via `RegenativeHealth`) — confirmed.
- **Fixed Designer-Configured Parameters on `DroneSkillUpgradeableConfigSO` / Prefab (confirmed non-upgradeable, unresolved/tentative values):**
  - `playerDetectionRadius` (confirmed fixed constant in config; tentative starting idea: ~14-18m, tune in spec/balance pass)
  - `droneAttackRadius` (confirmed fixed constant in config; tentative starting idea: ~3.5-5m orbit radius)
  - `anchorInnerRadius` (confirmed fixed constant in config; tentative starting idea: ~2.5-3.5m around car)
  - `droneRespawnCooldown` (confirmed fixed constant in config; unresolved seconds, e.g. 8-12s)
  - `droneHoverHeight` (confirmed concept: standing-enemy reachable height; unresolved exact meters matching enemy collider/attack height)
  - `droneFlightSpeed` & `droneOrbitAngularSpeed` (unresolved; flight speed must comfortably exceed `CarController.MaxOverallSpeed = 24f` m/s)
  - `tracerSpeed` & `regenerationTickInterval` (tentative: tracer speed aligned with `MinigunConstants.DEFAULT_TRACER_SPEED = 70f`; regen tick interval aligned with `RegenativeHealth`)

---

## 5. Next Step & Implementation Scope

- Recommended Next Skill: `gameplay-spec-writing` (to resolve remaining Open Questions — exact hover/collider heights for standing melee and boss AoE overlap volumes, aggro handoff edge cases in `EnemyMovementController`/`BarrelEnemyExplosionController`, numeric balance starting curves, and full multi-phase technical breakdown including `di-integration` / layer mask updates).
- Target Implementation Scope (Expected New & Modified Files):
  - Assets/Scripts/Skills/PlayerSkills/Drone/ (new: `DroneSkill.cs`, `CombatDrone.cs`, `DroneTargetCoordinator.cs`, `Constants/DroneConstants.cs`)
  - Assets/ScriptableObjects/Skills/PlayerSkills/DroneSkill/ (new: `DroneSkillUpgradeableConfigSO.cs`, `DroneSkillInfo.asset`, `DroneSkillUpgradeableConfig.asset`)
  - Assets/Scripts/LayerMasks/Constants/LayerMaskConstants.cs and Assets/Scripts/LayerMasks/EntityLayers.cs (new ally/drone layer and combined player+ally combat mask)
  - Assets/Scripts/HealthSystem/RegenativeHealth.cs (runtime setter/synchronization for upgraded `MaxHealth` and regeneration rate)
  - Assets/Scripts/Enemies/Base/Enemy.cs, EnemyMovementController.cs, EnemyCollisionsController.cs, EnemyAttackController.cs (drone aggro override, non-crawling eligibility check, obstacle-safe drone pursuit, clean pool reset)
  - Assets/Scripts/Enemies/Barrel/BarrelEnemyExplosionController.cs (detonation targeting against assigned aggro drone)
  - Boss AoE hitbox scripts under Assets/Scripts/Enemies/Bosses/ (update overlap layer masks to hit both `Player` and Drone/Ally layer while keeping `PlayerPosition` targeting unchanged)
  - Assets/Prefabs/Player.prefab and new drone prefab / VFX / audio / 3D preview models under Assets/Prefabs/ and Assets/Scripts/UI/Skills/SkillsVisualPresenter.cs
  - ProjectSettings/TagManager.asset (when adding the new Unity physics layer, requiring explicit user approval per ADR-004)
