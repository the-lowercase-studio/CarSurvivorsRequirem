# Spawners and Pooling System Documentation

## Purpose

The Spawners and Pooling system defines shared contracts, infrastructure patterns, and concrete implementations for creating, tracking, pooling, recycling, and managing the lifecycle of gameplay objects across grid space, world space, and scene transitions.

It is responsible for:

- Shared spawner contracts: Assets/Scripts/Spawners/ISpawnedObjectsCounter.cs, Assets/Scripts/Spawners/GridSpace/IOnRandomGridPosSpawner.cs, and Assets/Scripts/Spawners/WorldSpace/IInWorldSpaceSpawner.cs.
- Shared pooling contracts: Assets/Scripts/Pooling/IPoolable.cs and Assets/Scripts/Pooling/IObjectReleaseNotifier.cs.
- Object lifecycle actions and cross-scene persistence: Assets/Scripts/ObjectLifeCycle/Actions/INeedToCompleteBeforeDisable.cs, Assets/Scripts/ObjectLifeCycle/Actions/IEnableDisableFunctionalityTrigger.cs, and Assets/Scripts/ObjectLifeCycle/DontDestroyOnSceneLoad.cs.
- Pre-activation Reflex dependency injection and inactive staging for dynamically spawned or pooled prefabs via Assets/Scripts/ReflexDI/ReflexPrefabInstantiator.cs.
- Startup grid placement of map interactables via Assets/Scripts/Spawners/MapInteractablesSpawner.cs and shared spawn-weight payload Assets/Scripts/Spawners/SpawnChanceInfo.cs.
- Coordinating standard `UnityEngine.Pool.ObjectPool<T>` / `IObjectPool<T>` creation, pre-warming, active count tracking, and clean release/unsubscription semantics across spawner and pool owners.

It is not responsible for:

- Wave timing schedules, swarm pacing, or enemy spawn-chance redistribution algorithms (owned by Assets/Scripts/Waves/WaveManager.cs, Assets/Scripts/Spawners/Swarm/SwarmSpawner.cs, and Assets/Scripts/Spawners/Enemies/EnemiesSpawnChanceRedistributionSystem.cs; documented in .agents/context/game-systems/enemy-spawning-and-waves-system.md).
- Domain combat, AI, damage math, pickup reward effects, or VFX/audio playback logic (owned by enemies, collectibles, damage-numbers, level, interactables, tower-boss, and vfx systems).
- Authoring scene object transforms or prefab asset layouts beyond runtime contract requirements.

## Reading Map

- Primary spawner contracts and shared data:
  - Assets/Scripts/Spawners/ISpawnedObjectsCounter.cs
  - Assets/Scripts/Spawners/GridSpace/IOnRandomGridPosSpawner.cs
  - Assets/Scripts/Spawners/WorldSpace/IInWorldSpaceSpawner.cs
  - Assets/Scripts/Spawners/SpawnChanceInfo.cs
  - Assets/Scripts/Spawners/MapInteractablesSpawner.cs
  - Assets/Scripts/Spawners/Constants/MapInteractablesSpawnerConstants.cs
- Primary pooling and object lifecycle contracts:
  - Assets/Scripts/Pooling/IPoolable.cs
  - Assets/Scripts/Pooling/IObjectReleaseNotifier.cs
  - Assets/Scripts/ObjectLifeCycle/DontDestroyOnSceneLoad.cs
  - Assets/Scripts/ObjectLifeCycle/Actions/INeedToCompleteBeforeDisable.cs
  - Assets/Scripts/ObjectLifeCycle/Actions/IEnableDisableFunctionalityTrigger.cs
- DI instantiation and installer wiring:
  - Assets/Scripts/ReflexDI/ReflexPrefabInstantiator.cs
  - Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs
  - Assets/Scripts/ReflexDI/BootLoader.cs
