# Enemy Spawning and Waves System Documentation

## Purpose

The Enemy Spawning and Waves system controls gameplay pacing, enemy generation, and spatial distribution for combat encounters in Car Survivors. It manages classic wave progression, cross-tier elite enemy spawning from the next tier's ordered roster, high-density swarm event warnings and burst triggers, weighted enemy probability selection, progressive spawn chance redistribution, off-camera grid placement, object pooling for standard and elite enemy entities, composed active-enemy snapshots, cell occupancy density limits, boss encounter swarm suppression, and off-chunk enemy teleporter reconciliation.

It divides enemy spawning into three coordinated pacing mechanisms:
1. Standard Wave Pacing: Periodic batch spawning outside the active player chunk boundary with exponential scaling.
2. Cross-Tier Elite Wave Spawning: Per-standard-wave rolls by EliteEnemySpawner and EliteSpawnDirector that spawn rare crowned elites from the next tier's ordered roster (gold Tier 2 elites in Tier 1; red Tier 3 source-only elites in Tier 2) into dedicated 5-instance-per-entry pools under the shared Enemies holder without counting toward standard clear-acceleration.
3. Swarm Event Pacing: Periodic high-density spawn events that temporarily freeze standard waves, play a UI warning countdown with screen gamma midtone dimming, and spawn targeted enemy types inside the player chunk on walkable ground-supported cells (including camera-visible cells), materializing enemies in an inactive, untouchable state alongside the animated spawn indicator VFX until the effect completes.

It does not own individual enemy combat AI, movement behaviors, or individual enemy damage/health logic. Those responsibilities are owned by the Enemy System (enemies-system.md). Boss encounter execution is owned by the Golem Boss System (golem-boss-system.md).

## Reading Map

- Primary code locations:
  - Assets/Scripts/Waves/WaveManager.cs
  - Assets/Scripts/Waves/WaveConfig.cs
  - Assets/Scripts/Spawners/Swarm/SwarmSpawner.cs
  - Assets/Scripts/UI/HUD/SwarmNotificationPresenter.cs
  - Assets/Scripts/Spawners/Enemies/EnemiesSpawner.cs
  - Assets/Scripts/Spawners/Enemies/GameplayActiveEnemiesProvider.cs
  - Assets/Scripts/Spawners/Enemies/Elites/EliteEnemySpawner.cs
  - Assets/Scripts/Spawners/Enemies/Elites/EliteSpawnDirector.cs
  - Assets/Scripts/Spawners/Enemies/Elites/EliteSpawnConfigSO.cs
  - Assets/Scripts/Spawners/Enemies/Constants/EliteSpawnConstants.cs
  - Assets/Scripts/Spawners/Enemies/EnemiesSpawnChanceRedistributionSystem.cs
  - Assets/Scripts/Spawners/Enemies/EnemySpawnInfo.cs
  - Assets/Scripts/Spawners/SpawnChanceInfo.cs
  - Assets/Scripts/Indicators/SpawnIndicatorScaleAnimation.cs
  - Assets/Scripts/Enemies/Base/EnemiesOutsidePlayerChunkTeleporter.cs
  - Assets/Scripts/Navigation/GridSystem/GridCellsNotVisibleByMainCamera.cs
  - Assets/Scripts/Interactables/IncreaseDifficultyTotem.cs
  - Assets/Scripts/GameFlow/Config/GameLoopProgressionConfigSO.cs
  - Assets/Scripts/GameFlow/RunSessionService.cs
  - Assets/Scripts/ReflexDI/ReflexPrefabInstantiator.cs
  - Assets/Scripts/Editor/Tests/TierConfigDrivenEnemySpawningTests.cs
  - Assets/Scripts/Editor/Tests/WaveManagerTests.cs
  - Assets/Scripts/Editor/Tests/EnemiesSpawnChanceRedistributionTests.cs
  - Assets/Scripts/Editor/Tests/EnemiesSpawnerStandardWaveTests.cs
  - Assets/Scripts/Editor/Tests/EnemiesOutsidePlayerChunkTeleporterTests.cs
  - Assets/Scripts/Editor/Tests/GridCellsNotVisibleByMainCameraTests.cs
  - Assets/Scripts/Editor/Tests/IncreaseDifficultyTotemTests.cs
  - Assets/Scripts/Editor/Tests/SwarmSpawnerTests.cs
  - Assets/Scripts/Editor/Tests/SwarmNotificationPresenterTests.cs
  - Assets/Scripts/Editor/Tests/SwarmSystemIntegrationTests.cs
  - Assets/Tests/PlayMode/SwarmPlayModeTests.cs
