# Enemies System Documentation

## Purpose

Use this guide for regular melee and barrel enemies, including movement, target selection, damage, death presentation, pool reset, and off-chunk relocation. The wave system owns spawn pacing and cell allocation. The collectibles system owns drop pickup and reward dispatch. Boss encounter details are in the Golem and Tower guides.

## Reading Map

- Primary code locations:
  - Assets/Scripts/Enemies/Base/Enemy.cs
  - Assets/Scripts/Enemies/Base/EnemyTierShineController.cs
  - Assets/Scripts/Enemies/Base/EnemyMovementController.cs
  - Assets/Scripts/Enemies/Base/EnemyAttackController.cs
  - Assets/Scripts/Enemies/Base/EnemyDeathHandler.cs
  - Assets/Scripts/Enemies/Base/EnemyAnimator.cs
  - Assets/Scripts/Enemies/Base/EnemyCollisionsController.cs
  - Assets/Scripts/Enemies/Base/EnemiesOutsidePlayerChunkTeleporter.cs
  - Assets/Scripts/Enemies/Base/IAttackAnimationPlayer.cs
  - Assets/Scripts/Enemies/Base/IMovementController.cs
  - Assets/Scripts/Enemies/Barrel/BarrelEnemyExplosionController.cs
  - Assets/Scripts/Enemies/Barrel/BarrelEnemyDeathHandler.cs
  - Assets/Scripts/Enemies/Barrel/BarrelEnemyAttackFeedback.cs
  - Assets/Scripts/Enemies/Barrel/Constants/BarrelEnemyConstants.cs
  - Assets/Scripts/Enemies/Barrel/Constants/BarrelFeedbackShaderConstants.cs
  - Assets/Scripts/Enemies/EnemyDropHandler.cs
  - Assets/Scripts/Enemies/CollectibleDropNotifier.cs
  - Assets/Scripts/Enemies/DropAnimationConfiguration.cs
  - Assets/Scripts/Enemies/Constants/EnemyMovementConstants.cs
  - Assets/Scripts/Enemies/Constants/EnemyCombatConstants.cs
  - Assets/Scripts/Enemies/Constants/EnemyAnimationConstants.cs
  - Assets/Scripts/Enemies/Constants/EnemyVisualConstants.cs
  - Assets/Scripts/Enemies/Bosses/BossEncounterService.cs
  - Assets/Scripts/Enemies/Bosses/Constants/BossEncounterConstants.cs
  - Assets/Scripts/Spawners/Enemies/EnemiesSpawner.cs
  - Assets/Scripts/Spawners/Enemies/GameplayActiveEnemiesProvider.cs
  - Assets/Scripts/Spawners/Enemies/Elites/EliteEnemySpawner.cs
  - Assets/Scripts/Spawners/Enemies/EnemiesSpawnChanceRedistributionSystem.cs
  - Assets/Scripts/Spawners/Enemies/EnemySpawnInfo.cs
  - Assets/Scripts/ReflexDI/ReflexPrefabInstantiator.cs
  - Assets/Scripts/Editor/Tests/TierConfigDrivenEnemySpawningTests.cs
  - Assets/Scripts/Editor/Tests/EnemyCoreAndDeathTests.cs
  - Assets/Scripts/Editor/Tests/EnemyMovementControllerTests.cs
  - Assets/Scripts/Editor/Tests/EnemyCombatAndAnimatorTests.cs
  - Assets/Scripts/Editor/Tests/EnemyDroneAggroTests.cs
  - Assets/Scripts/Editor/Tests/BarrelEnemyTests.cs
  - Assets/Scripts/Editor/Tests/EnemyDropsAndCollectibleNotifierTests.cs
  - Assets/Scripts/Editor/Tests/BossEncounterServiceTests.cs
  - Assets/Scripts/Editor/Tests/EnemiesSpawnerStandardWaveTests.cs
  - Assets/Scripts/Editor/Tests/EnemiesSpawnChanceRedistributionTests.cs
  - Assets/Scripts/Editor/Tests/EnemiesOutsidePlayerChunkTeleporterTests.cs
  - Assets/Scripts/Editor/Tests/SwarmSystemIntegrationTests.cs
  - Assets/Tests/PlayMode/EnemiesAndCombatPlayModeTests.cs
  - Assets/Tests/PlayMode/SwarmPlayModeTests.cs
- Designer-authored data:
  - Assets/ScriptableObjects/Enemy/EnemyConfigSO.cs
  - Assets/ScriptableObjects/Enemy/EliteSpawnConfig.asset
  - Assets/ScriptableObjects/Enemy/Basic/Tier2/CrawlingZombie3Config_Tier2.asset
  - Assets/ScriptableObjects/Enemy/Basic/Tier2/StandingZombie3Config_Tier2.asset
  - Assets/ScriptableObjects/Enemy/Basic/Tier2/StandingZombie4Config_Tier2.asset
  - Assets/ScriptableObjects/Enemy/Basic/Tier2/BarrelEnemyConfig_Tier2.asset
  - Assets/ScriptableObjects/Enemy/Basic/Tier3/CrawlingZombie3Config_Tier3.asset
  - Assets/ScriptableObjects/Enemy/Basic/Tier3/StandingZombie3Config_Tier3.asset
  - Assets/ScriptableObjects/Enemy/Basic/Tier3/StandingZombie4Config_Tier3.asset
  - Assets/ScriptableObjects/Enemy/Basic/Tier3/BarrelEnemyConfig_Tier3.asset
  - Assets/Textures/Enemies/EliteCrownPlaceholder.png
  - Assets/ScriptableObjects/Enemy/Basic/Barrel/BarrelExplosionConfigSO.cs
  - Assets/ScriptableObjects/GameFlow/GameLoopProgressionConfig.asset
  - Assets/Shaders/EnemySurface.shader
  - Assets/Materials/Colors/DefaultColors/
  - Assets/Materials/Colors/Enemies/
  - Assets/Scripts/Enemies/DropAnimationConfiguration.cs
  - Standard Enemy prefabs configured with Enemy, EnemyTierShineController, EnemyMovementController, EnemyAttackController, EnemyDeathHandler, EnemyDropHandler, EnemyAnimator, EnemyCollisionsController, FlowFieldMovementController, Health, Collider, Rigidbody, Audio, and VFX (no GameObjectSelfInjector)
  - Barrel Enemy prefabs configured with Enemy, EnemyTierShineController, EnemyMovementController, EnemyCollisionsController, BarrelEnemyExplosionController, BarrelEnemyDeathHandler, BarrelEnemyAttackFeedback, CircularTelegraphIndicator, EnemyAnimator, Health, BoxCollider, Rigidbody, Audio, and VFX (no GameObjectSelfInjector)