- Concrete spawners and domain pools:
  - Assets/Scripts/Spawners/Enemies/EnemiesSpawner.cs (ObjectPool<Enemy>, IOnRandomGridPosSpawner<EnemiesSpawner>, IEnemyWaveSpawner, ISwarmEnemySpawner, IEnemySpawnDifficultyController, IStandardWavePlacement)
  - Assets/Scripts/Spawners/Enemies/Elites/EliteEnemySpawner.cs (per-entry ObjectPool<Enemy> pre-warmed to INSTANCES_PER_ENTRY = 5 with CountInactive > 0 checkout guard; see enemy-spawning-and-waves-system.md)
  - Assets/Scripts/Spawners/Enemies/GameplayActiveEnemiesProvider.cs (IActiveEnemiesProvider composing EnemiesSpawner and EliteEnemySpawner)
  - Assets/Scripts/Spawners/Enemies/EnemySpawnInfo.cs (runtime copy wrapper and ConfigOverride holder; see enemy-spawning-and-waves-system.md)
  - Assets/Scripts/Spawners/Enemies/EnemiesSpawnChanceRedistributionSystem.cs (see enemy-spawning-and-waves-system.md)
  - Assets/Scripts/Spawners/Swarm/SwarmSpawner.cs (see enemy-spawning-and-waves-system.md)
  - Assets/Scripts/DamageNumbers/DamageNumbersSpawner.cs (IObjectPool<DamageNumber>, IInWorldSpaceSpawner<DamageNumbersSpawner, DamageNubmersSpawnerConfig>, IEnableDisableFunctionalityTrigger<DamageNumbersSpawner>)
  - Assets/Scripts/LevelSystem/Exp/ExpParticleSpawner.cs (IObjectPool<ExpParticle>, IInWorldSpaceSpawner<ExpParticleSpawner, float>)
  - Assets/Scripts/Enemies/CollectibleDropNotifier.cs (per-prefab ObjectPool<GameObject>, ICollectibleDropNotifier, ICollectibleDropSuppressor)
  - Assets/Scripts/Spawners/MapInteractablesSpawner.cs (one-shot startup grid placement with recursive DI injection)
  - Assets/Scripts/VFX/ExplosionVfxPool.cs (pre-warmed bounded ObjectPool<PooledExplosionEffect>, IExplosionVfxPool; see vfx-system.md)
  - Assets/Scripts/Enemies/Bosses/Towers/MortarTower/Projectiles/MortarShellPool.cs (IObjectPool<MortarShellProjectile>; see tower-boss-system.md)
  - Assets/Scripts/Enemies/Bosses/Towers/RailgunTower/Projectiles/RailgunOrbPool.cs (IObjectPool<RailgunOrbProjectile>; see tower-boss-system.md)
  - Assets/Scripts/Enemies/Bosses/Towers/RailgunTower/Combat/RailgunWavePool.cs (IObjectPool<RailgunLinearWaveHitbox>; see tower-boss-system.md)
  - Assets/Scripts/Player/Car/CarDriftTrailSegmentPool.cs (fixed-array TrailRenderer segment pool; see player-system.md and vfx-system.md)
- Concrete pooled entities and lifecycle consumers:
  - Assets/Scripts/Enemies/Base/Enemy.cs (IPoolable; defers release via INeedToCompleteBeforeDisable)
  - Assets/Scripts/Enemies/Base/EnemyDeathHandler.cs (INeedToCompleteBeforeDisable, 5.0s _presentationTimeout watchdog)
  - Assets/Scripts/Enemies/Barrel/BarrelEnemyDeathHandler.cs (INeedToCompleteBeforeDisable, 5.0s _presentationTimeout watchdog)
  - Assets/Scripts/LevelSystem/Exp/ExpParticle.cs (IPoolable)
  - Assets/Scripts/Skills/ObjectsImpactingSkills/Crate/SkillCrate.cs (IPoolable)
  - Assets/Scripts/PowerUps/Collectibles/PowerUpCollectible.cs (IPoolable)
  - Assets/Scripts/DamageNumbers/DamageNumber.cs (pooled via OnLifeEnd rather than IPoolable)
  - Assets/Scripts/VFX/PooledExplosionEffect.cs (pooled via ExplosionVfxPool.Update polling HasFinished)
  - Assets/Scripts/Volumes/DeathVolume.cs (checks IDeathVolumeRecoverable, then IDamageable.TakeFullHpDamage(), else IPoolable.ReturnToPool())
  - Assets/Scripts/Settings/DamageNumbersSetting.cs (consumes IEnableDisableFunctionalityTrigger<DamageNumbersSpawner>)
  - Assets/Scripts/Enemies/Bosses/BossEncounterService.cs (uses ReflexPrefabInstantiator for GolemBoss and NextStagePortal; supplies IsPositionWithinAnyTowerArena)
  - Assets/Scripts/Skills/PlayerSkills/Minigun/MinigunTurret.cs (non-pooled note: uses ParticleSystem.Emit and fixed PendingHit[] storage instead of a projectile pool; clears pending hits and particle systems on disable/hide)