- Designer-authored data:
  - Assets/Scripts/Waves/WaveConfig.cs
  - Assets/ScriptableObjects/GameFlow/GameLoopProgressionConfig.asset
  - Assets/ScriptableObjects/Enemy/EliteSpawnConfig.asset
  - Assets/ScriptableObjects/Enemy/Basic/Tier2/
  - Assets/ScriptableObjects/Enemy/Basic/Tier3/
  - Assets/Textures/Enemies/EliteCrownPlaceholder.png
  - Assets/VFX/Spawning/Vfx_SingleEnemySpawnDuringSwarm.prefab
  - Enemy prefabs and pool limits referenced by EnemiesSpawner._poolEnemiesInfo and TierEnemySpawningConfig.EnemySpawnInfos
- DI installer:
  - Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs
- Related systems:
  - Boss management: Assets/Scripts/Enemies/Bosses/BossEncounterService.cs
  - Enemy entities and drops: Assets/Scripts/Enemies/Base/Enemy.cs, Assets/Scripts/Enemies/EnemyDropHandler.cs
  - Grid geometry and visibility: Assets/Scripts/Navigation/GridSystem/GridManager.cs, Assets/Scripts/Navigation/GridSystem/CellCameraVisibilityChecker.cs
- Related docs:
  - .agents/context/game-systems/enemies-system.md
  - .agents/context/game-systems/spawners-and-pooling-system.md
  - .agents/context/game-systems/navigation-system.md
  - .agents/context/game-systems/golem-boss-system.md
  - .agents/context/game-systems/ui-system.md
  - .agents/context/project-coding-standards.md
- Related agents or instructions:
  - .agents/skills/document-system/SKILL.md
  - .agents/skills/di-integration/SKILL.md
  - .agents/skills/check-optimalization/SKILL.md

## Architecture and Data Flow