- Related systems:
  - Wave orchestration: Assets/Scripts/Waves/WaveManager.cs
  - Swarm events: Assets/Scripts/Spawners/Swarm/SwarmSpawner.cs
  - Boss systems: Assets/Scripts/Enemies/Bosses/Golem/ (documented in .agents/context/game-systems/golem-boss-system.md) and Assets/Scripts/Enemies/Bosses/Towers/ (documented in .agents/context/game-systems/tower-boss-system.md)
  - Grid and off-camera cells: Assets/Scripts/Navigation/GridSystem/
  - Flow-field navigation: Assets/Scripts/Navigation/FlowFieldSystem/
  - Health and damage: Assets/Scripts/HealthSystem/
  - Status effects and knockback: Assets/Scripts/StatusEffects/
  - Damage numbers: Assets/Scripts/DamageNumbers/
  - Telegraph indicators: Assets/Scripts/Indicators/
  - Visual effects and explosion VFX: Assets/Scripts/VFX/
  - Experience particles: Assets/Scripts/LevelSystem/Exp/
  - Collectible items: Assets/Scripts/Skills/ObjectsImpactingSkills/
  - DI registration: Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs
- Related docs:
  - .agents/context/game-systems/enemy-spawning-and-waves-system.md
  - .agents/context/game-systems/tower-boss-system.md
  - .agents/context/game-systems/golem-boss-system.md
  - .agents/context/game-systems/navigation-system.md
  - .agents/context/game-systems/spawners-and-pooling-system.md
  - .agents/context/game-systems/health-system.md
  - .agents/context/game-systems/collectibles-system.md
  - .agents/context/game-systems/power-ups-system.md
  - .agents/context/game-systems/di-and-game-flow-system.md
  - .agents/context/game-systems/dev-console-system.md
  - .agents/context/project-coding-standards.md
- Related agents or instructions:
  - .agents/skills/document-system/SKILL.md
  - .agents/skills/architecture-review/SKILL.md
  - .agents/skills/check-optimalization/SKILL.md
  - .agents/skills/di-integration/SKILL.md

## Architecture and Data Flow

