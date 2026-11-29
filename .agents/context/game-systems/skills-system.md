# Skills System Documentation

## Purpose

The Skills system owns player skill registration, discovery, initialization, upgradeable stat primitives and progression, shared turret/projectile configuration contracts, skill selection flow, HUD presentation, pause and death stats inspection, and the runtime combat behavior of concrete player skills.

It is responsible for:
- Discovering direct child skill components implementing ISkillBase under the player skill registry on the car hierarchy.
- Enforcing the active skills limit of 3 skills (SkillConstants.MAX_ACTIVE_SKILLS = 3).
- Initializing the starting skill (direct child index 0) or restoring saved tier-carryover skills and deep-copying runtime stat configurations so ScriptableObject source assets remain unmutated.
- Tracking uninitialized and initialized skill counts and notifying listeners when a skill is initialized via OnSkillInitialized.
- Providing reusable upgradeable stat value types (UpgradeableStat<T>, FloatUpgradeableStat, IntUpgradeableStat, backed by ValueRange<T> and StatsUnits) with min/max bounds, subtract mode, unlimited max value support, inclusive integer roll ranges, random upgrade rolling, synchronous OnUpgrade notifications, Sprite icons, and display-unit formatting (SkillStatValueFormatter).
- Retaining the shared turret and projectile ScriptableObject configuration contracts (TurretConfigSO, ProjectileConfigSO) and abstract Turret<ConfigSO> base class consumed by turret-based player skills.
- Queuing reward requests via ISkillUpgradeFlow using lightweight tokens and lazy Just-In-Time (JIT) evaluation upon dequeue, with pending choice reservation to prevent over-allocation.
- Presenting dual-card new skill choices (SkillConstants.NEW_SKILL_CHOICE_COUNT = 2) with side-by-side preview cards and 1-2 hotkeys.
- Rendering dual-station 3D skill preview models with context-aware camera backgrounds (SkillVisualContext.StatUpgrade vs SkillVisualContext.NewSkillUnlocked).
- Presenting up to 3 randomized stat upgrade options (SkillConstants.MAX_SKILL_UPGRADE_OPTIONS = 3) with stat icons, rarity tiers, and 1-3 hotkeys.
- Displaying active player skills in the HUD (PlayerSkillsHUDPresenter) across 3 persistent slots with punch-scale acquisition animations.
- Displaying owned skill stats during pause and on the death screen (SkillsStatsPresenter) across up to 3 skill groups with unit-formatted stat values and live upgrade reaction.
- Running concrete skill behaviors for Saw Blades, Minigun Turrets, Lasergun Turrets, Landmines, and Drones:
  - Deterministic melee saw physics with per-enemy hit cooldowns, steering/drift visual spin modulation, and bounded forward knockback impulses.
  - Minigun combat with horizontal cosine oscillation, persistent ground holographic telegraph lane indication, ballistic tracer particle streams (70 m/s), time-of-flight impact scheduling, and piercing-limited target damage deduplication.
  - Lasergun combat with non-allocating target detection, distance sorting, line-of-sight checks, cumulating charge VFX, and multi-target LineRenderer beam firing.
  - Landmine placement via ground raycasts, trigger detection, radial damage, and scaled explosion VFX.
  - Drone deployment, autonomous target coordination and flight, minigun fire, and respawning.

It is not responsible for:
- Player experience gain, level threshold math, or EXP drop collection (owned by LevelSystem and ExpParticleSpawner).
- Skill-crate spawning positions and grid placement (owned by MapInteractablesSpawner and GridManager).
- Boss-specific projectiles (GolemArmProjectile in the Golem Boss system; MortarShellProjectile and RailgunOrbProjectile in the Tower Boss system). Note that the legacy standalone player Projectile MonoBehaviour, ProjectileSpawnConfig, ProjectileConstants, and Projectile.prefab / MinigunProjectile.prefab assets were retired in the Phase 1 unused-code cleanup.
- Health reduction and damage calculation on targets (owned by HealthSystem).
- Final balance values, which reside in designer-authored ScriptableObject assets and presets.

## Reading Map

- Primary code locations:
  - Assets/Scripts/Skills
  - Assets/Scripts/Skills/Constants/SkillConstants.cs
  - Assets/Scripts/Skills/SkillsRegistry.cs
  - Assets/Scripts/Skills/ISkillBase.cs
  - Assets/Scripts/Skills/UpgradeableSkill.cs
  - Assets/Scripts/Skills/Turret.cs
  - Assets/Scripts/Skills/StatsUnits.cs
  - Assets/Scripts/Skills/ItemsWithScriptableConfigsActivator.cs
  - Assets/Scripts/Skills/RandomUpgradeableSkillFinder.cs
  - Assets/Scripts/Skills/UpgradeFlow
  - Assets/Scripts/Skills/PlayerSkills
  - Assets/Scripts/Skills/PlayerSkills/Minigun/Constants/MinigunConstants.cs
  - Assets/Scripts/Skills/PlayerSkills/Drone/DroneSkill.cs
  - Assets/Scripts/Stats/UpgradeableStat.cs
  - Assets/Scripts/Stats/FloatUpgradeableStat.cs
  - Assets/Scripts/Stats/IntUpgradeableStat.cs
  - Assets/Scripts/Common/Types/ValueRange.cs
  - Assets/ScriptableObjects/ProjectileConfigSO.cs
  - Assets/ScriptableObjects/TurretConfigSO.cs
  - Assets/ScriptableObjects/Skills/SkillInfoSO.cs
  - Assets/ScriptableObjects/Skills/SkillUpgradeableStatsConfig.cs
  - Assets/ScriptableObjects/Skills/PlayerSkills/LandmineSkill/LandmineSkillUpgradeableConfigSO.cs
  - Assets/ScriptableObjects/Skills/PlayerSkills/LasergunSkill/LasergunSkillUpgradeableConfigSO.cs
  - Assets/ScriptableObjects/Skills/PlayerSkills/MinigunSkill/MinigunSkillUpgradeableConfigSO.cs
  - Assets/ScriptableObjects/Skills/PlayerSkills/SawSkill/SawSkillUpgradeableConfigSO.cs
  - Assets/ScriptableObjects/Skills/PlayerSkills/DroneSkill/DroneSkillUpgradeableConfigSO.cs
  - Assets/Scripts/UI/Skills/SkillUpgradePresenter.cs
  - Assets/Scripts/UI/Skills/SkillUpgradeButton.cs
  - Assets/Scripts/UI/Skills/SkillsVisualPresenter.cs
  - Assets/Scripts/UI/Skills/SkillsStatsPresenter.cs
  - Assets/Scripts/UI/Skills/SkillStatsGroupView.cs
  - Assets/Scripts/UI/Skills/SkillStatRowView.cs
  - Assets/Scripts/UI/Skills/SkillStatValueFormatter.cs
  - Assets/Scripts/UI/HUD/PlayerSkillsHUDPresenter.cs
- Authored assets, materials, and prefabs:
  - Assets/ScriptableObjects/Skills
  - Assets/ScriptableObjects/Skills/PlayerSkills/LasergunSkill/LaserProjectileStats.asset
  - Assets/ScriptableObjects/Skills/PlayerSkills/LasergunSkill/LasergunTurretStats.asset
  - Assets/ScriptableObjects/Skills/PlayerSkills/MinigunSkill/MinigunTurretSO.asset
  - Assets/ScriptableObjects/Skills/PlayerSkills/MinigunSkill/MinigunProjectileConfig.asset (legacy unreferenced asset pending ADR-004 cleanup)
  - Assets/Prefabs/Indicators/MinigunLaneIndicator.prefab
  - Assets/Prefabs/Skills/Drone/Drone.prefab
  - Assets/Prefabs/Skills/SkillsVisualRenderer.prefab
  - Assets/Materials/MinigunLane0.mat
  - Assets/Materials/MinigunLane1.mat
  - Assets/Shaders/HolographicIndicator.shader