- Core components:
  - WaveManager uses IEnemyWaveSpawner, ITimeFreezeState, and IRunSessionService, and implements IWaveFreezer and IStandardWaveSource. It applies active-tier modifiers to WaveConfig and advances scaled time only while neither standard wave freeze nor Freeze Timer is active. The returned spawn count controls whether a wave succeeds and grows. After each dispatched standard wave tick (after regular spawning, redistribution, and delay/growth commit), it increments int _dispatchedWaveCount and raises OnStandardWaveSpawned(dispatchedWave) even if the regular batch placed zero enemies.
  - WaveConfig: ScriptableObject defining wave pacing parameters: _startSpawnWaveDelay (default 8s), _firstWaveDelay (default 1s), _initialMaxEnemiesInWave (default 4), and _maxEnemiesInWaveMultiplier (default 1.2x).
  - SwarmSpawner: Scene component implementing ISwarmFreezer and ISwarmPhaseProvider (exposing zero-based SwarmRosterIndex => _currentSwarmIndex, which advances strictly after normal completion in EndSwarm and never on cancellation). Manages timed high-density swarm events (_minSwarmInterval = 120s, _maxSwarmInterval = 180s), scaled by per-tier SwarmIntervalMultiplier and SwarmSizeMultiplier from IRunSessionService.ActiveTierConfig.EnemySpawning, and stepped in Update via public AdvanceSwarm(float deltaTime) across explicit Idle, Warning, and Spawning states. Rolls cooldowns through RollNextSwarmInterval() (returning _effectiveMinSwarmInterval when max <= min and clamping Random.Range within [_effectiveMinSwarmInterval, _effectiveMaxSwarmInterval]). Freezes standard waves via IWaveFreezer, triggers warning and HUD presentation via ISwarmNotificationPresenter, selects target swarm enemy types sequentially based on _currentSwarmIndex (resetting _nextSwarmTime if EnemyConfigs.Count == 0), and drives incremental swarm spawning over ticks. Invokes CancelActiveSwarm() (hiding SwarmNotificationPresenter, unfreezing IWaveFreezer, resetting state, and rerolling _nextSwarmTime) if IsSuppressed becomes true during an active swarm or on OnDisable().
  - SwarmNotificationPresenter: Implements ISwarmNotificationPresenter. Animates HUD warning text via DOTween (DOScale, DOPunchScale) and dims screen midtones by lerping URP post-processing LiftGammaGain (_targetGamma = 0.7f, mapping [0f, 2f] to _targetGamma - 1f and guarding null Volume or VolumeProfile).
  - EnemiesSpawner: The central DI-bound standard/swarm spawner component implementing IOnRandomGridPosSpawner<EnemiesSpawner>, IEnemyWaveSpawner, ISwarmEnemySpawner, IEnemySpawnDifficultyController, IActiveEnemiesProvider, and IStandardWavePlacement. Injects IGridManager, Camera, IRunSessionService, and Reflex.Core.Container. In Awake(), clones the active tier's EnemySpawnInfos (or scene _poolEnemiesInfo fallback) via EnemySpawnInfo.CreateRuntimeCopy() into _runtimeEnemiesInfo so redistribution never mutates serialized ScriptableObject data, and creates an ObjectPool<Enemy> per entry that instantiates pooled enemies under an inactive staging parent via ReflexPrefabInstantiator.InstantiateInjectedObject with beforeActivate: enemy => enemy.SetBaseConfig(localInfo.ConfigOverride). Pre-warms pools in Start() while suppressing OnSpawnedEntityReleased notifications. Processes standard and swarm spawn calls, filters candidate cells for walkability, ground support, visibility (requireHiddenFromCamera: true for standard waves, false for swarms), and occupancy, checks out Swarm VFX spawns immediately into Enemy.BeginMaterialization and completes materialization immediately on OnVFXFinished (while SpawnIndicatorScaleAnimation runs its post-finish quick shrink before VFX destruction), maintains standard active entity count (CurrentlySpawnedObjectsCount), and shares EnemiesParent, CandidateCapacity, CollectCandidates, and TryGetPlacement with EliteEnemySpawner via IStandardWavePlacement.
  - EliteSpawnConfigSO, EliteSpawnDirector, and EliteEnemySpawner: Scene-bound elite wave subsystem. EliteSpawnConfigSO (Assets/ScriptableObjects/Enemy/EliteSpawnConfig.asset) stores _wavesPerCapIncrease (6), _perSlotSpawnChance (0.25), and 6 independent CollectibleDropEntry rewards at YOffset 0.85 (Skill Crate 25%, Armor 5%, Bubble Shield 5%, Fire Tails 3%, Freeze Timer 2%, Nuke 1%), validated fail-fast in DefaultGameplaySceneInstaller. EliteSpawnDirector (IEliteSpawnDirector) computes cap = min(MAX_LIVE_CAP [5], MIN_LIVE_CAP [1] + (waveNumber - 1) / wavesPerCapIncrease), freeSlots = max(0, cap - livingEliteCount), entryIndex = min(swarmRosterIndex, nextRosterCount - 1), and independent per-slot rolls using scene-local System.Random. EliteEnemySpawner validates crown/drop wiring on the strict next-tier roster (GameLoopProgressionConfigSO.GetNextEliteRoster(CurrentTierIndex)), pre-warms INSTANCES_PER_ENTRY (5) pooled enemies per source entry under _placement.EnemiesParent (via ReflexPrefabInstantiator with SetBaseConfig and one activation cycle), subscribes to OnStandardWaveSpawned, reconciles force-disabled checkouts, counts living elites (IsActiveCheckout && Health.IsAlive()), syncs physics transforms before initial candidate collection and after each successful checkout, checks pool.CountInactive > 0 before pool.Get(), configures crown and exclusive elite drops via Enemy.ConfigureEliteCheckout, activates, and calls ResetAfterRelocation(). OnDisable unsubscribes and drains active checkouts; OnDestroy disposes pools and destroys the staging parent.
  - GameplayActiveEnemiesProvider: Scene-bound IActiveEnemiesProvider composing EnemiesSpawner.CopyActiveEnemies(buffer) and EliteEnemySpawner.AppendActiveEnemies(buffer) so NukeEffectService and DroneTargetCoordinator observe active standard and elite enemies together without leaking elites into WaveManager's CurrentlySpawnedObjectsCount.
  - EnemiesSpawnChanceRedistributionSystem: Pure C# system helper initialized by EnemiesSpawner. Dynamically redistributes spawn probability weights on cloned _runtimeEnemiesInfo entries after each standard wave batch so harder enemies progressively appear.
  - EnemySpawnInfo & SpawnChanceInfo: Data structures holding enemy prefabs, optional _configOverride (EnemyConfigSO), max pool amounts, spawn probability weights, threshold flags, fixed-probability overrides, and CreateRuntimeCopy(). Tier 2 supplies a 4-enemy roster (470 total pre-warmed instances: CrawlingZombieLevel3 [380 HP / 50 dmg / 115 EXP], StandingZombieLevel3 [500 HP / 75 dmg / 140 EXP], BarrelEnemy [220 HP / 26 dmg / 110 EXP], StandingZombieLevel4 [900 HP / 98 dmg / 220 EXP]) with gold IsShiny = true. Tier 3 (source-only in GameLoopProgressionConfigSO._eliteSourceTier) reuses the same 4 prefabs in order with +25% HP, +20% EXP, unchanged damage/movement, and red HDR shine overrides (475 / 625 / 275 / 1125 HP; 138 / 168 / 132 / 264 EXP). Both playable tiers map SwarmRosterIndex 0..3+ to this ordered 4-entry elite ladder.
  - GridCellsNotVisibleByMainCamera: Static utility for camera-culled walkable cell sampling. Validates cell walkability, tests frustum visibility, checks occupancy caps using Physics.OverlapBoxNonAlloc against EntityLayers.Enemies, and provides both IEnumerable and caller-buffer (FillRandomWalkableCellsOutsidePlayerChunk) expanding-ring search outside the player chunk.
  - EnemiesOutsidePlayerChunkTeleporter: Periodic maintenance component (_checkForEnemiesOutsidePlayerChunkDelay = 2s) that computes exact `GridPlayerChunk` XZ bounds from corner cells (`Cells[0, 0]` and `Cells[Width - 1, Height - 1]` ± `CellSize * 0.5f`), queries active living enemies straying outside those bounds whose `MovementController.CanBeTeleported` passes (enforcing `EnemyMovementConstants.POST_RELOCATION_TELEPORT_GRACE_SECONDS = 3.0f` in unfrozen time), teleports them to random hidden walkable cells inside the chunk, and calls `ResetAfterRelocation()`.
  - IncreaseDifficultyTotem: Interactive map totem that calls IEnemySpawnDifficultyController to add a flat difficulty boost (RedistributionFactorBonus) to spawn chance redistribution.
  - BossEncounterService: Central service that manages boss encounters and suppresses swarm events by toggling ISwarmFreezer.IsSuppressed = true while an encounter is engaged.