- Core components:
  - Enemy: Aggregate root component for enemy GameObjects. Implements IHealthy, IDamageable, IKnockable, and IPoolable. Injects IInWorldSpaceSpawner<DamageNumbersSpawner, DamageNubmersSpawnerConfig> and ITimeFreezeState via Reflex (pre-activation via ReflexPrefabInstantiator). Caches root _collider = GetComponent<Collider>() and serialized _config into _baseConfig in Awake() (or overrides both _baseConfig and _config via SetBaseConfig(EnemyConfigSO) before activation when EnemiesSpawner applies an EnemySpawnInfo.ConfigOverride). Exposes ApplyRuntimeConfig(EnemyConfigSO) and ApplyTierShine(bool) to synchronize Health.MaxHealth, EnemyAnimator, and _tierShineController with Config.IsShiny in Awake(), OnGet(), and runtime config switches, and restores _baseConfig in OnRelease() if a temporary runtime config override was applied. Owns Swarm spawn materialization state (IsMaterializing, MaterializationToken, BeginMaterialization(float), SetMaterializationDuration(float), CompleteMaterialization(), scaled-time Update() shader progress driver, and ResetMaterializationState() on OnGet/OnRelease/OnDisable): while IsMaterializing is true, root _collider is disabled and TakeDamage, TakeFullHpDamage, and ApplyKnockBack return early. When active and alive (Health.IsAlive()), TakeDamage emits floating damage numbers in a hemisphere pattern, decrements health, and triggers blood VFX if still alive; ApplyKnockBack delegates to EnemyMovementController when neither IsFrozen nor IsMaterializing; and OnCanBeReleased fires when death sequences finish.
  - EnemyTierShineController: [ExecuteAlways] visual component attached to the root of all basic enemy prefabs (CrawlingZombie.prefab, StandingZombie.prefab, BarrelEnemy.prefab) with explicit serialized _targetRenderers (pointing to the body SkinnedMeshRenderer without runtime hierarchy fallback searches, per ADR-005), _isShineEnabled (default false), and _fallbackMaterializeHeight (default 1.6f). Tracks _hasAppliedShine and _hasAppliedMaterialize so that when neither shine nor materialization is active or dirty, RefreshPropertyBlocks() returns immediately with zero MaterialPropertyBlock allocations or writes (keeping standard wave enemies 100% SRP-Batcher compatible on the shared DefaultColors and Colors/Enemies materials using Custom/EnemySurface). When _isShineEnabled is true (driven by EnemyConfigSO.IsShiny on Tier 2 configs), writes EnemyVisualConstants.SHINE_ENABLED_PROPERTY_ID (_ShineEnabled = 1f) per compatible material slot via GetPropertyBlock/SetPropertyBlock. During Swarm spawn materialization (BeginMaterialization, SetMaterializeProgress, EndMaterialization), computes world-space vertical bounds across _targetRenderers (expanded by MATERIALIZE_BOUNDS_MARGIN = 0.05f, falling back to transform.position.y and _fallbackMaterializeHeight when bounds are degenerate) and updates _MaterializeEnabled, _MaterializeProgress, _MaterializeMinY, and _MaterializeHeight on Custom/EnemySurface while preserving _ShineEnabled and BarrelEnemyAttackFeedback overrides.
  - EnemyMovementController: Implements IMovementController. Coordinates flow-field locomotion, speed multipliers, grounding, gravity, obstacle-checked knockback, and post-knockback grid recovery. While _enemy.IsMaterializing is true, FixedUpdate zeroes velocity, MoveToPositionInTimeIgnoringSpeed returns early, and CanBeTeleported returns false. Ground probes ignore triggers (1.5m origin, 3.5m range, 20 snap speed); ungrounded enemies accumulate gravity, suppress horizontal pursuit after falling 1m below last ground, and die below Y = -10. Active knockback interpolates XZ without a world clamp while gravity owns Y, then sets _needsKnockbackRecovery = true on completion. During recovery, CanBeTeleported stays false; ungrounded enemies zero horizontal velocity and keep falling without steering toward shore, while grounded enemies in impassable cells search GridDirection.CardinalDirections up to KNOCKBACK_RECOVERY_MAX_CELLS (3) along the same row/column (no corner turns) for the nearest walkable cell with clear Impassable sphere/SphereCast clearance and continuous GroundSupportQuery support (max step height KNOCKBACK_RECOVERY_MAX_GROUND_HEIGHT_CHANGE = 0.5f), exiting recovery immediately upon reaching a walkable cell or clearing recovery if no unobstructed exit exists. Recovery state clears on OnDisable, new knockback, ResetAfterRelocation, and StopMovement. CanBeTeleported also enforces the 3.0s unfrozen teleport grace period.
  - EnemyCollisionsController: Polls Physics.OverlapSphereNonAlloc against EntityLayers.PlayerAndAllies (default radius 1.0 m, every 0.05 s) with trigger queries enabled. It skips materializing enemies, filters its own triggers, and reports contacts through OnCollisionWithPlayer.
  - EnemyAttackController: Owns the current melee target. CanAttackTarget validates player or assigned-drone eligibility, reach, facing arc, and terrain visibility at attack start and the animation hit frame.
  - EnemyAnimator: Implements IAttackAnimationPlayer. Sets Animator parameters (Speed, IsOnGround, IsMovingByCrawling, Attack). Toggles layer weights between walking layer (0) and crawling layer (1) based on Config.IsMovingByCrawling. Bridges animation events into OnAttackAnimationStart, OnAttackHitFrame, and OnAttackAnimationEnd. Periodically synchronizes attack animation state (every 0.05s), automatically calling OnAttackAnimationEnd if transition state enters falling or if duration exceeds MAX_ATTACK_ANIMATION_DURATION (3.5s) in Enemy.UnfrozenTime.
  - BarrelEnemyExplosionController: Owns Inactive, Approaching, Priming, Canceling, Detonating, and Dying states. Eligible priming contacts are the player body and targetable aggro drone hurtbox. OnAttackHitFrame latches HasDetonated = true and immediately calls _enemy.SuppressCollectibleDrops() before applying deduplicated player/drone damage or TakeFullHpDamage(), suppressing collectibles on both standard and elite self-detonations while preserving ExpForKill payout. OnDisable guards _warning != null because a detached warning root can be destroyed before its barrel during scene unload.
  - BarrelEnemyAttackFeedback: Coordinates telegraph feedback during priming on barrel enemies. Drives an infinite DOPunchRotation loop on a dedicated visual pivot (_visualPivot). Collects model renderers and builds MaterialPropertyBlock bindings for _BaseColor / _Color and _EmissionColor. Samples Animator normalized time up to _hitNormalizedTime, advancing a DOTween sequence to lerp colors towards warning tints. Fully resets rotation and restores original colors when cancelled or disabled.
  - BarrelEnemyDeathHandler: Implements INeedToCompleteBeforeDisable. Manages death and detonation presentation for barrel enemies (spawning EXP particles even on self-detonation, deferring synchronous completions to LateUpdate past health dispatch, guarding _warning != null in OnDisable during scene unload, and enforcing _presentationTimeout = 5.0s watchdog).
  - EnemyDeathHandler: Standard enemy death handler implementing INeedToCompleteBeforeDisable. Validates _presentationTimeout (default 5.0s) fail-fast in Awake(), dynamically counts non-null VFX/audio listeners in OnEnable, and tracks _isDispatchingDeathPresentation around Health_OnNoHealth so synchronous effect completions defer Complete() to LateUpdate rather than resetting Enemy.EliteDropEntries during Health.OnNoHealth dispatch.
  - EnemyDropHandler: Subscribes to Health.OnNoHealth. Returns early if _enemy.AreCollectibleDropsSuppressed is true (for example self-detonating barrels) or ICollectibleDropSuppressor.AreDropsSuppressed is true (for example Nuke). Uses _enemy.EliteDropEntries exclusively when set (never merging with prefab _dropEntries), fails fast if _animationConfig or _gridManager is null, skips invalid/zero-chance entries, rolls independent chances, resolves walkable scatter targets via the 5-tier grid search, and delegates to ICollectibleDropNotifier.SpawnCollectible.
  - CollectibleDropNotifier: Implements ICollectibleDropNotifier and ICollectibleDropSuppressor. Validates non-null prefab (ArgumentNullException), manages ObjectPool<GameObject> instances per collectible item prefab, kills competing ScaleToAnimationOnEnable tweens via go.transform.DOKill() on checkout, animates drops with a target-bound DOTween Sequence (.SetTarget(go.transform)) combining DOScale (Ease.OutBack) and DOJump to the resolved target position, and listens to ICollectible.OnCollected and IPoolable.OnCanBeReleased to remove _instancePoolMap tracking and recycle items back into their pools.
  - EnemiesOutsidePlayerChunkTeleporter: Every two seconds, computes exact GridPlayerChunk XZ bounds from corner cells (Cells[0, 0] and Cells[Width - 1, Height - 1] expanded by CellSize * 0.5f, aborting safely if playerChunk is invalid or corner cells are null) and selects active, living, movable enemies outside those XZ bounds whose CanBeTeleported passes (respecting the 3.0s unfrozen post-spawn/post-relocation grace window and skipping materializing enemies). It rechecks eligibility before committing, validates supported hidden placements, and calls ResetAfterRelocation() after assignment (clearing movement state and starting a fresh 3.0s grace period). Knockback/falling enemies retain their trajectory and gravity; there is no below-chunk rescue.
  - EnemiesSpawner owns the live enemy registry and one pool per runtime enemy entry. Its IEnemyWaveSpawner and ISwarmEnemySpawner contracts feed the same checkout path. A materializing enemy is already counted and active in the hierarchy, with combat gated. Use the wave and pooling guides for placement, reservation and release contracts.
  - EnemiesSpawnChanceRedistributionSystem: Gradually decrements spawn chance of lower-tier enemies after spawn batches and redistributes probability geometrically across higher-tier enemies whose threshold flags are unlocked, operating strictly on cloned runtime EnemySpawnInfo instances. Supports difficulty scalars from external game events via IncreaseSpawnChanceRedistributionFactor.
  - BossEncounterService: Implements IBossEncounterService. Tracks tower landmarks and GolemStatue (RegisterGolemStatue, UnregisterGolemStatue), counts defeated towers against required threshold (default 2, ignoring null tower references in NotifyTowerDefeated) and emits OnTowerDefeated(DefeatedTowersCount, RequiredTowersCount) to unlock GolemStatue for player-triggered Golem awakening, binds boss health to IBossHUDPresenter, suppresses standard swarms via ISwarmFreezer, applies tier boss config overrides from IRunSessionService, and instantiates ground-snapped NextStagePortal instances via ReflexPrefabInstantiator upon Golem defeat.