- Automated tests:
  - Assets/Scripts/Editor/Tests/EnemiesSpawnerStandardWaveTests.cs
  - Assets/Scripts/Editor/Tests/EnemiesSpawnChanceRedistributionTests.cs
  - Assets/Scripts/Editor/Tests/TierConfigDrivenEnemySpawningTests.cs
  - Assets/Scripts/Editor/Tests/SwarmSpawnerTests.cs
  - Assets/Scripts/Editor/Tests/SwarmSystemIntegrationTests.cs
  - Assets/Scripts/Editor/Tests/ExpParticleSpawnerTests.cs
  - Assets/Scripts/Editor/Tests/CollectibleDropNotifierTests.cs
  - Assets/Scripts/Editor/Tests/BossDamageNumbersTests.cs
  - Assets/Scripts/Editor/Tests/BossEncounterServiceTests.cs
  - Assets/Tests/PlayMode/SwarmPlayModeTests.cs
  - Assets/Tests/PlayMode/CollectiblesPlayModeTests.cs
  - Assets/Tests/PlayMode/LevelAndExpPlayModeTests.cs
- Related docs:
  - .agents/context/game-systems/enemy-spawning-and-waves-system.md
  - .agents/context/game-systems/enemies-system.md
  - .agents/context/game-systems/collectibles-system.md
  - .agents/context/game-systems/damage-numbers-system.md
  - .agents/context/game-systems/level-system.md
  - .agents/context/game-systems/interactables-system.md
  - .agents/context/game-systems/vfx-system.md
  - .agents/context/game-systems/tower-boss-system.md
  - .agents/context/game-systems/di-and-game-flow-system.md
  - .agents/context/game-systems/settings-system.md
  - .agents/context/project-coding-standards.md
- Related agents or instructions:
  - .agents/skills/document-system/SKILL.md
  - .agents/skills/di-integration/SKILL.md
  - .agents/skills/architecture-review/SKILL.md
  - .agents/skills/check-optimalization/SKILL.md

## Architecture and Data Flow