- Related runtime code:
  - Assets/Scripts/Player/PlayerManager.cs
  - Assets/Scripts/Player/Car/CarController.cs
  - Assets/Scripts/Skills/ObjectsImpactingSkills/Crate/SkillCrate.cs
  - Assets/Scripts/Initializers/IInitializableWithScriptableConfig.cs
  - Assets/Scripts/Utils/DeepCopyUtility.cs
  - Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs
  - Assets/Scripts/GameFlow/RunSessionService.cs
  - Assets/Scripts/Indicators/RectangularTelegraphIndicator.cs
- Automated tests:
  - Assets/Scripts/Editor/Tests/UpgradeableStatTests.cs
  - Assets/Scripts/Editor/Tests/SkillConfigRuntimeTests.cs
  - Assets/Scripts/Editor/Tests/SkillUpgradeFlowTests.cs
  - Assets/Scripts/Editor/Tests/SkillsTierCarryoverTests.cs
  - Assets/Scripts/Editor/Tests/SkillsCoreInfrastructureTests.cs
  - Assets/Scripts/Editor/Tests/MinigunCombatTests.cs
  - Assets/Scripts/Editor/Tests/SawAndLandmineCombatTests.cs
  - Assets/Scripts/Editor/Tests/LasergunTurretTests.cs
  - Assets/Scripts/Editor/Tests/SkillsUITests.cs
  - Assets/Scripts/Editor/Tests/SkillAssetsIntegrityTests.cs
  - Assets/Tests/PlayMode/EnemiesAndCombatPlayModeTests.cs
- Related docs:
  - .agents/context/game-systems/drone-skill-system.md
  - .agents/context/game-systems/health-system.md
  - .agents/context/game-systems/collectibles-system.md
  - .agents/context/game-systems/level-system.md
  - .agents/context/game-systems/player-system.md
  - .agents/context/game-systems/ui-system.md
  - .agents/context/game-systems/golem-boss-system.md
  - .agents/context/game-systems/tower-boss-system.md
  - .agents/context/project-coding-standards.md
  - .agents/context/ai-game-dev-best-practices.md
  - .agents/context/adr/ADR-004-designer-authored-data-and-prefabs.md
- Related agents or instructions:
  - .agents/skills/document-system/SKILL.md
  - .agents/skills/di-integration/SKILL.md for Reflex DI bindings.
  - .agents/skills/architecture-review/SKILL.md for ownership, events, and boundary verification.
  - .agents/skills/check-optimalization/SKILL.md for performance, pooling, and physics queries.

## Architecture and Data Flow