- Key interfaces:
  - IHealthy, IDamageable, IKnockable: Health management, damage reception, and knockback handling.
  - IPoolable: Pool lifecycle contracts (OnGet, ReturnToPool, OnRelease, OnCanBeReleased).
  - INeedToCompleteBeforeDisable: Contract delaying pool release until death presentation finishes (OnCompleted).
  - IMovementController: Locomotion, knockback, grounding, CanBeTeleported, ResetAfterRelocation, and SetMovementSpeedMultiplier(float multiplier). Concrete EnemyMovementController also owns pursuit suppression and movement stops.
  - IAttackAnimationPlayer: Animation event forwarding (OnAttackAnimationStart, OnAttackHitFrame, OnAttackAnimationEnd).
  - ICollisionsController: Contact detection interface emitting OnCollisionWithPlayer.
  - ICollectibleDropNotifier: Collectible item spawning with jump/scale animation and collection notification.
  - IOnRandomGridPosSpawner<EnemiesSpawner>: Wave spawner contract for batch enemy spawning.
  - ISwarmEnemySpawner: Swarm spawner contract for spawning specific enemy configurations.
  - IEnemySpawnDifficultyController: Interface for modifying dynamic spawn difficulty scalars.
  - IBossEncounterService: Boss encounter tracking, tower counting, HUD coupling, and Golem lifecycle orchestration.

- Centralized Constants:
  - EnemyMovementConstants:
    - GROUND_CHECK_ORIGIN_Y = 1.5f (raycast start height above root)
    - GROUND_CHECK_DISTANCE = 3.5f (maximum raycast distance for ground detection)
    - GROUND_SNAP_LERP_SPEED = 20.0f (vertical lerp rate to ground surface)
    - FALL_GRAVITY = 25.0f (acceleration applied during falling)
    - FALL_DEATH_Y_THRESHOLD = -10.0f (lethal void Y coordinate)
    - FALL_SUPPRESSION_Y_OFFSET = 1.0f (downward distance before horizontal movement is suppressed)
    - MOVING_TO_POSITION_ACCURACY = 0.02f (position arrival tolerance)
    - OBSTACLE_CHECK_RADIUS = 0.4f (sphere cast radius for impassable obstacles)
    - OBSTACLE_SAFETY_BUFFER = 0.1f (offset subtracted from obstacle hit distance)
    - KNOCKBACK_RECOVERY_MAX_CELLS = 3 (cardinal cell search radius for post-knockback grid recovery)
    - KNOCKBACK_RECOVERY_MAX_GROUND_HEIGHT_CHANGE = 0.5f (maximum ground Y delta between consecutive recovery support samples)
    - DEFAULT_ACCELERATION_SPEED_MULTIPLIER = 4.0f (multiplier used when Config.Acceleration <= 0)
    - MIN_VELOCITY_FOR_ROTATION_SQR = 0.001f (minimum squared velocity before updating facing rotation)
    - WORLD_BOUNDARY_SAFETY_PADDING = 0.5f (margin inside world grid boundaries)
    - POST_RELOCATION_TELEPORT_GRACE_SECONDS = 3.0f (unfrozen seconds after `OnEnable` spawn/activation or `ResetAfterRelocation` relocation during which `CanBeTeleported` stays false)
  - EnemyCombatConstants:
    - ARC_DEBUG_SEGMENTS = 16 (gizmo circle segments for attack arc)
    - CIRCLE_DEBUG_SEGMENTS = 16 (gizmo circle segments for collision check radius)
  - EnemyAnimationConstants:
    - ANIM_PARAM_SPEED = "Speed"
    - ANIM_PARAM_IS_ON_GROUND = "IsOnGround"
    - ANIM_PARAM_IS_MOVING_BY_CRAWLING = "IsMovingByCrawling"
    - ANIM_TRIGGER_ATTACK = "Attack"
    - ANIM_STATE_ZOMBIE_ATTACK_STANDING = "Zombie Attack Standing"
    - ANIM_STATE_ZOMBIE_BITING_CRAWLING = "Zombie Biting Crawling"
    - ANIM_STATE_ATTACK = "Attack"
    - ANIM_STATE_FALLING = "Falling"
    - ANIM_STATE_FALL_OVER = "FallOver"
    - MAX_ATTACK_ANIMATION_DURATION = 3.5f (failsafe watchdog duration for attack animations)
  - BarrelEnemyConstants:
    - INITIAL_ANIMATOR_STATE = "StandingLayer.Idle"
    - DEATH_AUDIO = "Death"
    - ATTACK_HIT_EVENT = "Call_OnAttackHitFrame"
    - DISK_CONTACT_TOLERANCE = 0.0001f
  - BarrelFeedbackShaderConstants:
    - EMISSION_KEYWORD = "_EMISSION"
    - BASE_COLOR_ID = Shader.PropertyToID("_BaseColor")
    - COLOR_ID = Shader.PropertyToID("_Color")
    - EMISSION_COLOR_ID = Shader.PropertyToID("_EmissionColor")
  - EnemyVisualConstants:
    - SHINE_ENABLED_PROPERTY_ID = Shader.PropertyToID("_ShineEnabled")
    - SHINE_COLOR_PROPERTY_ID = Shader.PropertyToID("_ShineColor")
    - RIM_COLOR_PROPERTY_ID = Shader.PropertyToID("_RimColor")
    - MATERIALIZE_ENABLED_PROPERTY_ID = Shader.PropertyToID("_MaterializeEnabled")
    - MATERIALIZE_PROGRESS_PROPERTY_ID = Shader.PropertyToID("_MaterializeProgress")
    - MATERIALIZE_MIN_Y_PROPERTY_ID = Shader.PropertyToID("_MaterializeMinY")
    - MATERIALIZE_HEIGHT_PROPERTY_ID = Shader.PropertyToID("_MaterializeHeight")
    - DEFAULT_MATERIALIZE_HEIGHT = 1.6f
    - MATERIALIZE_BOUNDS_MARGIN = 0.05f
    - MIN_MATERIALIZE_HEIGHT = 0.1f
  - BossEncounterConstants:
    - DEFAULT_GOLEM_DISPLAY_NAME = "ANCIENT GOLEM"
    - DEFAULT_SPAWN_OFFSET_DISTANCE = 15f
    - DEFAULT_REQUIRED_TOWERS = 2