- Key interfaces:
  - IWaveFreezer / IStandardWaveSource: Implemented by WaveManager. IWaveFreezer allows SwarmSpawner to pause/resume standard waves; IStandardWaveSource publishes OnStandardWaveSpawned(int waveNumber) to EliteEnemySpawner.
  - ISwarmFreezer / ISwarmPhaseProvider: Implemented by SwarmSpawner. ISwarmFreezer allows BossEncounterService to suppress swarms; ISwarmPhaseProvider exposes SwarmRosterIndex for elite roster selection.
  - IEnemyWaveSpawner exposes SpawnWave(int) and the live checkout count to WaveManager. IOnRandomGridPosSpawner<EnemiesSpawner> is a separate generic binding that delegates its void spawn call to SpawnWave.
  - IStandardWavePlacement: Implemented by EnemiesSpawner. Shares EnemiesParent, CandidateCapacity, CollectCandidates, and TryGetPlacement with EliteEnemySpawner.
  - IEliteSpawnDirector: Implemented by EliteSpawnDirector. Pure C# policy returning (EntryIndex, Attempts) per wave dispatch.
  - IActiveEnemiesProvider: Bound to GameplayActiveEnemiesProvider (composing EnemiesSpawner and EliteEnemySpawner) for NukeEffectService and DroneTargetCoordinator.
  - ISwarmEnemySpawner: Implemented by EnemiesSpawner. Injected into SwarmSpawner to retrieve enemy configurations (EnemyConfigs) and trigger spawns for specific enemy types.
  - ISwarmNotificationPresenter: Injected into SwarmSpawner to present incoming countdowns, ongoing burst notices, and screen dimming.
  - IEnemySpawnDifficultyController: Injected into map interactables (e.g. IncreaseDifficultyTotem) to boost enemy chance redistribution speed.