- Core contracts and components:
  - `IPoolable` (Assets/Scripts/Pooling/IPoolable.cs): Standard pooled lifecycle contract exposing `OnGet()`, `OnRelease()`, `ReturnToPool()`, and `event EventHandler OnCanBeReleased`.
  - `IObjectReleaseNotifier` (Assets/Scripts/Pooling/IObjectReleaseNotifier.cs): Exposes `event EventHandler OnSpawnedEntityReleased` for release-driven consumers; inherited by `IOnRandomGridPosSpawner<TSelf>` and `IInWorldSpaceSpawner<TSelf, TSpecificConfig>`.
  - `ISpawnedObjectsCounter` (Assets/Scripts/Spawners/ISpawnedObjectsCounter.cs): Exposes `uint CurrentlySpawnedObjectsCount { get; }`; inherited by both generic spawner interfaces.
  - `IOnRandomGridPosSpawner<TSelf>` (Assets/Scripts/Spawners/GridSpace/IOnRandomGridPosSpawner.cs): Extends `ISpawnedObjectsCounter` and `IObjectReleaseNotifier` with `void SpawnAtRandomGridPos(int count = 1)` where `TSelf : IOnRandomGridPosSpawner<TSelf>`.
  - `IInWorldSpaceSpawner<TSelf, TSpecificConfig>` (Assets/Scripts/Spawners/WorldSpace/IInWorldSpaceSpawner.cs): Extends `ISpawnedObjectsCounter` and `IObjectReleaseNotifier` with `void Spawn(Vector3 pos, TSpecificConfig specificConfig, int count = 1)` where `TSelf : IInWorldSpaceSpawner<TSelf, TSpecificConfig>`.
  - `TSelf` generic constraints: Both spawner interfaces and `IEnableDisableFunctionalityTrigger<T>` bind uniquely per concrete type in Reflex DI so multiple spawners and toggles coexist without service-locator keys.
  - `INeedToCompleteBeforeDisable` (Assets/Scripts/ObjectLifeCycle/Actions/INeedToCompleteBeforeDisable.cs): Exposes `event EventHandler OnCompleted` for secondary components that must finish async or presentation sequences (such as `EnemyDeathHandler` and `BarrelEnemyDeathHandler` VFX/SFX/indicator teardown) before the owning entity releases back to its pool.
  - `IEnableDisableFunctionalityTrigger<T>` (Assets/Scripts/ObjectLifeCycle/Actions/IEnableDisableFunctionalityTrigger.cs): Exposes `EnableFunctionality()` and `DisableFunctionality()` for toggleable services such as `DamageNumbersSpawner` driven by `DamageNumbersSetting`.
  - `DontDestroyOnSceneLoad` (Assets/Scripts/ObjectLifeCycle/DontDestroyOnSceneLoad.cs): Calls `DontDestroyOnLoad(gameObject)` in `Awake()` for boot-scene persistent objects.
  - `ReflexPrefabInstantiator` (Assets/Scripts/ReflexDI/ReflexPrefabInstantiator.cs): Static helper providing `CreateInactiveStagingParent(string ownerName)` and three `InstantiateInjectedObject` overloads (`T` local, `T` world pose, `GameObject` world pose) accepting `(..., Transform parent, Container container, Transform stagingParent = null, Action<T> beforeActivate = null)`. It instantiates under an inactive staging parent, calls `GameObjectInjector.InjectObject(instance, container)` for root `[Inject]` fields, executes `beforeActivate`, and reparents to `parent` so `Awake()` and `OnEnable()` observe injected dependencies and runtime config overrides without using `GameObjectSelfInjector`.
  - `SpawnChanceInfo` (Assets/Scripts/Spawners/SpawnChanceInfo.cs): Serializable probability entry (`SpawnChance`, preserved spelling `TresholdToStartAddingSpawnChanceToOtherInfos`, `SpawnChanceWillNotChange`, `[HideInInspector] HasEverReachedThreshold`) consumed by `EnemiesSpawner` and `EnemiesSpawnChanceRedistributionSystem`.
  - `MapInteractablesSpawner` (Assets/Scripts/Spawners/MapInteractablesSpawner.cs): Scene component holding `_spawnParent`, `_towerArenaExclusionBuffer` (default `MapInteractablesSpawnerConstants.DEFAULT_TOWER_ARENA_EXCLUSION_BUFFER = 5f`), and `List<InteractableSpawnRule> _spawnRules` (`Prefab`, `MinSpawnCount`, `MaxSpawnCount`, `MinDistanceToImpassable`, `MinDistanceToOtherInteractable = 3`, `MinDistanceToSameType`).
