# Skills System

## Purpose

Use this document to change player skill discovery, runtime stats, rewards, tier restoration, or player weapon behavior. Level owns EXP and earned levels, Collectibles owns crate delivery, and UI/Input owns context precedence and device routing.

## Reading Map

| Area | Source |
| --- | --- |
| Discovery and activation | Assets/Scripts/Skills/SkillsRegistry.cs, Assets/Scripts/Skills/UpgradeableSkill.cs, Assets/Scripts/Skills/ItemsWithScriptableConfigsActivator.cs |
| Reward requests and rolls | Assets/Scripts/Skills/UpgradeFlow/, Assets/Scripts/Skills/RandomUpgradeableSkillFinder.cs, Assets/Scripts/Skills/Constants/SkillConstants.cs |
| Runtime stats and authored data | Assets/Scripts/Stats/, Assets/Scripts/Common/Types/ValueRange.cs, Assets/Scripts/Utils/DeepCopyUtility.cs, Assets/ScriptableObjects/Skills/, Assets/ScriptableObjects/TurretConfigSO.cs, Assets/ScriptableObjects/ProjectileConfigSO.cs |
| Player combat | Assets/Scripts/Skills/PlayerSkills/, Assets/Scripts/StatusEffects/EntityManipulationHelper.cs, Assets/Scripts/LayerMasks/ |
| Recurring weapon timing | Assets/Scripts/Skills/PlayerSkills/Minigun/MinigunSkill.cs, Assets/Scripts/Skills/PlayerSkills/Lasergun/LasergunSkill.cs, Assets/Scripts/Skills/PlayerSkills/LandmineTrap/LandmineSkill.cs |
| Level and crate inputs | Assets/Scripts/LevelSystem/LevelController.cs, Assets/Scripts/UI/Level/PlayerLevelPresenter.cs, Assets/Scripts/Enemies/CollectibleDropNotifier.cs |
| Presentation | Assets/Scripts/UI/Skills/, Assets/Scripts/UI/HUD/PlayerSkillsHUDPresenter.cs |
| Tier persistence and DI | Assets/Scripts/GameFlow/RunSessionService.cs, Assets/Scripts/Interactables/NextStagePortal.cs, Assets/Scripts/ReflexDI/ProjectInstaller.cs, Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs |
| Authored references | Assets/Prefabs/Player/Player.prefab, Assets/Prefabs/UI/SkillsUpgrader/SkillUpgradePresenter.prefab, Assets/Prefabs/Skills/SkillsVisualRenderer.prefab, Assets/Prefabs/Indicators/MinigunLaneIndicator.prefab |

Related systems include .agents/context/game-systems/level-system.md, .agents/context/game-systems/collectibles-system.md, .agents/context/game-systems/input-system.md, .agents/context/game-systems/ui-system.md, .agents/context/game-systems/di-and-game-flow-system.md, .agents/context/game-systems/status-effects-system.md, and .agents/context/game-systems/drone-skill-system.md.

## Registry and Runtime Stats

1. SkillsRegistry.Awake discovers ISkillBase components on direct children in hierarchy order. Start resets all upgradeable configs and refreshes counts. It restores matching owned skills in snapshot order when possible and initializes direct child index 0 if no skill is restored.
2. RunSessionService snapshots initialized skill names and each config's ordered display-stat entries, including capped entries. A skill key is SkillInfoSO.Name, falling back to the asset name when empty. SkillsRegistry restores each matching stat by ordinal name with its saved value and CanBeUpgraded flag, synchronizes derived config values, then initializes the skill.
3. InitializeSkill updates counts and raises OnSkillInitialized synchronously after initialization. PlayerSkillsHUDPresenter synchronizes existing skills and reacts to that event for newly initialized skills. The reward flow enforces the three-skill cap at admission and resolution. InitializeSkill itself is an activation API that expects callers to manage capacity.
4. Config ResetRuntimeState clones authored float/int stat definitions into runtime properties. UpgradeableStat applies the configured delta (including subtract and minimum-roll modes), enforces its configured limit and publishes OnUpgrade after committing the value. RestoreRuntimeState assigns the saved value and flag without firing OnUpgrade. Lasergun's SyncDerivedRuntimeState then copies Range and Damage into its shared turret and projectile configs.
5. GetUpgradeableStatsThatCanBeUpgraded discovers public IUpgradeableStat properties with CanBeUpgraded set. AppendStatsForDisplay lists supported runtime stats in explicit order and includes capped stats. Keep property names stable for snapshots and restored reward offers.

## Reward Queue and Presentation