- Centralized constants:
  - EliteSpawnConstants (Assets/Scripts/Spawners/Enemies/Constants/EliteSpawnConstants.cs): MIN_LIVE_CAP = 1, MAX_LIVE_CAP = 5, INSTANCES_PER_ENTRY = 5.
- Runtime flow:
  - Initialization:
    1. EnemiesSpawner.Awake creates an ObjectPool<Enemy> for each configured EnemySpawnInfo with defaultCapacity and maxSize matching MaxAmount.
    2. WaveManager.Start loads parameters from WaveConfig (or defaults), setting _currentSpawnWaveDelay to _firstWaveDelay (1.0s) and _maxEnemiesInWave to _initialMaxEnemiesInWave (4).
    3. EnemiesSpawner.Start initializes EnemiesSpawnChanceRedistributionSystem and pre-warms all pools by retrieving and immediately releasing MaxAmount instances for each enemy type.
    4. SwarmSpawner.Start chooses the initial _nextSwarmTime within range [_minSwarmInterval, _maxSwarmInterval] (120s to 180s).
  - Standard wave flow
    1. The first attempt waits for FirstWaveDelay and runs on the step that reaches it. A successful timed attempt carries overshoot modulo the effective wave delay, so an overdue step never queues extra waves. After a successful wave, a zero checkout count can bypass the current delay and start a fresh interval. When an attempt places zero enemies, retry waits for the full effective delay even if the count is zero, and the requested wave size stays unchanged.
    2. SpawnWave scans expanding rings outside the player chunk, shuffles candidates, and revalidates hidden visibility, grid membership, walkability, exact ground support and occupancy before each checkout. It sums overlap occupancy and pending swarm reservations against the cell cap.
    3. Each accepted candidate uses the weighted runtime roster and a matching pool. Partial waves count as success. Once any spawn succeeds, the spawner redistributes weights once and WaveManager advances its next requested count using the configured growth and cap.
    4. WaveManager increments _dispatchedWaveCount and raises OnStandardWaveSpawned(dispatchedWave). EliteEnemySpawner reconciles force-disabled checkouts, counts living elites (ignoring dying elites waiting on death presentation), queries IEliteSpawnDirector, and when attempts > 0 and pool.CountInactive > 0, calls Physics.SyncTransforms() (accounting for disabled auto-sync), collects shuffled candidates via IStandardWavePlacement.CollectCandidates into its reused buffer, and checks out up to the requested attempts (syncing transforms again between same-tick elite placements). Failed placements or exhausted pools skip without carryover or archetype substitution.
  - Swarm Event Flow:
    1. SwarmSpawner.AdvanceSwarm decrements _nextSwarmTime when in Idle phase and neither IsSuppressed nor ITimeFreezeState.IsFrozen is true.
    2. When _nextSwarmTime <= 0, SwarmSpawner freezes standard waves (_waveFreezer.IsFrozen = true), selects the target enemy type from EnemyConfigs[clampedIndex] (or rerolls _nextSwarmTime if EnemyConfigs is empty), picks swarm size (_effectiveMinSwarmSize to _effectiveMaxSwarmSize, clamped to MaxAmount), and enters Warning phase.
    3. Warning Phase (_swarmWarningDuration = 10s): SwarmNotificationPresenter displays integer-ceiling countdown text and tweens URP LiftGammaGain midtones toward _targetGamma (0.7f).
    4. The first batch runs when the full warning ends; warning overshoot does not count toward the next batch. A positive _spawnTickInterval gives max(1, round(_swarmDuration / _spawnTickInterval)) ordered batches; a nonpositive interval gives one. Each batch requests its share of the rounded cumulative target. Later batches carry overshoot and deliver at most one planned batch per step until caught up. This preserves the requested total, subject to successful placement by EnemiesSpawner.
       - EnemiesSpawner checks inside-chunk cells with camera visibility allowed. With spawn VFX, it checks out and counts an enemy immediately, reserves its cell and disables combat via materialization. Completion or cancellation removes the reservation and callback. Completion validates token, walkability and unchanged support, then materializes or returns the instance. Camera or chunk motion alone does not invalidate the commitment.
    5. Completion or Cancellation: On normal completion, SwarmNotificationPresenter.Hide restores screen gamma and scales text to zero, _waveFreezer.IsFrozen is set to false, _currentSwarmIndex is incremented, and _nextSwarmTime is reset via RollNextSwarmInterval(). If IsSuppressed becomes true mid-swarm or OnDisable() runs, CancelActiveSwarm() hides the notification, unfreezes standard waves, resets swarm state, and rerolls _nextSwarmTime.
  - Teleportation Reconciliation Flow:
    1. EnemiesOutsidePlayerChunkTeleporter periodically inspects all active enemies in _enemiesHolder against exact `GridPlayerChunk` corner-cell XZ bounds (`Cells[0, 0]` and `Cells[Width - 1, Height - 1]` expanded by `CellSize * 0.5f`).
    2. Any living enemy outside those chunk XZ bounds whose `MovementController.CanBeTeleported` returns true (excluding stopped, knocked, airborne, falling, frozen, and recently enabled/relocated enemies within `POST_RELOCATION_TELEPORT_GRACE_SECONDS = 3.0f` unfrozen seconds) is identified.
    3. The teleporter samples hidden walkable cells inside the player chunk via GridCellsNotVisibleByMainCamera.FillWalkableCells, shuffles them, validates exact ground support, repositions the stray enemies, and calls `ResetAfterRelocation()` on their movement controllers (clearing velocity/spatial state and restarting the 3.0s unfrozen teleport grace period).
  - Release Flow:
    1. Upon enemy death and presentation completion, Enemy raises OnCanBeReleased.
    2. EnemiesSpawner cancels pending VFX, removes the active entry and deactivates the instance as part of pool release. Its release event precedes the checkout-count decrement.