- Runtime flows:
  - DI Registration & Cross-Scene Camera Refresh:
    - `DefaultGameplaySceneInstaller` registers scene spawners and pools (`IOnRandomGridPosSpawner<EnemiesSpawner>`, `IEnemyWaveSpawner`, `ISwarmEnemySpawner`, `IEnemySpawnDifficultyController`, `IStandardWavePlacement`, `GameplayActiveEnemiesProvider` as `IActiveEnemiesProvider`, `EliteSpawnConfigSO`, `IEliteSpawnDirector`, `ICollectibleDropNotifier`, `ICollectibleDropSuppressor`, `IInWorldSpaceSpawner<ExpParticleSpawner, float>`, and `IExplosionVfxPool`).
    - `BootLoader.InstallExtra` registers Boot-scene `DamageNumbersSpawner` into every scene container as `IInWorldSpaceSpawner<DamageNumbersSpawner, DamageNubmersSpawnerConfig>` and `IEnableDisableFunctionalityTrigger<DamageNumbersSpawner>`, and passes `DefaultGameplaySceneInstaller.MainCamera` to `DamageNumbersSpawner.Initialize(Camera)` so both future creations and cached pooled `DamageNumber` camera-facing effects stay bound to the active scene camera across reloads.
  - Pre-Activation Pool Creation & Pre-Warming:
    - Pooled spawners whose prefabs have root `[Inject]` fields (`EnemiesSpawner`, `EliteEnemySpawner`, `ExpParticleSpawner`) create an inactive staging parent via `ReflexPrefabInstantiator.CreateInactiveStagingParent(...)`, pass it to `ReflexPrefabInstantiator.InstantiateInjectedObject(...)` inside their `ObjectPool<T>` `createFunc`, and destroy the staging parent GameObject in `OnDestroy()`. `EliteEnemySpawner` pre-warms `EliteSpawnConstants.INSTANCES_PER_ENTRY` (5) instances per next-tier roster entry in `Start()` and guards `pool.CountInactive > 0` before `pool.Get()` so `ObjectPool` never allocates past its 5-instance bound.
    - `EnemiesSpawner.Awake()` clones active tier `EnemySpawnInfo` entries (via `CreateRuntimeCopy()`) and builds one `ObjectPool<Enemy>` per entry (`defaultCapacity` and `maxSize` = `MaxAmount`), passing `beforeActivate: enemy => enemy.SetBaseConfig(localInfo.ConfigOverride)` when `ConfigOverride != null`.
    - `EnemiesSpawner.Start()` pre-warms all pools to `MaxAmount` while `_isPreWarming = true` so startup pool releases do not emit `OnSpawnedEntityReleased`.
    - `ExplosionVfxPool` pre-warms `_prewarmCount` (default 32) up to `_capacityLimit` (32) by instantiating `PooledExplosionEffect`, cycling active true/false once to warm nested `VFXPlayer` caches, and ignoring `Play()` when `_pool.CountInactive == 0` or `_activeEffects.Count >= _capacityLimit` to avoid runtime allocations.
  - Pool Checkout, Active Tracking & Release Lifecycle:
    - EnemiesSpawner tracks checked-out enemies, including materializing units. Release cancels any pending VFX and occupancy reservation, clears association and deactivates the enemy. The release event precedes decrementing the count and is suppressed during prewarm.
    - ExpParticleSpawner owns a set of checked-out particles. Normal release claims that membership once, decrements the count, releases through the pool, then raises the release event. Disable stops periodic queue drains. Destroy resets and destroys checked-out particles, clears the stored pool and queued work, and destroys the staging parent.
    - `CollectibleDropNotifier` maintains lazy per-prefab `ObjectPool<GameObject>` instances without `ISpawnedObjectsCounter` or `IObjectReleaseNotifier`; `actionOnGet` activates first then invokes `IPoolable.OnGet()` and subscribes `IPoolable.OnCanBeReleased` and `ICollectible.OnCollected`, while `actionOnRelease` runs `go.transform.DOKill()`, `IPoolable.OnRelease()`, unsubscribes, and deactivates.
    - `DamageNumbersSpawner` pools `DamageNumber` via `IObjectPool<DamageNumber>` and `DamageNumber.OnLifeEnd` (without `IPoolable`). If no damage threshold matches in `Spawn()`, it releases the fetched `DamageNumber` immediately without incrementing `CurrentlySpawnedObjectsCount`.
    - Tower projectile and wave pools own leased attacks and expose ReturnAll for encounter cleanup. MortarShellPool also passes ITimeFreezeState to shells so a tween started during an existing freeze can pause and resume on thaw.
  - Deferred Disable & Out-of-Bounds Cleanup:
    - On enemy death (`Health.OnNoHealth`), `EnemyDeathHandler` and `BarrelEnemyDeathHandler` disable colliders, hide visuals, start VFX/SFX/telegraph contraction, and defer `INeedToCompleteBeforeDisable.OnCompleted` until presentation finishes or `_presentationTimeout` (5.0s) elapses in `LateUpdate()` (even synchronously completed death effects wait until `LateUpdate()` so pool cleanup never clears `Enemy.EliteDropEntries` mid-`OnNoHealth` dispatch). `Enemy` subscribes to `OnCompleted` in `OnGet()`, emits `OnCanBeReleased`, and unsubscribes in `OnRelease()`.
    - `DeathVolume.OnTriggerEnter` checks `IDeathVolumeRecoverable.RequestDeathVolumeRecovery()` first (returning early), then `IDamageable.TakeFullHpDamage()`, and falls back to `IPoolable.ReturnToPool()` for non-damageable pooled entities (such as `ExpParticle`, `SkillCrate`, and `PowerUpCollectible`).
  - Map Interactables Startup Placement:
    - `MapInteractablesSpawner.Start()` fails fast with `InvalidOperationException` if `_gridManager`/`WorldGrid` or `_playerManager`/`GameObject` is missing, and optionally resolves `IBossEncounterService` via `_container.HasBinding<IBossEncounterService>()`.
    - It computes initial player chunk bounds (`GetInitialPlayerChunkBounds`, matching `GridManager` chunk clamping or falling back to `playerInitialCell`), skips cells inside the player chunk or within any tower arena plus `_towerArenaExclusionBuffer` (`IBossEncounterService.IsPositionWithinAnyTowerArena`), shuffles remaining walkable cells, validates `MinDistanceToImpassable`, `MinDistanceToOtherInteractable`, and `MinDistanceToSameType`, instantiates prefabs with random Y rotation under `_spawnParent`, and calls `Reflex.Injectors.GameObjectInjector.InjectRecursive(spawnedObject, _container)`.