- Runtime flows:
  - Standard waves call IEnemyWaveSpawner.SpawnWave. EnemiesSpawner uses weighted selection and supported off-chunk placements, then reports accepted checkouts. Placement, capacity and weight redistribution are documented in .agents/context/game-systems/enemy-spawning-and-waves-system.md.
  - Swarm Spawning & Materialization Flow:
    1. SwarmSpawner invokes EnemiesSpawner.SpawnSpecificEnemy(enemyInfo, count).
    2. Spawner selects walkable, ground-supported, occupancy-valid cells inside the active player chunk via GridCellsNotVisibleByMainCamera.GetRandomWalkableCells(..., requireHiddenFromCamera: false) and TryGetPlacement(..., requireHiddenFromCamera: false) (allowing placement inside the camera view).
    3. With spawn VFX, EnemiesSpawner checks out an active enemy, starts materialization, reserves a slot and captures its token. The root collider, movement, attacks, damage, knockback and relocation are gated during the shader reveal. Completion releases the reservation, checks the token and support, and either enables combat or returns the enemy. Without VFX, the enemy activates directly.
  - Movement, Grounding, Falling, and Knockback Flow:
    1. FixedUpdate runs EnemyMovementController.MovementHandler().
    2. Raycasts downward (3.5m) against TerrainLayers.Walkable. If grounded, snaps Y smoothly to terrain point with speed 20. If ungrounded, applies 25m/s² downward gravity; if Y drops below -10m, triggers TakeFullHpDamage(). If falling past 1m below last ground point, horizontal movement is paused.
    3. Active knockback interpolates XZ toward its obstacle-checked target with sine easing while gravity continues to own Y. It is not clamped to the world rectangle; skills can knock enemies off supported terrain and outside world bounds. Upon finishing knockback, EnemyMovementController latches _needsKnockbackRecovery: ungrounded enemies keep falling without steering back to shore, while grounded enemies in impassable cells step along the nearest clear, supported cardinal exit (up to 3 cells, no corner turns) and resume normal pursuit once back on a walkable cell (teleporter waits while recovery is pending).
    4. Ordinary pursuit samples IFlowFieldMovementController. AssignDroneAggro accepts a targetable drone for a living, active, non-materializing, non-crawling enemy and passes it to EnemyMovementController. Direct drone pursuit uses the drone's XZ position, accelerates with the existing speed multiplier, and rejects steps that hit TerrainLayers.Impassable in a sphere cast. Grounded in-bounds steps still use IsValidVoluntaryStep with a flow-step fallback. When the drone ceases to be targetable, the controller clears matching aggro and resumes flow-field pursuit.
    5. Rotates toward movement direction with Config.RotationSpeed when squared velocity exceeds 0.001.
  - Standard Melee Attack Flow:
    1. EnemyCollisionsController reports player and drone contacts. EnemyAttackController ignores contacts during freeze, materialization, or an attack animation.
    2. The player remains eligible during drone pursuit. Against a drone, melee requires the current targetable AggroDroneTarget.HurtboxCollider and a non-crawling enemy.
    3. A buffered overlap confirms reach on the candidate's layer. ClosestPoint supplies the direction for facing and the TerrainLayers.All raycast.
    4. Sets "Attack" trigger on EnemyAnimator; movement controller halts pursuit.
    5. When animation hits the impact frame, EnemyAnimator fires OnAttackHitFrame.
    6. EnemyAttackController revalidates the saved collider and applies Config.Damage to its IDamageable or its parent's IDamageable.
    7. On animation end, movement controller starts a 0.2s post-attack delay before resuming locomotion.
  - Barrel Suicide Bomber Attack and Explosion Flow:
    1. BarrelEnemyExplosionController receives OnCollisionWithPlayer from EnemyCollisionsController.
    2. Confirms player-body or authorized aggro-drone contact within ActivationRange using the capsule checks for the respective layer.
    3. Transitions to Priming state, locks pursuit on EnemyMovementController, displays CircularTelegraphIndicator, plays attack animation, and starts BarrelEnemyAttackFeedback.
    4. Attack feedback begins an infinite punch rotation tween on the visual pivot and lerps material base color and emission toward warning colors over the attack animation timeline.
    5. If animation hit event is delayed past 3.5s, the watchdog in Update() forces CancelPriming(), collapsing the telegraph indicator and restoring normal pursuit.
    6. OnAttackHitFrame transitions to Detonating and plays explosion VFX. The player capsule check uses ExplosionRadius with DISK_CONTACT_TOLERANCE. A buffered sphere overlap includes nearby drone triggers on EntityLayers.Drone. Each IDamageable receives damage once. If the barrel is still in the same active lifetime after dispatch, it hides its body, takes full health damage, and completes detonation.
  - Standard Enemy Death and EXP Payout Flow:
    1. When Health reaches 0, Health.OnNoHealth fires.
    2. EnemyDeathHandler disables collider, sets Rigidbody isKinematic = true, hides visuals, plays death VFX, plays "Death" SFX, and spawns EXP particles via ExpParticleSpawner.
    3. EnemyDropHandler evaluates drop chances, resolves walkable grid landing positions, and calls CollectibleDropNotifier.SpawnCollectible.
    4. When both death VFX and SFX finish, EnemyDeathHandler fires OnCompleted.
    5. Enemy dispatches OnCanBeReleased, signaling EnemiesSpawner to release the instance back into ObjectPool<Enemy>.
  - Barrel Death and Detonation Sequence Flow:
    1. Triggered either by lethal external damage (Health.OnNoHealth) or by self-detonation (TakeFullHpDamage()).
    2. BarrelEnemyDeathHandler hides body, disables collider, makes Rigidbody kinematic, and spawns EXP particles.
    3. If killed before detonation, contracts warning indicator, plays death VFX, and plays death audio.
    4. A LateUpdate watchdog monitors presentation time: if callbacks do not arrive within _presentationTimeout (5.0s), completion is forced automatically to prevent pooling leaks.
    5. If self-detonated, CompleteDetonationAfterDispatch() completes immediately after explosion dispatch.
    6. Fires OnCompleted, signaling Enemy.OnCanBeReleased for pool recycling.
  - Drop processing is an independent Health.OnNoHealth subscriber. EnemyDropHandler uses the current drop suppression depth and grid walkability to prepare a landing point, then the notifier owns the pickup lifetime. See .agents/context/game-systems/collectibles-system.md.
  - Off-Chunk Enemy Relocation Flow:
    1. EnemiesOutsidePlayerChunkTeleporter executes every 2.0s.
    2. Computes exact `GridPlayerChunk` XZ bounds from `Cells[0, 0]` and `Cells[Width - 1, Height - 1]` expanded by `CellSize * 0.5f` (guarding null corner cells) and identifies active, living enemies outside the chunk in XZ whose `CanBeTeleported` allows relocation (stopped, knocked, airborne, falling, frozen, and recently activated/relocated enemies within `POST_RELOCATION_TELEPORT_GRACE_SECONDS = 3.0f` unfrozen seconds remain untouched; no Y-based rescue is performed).
    3. Gathers hidden walkable cells inside the player chunk via GridCellsNotVisibleByMainCamera.FillWalkableCells and shuffles them.
    4. Revalidates eligibility and exact support before moving. ResetAfterRelocation clears horizontal/vertical velocity, knockback endpoints/timing, off-grid targets, separation, and ground/previous-position samples at the assigned position, and refreshes `_teleportAllowedUnfrozenTime` (`Enemy.UnfrozenTime + 3.0f`) to prevent back-to-back thrashing. Stopped flags, attack delays, and barrel pursuit suppression are preserved.
  - Pool Recycling Flow:
    1. EnemiesSpawner observes Enemy.OnCanBeReleased.
    2. Calls Enemy.OnRelease() to unsubscribe internal death listeners and reset animator triggers.
    3. EnemiesSpawner cancels pending materialization if needed, removes membership, resets the enemy, unsubscribes its callback, deactivates the GameObject and removes pool tracking. It publishes OnSpawnedEntityReleased before decrementing CurrentlySpawnedObjectsCount. Prewarm suppresses the release event.