## Rules and Invariants

- Critical behavior rules:
  - Standard wave spawning occurs strictly outside the active player chunk boundary on walkable grid cells hidden from camera view.
  - Swarm spawning occurs inside the active player chunk boundary on walkable ground-supported grid cells (including cells visible to the camera, via requireHiddenFromCamera: false), with checked-out enemies counted during materialization and unable to participate in combat until completion.
  - Both modes use overlap counts plus pending swarm reservations when a positive per-cell cap is configured.
  - EliteEnemySpawner must check pool.CountInactive > 0 before calling ObjectPool<Enemy>.Get() (Unity maxSize bounds retention on release, not instantiation) and must synchronize physics transforms before candidate collection and after each same-tick elite checkout.
  - Living or dying elites never enter EnemiesSpawner.CurrentlySpawnedObjectsCount; clear-triggered wave acceleration remains governed strictly by standard enemies, while GameplayActiveEnemiesProvider exposes both standard and elite enemies to Nuke and drones.
  - Standard waves must remain frozen (IsFrozen = true) throughout the entire duration (warning + spawning) of a swarm event; no elite rolls occur during Swarm freeze, Time Freeze, or pause.
  - Boss encounter suppression cancels warning and future swarm spawn ticks, hides the HUD warning, and unfreezes standard waves. Already committed materializations remain owned by EnemiesSpawner until their VFX finishes or the spawner cancels them.
  - Clear-triggered pacing requires a prior successful wave and no pending empty-attempt retry.
  - Spawn chance redistribution runs once per successful standard batch.
  - Pool instances must be pre-warmed to MaxAmount during Start() to eliminate runtime instantiation hitches.
  - Off-chunk enemy relocation respects `EnemyMovementConstants.POST_RELOCATION_TELEPORT_GRACE_SECONDS = 3.0f` measured in `Enemy.UnfrozenTime` (`OnEnable` and `ResetAfterRelocation`), preventing newly spawned (including swarm enemies placed at the chunk edge) or just-teleported enemies from immediately thrashing back across the chunk boundary even across a FreezeTimer pause.