## Rules and Invariants

- Critical behavior rules:
  - Consumers must depend on Reflex-bound spawner/lifecycle interfaces (`IOnRandomGridPosSpawner<T>`, `IInWorldSpaceSpawner<T, TConfig>`, `IEnableDisableFunctionalityTrigger<T>`, `ICollectibleDropNotifier`, etc.) rather than singletons or scene lookups.
  - `OnGet()` must reset all transient state (health, flags such as `_isCollected` / `_expCollected`, materialization state, active animations/timers) for clean reuse; `OnRelease()` must be idempotent (both `Enemy.ReturnToPool()` and `EnemiesSpawner.OnEnemyRelease()` invoke `OnRelease()`), stop active tweens/coroutines, unhook internal listeners, and restore defaults (including `Enemy` restoring `_baseConfig` if temporarily overridden).
  - `ReturnToPool()` must raise `OnCanBeReleased` so owning spawners release through their `ObjectPool<T>`. Do not call `Destroy()` on pooled objects during normal gameplay release loops.
  - Subscribe on checkout/get and unsubscribe on release symmetrically to avoid leaked handlers or duplicate invocations across reuse cycles.
  - Balance the checkout count on each pool get and release. Read the concrete owner for event ordering. Enemy listeners see the count before decrement, EXP listeners after it.
  - Do not attach `GameObjectSelfInjector` to pooled/spawned prefabs; use `ReflexPrefabInstantiator` for root `[Inject]` prefabs (with `beforeActivate` for pre-`Awake()` config overrides) or `GameObjectInjector.InjectRecursive` when child components also require injection (such as `MapInteractablesSpawner`).
  - `MapInteractablesSpawner` must run in `Start()` (not `Awake()` or `OnEnable()`) so `IGridManager.WorldGrid` is built, `EncounterArenaController.OnEnable()` has registered tower arenas with `IBossEncounterService`, and `_container` is ready.