## Rules and Invariants

- Critical behavior rules:
  - All configured enemy prefabs in EnemiesSpawner._poolEnemiesInfo must be pre-warmed during Start() up to their configured MaxAmount capacity.
  - Standard wave enemies must spawn on walkable cells that are both outside camera visibility and outside the active player chunk boundary.
  - Swarm enemies spawn on walkable, ground-supported cells inside the active player chunk (including camera-visible cells) and materialize in an inactive, untouchable state over the Swarm spawn VFX duration before activating into combat.
  - Enemy MaxHealth is re-assigned from EnemyConfigSO upon pool retrieval in Enemy.OnGet().
  - Melee damage must only be applied on EnemyAnimator.OnAttackHitFrame, never immediately on collision contact.
  - ClearDroneAggro(expectedTarget) only clears a matching assignment when an expected target is supplied. Enemy.OnRelease and OnDisable clear aggro unconditionally. A drone clears its tracked assignments on death, shutdown, or disable.
  - Attack line-of-sight must be clear of impassable terrain (tested via Physics.Raycast against TerrainLayers.All) before attack animations are allowed to begin.
  - Barrel enemies require an authored visual pivot, model renderers, Animator, CircularTelegraphIndicator, and BarrelExplosionConfigSO with finite positive ranges where ActivationRange <= ExplosionRadius.
  - Suicide bomber detonations must check player body capsule overlap within ExplosionRadius before inflicting damage.
  - Collectible item drops scattered on enemy death must resolve to a valid walkable cell on WorldGrid.
  - Object pool release must never occur until death presentation sequences (VFX, SFX, and indicators) finish or reach their failsafe watchdog timeout.
  - Knockback paths retain obstacle SphereCasts and can cross world/ground edges. Grounded enemies ending knockback inside an impassable cell recover along a direct supported cardinal exit (<= 3 cells, max 0.5m step height), while ungrounded enemies fall and retain DeathVolume/low-Y death without steering toward shore.
  - Elite checkouts use their exclusive EliteDropEntries table (never merged with prefab drops), hide their world-space crown immediately on Health.OnNoHealth / OnRelease / OnDisable, and retain drop context through synchronous OnNoHealth dispatch because EnemyDeathHandler defers synchronous completion to LateUpdate. Self-detonating standard and elite barrels suppress collectible drops on detonation commitment while keeping ExpForKill payout.
  - External movement speed modifiers applied via IMovementController.SetMovementSpeedMultiplier (such as the 0.6x slow from FireTailsService) must automatically reset to 1.0f in EnemyMovementController.OnEnable(), OnDisable(), and ResetAfterRelocation() so pooled or relocated enemies never retain stale slow multipliers.
  - Spawn candidates require exact support before pool checkout. Swarm spawns with VFX check out the enemy immediately into IsMaterializing state and revalidate walkability and ground support on VFX completion (regardless of camera visibility or player chunk movement during the VFX); if ground support is lost or EnemiesSpawner disables, the materializing enemy returns to its pool via ReturnToPool().