- Ordering or sequencing guarantees:
  - Object pools are created in Awake() before redistribution initialization and pool pre-warming in Start().
  - Swarm warning shows the current positive ceiling in seconds when it changes. A hitch can skip a displayed numeral without shortening the authored warning interval.
  - Swarm completion unfreezes standard waves and restores post-processing gamma before scheduling the next swarm interval.
- Constraints contributors must preserve:
  - Keep wave, swarm, and spawner dependencies explicit through Reflex DI bindings.
  - Preserve field naming and spelling on serialized members (e.g. TresholdToStartAddingSpawnChanceToOtherInfos, SpawnChanceWillNotChange) to prevent asset data loss.
  - Keep ground support and grid-membership checks on placement. Standard waves require hidden cells. Swarms may commit to visible cells.

## Spawn Chance Redistribution Algorithm

The EnemiesSpawnChanceRedistributionSystem executes after a standard wave places at least one enemy.
1. Threshold Assessment: Evaluates configured EnemySpawnInfo entries and sets HasEverReachedThreshold = true when SpawnChance >= TresholdToStartAddingSpawnChanceToOtherInfos.
2. Active Source Selection: Operates on entries where SpawnChanceWillNotChange is false, starting at index 0.
3. Subtraction: Calculates spawnChanceScalar = _spawnChanceDecreaseFactor.GetRandomValueInRange() + RedistributionFactorBonus.
4. Redistribution:
   - If the current source's SpawnChance > spawnChanceScalar, it is decremented by spawnChanceScalar, and that amount is distributed to eligible downstream entries.
   - If the current source's SpawnChance <= spawnChanceScalar, its remaining chance is zeroed and distributed, and the active source advances to the next entry in the list.
5. Geometric Cascade: The distributed amount is split geometrically across eligible downstream entries where HasEverReachedThreshold is true (50% to first eligible entry, 25% to second, etc., with the remainder assigned to the final eligible entry). If no downstream entries are eligible, the full amount is assigned to the last entry in the list.
6. Dynamic Difficulty Boost: When the player activates an IncreaseDifficultyTotem, RedistributionFactorBonus is incremented, accelerating the rate at which harder enemies replace easier ones.