- Ordering or sequencing guarantees:
  - `EnemiesSpawner.Awake()` creates pools before `Start()` initializes redistribution and pre-warms pools (`OnSpawnedEntityReleased` is suppressed while `_isPreWarming` is true).
  - `ReflexPrefabInstantiator` injects root dependencies and executes `beforeActivate` under an inactive staging parent strictly before reparenting activates `Awake()` and `OnEnable()`.
  - Enemy pool release is gated by `INeedToCompleteBeforeDisable.OnCompleted` (with a 5.0s `_presentationTimeout` watchdog).
  - `DeathVolume` evaluates `IDeathVolumeRecoverable` before `IDamageable` before `IPoolable`.
- Constraints contributors must preserve:
  - Preserve serialized field names and preserved spellings on `SpawnChanceInfo` (`TresholdToStartAddingSpawnChanceToOtherInfos`, `SpawnChanceWillNotChange`) and `DamageNubmersSpawnerConfig` to prevent serialized data loss.
  - Guard pickup `OnTriggerEnter` handlers against duplicate release calls in the same physics frame (as `SkillCrate` and `PowerUpCollectible` do with `_isCollected`), because releasing an already-pooled object to `ObjectPool<T>` throws when collection checks are active or corrupts pool state.
  - Destroy persistent staging parents created via `ReflexPrefabInstantiator.CreateInactiveStagingParent` in `OnDestroy()`.

## Extension Points

- Safe extension areas:
  - Implement `IPoolable` on new pooled gameplay objects managed by an `ObjectPool<T>` spawner.
  - Implement `INeedToCompleteBeforeDisable` on secondary components when disable/release must wait for death presentation or teardown animations (always guarantee `OnCompleted` fires via a watchdog timeout).
  - Implement `IInWorldSpaceSpawner<TSpawner, TConfig>` or `IOnRandomGridPosSpawner<TSpawner>` for new spawners and bind them in `DefaultGameplaySceneInstaller` (or `BootLoader` for persistent cross-scene spawners).
  - Implement `IEnableDisableFunctionalityTrigger<T>` on settings-toggleable runtime services.
  - Add new startup map interactables by appending an `InteractableSpawnRule` entry on `MapInteractablesSpawner` in the scene.
  - Attach `DontDestroyOnSceneLoad` to Boot-scene objects meant to survive scene transitions.
- Required dependencies and contracts:
  - `MapInteractablesSpawner` requires `_gridManager` (`WorldGrid`), `_playerManager` (`GameObject`), and Reflex `Container`; `IBossEncounterService` is resolved optionally so test scenes without towers still work.
  - Prefab pools with root `[Inject]` fields require an injected `Reflex.Core.Container` passed to `ReflexPrefabInstantiator`.
  - Components implementing `INeedToCompleteBeforeDisable` MUST raise `OnCompleted`; failing to raise it freezes the pooled entity active indefinitely.
- Testing implications:
  - Compile runtime and test assemblies after C# changes:
    - `dotnet build CarSurvivors.Runtime.csproj -p:BuildProjectReferences=false`
    - `dotnet build CarSurvivors.Editor.Tests.csproj -p:BuildProjectReferences=false`
    - `dotnet build CarSurvivors.PlayMode.Tests.csproj -p:BuildProjectReferences=false`
  - EditMode/PlayMode coverage exists across `EnemiesSpawnerStandardWaveTests.cs`, `TierConfigDrivenEnemySpawningTests.cs`, `ExpParticleSpawnerTests.cs`, `CollectibleDropNotifierTests.cs`, `BossDamageNumbersTests.cs`, `BossEncounterServiceTests.cs`, `CollectiblesPlayModeTests.cs`, `LevelAndExpPlayModeTests.cs`, and `SwarmPlayModeTests.cs`.
  - Play Mode / Editor checks for new pooled/spawned prefabs: verify `CurrentlySpawnedObjectsCount` symmetry, clean state across reuse cycles (no duplicate listeners, stale velocities, or unkilled tweens), staging-parent cleanup, and `DeathVolume` out-of-bounds release.