- Ordering or sequencing guarantees:
  - ObjectPool<Enemy> instances are created in EnemiesSpawner.Awake() and pre-warmed in Start() (with OnSpawnedEntityReleased suppressed during pre-warming).
  - Movement is paused immediately when attack animations start and remains locked for a 0.2s post-attack delay.
  - Both standard EnemyDeathHandler and BarrelEnemyDeathHandler track pending death effects and enforce a 5.0s presentation watchdog (_presentationTimeout) in LateUpdate to guarantee OnCompleted fires even if animation, VFX, or audio callbacks fail.
  - EnemyAnimator cancels attack animations if the duration exceeds MAX_ATTACK_ANIMATION_DURATION (3.5s) in Enemy.UnfrozenTime.
- Constraints contributors must preserve:
  - EnemiesSpawner, CollectibleDropNotifier, and BossEncounterService must be injected via Reflex DI interfaces, never accessed via singletons or scene searches.
  - Tunable gameplay values must live in EnemyConfigSO, BarrelExplosionConfigSO, DropAnimationConfiguration, or serialized fields.
  - All constants must be centralized in their respective Constants classes (EnemyMovementConstants, EnemyCombatConstants, EnemyAnimationConstants, EnemyVisualConstants, BarrelEnemyConstants, BarrelFeedbackShaderConstants, BossEncounterConstants).
  - All material slots on EnemyTierShineController._targetRenderers across basic enemy prefabs must use Custom/EnemySurface (with _ShineEnabled = 0 by default on material assets, and Tier 1 prefabs/configs keeping _isShineEnabled = false and IsShiny = false). Keep enemy-specific materials under Assets/Materials/Colors/Enemies/ separate from shared non-enemy materials (such as EmisiveRed.mat, EmisiveYellow.mat, EmissveOrange.mat, and GreyMetalic.mat).
  - All repository files, code identifiers, comments, inspector tooltips, and documentation must remain strictly in English.

## Extension Points

- Safe extension areas:
  - Adding a new standard enemy type:
    1. Create an enemy prefab with Enemy, EnemyMovementController, EnemyAttackController, EnemyDeathHandler, EnemyDropHandler, EnemyAnimator, EnemyCollisionsController, FlowFieldMovementController, Health, Collider, Rigidbody, Audio, and VFX.
    2. Create an EnemyConfigSO asset defining health, speed, rotation speed, acceleration, damage, danger level, exp reward, and crawling state.
    3. Add a new EnemySpawnInfo entry to EnemiesSpawner._poolEnemiesInfo in the scene with the prefab, pool capacity (MaxAmount), and spawn chance info.
  - Adding a new self-destructing / suicide enemy type:
    1. Build upon the Barrel enemy architecture: attach BarrelEnemyExplosionController, BarrelEnemyDeathHandler, BarrelEnemyAttackFeedback, CircularTelegraphIndicator, and BoxCollider.
    2. Author a dedicated BarrelExplosionConfigSO specifying ExplosionRadius and ActivationRange.
    3. Ensure the Animator's attack clip includes an animation event named Call_OnAttackHitFrame.
    4. Register the prefab in EnemiesSpawner._poolEnemiesInfo.
  - Adding new collectible drops to enemies:
    1. Add a CollectibleDropEntry element to the EnemyDropHandler component on the enemy prefab.
    2. Set the collectible prefab, drop chance percentage (0-100%), and vertical spawn offset.
  - Tuning locomotion, physics, and combat constants:
    1. Adjust movement and grounding parameters in Assets/Scripts/Enemies/Constants/EnemyMovementConstants.cs.
    2. Adjust debug segments in Assets/Scripts/Enemies/Constants/EnemyCombatConstants.cs.
    3. Adjust animator parameters and watchdog durations in Assets/Scripts/Enemies/Constants/EnemyAnimationConstants.cs.
    4. Adjust suicide bomber defaults in Assets/Scripts/Enemies/Barrel/Constants/BarrelEnemyConstants.cs.