- ILevelController.OnLvlUp earns each reward. SkillUpgradePresenter calls QueueLevelReward with the level and whether it qualifies for a new skill. The interval is authored in the presenter. The base prefab sets it to 6, with eligibility at levels greater than 1 where (level - 1) is a multiple of the interval.
- The flow stores request type and level. The presenter seeds the visible level from LevelData in Start and advances it from IPlayerLevelPresenter.OnExpSliderVisualEndValueReached. TryGetNextRequest scans for eligible entries, so a level-zero crate or developer request can pass an earlier level request that is still waiting on the HUD.
- New-skill admission counts queued new-skill tokens against the capacity. The token releases its reservation when dequeued. Resolution rechecks current ownership, offers up to two uninitialized skills, and falls back to a stat upgrade if a new-skill choice is unavailable.
- A stat request samples an eligible initialized skill at resolution time and exposes up to three shuffled options. Each option binds its specific runtime stat and rolled value to Apply and carries display text, icon and rarity. Rarity uses the stat override or SkillUpgradeRarityCalculator. Exhausted requests are skipped.
- SkillUpgradePresenter owns the resolved active request until selection. It acquires LiveReward with the number of visible slots, reacts to clicks or eligible upgrade commands, and debounces each selection by frame while consuming held controls until release. It clears the active request before applying and resolves the next eligible request afterward. Auto mode applies the first active option, then drains eligible requests in the same flow.
- SkillsVisualPresenter matches preview objects by exact SkillInfoSO.Name in the authored preview arrays. SkillsStatsPresenter displays the owned skills in registry order, updates the pause display on ownership and stat changes, and freezes the death display. SkillStatValueFormatter formats CurrentValue directly. Percentage upgrade text uses GetWhatPercentOfValueIsUpgradeValue for the delta.

## Tier Transition

1. DefaultGameplaySceneInstaller binds a scene-scoped ISkillUpgradeFlow. ProjectInstaller exposes one RunSessionService through IRunSessionService and IRunSkillRewardCarryover.
2. NextStagePortal hides the current reward sections and releases LiveReward when entry starts. On completion of a non-final portal transition, it captures pending rewards before taking the owned skill snapshot and advancing the tier. A developer tier jump captures pending rewards when it preserves the existing run. Resetting the session clears pending carryover.
3. SkillRewardCarryover stores queued request types and the active offer as skill names or a skill name with stat names and rolled values. The carryover data holds no scene objects or callbacks. The new presenter takes it once and normally waits a frame for registry startup. It rebinds the eligible portions of the active offer to the new scene's skills and stats without rerolling surviving options.
4. If no active offer can be rebound, the flow requeues its request type. Carried entries are restored at level zero ahead of newly earned entries, which keep their level tags. Keep presenter selection, scene-scoped queue, project-scoped carryover and owned stat restoration in this order.

## Combat Boundaries

| Skill | Implementation contract |
| --- | --- |
| Saw | SawSkill initializes the authored blade. SawBlade applies enemy-contact damage on enter and stay with a per-collider cooldown, forwards the collider's closest point, and bounds knockback using driving speed and the authored stat. Preserve cooldown cleanup on disable. |
| Minigun | MinigunSkill drives the scaled volley timer and authored turrets. MinigunShotResolver uses a terrain-limited horizontal lane, orders contacts and deduplicates damage owners within the piercing budget. MinigunTurret draws the persistent lane, emits tracer particles and schedules damage and impact effects using tracer travel time. It rechecks current target activity and health on delivery and clears pending impacts when shooting is disabled. |
| Lasergun | LasergunSkill advances a scaled shot timer and synchronizes target/turret counts. LasergunTurret scans an enemy-layer overlap buffer, resolves distinct IDamageable owners, retains each owner's closest eligible collider and sorts by distance. It checks terrain line of sight and primary-target aim, then uses each valid collider's closest point to deal damage when the beam fires. Charge VFX completion may trigger fire. Target-count upgrades can instantiate additional line renderers. |
| Landmine | LandmineSkill gates placement with a Ground raycast and instantiates the mine at the skill position on a scaled timer. Landmine explodes on enemy contact, applies damage once per resolved owner using the first collider's bounds center, and still dispatches knockback per eligible collider. It hides the mine visual and destroys the object on optional effect completion or immediately when no effect is configured. |
| Drone | DroneSkill owns deployment and forwards runtime stats to CombatDrone. Use .agents/context/game-systems/drone-skill-system.md for targeting, flight, aggro, firing and respawn contracts. |