- Core components:
  - SkillsRegistry: Discovers direct child components implementing ISkillBase in Awake. In Start, injects IRunSessionService, calls ResetRuntimeState() on all upgradeable skill configs, and checks _runSessionService.TryGetRestoredSkills(out var restoredSkills): when a multi-tier carryover snapshot exists, restores each matching skill's stats via IUpgradeableStat.RestoreRuntimeState(value, canBeUpgraded), calls ISkillUpgradeableStatsConfig.SyncDerivedRuntimeState(), and initializes the restored skills in saved order; otherwise falls back to initializing Skills[0] as the starting skill (with a safety check for non-empty collections). Raises OnSkillInitialized whenever a skill is initialized.
  - SkillConstants (Assets/Scripts/Skills/Constants/SkillConstants.cs): Defines global constraints and tuning values:
    - MAX_ACTIVE_SKILLS = 3
    - NEW_SKILL_CHOICE_COUNT = 2
    - MAX_SKILL_UPGRADE_OPTIONS = 3
    - RARE_THRESHOLD = 0.5f
    - ULTRA_RARE_THRESHOLD = 0.8f
    - DEFAULT_COLLISION_KNOCKBACK = 2f
    - TARGET_BUFFER_SIZE = 64
    - MIN_NUMBER_OF_TARGETS = 1
    - SMALLEST_ANGLE_QUALIFYING_AS_LOOKING_AT_TARGET = 4f
    - CAN_PLACE_MINE_RAY_DISTANCE = 5f
    - TIME_TO_ARRIVE_AT_LOCATION_MULTIPLIER = 0.2f
    - SAW_MIN_KNOCKBACK_DISTANCE = 1.2f
    - SAW_MAX_KNOCKBACK_DISTANCE = 3.5f
    - SAW_KNOCKBACK_SPEED_FACTOR = 0.5f
    - SAW_MIN_KNOCKBACK_DURATION = 0.12f
    - SAW_MAX_KNOCKBACK_DURATION = 0.22f
    - SAW_COOLDOWN_PURGE_INTERVAL = 3.0f
  - MinigunConstants (Assets/Scripts/Skills/PlayerSkills/Minigun/Constants/MinigunConstants.cs): Defines Minigun-specific tuning and presentation values:
    - QUERY_DEPTH = 0.001f
    - FAST_QUERY_CAPACITY = 64
    - OVERFLOW_QUERY_CAPACITY = 2048
    - MAX_TARGETS = 17
    - DEFAULT_TRACER_SPEED = 70f
    - MAX_TRACER_LIFETIME = 0.5f
    - MIN_TRACER_SPAWN_DISTANCE = 0.2f
    - DEFAULT_IMPACT_SPARK_COUNT = 6
    - MAX_PENDING_HITS = 64
  - UpgradeableStat<T>, FloatUpgradeableStat, and IntUpgradeableStat (Assets/Scripts/Stats/): Manage stat progression and serialization. FloatUpgradeableStat and IntUpgradeableStat provide concrete non-generic serializable wrappers whose OnAfterDeserialize() assigns serialized backing fields (_floatMinMaxRange / _floatRangeOfPossibleValuesForUpgrade or _int...) to MinMaxRange and _rangeOfPossibleValuesForUpgrade before calling base.OnAfterDeserialize(), which initializes Value = MinMaxRange.Min and computes CanBeUpgraded = !ShouldApplyMaxValueLimit() || !Mathf.Approximately(minValueFloat, maxValueFloat). They implement ICloneable and provide a strongly-typed Clone() method plus RestoreRuntimeState(double value, bool canBeUpgraded) for multi-tier carryover (using Mathf.RoundToInt for int stats before Convert.ChangeType). They expose Value, CurrentValue (read-only double preserving int precision), MinMaxRange, UpgradeRangeMin, UpgradeRangeMax, IsSubstractModeOn, HasUnlimitedMaxValue, AlwaysUseMinValueForUpgrade, IsIntegerUpgradeRange, Unit (StatsUnits), Sprite Icon (plus SetIcon(Sprite)), OverrideDefaultRarity, Rarity, GetUpgradeValueBasedOnUpdateRange(), GetWhatPercentOfValueIsUpgradeValue(float), Upgrade(float), and the OnUpgrade event.
  - ValueRange<T>, FloatValueRange, and IntValueRange (Assets/Scripts/Common/Types/ValueRange.cs): Supply min/max bounds and GetRandomValueInRange() for float (rounded to 2 decimals) and int (inclusive upper bound Max + 1); throw InvalidOperationException for unsupported types (ByteUpgradeableStat and ByteValueRange were removed).
  - StatsUnits and StatsUnitsExtensions (Assets/Scripts/Skills/StatsUnits.cs): Define None (""), Percentage ("%"), Seconds ("s"), and Meters ("m") display units via ToDisplayString().
  - DeepCopyUtility (Assets/Scripts/Utils/DeepCopyUtility.cs): Provides fast-path in-memory cloning via ICloneable, UpgradeableStat<float>, and UpgradeableStat<int> before falling back to JsonUtility serialization. This preserves UnityEngine.Object references (such as Sprite Icon) without modifying source ScriptableObject assets.
  - SkillUpgradeableStatsConfig (Assets/ScriptableObjects/Skills/SkillUpgradeableStatsConfig.cs): Reflects over public instance properties assignable to IUpgradeableStat where CanBeUpgraded is true in GetUpgradeableStatsThatCanBeUpgraded(), returning NameUpgradableStatPair records. Provides abstract ResetRuntimeState(), abstract AppendStatsForDisplay(List<NameUpgradableStatPair>) for owned stats inspection (preserving capped stats), and virtual SyncDerivedRuntimeState() for synchronizing derived sub-config fields after stat restoration or reset.
  - ProjectileConfigSO (Assets/ScriptableObjects/ProjectileConfigSO.cs): Shared ScriptableObject storing serialized starting projectile stats (_startDamage, _startSize, _startSpeed, _startRange, _startMaxPiercing, DisapearingDuration) and copying them into mutable runtime properties (Damage, Speed, Size, Range, MaxPiercing) in OnEnable(). Damage and MaxPiercing are int values. Retained for turret-skill configuration after the legacy standalone Projectile MonoBehaviour was retired.
  - TurretConfigSO (Assets/ScriptableObjects/TurretConfigSO.cs): ScriptableObject aggregating ProjectileConfigSO ProjectileStatsSO alongside _startRange (copied to runtime Range in OnEnable()), RotationAngle, RotationDuration, RotationSpeed, and SearchForTargetInterval.
  - Turret<ConfigSO> (Assets/Scripts/Skills/Turret.cs): Abstract base MonoBehaviour implementing IInitializableWithScriptableConfig<ConfigSO> with serialized _config and _gunTip, exposing Initialize(ConfigSO), IsInitialized(), and abstract Shoot(float shootPreparingAnimationSpeed = 1f).
  - SkillUpgradeFlow: Owns reward queueing. Tracks _pendingNewSkillChoicesCount to reserve active slots while new skill popups await player input. Stores requests as lightweight QueuedSkillRewardRequest tokens. When dequeued in TryGetNextRequest, tokens evaluate candidates lazily Just-In-Time against currently initialized skills:
    - New skill requests check if InitializedSkillsCount < MAX_ACTIVE_SKILLS, pick up to 2 uninitialized candidate skills, and emit a NewSkillChoice request. If the active skill cap is reached or no uninitialized skills remain, the flow falls back to a stat upgrade request.
    - Stat upgrade requests sample eligible initialized skills dynamically via RandomUpgradeableSkillFinder. If a candidate has no upgradeable stats remaining, it is skipped cleanly. In CreateUpgradeOptions, percentage stats format upgrade delta text via GetWhatPercentOfValueIsUpgradeValue(upgradeValue), while non-percentage stats use the rolled upgradeValue directly.
  - SkillUpgradeRequest: A readonly struct carrying RequestType (NewSkillChoice vs UpgradeSkill), SkillChoices, target UpgradeableSkill, and UpgradeOptions.
  - SkillUpgradeOption: Carries the display string, upgrade action callback, rarity tier, and stat Sprite icon for an upgrade button.
  - SkillUpgradeRarityCalculator: Evaluates rolled values against the stat upgrade range (using inclusive integer upper bound UpgradeRangeMax and Mathf.Approximately threshold tolerance for RARE_THRESHOLD = 0.5f and ULTRA_RARE_THRESHOLD = 0.8f), classifying options as Common, Rare (>= 0.5), or UltraRare (>= 0.8). If OverrideDefaultRarity is enabled on the stat, the manual Rarity override takes precedence.
  - SkillUpgradePresenter: Orchestrates popup presentation, subscribing to level-up events, skill-crate collection, queue notifications, and IInputCommands. Acquires InputContextScopeKind.LiveReward while active (keeping vehicle controls live), drives dual-card Buttons plus dynamic upgrade buttons, maps UpgradeSelectChoice1..2 (and slot-3 UpgradeSelectChoice3 for stat upgrades) through IInputCommands and InputPromptView badges, protected by frame-debounce checks and consumed-control clearing.
  - SkillsVisualPresenter: Manages dual 3D preview renderers (Slot 0 primary, Slot 1 secondary), changes camera background colors by context (SkillVisualContext.StatUpgrade vs SkillVisualContext.NewSkillUnlocked), and activates matching visual models by SkillInfoSO.Name.
  - PlayerSkillsHUDPresenter: Manages 3 persistent HUD slots showing empty frames or active skill 2D icons with punch-scale animations on acquisition. Registers with ISkillsRegistry.OnSkillInitialized.
  - SkillsStatsPresenter and SkillStatValueFormatter: Manage owned skill stats display on pause and death screens. SkillsStatsPresenter iterates initialized skills in registry order, populates up to 3 SkillStatsGroupView instances containing SkillStatRowView rows, subscribes to stat OnUpgrade events while in Pause mode, freezes an immutable snapshot on death, and unbinds cleanly on scene changes. SkillStatValueFormatter formats IUpgradeableStat.CurrentValue using CultureInfo.InvariantCulture (integer format 0 for IsIntegerUpgradeRange, float format 0.## otherwise, clamping -0 to 0), placing a space before Seconds/Meters suffixes and appending Percentage (%) directly to the raw CurrentValue (e.g. 1.5 displays as 1.5%, never calling GetWhatPercentOfValueIsUpgradeValue). Missing stats, non-finite values, and unsupported units fail explicitly.
  - RectangularTelegraphIndicator (Assets/Scripts/Indicators/RectangularTelegraphIndicator.cs) and MinigunLaneIndicator.prefab: Used by MinigunTurret via UpdatePersistent to project a ground-conforming holographic corridor showing firing direction, width, and terrain-limited length. Uses Custom/HolographicIndicator shader across PlaneBorder (MinigunLane1.mat: _EnableBorder = 1, _EnableEndCaps = 1, _EnableEndHazard = 1, _EnableFill = 1, _EnableGrid = 0, _EnableGrunge = 1) and PlaneFill (MinigunLane0.mat: all _Enable* toggles = 0).

- Key interfaces:
  - ISkillBase: Foundational player skill contract extending IInitializable and exposing SkillInfoSO.
  - IUpgradeableSkill: Extends ISkillBase, exposing CanBeUpgraded() and ISkillUpgradeableStatsConfig Config.
  - ISkillsRegistry: Defines skill discovery collections, uninitialized/initialized skill counts, InitializeSkill, and the OnSkillInitialized event.
  - ISkillUpgradeFlow: Manages the reward queue, offering QueueRandomNewSkillRequest, QueueRandomSkillUpgradeRequest, TryGetNextRequest, and OnRequestQueued.
  - ISkillUpgradeableStatsConfig: Declares ResetRuntimeState(), SyncDerivedRuntimeState(), AppendStatsForDisplay(List<NameUpgradableStatPair>), and GetUpgradeableStatsThatCanBeUpgraded().
  - IUpgradeableStat: Exposes CanBeUpgraded, HasUnlimitedMaxValue, IsSubstractModeOn, AlwaysUseMinValueForUpgrade, IsIntegerUpgradeRange, CurrentValue, UpgradeRangeMin, UpgradeRangeMax, OverrideDefaultRarity, Rarity, Icon, Unit, SetIcon, Upgrade, RestoreRuntimeState, GetUpgradeValueBasedOnUpdateRange, GetWhatPercentOfValueIsUpgradeValue, and OnUpgrade.
  - IValueRange<T>: Declares GetRandomValueInRange().
  - IItemsWithScriptableConfigsActivator<TItem, TScriptableConfig>: Activates and tracks child components (blades, turrets) based on configured item counts.
  - IInitializableWithScriptableConfig<TScriptableConfig>: Interface for sub-skill entities requiring a typed ScriptableObject configuration.
  - ISkillUpgradeCollectible: Marker interface extending ICollectible for skill crates that trigger upgrade rewards.
  - ISkillsVisualPresenter: Coordinates preview camera contexts, background colors, and 3D visual activation.
  - IPlayerSkillsHUDPresenter: Displays active skill icons across persistent HUD slots.
  - ISkillsStatsPresenter: Coordinates owned skill stats panel visibility on pause and death.

- Concrete player skills:
  - SawSkill / SawBlade:
    - SawSkill initializes child SawBlade components using ItemsWithScriptableConfigsActivator. The authored blade is active immediately; saw count is fixed at 1 (blade count stat retired). Supported runtime stats are KnockbackRange and Damage.
    - SawBlade rotates around the car using XYZRotationLoop. Update() delegates to public StepFrame(float currentTime, float deltaTime), which queries ICarController in UpdateRotationSpeedMultiplier to dynamically ramp spin speed during steering or drifting (steer intensity floor of 0.85 when drifting, smooth interpolation via _spinRampSpeed) and purges stale hit cooldowns.
    - Handles both OnTriggerEnter and OnTriggerStay via public ProcessEnemyCollisionAtTime(Collider other, float currentTime), forwarding other.ClosestPoint(transform.position) to EntityManipulationHelper.Damage so multi-collider bosses (such as RailgunTowerBoss legs) anchor damage numbers at the struck point.
    - Employs zero-allocation per-enemy attack cooldown tracking via _lastHitTimesByCollider dictionary against _config.AttackCooldown (default 0.14f fallback), purged every 3.0 seconds (SkillConstants.SAW_COOLDOWN_PURGE_INTERVAL) for entries older than 2.0 seconds using _staleCollidersCache.
    - Applies bounded knockback: base distance equals SkillConstants.DEFAULT_COLLISION_KNOCKBACK * knockbackStat, multiplied by 1.0 + (SkillConstants.SAW_KNOCKBACK_SPEED_FACTOR * speedRatio), clamped strictly between SkillConstants.SAW_MIN_KNOCKBACK_DISTANCE (1.2m) and SkillConstants.SAW_MAX_KNOCKBACK_DISTANCE (3.5m).
    - Maps arrival duration linearly across SkillConstants.SAW_MIN_KNOCKBACK_DURATION (0.12s) and SkillConstants.SAW_MAX_KNOCKBACK_DURATION (0.22s) using Mathf.InverseLerp(SAW_MIN_KNOCKBACK_DISTANCE, SAW_MAX_KNOCKBACK_DISTANCE, knockbackDistance) and Mathf.Lerp.
    - Knockback impulse vector is normalized strictly on the XZ plane (transform.forward with y = 0f, falling back to Vector3.forward).
  - MinigunSkill / MinigunTurret:
    - MinigunSkill initializes typed turrets up to NumberOfTurrets. LateUpdate() delegates to public AdvanceVolleyTimer(float scaledTime, float deltaTime), which applies all lane poses before firing at most one instant volley per scaled frame interval while player IHealth is alive. Acquisition marks the first shot pending until the first unpaused presentation update.
    - MinigunTurret uses TurretConfigSO only for sweep RotationAngle and RotationDuration, oscillating its visual horizontally via a mathematical cosine wave (Mathf.Cos(scaledTime * Mathf.PI / _config.RotationDuration), with _inverseRotation support) to eliminate runtime tween allocations.
    - Firing presentation uses a persistent ground telegraph lane indicator (MinigunLaneIndicator.prefab via RectangularTelegraphIndicator.UpdatePersistent).
    - Shot resolution uses MinigunShotResolver and MinigunSkillUpgradeableConfigSO runtime stats directly (without reading ProjectileConfigSO) via thin oriented box overlap/sweep queries, orders and deduplicates living damageable owners, and captures at most 1 + Piercing targets. Impassable terrain (TerrainLayers.Impassable) always stops the corridor immediately. Full 64-entry buffers retry preallocated 2048-entry storage; saturated overflow rejects damage.
    - Visual bullet presentation uses a ballistic tracer particle stream (_tracerParticleSystem) traveling at _tracerSpeed (default 70 m/s). Tracers terminate precisely at the obstacle or enemy that exhausts the shot budget.
    - Impact delivery uses a zero-allocation circular buffer of PendingHit structures (capacity 64, MinigunConstants.MAX_PENDING_HITS). In ScheduleOrApplyShotHits, point-blank evaluation (hit.Distance < MinigunConstants.MIN_TRACER_SPAWN_DISTANCE, 0.2m) is checked per MinigunTargetHit rather than against total result.Distance, so point-blank targets receive damage (forwarding impactPosition to EntityManipulationHelper.Damage / IPositionalDamageable) and impact sparks immediately even when Piercing > 0 extends the corridor; distant hits and terrain endpoints are scheduled with delay hit.Distance / _tracerSpeed and executed during UpdatePresentation. Target liveness is re-verified defensively before applying delayed damage.
    - Legacy binary LineRenderer shot beam and physical MinigunProjectile pooling were completely removed to eliminate strobe clutter and per-shot pooling overhead.
  - LasergunSkill / LasergunTurret:
    - LasergunSkill initializes LasergunTurret (inheriting Turret<TurretConfigSO>) instances up to NumberOfTurrets, propagates NumberOfTargets updates event-driven to all turrets, and drives firing via a scaled-time elapsed timer in Update() (AdvanceFireTimer(float deltaTime)) that reads live _config.DelayBetweenShoots.Value every frame so fire-rate upgrades take effect immediately without restarting a coroutine.
    - LasergunSkillSO.ResetRuntimeState() assigns TurretConfig.ProjectileStatsSO = _projectileConfig, subscribes Range.OnUpgrade and Damage.OnUpgrade, and invokes SyncDerivedRuntimeState(), which synchronizes _turretConfig.Range, _projectileConfig.Range, and _projectileConfig.Damage on initial setup, stat upgrades, and Tier 2 restoration without mutating serialized _startRange or _startDamage on disk.
    - LasergunTurret searches for enemies using Physics.OverlapSphereNonAlloc on EntityLayers.Enemies into a preallocated buffer (_targetBuffer, size 64), using _config.Range.
    - Filters targets by line-of-sight against TerrainLayers.All and sorts candidates by distance.
    - Tracks closest targets up to NumberOfTargets, rotates toward the primary target in FixedUpdate, guards Shoot() with _isChargingLaser so a faster DelayBetweenShoots cannot restart _laserCumulatingVFX mid-charge, scales _laserCumulatingVFX by shoot frequency (VFXPlayer scales each particle system duration by simulationSpeed), renders LineRenderer beams to all hit targets, plays Shoot audio, reads _config.ProjectileStatsSO.Damage when forwarding _hitTargetClosestPoints[i] to EntityManipulationHelper.Damage, and calls _laserCumulatingVFX.StopPlayback() and clears _primaryTarget in OnDisable().
  - LandmineSkill / Landmine:
    - LandmineSkill validates _config, _config.SpawnCooldown, and _landminePrefab fail-fast in Initialize(), and drives placement via a scaled-time elapsed timer in Update() (AdvanceSpawnTimer(float deltaTime)) reading live _config.SpawnCooldown.Value every frame, performing a downward raycast checking for TerrainLayers.Ground within CAN_PLACE_MINE_RAY_DISTANCE (5m) and instantiating a Landmine prefab when valid ground is detected.
    - Landmine scales X and Z to Size.Value (preserving Y scale) and activates. When an enemy enters its trigger, it queries an overlap sphere against EntityLayers.Enemies with QueryTriggerInteraction.Collide.
    - Plays explosion VFX via _deathVfxPlayer scaled to ExplosionRadius.Value, plays Explosion audio, applies damage, and calculates radial knockback directed away from the mine center. The mine visual is disabled immediately and the object is destroyed upon VFX completion (or immediately after damage/visual hiding when _deathVfxPlayer is null, using DestroyImmediate when !Application.isPlaying and Destroy in Play Mode).

  - DroneSkill / CombatDrone deploys world-space drones from the player SkillsRegistry. DroneSkill reads restored NumberOfDrones, MaxHealth, and HealthRegeneration on initialization and listens to their upgrade events. CombatDrone reads Damage and ShotDelay live. Both preview stations use the Drone skill name. See .agents/context/game-systems/drone-skill-system.md for targeting, flight, and combat contracts.

- Runtime flow:
  1. Reflex DI Boot: DefaultGameplaySceneInstaller binds PlayerManager as IPlayerManager, SkillsVisualPresenter as ISkillsVisualPresenter, SkillUpgradeFlow as ISkillUpgradeFlow, PlayerSkillsHUDPresenter as IPlayerSkillsHUDPresenter, and CollectibleDropNotifier as ICollectibleDropNotifier.
  2. Registry Scan: In Awake, PlayerManager captures ISkillsRegistry. SkillsRegistry scans direct child transforms and caches all components implementing ISkillBase in Skills.
  3. Registry Start: SkillsRegistry calls ResetRuntimeState() on all upgradeable skill configs, deep-copying stats in memory and syncing derived TurretConfigSO / ProjectileConfigSO values. If IRunSessionService provides saved carryover skills, it restores saved stats via RestoreRuntimeState, calls SyncDerivedRuntimeState(), and initializes saved skills in order; otherwise it counts uninitialized skills and calls InitializeSkill(Skills[0]), activating the starting skill and firing OnSkillInitialized.
  4. HUD Initialization: PlayerSkillsHUDPresenter initializes 3 empty slot frames and populates active skill icons from initialized skills.
  5. Reward Triggers:
     - Skill Crate: When a player collects a crate, CollectibleDropNotifier fires OnSkillUpgradeCollectibleCollected, triggering SkillUpgradeFlow.QueueRandomSkillUpgradeRequest.
     - Level Up: PlayerLevelPresenter fires OnExpSliderVisualEndValueReached. If the level satisfies the interval ((level - 1) % _newSkillLevelInterval == 0) and (InitializedSkillsCount + _pendingNewSkillChoicesCount < MAX_ACTIVE_SKILLS), QueueRandomNewSkillRequest is called; otherwise, QueueRandomSkillUpgradeRequest is queued.
  6. Queue Notification: SkillUpgradeFlow raises OnRequestQueued, prompting SkillUpgradePresenter.TryShowQueuedRewardSection.
  7. Lazy Request Resolution: SkillUpgradePresenter calls TryGetNextRequest:
     - If NewSkillChoice: Decrements _pendingNewSkillChoicesCount. Up to 2 uninitialized candidate skills are returned without initializing them. SkillUpgradePresenter displays the 2-card UI with dual 3D preview renderers. The player presses 1 or 2 to choose, and the chosen skill is initialized via SkillsRegistry.InitializeSkill, firing OnSkillInitialized and updating the HUD.
     - If UpgradeSkill: Candidate initialized skills are sampled dynamically. SkillUpgradeableStatsConfig.GetUpgradeableStatsThatCanBeUpgraded reflects over public IUpgradeableStat properties with CanBeUpgraded == true; up to 3 upgrade options are rolled via GetUpgradeValueBasedOnUpdateRange (or UpgradeRangeMin when AlwaysUseMinValueForUpgrade is true), assigned rarities and stat Sprite icons, and presented on SkillUpgradeButton controls. The player presses 1-3 or clicks a button, invoking Option.Apply() which synchronously executes IUpgradeableStat.Upgrade.
  8. Progression Updates: IUpgradeableStat.Upgrade applies the delta, checks max limits when ShouldApplyMaxValueLimit() holds, updates Value and CanBeUpgraded, and raises OnUpgrade synchronously. Concrete skill components and configs (such as LasergunSkillSO) listen to OnUpgrade to update active item counts, line renderers, or derived TurretConfigSO / ProjectileConfigSO properties.
  9. Stats Inspection: When the game pauses or the player dies, SkillsStatsPresenter opens the stats panel, calling AppendStatsForDisplay on each initialized skill's config and formatting values via SkillStatValueFormatter. In Pause mode, it subscribes to stat OnUpgrade events to refresh numbers live. On death, it captures an immutable snapshot and freezes values.

## Rules and Invariants

- Critical behavior rules:
  - Skill Discovery: Skills must be direct children of the SkillsRegistry GameObject to be discovered during Awake.
  - Active Skills Cap: The player cannot exceed SkillConstants.MAX_ACTIVE_SKILLS (3 skills). Any new skill request queued when 3 skills are active or reserved is rejected or falls back to a stat upgrade.
  - Dual Skill Choice: New skill unlocks offer exactly up to SkillConstants.NEW_SKILL_CHOICE_COUNT (2 choices), selectable via button clicks or UpgradeSelectChoice1 / UpgradeSelectChoice2 commands from IInputCommands (keys 1/2 or gamepad Y/X top-to-bottom; slot 3 stat upgrades use key 3 or gamepad A, with Switch Pro overrides matching printed Y/X/A).
  - Just-In-Time Evaluation: Queued stat upgrade requests must not bind a target skill at enqueue time. They store a token and dynamically evaluate candidate skills upon dequeue, ensuring newly unlocked skills are immediately eligible for subsequent upgrades during multi-reward surges.
  - Pending Choices Reservation: SkillUpgradeFlow tracks _pendingNewSkillChoicesCount upon enqueueing new skill choices, preventing over-queueing beyond the 3-skill maximum during rapid multi-level surges.
  - In-Memory Deep Copy: ScriptableObject configurations must never be mutated at runtime. Serialized starting stats must be deep-copied in ResetRuntimeState() using DeepCopyUtility.DeepCopy, which leverages ICloneable fast-paths before falling back to JSON serialization.
  - Stat Icon Preservation: Sprite Icon references must survive the deep-copy process. Bypassing the ICloneable pathway into JsonUtility will drop UnityEngine.Object references and cause blank stat icons in the UI.
  - Reflection Discovery & Upgrade Math Invariants:
    - Upgradeable stats intended for skill upgrade selection must be exposed as public properties assignable to IUpgradeableStat on SkillUpgradeableStatsConfig subclasses so GetUpgradeableStatsThatCanBeUpgraded finds them.
    - UpgradeableStat<T>.Upgrade is synchronous and raises OnUpgrade immediately after updating Value.
    - CanBeUpgraded flips to false when reaching MinMaxRange.Max only when ShouldApplyMaxValueLimit() is true (IsSubstractModeOn || !HasUnlimitedMaxValue).
    - HasUnlimitedMaxValue = true disables max-value clamping for non-subtract stats, preventing upgrade starvation; subtract-mode stats (IsSubstractModeOn = true) still apply MinMaxRange.Max as the stopping target and invert the upgrade delta.
    - StatsUnits and rarity overrides (OverrideDefaultRarity, Rarity, Icon) are presentation hints; stat math must not branch on units, rarity, or icon, and gameplay code must read the numeric stat value directly.
  - Derived Turret & Projectile Config Sync: LasergunSkillSO.ResetRuntimeState() and SyncDerivedRuntimeState() must keep _projectileConfig.Damage, _projectileConfig.Range, and _turretConfig.Range synchronized with deep-copied UpgradeableStat values without mutating serialized _startDamage or _startRange fields on disk. Because ProjectileConfigSO runtime properties (Damage, Range, etc.) are mutable on the asset instance during play, they rely on OnEnable() and LasergunSkillSO.ResetRuntimeState() / SyncDerivedRuntimeState() to reset cleanly across runs and tier transitions.
  - Visual Matching: 3D preview models under SkillsVisualPresenter must have GameObject names that exactly match SkillInfoSO.Name.
  - Input Debounce & Prompt Layering: UI click/choice handlers check and assign _lastHandledInputFrame == Time.frameCount inside HandleSkillUpgradeOptionSelected and SelectNewSkillChoice; InvokeUpgradeButton checks _lastHandledInputFrame without assigning it beforehand because _button.onClick.Invoke() fires HandleSkillUpgradeOptionSelected synchronously on the same frame. World-space InputPromptView fallback labels on SkillUpgradePresenter and UpgradeButton share Layer 16 (WorldUI) with their icon images.
  - Presentation-Only Rarity: SkillUpgradeRarity (Common, Rare, UltraRare) is exclusively visual for card borders and labels. Gameplay effects must not scale based on the visual rarity label.
  - Zero-Allocation Saw Hit Tracking: SawBlade must track enemy hit timestamps in a preallocated dictionary and clear stale entries via a pooled/cached list without runtime GC allocations.
  - Bounded Melee Impulse: Saw melee knockback must always clamp between SAW_MIN_KNOCKBACK_DISTANCE (1.2m) and SAW_MAX_KNOCKBACK_DISTANCE (3.5m), and arrival duration must clamp between 0.12s and 0.22s.
  - Minigun Visual & Ballistic Invariants:
    - Persistent telegraph lane indicator (MinigunLaneIndicator.prefab) pairs PlaneBorder (MinigunLane1.mat: _EnableBorder = 1, _EnableFill = 1, _EnableEndCaps = 1, _EnableEndHazard = 1, _EnableGrunge = 1, _EnableGrid = 0 for distressed emissive orange border, outer glow, dark semi-transparent fill with grunge specks, and transverse hazard warning stripe end cap) with PlaneFill (MinigunLane0.mat: shader toggles disabled).
    - Visual tracer bullets travel along the lane at _tracerSpeed (default 70 m/s) and terminate at the precise stopping entity (wall or final pierced enemy).
    - Time-of-flight impact delivery uses preallocated PendingHit[64] queue; zero allocations in UpdatePresentation loop.
    - Targets are verified alive before applying delayed damage; dead targets do not receive damage or consume subsequent shot budgets.
    - Point-blank hits (<0.2m) apply damage and sparks immediately without scheduling delay.
    - Turret disable/hide clears pending hits and particle systems cleanly.
  - Lasergun Invariants:
    - Target acquisition is non-allocating using Physics.OverlapSphereNonAlloc and line-of-sight checks against TerrainLayers.All.
    - Laser shoot audio plays once per turret firing sequence regardless of the number of targets struck.
  - Owned Stats & Current-Value Display Invariants:
    - AppendStatsForDisplay appends runtime stat references in explicit order without resetting configs, clearing the destination, or filtering capped stats. Reaching a cap removes a stat from GetUpgradeableStatsThatCanBeUpgraded without removing its overview row.
    - Supported counts and order: Saw 2 (KnockbackRange, Damage); Minigun 6 (ShotDelay, Range, NumberOfTurrets, BeamWidth, Damage, Piercing); Lasergun 5 (DelayBetweenShoots, NumberOfTurrets, NumberOfTargets, Range, Damage); Landmine 5 (SpawnCooldown, ExplosionRadius, Size, KnockbackRange, Damage).
    - SkillStatValueFormatter formats CurrentValue directly (never calling GetWhatPercentOfValueIsUpgradeValue, which remains specific to upgrade-delta text in SkillUpgradeFlow); Percentage displays raw CurrentValue followed directly by % (1.5 displays as 1.5%), rounded negative zero displays as 0, and missing stats, non-finite values, or unsupported units fail explicitly.
    - SkillsStatsPresenter iterates initialized skills in registry order, refreshes ownership while paused, and freezes values when the death menu opens. It never modifies skill ownership, upgrade math, configs, or gameplay time.

- Ordering or sequencing guarantees:
  - Unity deserialization calls OnAfterDeserialize; FloatUpgradeableStat and IntUpgradeableStat assign serialized backing ranges (_floatMinMaxRange / _intMinMaxRange and _rangeOfPossibleValuesForUpgrade) before invoking base.OnAfterDeserialize(), which seeds Value and CanBeUpgraded.
  - Config OnEnable and SkillsRegistry.Start ResetRuntimeState() prepare deep-copied runtime stats and derived config values before SkillsRegistry.InitializeSkill(Skills[0]) or snapshot restoration runs.
  - SkillsRegistry.Awake discovers child skills before Start resets configs and initializes starting or restored skills.
  - Uninitialized skills chosen from the UI are initialized explicitly by SkillsRegistry.InitializeSkill upon player confirmation, never automatically upon dequeuing the request.
  - SkillsRegistry.OnSkillInitialized fires synchronously from InitializeSkill, ensuring HUD slot assignment occurs before any subsequent reward dequeues.
  - IUpgradeableStat.Upgrade fires OnUpgrade synchronously, running subscribers in subscription order from the same Upgrade call so turrets, activators, and derived projectile/turret configs update immediately.

- Constraints contributors must preserve:
  - Preserve serialized field names in UpgradeableStat<T>, FloatUpgradeableStat, IntUpgradeableStat, ProjectileConfigSO (_startDamage, _startSize, _startSpeed, _startRange, _startMaxPiercing, DisapearingDuration), TurretConfigSO, and skill config assets unless an ADR-004 asset migration is explicitly approved.
  - Preserve inspector-assigned references on prefabs (SkillInfoSO, configs, child turrets, blades, VFX players, audio players).
  - Treat changes to stat ranges, units, subtract mode, cooldowns, damage, range, projectile stats, target counts, and spawn cadence as player-facing balance changes.
  - Do not add new stat types, units, or upgrade range metadata changes without verifying SkillUpgradeRarityCalculator, SkillStatValueFormatter, and SkillUpgradeFlow / SkillUpgradeButton UI behavior.
  - Keep stat classes focused on updating values and notifying consumers; do not hide gameplay side effects inside UpgradeableStat<T>.
  - Do not reintroduce the retired generic Projectile MonoBehaviour or prefab references on Turret<ConfigSO> unless a new pooled physical player projectile weapon is explicitly designed and approved.
  - Keep DI dependencies explicit through Reflex; avoid introducing singletons, static service state, or FindAnyObjectByType searches.
  - Do not edit .prefab, .unity, .asset, or .meta files directly unless explicitly requested and safe to review as text under ADR-004.

## Extension Points

- Safe extension areas:
  - Adding a new player skill:
    1. Create a concrete skill class inheriting UpgradeableSkill<TConfig> under Assets/Scripts/Skills/PlayerSkills/.
    2. Create a configuration ScriptableObject inheriting SkillUpgradeableStatsConfig under Assets/ScriptableObjects/Skills/.
    3. Implement ResetRuntimeState() and AppendStatsForDisplay(List<NameUpgradableStatPair>) (and SyncDerivedRuntimeState() if sub-configs require derived synchronization) on the config.
    4. Create a SkillInfoSO asset with UI name, description, and 2D Sprite Icon.
    5. Add the skill component as a direct child under the player car's Skills GameObject.
    6. Add matching 3D preview visual models with identical names under both primary and secondary visual arrays in SkillsVisualPresenter.
  - Adding upgradeable stats to an existing skill:
    1. Add serialized FloatUpgradeableStat or IntUpgradeableStat fields to the skill's config ScriptableObject.
    2. In ResetRuntimeState(), deep-copy each field via DeepCopyUtility.DeepCopy.
    3. Expose each copied stat as a public property implementing IUpgradeableStat so reflection in SkillUpgradeableStatsConfig discovers it.
    4. Add each stat to AppendStatsForDisplay(destination).
    5. Subscribe to OnUpgrade in the concrete skill or config (and sync inside SyncDerivedRuntimeState()) to apply changes to gameplay values or derived configs.
  - Adding a new stat value type or display unit:
    - Derive a concrete non-generic serializable wrapper from UpgradeableStat<T> (with T : struct, IComparable<T>, IConvertible) and extend ValueRange<T>.GetRandomValueInRange if random upgrade rolling is required.
    - Add a new display unit in Assets/Scripts/Skills/StatsUnits.cs only after reviewing both SkillStatValueFormatter and SkillUpgradeFlow percent-delta formatting.
  - Adding a future pooled physical projectile weapon:
    - Design a dedicated pooled projectile component implementing IPoolable and IInitializableWithScriptableConfig<TConfig> under the owning skill folder (similar to MortarShellPool / RailgunOrbPool in the Tower Boss system), rather than reviving the retired legacy Projectile MonoBehaviour.
  - Custom stat icons and rarity overrides:
    - Assign Icon in the Inspector or via SetIcon(Sprite icon).
    - Set OverrideDefaultRarity = true and select the desired Rarity on the stat instance in the Unity Inspector when upgrade range position does not communicate the upgrade's actual impact.
  - Expanding active skills capacity:
    - Update SkillConstants.MAX_ACTIVE_SKILLS and wire additional slot frames/images in PlayerSkillsHUDPresenter, SkillsStatsPresenter, and UI layouts.

- Required dependencies and contracts:
  - New skill configs must inherit SkillUpgradeableStatsConfig and implement ResetRuntimeState() and AppendStatsForDisplay(List<NameUpgradableStatPair>).
  - Upgradeable stat value type T must be a struct implementing IComparable<T> and IConvertible; random upgrade values currently support only float and int. Min/max and upgrade ranges must be assigned for stats that should upgrade, and public stat properties must remain accessible to reflection.
  - New child activatable items must implement IInitializableWithScriptableConfig<T> and correctly maintain IsInitialized().
  - New skill visuals must match SkillInfoSO.Name exactly.

- Testing implications:
  - Targeted compilation check:
    dotnet build CarSurvivors.Runtime.csproj -p:BuildProjectReferences=false
    dotnet build CarSurvivors.Editor.Tests.csproj -p:BuildProjectReferences=false
    dotnet build CarSurvivors.PlayMode.Tests.csproj -p:BuildProjectReferences=false
  - Existing unit and integration coverage under the test execution policy in AGENTS.md
    - Assets/Scripts/Editor/Tests/UpgradeableStatTests.cs validates UpgradeableStat<T> cloning, clamping, subtract mode, unlimited max, int conversion, GetWhatPercentOfValueIsUpgradeValue, OnUpgrade events, and RestoreRuntimeState carryover.
    - Assets/Scripts/Editor/Tests/SkillConfigRuntimeTests.cs validates DeepCopyUtility stat cloning, AppendStatsForDisplay, SyncDerivedRuntimeState (including Lasergun ProjectileConfigSO / TurretConfigSO range and damage sync), VFXPlayer simulationSpeed duration scaling, and scaled-time cadence timers in LasergunSkill and LandmineSkill.
    - Assets/Scripts/Editor/Tests/SkillUpgradeFlowTests.cs validates JIT reward queueing, pending slot reservation, fallback to stat upgrades, AlwaysUseMinValueForUpgrade consistency, and SkillUpgradeRarityCalculator boundaries.
    - Assets/Scripts/Editor/Tests/SkillsTierCarryoverTests.cs validates multi-tier skill and stat snapshot/restore across RunSessionService and SkillsRegistry.
    - Assets/Scripts/Editor/Tests/SkillsCoreInfrastructureTests.cs validates SkillsRegistry child discovery, startup reset/fallback, InitializeSkill counts/events, ItemsWithScriptableConfigsActivator, UpgradeableSkill null-config warnings, SkillCrate single-collection trigger guard, and StatsUnitsExtensions.
    - Assets/Scripts/Editor/Tests/MinigunCombatTests.cs validates MinigunShotResolver geometry/terrain/piercing/deduplication rules, MinigunTurret reference validation, cosine sweep, per-hit immediate (<0.2m) vs delayed tracer impact delivery, and MinigunSkill AdvanceVolleyTimer cadence.
    - Assets/Scripts/Editor/Tests/SawAndLandmineCombatTests.cs validates SawSkill/SawBlade ProcessEnemyCollisionAtTime cooldowns, positional damage forwarding, linear knockback duration/distance mapping, StepFrame spin ramping and stale-hit purging, and Landmine trigger filtering, AoE damage/knockback, and EditMode/PlayMode destruction.
    - Assets/Scripts/Editor/Tests/LasergunTurretTests.cs validates LasergunTurret target capacity clamping, LineRenderer scaling, distance sorting, TerrainLayers.All line-of-sight filtering, rotation threshold gating, and OnDisable cleanup.
    - Assets/Scripts/Editor/Tests/SkillsUITests.cs validates SkillStatValueFormatter, PlayerSkillsHUDPresenter, SkillsVisualPresenter, SkillStatRowView, SkillStatsGroupView, SkillsStatsPresenter pause live-refresh vs death freeze, SkillUpgradeButton, and SkillUpgradePresenter modal flows.
    - Assets/Scripts/Editor/Tests/SkillAssetsIntegrityTests.cs validates Player.prefab SkillsRegistry hierarchy and authored skill/UI prefabs.
    - Assets/Scripts/Editor/Tests/DroneCombatAndTargetingTests.cs covers drone coordination, flight and firing, and tier restoration for the five stats.
    - Assets/Tests/PlayMode/EnemiesAndCombatPlayModeTests.cs validates live PlayMode physics/frame integration for SawBlade enter/stay cooldowns, Landmine OverlapSphere detonation and VFX completion, and MinigunSkill volley and piercing tracer flight.
  - Play-mode verification:
    - Verify initial starting skill activates and displays in HUD slot 1 with punch animation.
    - Collect skill crates and verify stat upgrade popup displays 3 options with correct stat icons and rarity borders.
    - Test hotkeys 1, 2, 3 and verify input debounce prevents double-skips.
    - Reach level 4 (or next configured interval) and verify 2-choice new skill card appears with dual 3D preview renderers.
    - Verify selecting a 2nd and 3rd skill populates HUD slots 2 and 3.
    - Once 3 active skills are acquired, verify subsequent level-up rewards only offer stat upgrades.
    - Max out stats on active skills (including unlimited-max and subtract-mode stats) and verify exhausted limited stats drop from upgrade options while remaining visible in owned-stats overview, and exhausted skills are skipped without freezing gameplay.
    - Ram into dense swarms with Saw equipped and verify steady periodic damage cadence on both enter and stay without FPS drops or GC allocations.
    - Fire Minigun and verify holographic lane indicator displays distressed emissive orange borders with outer glow, dark semi-transparent fill, and a transverse diagonal hazard stripe end cap at the range limit, visual tracer bullets stream at 70 m/s along the lane, and impact sparks trigger on enemy contact or wall collision with zero strobe flash.
    - Open pause menu and death screen to verify owned skill stats panel populates up to 3 columns with correct icons and unit formatting, and verify runtime stat/config state resets cleanly on scene/domain reload.

## Integration Notes

- Upstream dependencies:
  - Reflex DI Container provides IPlayerManager, IPlayerLevelPresenter, ICollectibleDropNotifier, ISkillUpgradeFlow, ISkillsVisualPresenter, and IGameSceneLoader.
  - PlayerManager provides access to ISkillsRegistry and ICarController.
  - ValueRange<T> supplies min/max bounds and random upgrade range rolling for UpgradeableStat<T>.
  - DeepCopyUtility provides in-memory cloning for all upgradeable stats.
  - EntityLayers and TerrainLayers gate collision detection, targeting queries, minigun sweeps, and landmine placement.

- Downstream consumers:
  - SkillUpgradePresenter consumes ISkillUpgradeFlow, ISkillsRegistry, ISkillsVisualPresenter, and IUpgradeableStat (icons, rarity overrides, upgrade actions).
  - PlayerSkillsHUDPresenter consumes ISkillsRegistry.OnSkillInitialized.
  - SkillsStatsPresenter consumes ISkillsRegistry, SkillUpgradeableStatsConfig.AppendStatsForDisplay, SkillStatValueFormatter, and IUpgradeableStat.OnUpgrade.
  - LasergunTurret consumes TurretConfigSO and its synced ProjectileConfigSO.Damage / Range when firing beam attacks.
  - SawBlade, MinigunTurret, LasergunTurret, and Landmine interact with IDamageable, IPositionalDamageable, IKnockable, and IVFXPlayer.
  - EnemyMovementController receives knockback requests from SawBlade and Landmine, clamping knockback coordinates against world grid boundaries with safety padding.

- Cross-system coupling risks:
  - Skill progression depends on events from LevelSystem (level rewards) and CollectiblesSystem (crates).
  - Reflection in SkillUpgradeableStatsConfig.GetUpgradeableStatsThatCanBeUpgraded couples upgrade availability to public IUpgradeableStat property shape, while UI button text generation converts PascalCase property names via statName.PascalCaseToWords().
  - SkillUpgradeRarityCalculator depends on UpgradeRangeMin, UpgradeRangeMax, AlwaysUseMinValueForUpgrade, IsIntegerUpgradeRange, and optional stat-level overrides.
  - Changing StatsUnits display strings or SkillStatValueFormatter / GetWhatPercentOfValueIsUpgradeValue directly alters player-facing upgrade and overview text.
  - ProjectileConfigSO runtime properties (Damage, Range, etc.) and TurretConfigSO.Range are mutable on the asset instance during play and rely on OnEnable() and LasergunSkillSO.ResetRuntimeState() / SyncDerivedRuntimeState() to reset cleanly at run start and tier transitions; mutating a shared config instance affects all consumers referencing that asset.
  - Dual-station preview rendering couples SkillsVisualPresenter with specific camera clear flags, solid background colors, and render texture wiring.
  - Holographic indicator shader and materials (MinigunLane0, MinigunLane1) require exact keyword and toggle alignments on MinigunLaneIndicator.prefab to maintain the lane indicator aesthetic without visual artifacting.

## Known Risks and Open Questions

- Known limitations:
  - Preserved spelling errors exist in public and serialized contracts: IsSubstractModeOn (IUpgradeableStat / UpgradeableStat<T>) and DisapearingDuration (ProjectileConfigSO).
  - FloatUpgradeableStat and IntUpgradeableStat constructors include an unused maxValue parameter in two constructor overloads.
  - ProjectileConfigSO still serializes legacy unused fields (DisapearingDuration, _startSize, _startSpeed, _startRange, _startMaxPiercing) and Assets/ScriptableObjects/Skills/PlayerSkills/MinigunSkill/MinigunProjectileConfig.asset remains on disk pending an ADR-004 Phase 2 asset cleanup decision.
  - UI percentage upgrade-delta text uses GetWhatPercentOfValueIsUpgradeValue while owned-stats overview displays raw CurrentValue with % via SkillStatValueFormatter; behavior should be verified before changing GetWhatPercentOfValueIsUpgradeValue.
  - Saw blade count upgrade is intentionally retired. SawSkill initializes the authored blade; its supported runtime stats are KnockbackRange and Damage.
  - Starting skill selection relies on direct child hierarchy order (Skills[0]) when no carryover snapshot is active rather than an explicit designer-selected loadout property.
  - LasergunTurret dynamically instantiates additional LineRenderer components at runtime if NumberOfTargets exceeds the initial capacity, cloning from _laserLineRenderer.

- Open design questions:
  - Should the starting skill be configurable via player selection in the main menu or car loadout settings?
  - Should the active skill cap (currently 3) be expandable through meta-progression, car chassis passives, or power-up items?
  - Should crate pickups occasionally offer new skill choices, or remain strictly stat upgrades?
  - Should runtime stat state live in a dedicated run-state service rather than ScriptableObject ResetRuntimeState() copies, and should preserved naming typos (IsSubstractModeOn, DisapearingDuration) be migrated alongside an ADR-004 asset update?

- Suggested follow-up tasks:
  - If Phase 2 asset cleanup is approved under ADR-004, trim unused serialized properties on ProjectileConfigSO and remove the unreferenced MinigunProjectileConfig.asset.
  - Review ValueRange<T>.GetRandomValueInRange before adding any new concrete UpgradeableStat<T> types.
  - Pre-allocate or pool extra LineRenderer instances in LasergunTurret to avoid dynamic runtime component instantiation during target-count upgrades.
  - Keep new supported stats in each config's explicit AppendStatsForDisplay enumeration and review the UI group row capacity before expanding stats.