## Extension Points

- Wave Configuration: Create or edit WaveConfig ScriptableObjects to tune initial wave delays, standard delays, initial wave sizes, and exponential multipliers.
- New Enemy Types:
  1. Author an enemy prefab with required components and EnemyConfigSO.
  2. Add an EnemySpawnInfo entry to EnemiesSpawner._poolEnemiesInfo with desired prefab, MaxAmount, initial SpawnChance, and threshold values.
- Elite Tuning: Adjust _wavesPerCapIncrease, _perSlotSpawnChance, and _dropEntries in Assets/ScriptableObjects/Enemy/EliteSpawnConfig.asset, or replace IEliteSpawnDirector in DefaultGameplaySceneInstaller to adopt adaptive spawn policies while preserving EliteSpawnConstants bounds.
- Swarm Tuning: Adjust _minSwarmInterval, _maxSwarmInterval, _minSwarmSize, _maxSwarmSize, _swarmWarningDuration, _swarmDuration, and _spawnTickInterval in SwarmSpawner.
- Post-Processing & Presentation: Customize warning text animations, gamma midtone targets (_targetGamma), and transition durations in SwarmNotificationPresenter.
- Interactable Difficulty Modifiers: Implement new map interactables calling IEnemySpawnDifficultyController.IncreaseSpawnChanceRedistributionFactor.
- Assets/Scripts/Editor/Tests/WaveManagerTests.cs checks first and recurring waves on the crossing step. Swarm fixtures are in the Reading Map; test execution follows AGENTS.md.

## Integration Notes

- Upstream dependencies:
  - IGridManager: Supplies WorldGrid and GridPlayerChunk for cell sampling, walkability queries, and chunk bounds.
  - Camera: Injected main camera used for viewport visibility culling.
  - Reflex DI: Injects spawner, presenter, volume, and wave freezer interfaces via DefaultGameplaySceneInstaller.
  - URP Volume & LiftGammaGain: Controls screen midtone gamma dimming during swarm warnings.
  - DOTween: Controls HUD notification scale animations and post-processing gamma tweening.
- Downstream consumers:
  - WaveManager and SwarmSpawner drive enemy generation through EnemiesSpawner.
  - BossEncounterService suppresses swarms via ISwarmFreezer.
  - IncreaseDifficultyTotem modifies spawn progression via IEnemySpawnDifficultyController.
  - EnemiesOutsidePlayerChunkTeleporter maintains enemy proximity to the player.
- Cross-system coupling risks:
  - Delayed clear-triggered pacing: If an enemy entity gets stuck or fails to trigger its release callback upon death, CurrentlySpawnedObjectsCount will remain > 0, preventing immediate wave spawns and forcing full wave countdown delays.
  - Post-Processing Requirement: SwarmNotificationPresenter expects a Volume profile containing a LiftGammaGain component; if missing, screen dimming is safely bypassed but warning text remains active.

## Known Risks and Open Questions

- Known limitations:
  - ObjectPool.Release vs Manual Event Flow: In EnemiesSpawner, Enemy_OnRelease looks up the instance in _instancePoolMap to call pool.Release(enemy); if not found, it falls back to OnEnemyRelease(enemy). Care should be taken when modifying pool lifecycle events.
  - Spelling Invariants: Preserved misspelling TresholdToStartAddingSpawnChanceToOtherInfos must be maintained across all call sites to ensure inspector data compatibility.
  - Capped-player checks remain pending for first-wave, retry, and clear boundaries, growth after successful placement, and swarm batch count and order under a hitch. Check that pause and Freeze Timer preserve countdowns and that standard waves resume only after the swarm completes or cancels. Profile dense batches with materialization VFX active.
- Open design questions:
  - Should stray enemy teleportation include an arrival VFX/SFX telegraph similar to swarm spawns?