## Integration Notes

- Upstream dependencies:
  - `UnityEngine.Pool` (`ObjectPool<T>`, `IObjectPool<T>`) backs runtime entity/VFX/projectile pools.
  - Reflex DI (`DefaultGameplaySceneInstaller`, `BootLoader`, `ReflexPrefabInstantiator`, `GameObjectInjector`) binds spawners/triggers and injects spawned prefabs.
  - `IGridManager` and `IPlayerManager` supply grid geometry, chunk bounds, and player position for grid spawners and `MapInteractablesSpawner`.
  - `IBossEncounterService` (optional in `MapInteractablesSpawner`) supplies `IsPositionWithinAnyTowerArena` to keep random map interactables out of tower arenas.
- Downstream consumers:
  - WaveManager uses IEnemyWaveSpawner.SpawnWave and the checkout count. SwarmSpawner uses ISwarmEnemySpawner. Nuke and Drone read IActiveEnemiesProvider. IncreaseDifficultyTotem uses IEnemySpawnDifficultyController.
  - `Enemy`, `GolemBoss`, and `TowerBossBase` spawn floating text via `IInWorldSpaceSpawner<DamageNumbersSpawner, DamageNubmersSpawnerConfig>`.
  - `EnemyDeathHandler`, `BarrelEnemyDeathHandler`, `GolemBoss`, and `TowerBossBase` spawn EXP via `IInWorldSpaceSpawner<ExpParticleSpawner, float>`.
  - `EnemyDropHandler` and `GameplayDevCommandsRegistrar` spawn collectibles via `ICollectibleDropNotifier`.
  - `DamageNumbersSetting` toggles `DamageNumbersSpawner` via `IEnableDisableFunctionalityTrigger<DamageNumbersSpawner>`.
- Cross-system coupling risks:
  - Failing to unsubscribe release/death listeners causes double-release errors or stale state on pooled reuse.
  - `EnemiesSpawner.PreWarmPools()` sets `_isPreWarming = true` to suppress `OnSpawnedEntityReleased` during `Start()`; removing this guard would emit spurious release events at scene boot.
  - `BootLoader` camera propagation (`DamageNumbersSpawner.Initialize(Camera)`) is critical across tier reloads because `DamageNumbersSpawner` persists via `DontDestroyOnSceneLoad` while scene cameras are destroyed and recreated.

## Known Risks and Open Questions

- Known limitations:
  - `DontDestroyOnSceneLoad` does not guard against duplicate instances if multiple loaded scenes carry the component.
  - `EnemiesSpawner.Enemy_OnRelease` falls back to calling `OnEnemyRelease(enemy)` directly if an instance is missing from `_instancePoolMap`, bypassing `ObjectPool<Enemy>.Release`.
  - `CollectibleDropNotifier` creates per-prefab `ObjectPool<GameObject>` instances lazily without a `maxSize` cap.
  - `ExpParticleSpawner` logs an error in `Awake()` for missing `_expParticlePrefab` or empty `_expTresholdDeviders` without throwing, and configures `_expParticlePool` (`defaultCapacity: 20, maxSize: 100`) without pre-warming.
  - `SpawnChanceInfo` retains misspelled `TresholdToStartAddingSpawnChanceToOtherInfos` for serialized asset compatibility.
- Open design questions:
  - Should `CollectibleDropNotifier` expose a configurable pool `maxSize` or pre-warming policy, or implement `ISpawnedObjectsCounter` if active drop tracking is needed?
  - Should `DontDestroyOnSceneLoad` stay strictly scoped to Boot-scene single-instance objects or add explicit duplicate destruction guards?
- Suggested follow-up tasks:
  - Audit future pooled prefabs to ensure none carry `GameObjectSelfInjector` and all use `ReflexPrefabInstantiator` when root `[Inject]` fields are present.