- Required dependencies and contracts:
  - Standard enemy prefabs require: Enemy (with inactive _eliteCrown child FaceMainCameraDirection + SpriteRenderer), EnemyTierShineController, EnemyMovementController, EnemyAttackController, EnemyDeathHandler, EnemyDropHandler, EnemyAnimator, EnemyCollisionsController, FlowFieldMovementController, Health, Collider, Rigidbody (isKinematic = true), VFXPlayer (blood and death VFX), and AudioClipPlayer.
  - Barrel enemy prefabs require: Enemy (with inactive _eliteCrown child outside the attack feedback pivot), EnemyTierShineController, EnemyMovementController, EnemyCollisionsController, BarrelEnemyExplosionController, BarrelEnemyDeathHandler, BarrelEnemyAttackFeedback, CircularTelegraphIndicator, EnemyAnimator, EnemyDropHandler, Health, BoxCollider, Rigidbody (isKinematic = true), VFXPlayer (blood and death VFX), and AudioClipPlayer.
  - Scene DI registrations in DefaultGameplaySceneInstaller: IOnRandomGridPosSpawner<EnemiesSpawner> / IEnemyWaveSpawner / ISwarmEnemySpawner / IEnemySpawnDifficultyController / IStandardWavePlacement (EnemiesSpawner), IActiveEnemiesProvider (GameplayActiveEnemiesProvider composing EnemiesSpawner and EliteEnemySpawner), EliteSpawnConfigSO, IEliteSpawnDirector (EliteSpawnDirector), IStandardWaveSource (WaveManager), ISwarmPhaseProvider (SwarmSpawner), ICollectibleDropNotifier / ICollectibleDropSuppressor (CollectibleDropNotifier), DropAnimationConfiguration, IInWorldSpaceSpawner<ExpParticleSpawner, float>, IInWorldSpaceSpawner<DamageNumbersSpawner, DamageNubmersSpawnerConfig>, IExplosionVfxPool, IBossEncounterService, IGridManager, Camera, and IPlayerManager.
- Testing implications:
  - Verify C# compilation:
    dotnet build CarSurvivors.Runtime.csproj -p:BuildProjectReferences=false
    dotnet build CarSurvivors.Editor.Tests.csproj -p:BuildProjectReferences=false
    dotnet build CarSurvivors.PlayMode.Tests.csproj -p:BuildProjectReferences=false
  - Existing EditMode and PlayMode coverage under the test execution policy in AGENTS.md
    - Assets/Scripts/Editor/Tests/EnemyCoreAndDeathTests.cs, EnemyMovementControllerTests.cs, EnemyCombatAndAnimatorTests.cs, BarrelEnemyTests.cs, EnemyDropsAndCollectibleNotifierTests.cs, BossEncounterServiceTests.cs, TierConfigDrivenEnemySpawningTests.cs (including AuthoredAssets_AllBasicEnemyPrefabs_TargetRenderersSupportMaterializationWithoutTier1Shine), EnemiesSpawnerStandardWaveTests.cs, EnemiesSpawnChanceRedistributionTests.cs, EnemiesOutsidePlayerChunkTeleporterTests.cs, and SwarmSystemIntegrationTests.cs.
    - Assets/Tests/PlayMode/EnemiesAndCombatPlayModeTests.cs and Assets/Tests/PlayMode/SwarmPlayModeTests.cs.
    - Assets/Scripts/Editor/Tests/EnemyDroneAggroTests.cs covers standing and crawling eligibility, release, and matching-target cleanup.
  - Play Mode verification checklist:
    - Pools pre-warm without runtime allocations on initial wave spawns.
    - Standard wave enemies spawn off-camera outside player chunk.
    - Swarm enemies spawn inside player chunk with optional spawn VFX.
    - Knockback stops safely at impassable obstacles, crosses world edges, recovers out of grounded blocked cells along clear cardinal exits (blocked by walls when obstructed), and falls into water beside the shore without recovery or teleporter interruption (pending Play Mode verification in Assets/Scenes/RuinedBloodCity.unity).
    - Attack raycast checks block melee attacks through walls.
    - Barrel enemies trigger priming telegraph indicator upon reaching player contact range.
    - Punch rotation and color/emission transitions play smoothly during barrel attack priming.
    - Barrel detonations trigger explosion VFX, damage player if within radius, and release cleanly to pool.
    - Check melee and barrel behavior with a drone and the player both nearby, including crawling enemies, terrain blocking, and cleanup on drone death.
    - Death sequences complete VFX and SFX before enemy pool release.
    - Collectible drops scatter cleanly onto walkable grid cells.
    - Enemies outside chunk boundary teleport smoothly to hidden cells inside player chunk without re-teleporting during the 3.0s unfrozen post-spawn/post-relocation grace window (countdown pauses while frozen by FreezeTimer).

## Integration Notes

- Upstream dependencies:
  - WaveManager drives wave enemy spawn counts.
  - SwarmSpawner triggers event-based swarm spawns.
  - IGridManager supplies world and chunk grid geometry for navigation, spawning, and drop placement.
  - IPlayerManager provides player position, collider bounds, and transform references.
  - IExplosionVfxPool provides explosion visual effects for suicide units.
- Downstream consumers:
  - Player car receives damage via IDamageable.
  - Drone hurtboxes receive damage through IDamageable and supply chase data through IDroneAggroTarget. See .agents/context/game-systems/drone-skill-system.md.
  - Car weapons and projectile systems target enemies on EntityLayers.Enemy.
  - LevelController consumes EXP particles spawned upon enemy death.
  - Skill upgrade UI and CollectibleDropNotifier consume dropped items.
  - BossHUDPresenter displays boss health bars triggered by BossEncounterService.
  - SwarmFreezer suppresses swarm spawns during boss encounters.
- Cross-system coupling risks:
  - If GridManager grid generation fails or returns zero walkable cells, spawning, teleportation, and drop resolution will fail or fallback to raw start positions.
  - If model materials on barrel enemies lack _BaseColor or _Color shader properties, attack feedback color transitions will log errors.

## Known Risks and Open Questions

- Known limitations:
  - ResetAfterRelocation clears the movement controller's drone reference. Enemy.AggroDroneTarget can still authorize attacks against that drone until the assignment is cleared or replaced.
  - CollectibleDropNotifier uses ObjectPool<GameObject> rather than strongly-typed component pools, requiring runtime TryGetComponent lookups upon retrieval and release.
- Open design questions:
  - Should the shared death presentation watchdog logic in EnemyDeathHandler and BarrelEnemyDeathHandler be extracted into a common base class?
- Suggested follow-up tasks:
  - Convert CollectibleDropNotifier to strongly-typed component pools.