Collider damage resolves the local component or a parent through EntityManipulationHelper.TryGetDamageable. Positional targets receive the weapon's hit point. Weapon-specific checks still own overlap, range, life checks and deduplication. ProjectileConfigSO remains shared configuration for the Lasergun. Boss projectile lifecycles are documented in .agents/context/game-systems/golem-boss-system.md and .agents/context/game-systems/tower-boss-system.md.

Minigun, Lasergun, and Landmine attempt their first action on the first eligible positive scaled step after initialization, then start the recurring interval from that attempt. On later steps, they compare elapsed progress to the live upgraded interval and retain the remainder. Each step offers at most one volley or placement attempt against current geometry; skipped slots never queue. Disable clears the timer state. Minigun processes due impacts in LateUpdate before attempting a new volley and rechecks liveness between turrets. Lasergun consumes the slot even when a turret declines it, including while charging or aiming; its charge callback owns actual beam fire when charge VFX is configured. Landmine consumes the slot even if the ground raycast rejects the placement.

## Extending Skills

- Add a direct child skill with its SkillInfoSO and config. Implement ResetRuntimeState and AppendStatsForDisplay, and synchronize derived state where needed. Add exact-name preview objects and wire mechanical references in the applicable prefab under .agents/context/adr/ADR-004-designer-authored-data-and-prefabs.md.
- Expose new cloned stats as public IUpgradeableStat properties and append them to the display list in a defined order. Preserve serialized fields for existing configs. Review the runtime upgrade listeners, the display-row budget, and both percentage formatting paths before changing stat types or units.
- Keep combat cadence and enable/disable cleanup in the owning weapon. Use Assets/Scripts/Skills/Constants/SkillConstants.cs and each weapon's config and constants for limits, query bounds and tuning.

Current display order comes from the per-skill configs:

- Saw: KnockbackRange, Damage.
- Minigun: ShotDelay, Range, NumberOfTurrets, BeamWidth, Damage, Piercing.
- Lasergun: DelayBetweenShoots, NumberOfTurrets, NumberOfTargets, Range, Damage.
- Landmine: SpawnCooldown, ExplosionRadius, Size, KnockbackRange, Damage.
- Drone: NumberOfDrones, Damage, ShotDelay, MaxHealth, HealthRegeneration.

## Verification and Risks

- Source review can establish reward ordering, ownership, key matching and weapon hit routing. Live input, preview render textures, weapon feedback, pooled-target reuse, and in-flight reward handoff remain Unity checks. Verify a pending level reward and an already displayed offer across a non-final portal. Verify crate rewards still appear while a level animation is pending, and verify pause/live reward input precedence.
- Minigun pending impacts hold a target reference and recheck current life and activity. Review pooled enemy reuse if changing delivery delay or time-of-flight scheduling. Changing a skill or stat identity affects the restored offer and owned-stat snapshot independently.
- Capped-player gameplay comparisons are pending. For cadence checks across skills, bosses, regeneration, Fire Tails, and spawning, compare measured 15, 30, 60, and 120 FPS runs over equal scaled time with the same tier, upgrades, target setup, and timed path. Keep the 0.02 s physics step in ProjectSettings/TimeManager.asset. Record actual frame times, scheduled opportunities, and delivered events separately, including an 80–200 ms hitch and one above the maximum timestep. The prior 15 FPS Editor request did not reach that frame rate, and the standalone smoke build could launch but lacked cap control and telemetry.
- For weapons, compare eligible shots, declined Lasergun opportunities, and mine attempts on valid and invalid ground, including the first attempt and a high-upgrade hitch. Pending Minigun impact ordering, turret aim, and Saw contact remain separate investigations if a gameplay difference is reproduced.
- Existing EditMode references for authorized runs include Assets/Scripts/Editor/Tests/SkillUpgradeFlowTests.cs, Assets/Scripts/Editor/Tests/SkillsTierCarryoverTests.cs, Assets/Scripts/Editor/Tests/SkillsUITests.cs, Assets/Scripts/Editor/Tests/SkillConfigRuntimeTests.cs, Assets/Scripts/Editor/Tests/SkillsCoreInfrastructureTests.cs, Assets/Scripts/Editor/Tests/SkillAssetsIntegrityTests.cs, and Assets/Scripts/Editor/Tests/UpgradeableStatTests.cs.
- Combat editing references include Assets/Scripts/Editor/Tests/MinigunCombatTests.cs, Assets/Scripts/Editor/Tests/LasergunTurretTests.cs, Assets/Scripts/Editor/Tests/SawAndLandmineCombatTests.cs, Assets/Scripts/Editor/Tests/DroneCombatAndTargetingTests.cs, and Assets/Tests/PlayMode/EnemiesAndCombatPlayModeTests.cs. Targeted compilation and test authority follow AGENTS.md.
