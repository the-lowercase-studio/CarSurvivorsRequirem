# DI and Game Flow System Documentation

## Purpose

The DI and Game Flow system owns Reflex dependency injection container setup, boot-scene cross-scene service registration, code-driven pre-activation prefab injection, asynchronous scene loading, global time scale and pause/resume management, multi-tier roguelite run progression, build snapshot carryover, per-tier visual theme swapping, and win/loss transition coordination.

It is responsible for:

- Project-level Reflex singleton bindings that survive scene transitions (input, time scale, scene loading, progression config, multi-tier run session state, and scoreboard).
- Scene-level dependency injection containers for Main Menu settings/UI input scope and Gameplay scene references/services.
- Boot-scene cross-scene service registration injected into each newly built scene container via SceneScope.OnSceneContainerBuilding (audio mixers, background audio, loading overlay, and damage numbers spawner initialized with the active gameplay camera).
- Code-driven pre-activation prefab injection via ReflexPrefabInstantiator (replacing prefab-attached GameObjectSelfInjector components).
- Managing scene navigation across Boot -> Main Menu -> Gameplay (RuinedBloodCity) with double-load protection and lifecycle events via IGameSceneLoader / GameSceneLoader.
- Global time scale control (Time.timeScale) and pause/resume state tracking through IGameTimeService / GameTimeService, plus automatic 1x unpaused reset on scene loads.
- Multi-tier run session state, tier configuration lookup, build snapshot capture/restoration (level, EXP, timer, initialized skills, and upgraded stat values), dev-build god-mode state, and session resets via IRunSessionService / RunSessionService and GameLoopProgressionConfigSO.
- Applying active tier visual themes (post-processing VolumeProfile, RenderSettings.skybox, directional light overrides, and shared water materials) on scene startup via ITierVisualThemeController / TierVisualThemeController.
- Coordinating pause state and end-of-run transitions across the pause menu, developer console overlay, stage portal transitions, death screen, and final-tier completion screen.

It is not responsible for:

- Domain gameplay logic inside bound services (combat, skill execution, enemy/wave spawning, boss AI, audio mixing, or UI layout/button formatting).
- Skill upgrade selection algorithms or EXP curve calculations (owned by Skills and Level systems).
- Unity scene visual or hierarchy setup beyond installer and theme references.

## Reading Map

- Primary code locations:
  - Assets/Scripts/ReflexDI/BootLoader.cs
  - Assets/Scripts/ReflexDI/ProjectInstaller.cs
  - Assets/Scripts/ReflexDI/MainMenuInstaller.cs
  - Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs
  - Assets/Scripts/ReflexDI/ReflexPrefabInstantiator.cs
  - Assets/Scripts/GameFlow/GameSceneLoader.cs
  - Assets/Scripts/GameFlow/GameTimeService.cs
  - Assets/Scripts/GameFlow/RunSessionService.cs
  - Assets/Scripts/GameFlow/TierVisualThemeController.cs
  - Assets/Scripts/GameFlow/Config/GameLoopProgressionConfigSO.cs
  - Assets/Scripts/GameFlow/Constants/GameTimeConstants.cs
  - Assets/Scripts/GameFlow/Constants/ProgressionConstants.cs
- Assembly definitions and internals visibility:
  - Assets/Scripts/CarSurvivors.Runtime.asmdef
  - Assets/Scripts/AssemblyInfo.cs
  - Assets/ScriptableObjects/CarSurvivors.ScriptableObjects.asmref
  - Assets/Scripts/Editor/CarSurvivors.Editor.asmdef
  - Assets/Scripts/Editor/Tests/CarSurvivors.Editor.Tests.asmdef
  - Assets/Tests/PlayMode/CarSurvivors.PlayMode.Tests.asmdef
  - Assets/Plugins/Demigiant/DOTween/Modules/DOTween.Modules.asmdef
- Authoritative prefabs, scenes, and designer-authored data:
  - Assets/Resources/ProjectScope.prefab
  - Assets/Scenes/Boot.unity
  - Assets/Scenes/MainMenu.unity
  - Assets/Scenes/RuinedBloodCity.unity
  - Assets/ScriptableObjects/GameFlow/GameLoopProgressionConfig.asset
  - Assets/Settings/Tier2VolumeProfile.asset
  - Assets/Materials/Skybox/Tier2Skybox.mat
  - Assets/Materials/Environment/Water/WaterLarge_Tier2.mat
  - Assets/Materials/Environment/Water/WaterSmall_Tier2.mat
- Related runtime integrations:
  - Assets/Scripts/UI/Loading/LoadingOverlayPresenter.cs
  - Assets/Scripts/UI/EndOfRun/DemoThankYouPresenter.cs
  - Assets/Scripts/UI/Common/MenuButtonsFunctionality.cs
  - Assets/Scripts/UI/Pause/PausePresenter.cs
  - Assets/Scripts/UI/Death/PlayerDeathPresenter.cs
  - Assets/Scripts/UI/DevConsole/DevConsolePresenter.cs
  - Assets/Scripts/UI/DevConsole/GameplayDevCommandsRegistrar.cs
  - Assets/Scripts/UI/HUD/TimerPresenter.cs
  - Assets/Scripts/UI/Skills/SkillsStatsPresenter.cs
  - Assets/Scripts/Input/GameInputService.cs
  - Assets/Scripts/Audio/BackgroundAudioManager.cs
  - Assets/Scripts/Interactables/NextStagePortal.cs
  - Assets/Scripts/Interactables/GolemStatue.cs
  - Assets/Scripts/Spawners/MapInteractablesSpawner.cs
  - Assets/Scripts/Spawners/Enemies/EnemiesSpawner.cs
  - Assets/Scripts/UI/HUD/BossLocationIndicatorsPresenter.cs
  - Assets/Scripts/Spawners/Enemies/Elites/EliteEnemySpawner.cs
  - Assets/Scripts/Spawners/Enemies/Elites/EliteSpawnDirector.cs
  - Assets/Scripts/Spawners/Enemies/Elites/EliteSpawnConfigSO.cs
  - Assets/Scripts/Spawners/Enemies/GameplayActiveEnemiesProvider.cs
  - Assets/Scripts/LevelSystem/Exp/ExpParticleSpawner.cs
  - Assets/Scripts/Enemies/Bosses/BossEncounterService.cs
  - Assets/Scripts/Player/PlayerDeathHandler.cs
  - Assets/Scripts/Player/PlayerDamagedHandler.cs
  - Assets/Scripts/Skills/SkillsRegistry.cs
  - Assets/Scripts/LevelSystem/LevelController.cs
- Automated tests:
  - Assets/Scripts/Editor/Tests/SkillsTierCarryoverTests.cs
  - Assets/Scripts/Editor/Tests/TierConfigDrivenEnemySpawningTests.cs
  - Assets/Scripts/Editor/Tests/ScoreBoardDualSortTests.cs
  - Assets/Tests/PlayMode/PlayModeTestHarness.cs
  - Assets/Tests/PlayMode/BootMainMenuGameplaySmokeTests.cs
- Related docs:
  - .agents/context/game-systems/audio-system.md
  - .agents/context/game-systems/damage-numbers-system.md
  - .agents/context/game-systems/dev-console-system.md
  - .agents/context/game-systems/enemy-spawning-and-waves-system.md
  - .agents/context/game-systems/golem-boss-system.md
  - .agents/context/game-systems/input-system.md
  - .agents/context/game-systems/interactables-system.md
  - .agents/context/game-systems/level-system.md
  - .agents/context/game-systems/navigation-system.md
  - .agents/context/game-systems/player-system.md
  - .agents/context/game-systems/power-ups-system.md
  - .agents/context/game-systems/scoreboard-system.md
  - .agents/context/game-systems/settings-system.md
  - .agents/context/game-systems/skills-system.md
  - .agents/context/game-systems/spawners-and-pooling-system.md
  - .agents/context/game-systems/tower-boss-system.md
  - .agents/context/game-systems/ui-system.md
  - .agents/context/adr/ADR-001-reflex-di-architecture.md
  - .agents/context/adr/ADR-004-designer-authored-data-and-prefabs.md
  - .agents/context/adr/ADR-005-fail-fast-and-inspector-null-checks-policy.md
  - .agents/context/project-coding-standards.md
  - .agents/context/technology-documentation.md
- Related agents or instructions:
  - .agents/skills/di-integration/SKILL.md
  - .agents/skills/architecture-review/SKILL.md
  - .agents/skills/document-system/SKILL.md

## Architecture and Data Flow

- Core components (DI installers and prefab injection):
  - Assets/Scripts/ReflexDI/ProjectInstaller.cs registers project-scoped singletons on Assets/Resources/ProjectScope.prefab:
    - Input: validates _inputActions, _inputGlyphCatalog, and _inputRuntimeConfig fail-fast, binds them as singletons, registers Assets/Scripts/Input/GameInputService.cs (as IGameplayInput, IInputCommands, IInputContexts, IInputDeviceContext, IInputActionSource, IInputRuntime) and Assets/Scripts/Input/InputPromptService.cs (as IInputPromptProvider), and subscribes builder.OnContainerBuilt += SpawnInputRuntimeDriver to instantiate, AttributeInjector.Inject, and activate a persistent DontDestroyOnLoad InputRuntimeDriver before any scene Awake runs.
    - Scene Loading, Time Scale & Progression: validates _progressionConfig (calling GameLoopProgressionConfigSO.ValidateEliteSources(), which runs ValidateConfiguration() plus distinct _eliteSourceTier ID, non-empty next-tier rosters, valid prefabs, and finite valid stats on every elite source entry) and binds Assets/Scripts/GameFlow/GameTimeService.cs (as IGameTimeService), Assets/Scripts/GameFlow/GameSceneLoader.cs (as IGameSceneLoader), _progressionConfig (GameLoopProgressionConfigSO), and Assets/Scripts/GameFlow/RunSessionService.cs (as IRunSessionService and IRunSkillRewardCarryover on the same singleton).
    - ScoreBoard: binds Assets/Scripts/ScoreBoard/StoredScoreBoard.cs, Assets/Scripts/ScoreBoard/ScoreBoardNewScoreSaver.cs (as IScoreBoardNewScoreSaver), and Assets/Scripts/ScoreBoard/ScoreBoardBestScoreGetter.cs (as IScoreBoardBestScoreGetter).
  - Assets/Scripts/ReflexDI/MainMenuInstaller.cs registers menu-scoped settings services (scoped lifetime): AudioVolumeSetting, GraphicSetting, FullScreenSetting, ResolutionSetting, and DamageNumbersSetting (each bound to their ISetting<TSelf, TValue> and ISettingLoader interfaces), plus the scene UiInputScope singleton (fail-fast validated).
  - Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs binds scene object references and services:
    - Camera: Main Camera (Camera) and optional CinemachineCombatFollowOffsetController (ICinemachineCombatFollowOffsetController).
    - Player: PlayerManager (IPlayerManager) and child ISkillUpgradePresenter.
    - UI Presenters & Input Scope: UiInputScope (fail-fast validated), SkillsStatsPresenter (ISkillsStatsPresenter, fail-fast validated), PausePresenter (IPausePresenter, fail-fast validated), PlayerDeathPresenter (IPlayerDeathPresenter), optional DemoThankYouPresenter (IDemoThankYouPresenter), PlayerLevelPresenter (IPlayerLevelPresenter), SkillsVisualPresenter (ISkillsVisualPresenter), TimerPresenter (ITimerPresenter), SwarmNotificationPresenter (ISwarmNotificationPresenter), and optional BossHUDPresenter (IBossHUDPresenter), ArenaLeashWarningPresenter (IArenaLeashWarningPresenter), and PlayerSkillsHUDPresenter (IPlayerSkillsHUDPresenter). Scene-local presenters with no external callers (such as BossLocationIndicatorsPresenter) consume injected scene/project contracts directly without adding installer bindings.
    - Dev Console: DevConsoleService (IDevConsoleService), and optional DevConsolePresenter (IDevConsolePresenter) and GameplayDevCommandsRegistrar (IGameplayDevCommandsRegistrar).
    - Grid & Skill Upgrade Flow: GridManager (IGridManager) and SkillUpgradeFlow (ISkillUpgradeFlow).
    - Spawners & Collectibles: fail-fast validates _eliteEnemySpawner, _eliteSpawnConfig (calling ValidateConfiguration()), _enemiesSpawner, _waveManager, _swarmSpawner, and _mainCamera; binds EnemiesSpawner (IOnRandomGridPosSpawner<EnemiesSpawner>, IEnemyWaveSpawner, ISwarmEnemySpawner, IEnemySpawnDifficultyController, IStandardWavePlacement), GameplayActiveEnemiesProvider (composing EnemiesSpawner and EliteEnemySpawner as the single scene IActiveEnemiesProvider), EliteSpawnConfigSO, EliteSpawnDirector (IEliteSpawnDirector), CollectibleDropNotifier (ICollectibleDropNotifier, ICollectibleDropSuppressor), DropAnimationConfiguration, ExpParticleSpawner (IInWorldSpaceSpawner<ExpParticleSpawner, float>), and ExplosionVfxPool (IExplosionVfxPool, fail-fast validated).
    - Waves, Swarms & Bosses: WaveManager (IWaveFreezer, IStandardWaveSource), SwarmSpawner (ISwarmFreezer, ISwarmPhaseProvider), and optional BossEncounterService (IBossEncounterService).
    - Post-Processing, Tier Visuals & Power-Up Services: Post-Processing Volume (Volume), optional TierVisualThemeController (ITierVisualThemeController), and fail-fast validated NukeEffectService, TimeFreezeService (bound as ITimeFreezeState), BubbleShieldService (bound as IBubbleShield), ArmorService (bound as IArmorService), and FireTailsService (bound as IFireTailsService).
  - Assets/Scripts/ReflexDI/BootLoader.cs validates _loadingOverlayPresenter fail-fast in Start() and hooks SceneScope.OnSceneContainerBuilding (unhooking in OnDisable()) to register boot-scene services into every newly built scene container: AudioMixersManager (IAudioMixersManager), BackgroundAudioManager (IBackgroundAudioManager), LoadingOverlayPresenter (ILoadingOverlayPresenter), and DamageNumbersSpawner (IInWorldSpaceSpawner<DamageNumbersSpawner, DamageNubmersSpawnerConfig> and IEnableDisableFunctionalityTrigger<DamageNumbersSpawner>). It also scans scene root objects via GetComponentInChildren<DefaultGameplaySceneInstaller>() to pass the active scene MainCamera to DamageNumbersSpawner.Initialize(Camera).
  - Assets/Scripts/ReflexDI/ReflexPrefabInstantiator.cs provides static pre-activation injection helpers (CreateInactiveStagingParent and InstantiateInjectedObject overloads). It instantiates prefabs under an inactive staging transform so Awake() and OnEnable() do not run yet, calls GameObjectInjector.InjectObject(instance, container) to populate all [Inject] fields on root MonoBehaviours, optionally executes an Action<T> beforeActivate callback (for example, EnemiesSpawner calling Enemy.SetBaseConfig(ConfigOverride)), and reparents the instance to its active destination parent so Awake() and OnEnable() execute with all dependencies and overrides already in place.
- Core components (Game Flow services and transition presenters):
  - GameScene: Serialized enum defining available scenes (MainMenu = 1, RuinedBloodCity = 2). Boot scene index is 0.
  - GameSceneLoader returns the active operation for a duplicate load. A null operation returns with no loading state or start event. On success it stores the operation and completion callback, then raises OnStartLoadingScene synchronously. Completion clears the operation and IsLoading, resets game time, updates CurrentLoadedScene and raises OnSceneLoaded.
  - GameTimeService (implementing IGameTimeService): Project singleton tracking TargetTimeScale (default 1f, bounded within [0.05f, 100f]) and IsPaused. Pause() sets IsPaused = true and applies Time.timeScale = 0f while preserving TargetTimeScale; Resume() sets IsPaused = false and applies TargetTimeScale; SetTimeScale(float) validates finite bounds and writes Time.timeScale immediately only when !IsPaused; Reset() restores TargetTimeScale = 1f, IsPaused = false, and Time.timeScale = 1f. Provides an injectable Action<float> constructor overload for deterministic unit testing.
  - GameLoopProgressionConfigSO: ScriptableObject defining playable LoopTierConfig entries (_tiers), a source-only next-tier tail (_eliteSourceTier, used exclusively for ID and ordered enemy roster when the final playable tier spawns elites; never exposed as a playable stage in TotalTiersCount, IsFinalTier, portal transitions, or loadtier), _portalVortexDuration (default 1.2s), and _portalVortexSpins (default 2.0). Exposes fail-fast ValidateConfiguration(), strict ValidateEliteSources(), clamped GetTier(int), and strict zero-based GetNextEliteRoster(int playableTierIndex) (throws on invalid indices or empty rosters; never falls back to GetTier). Each LoopTierConfig groups TierId, DisplayName, StatueProgressFormat, StatueChallengePrompt, optional OverrideScene/SceneOverride, TierEnemySpawningConfig, TierBossConfig, and TierVisualThemeConfig.
  - RunSessionService (implementing IRunSessionService): Project singleton tracking CurrentTierIndex, TotalTiersCount, IsFinalTier, ActiveTierConfig, ProgressionConfig, HasPendingRestorationSnapshot, AccumulatedRunSeconds, and dev-build-gated IsGodModeEnabled. Captures in-memory RunSessionSnapshot data (Level, Exp, ElapsedSeconds, and SavedSkillSnapshot / SavedStatValue lists) via CaptureSnapshotAndAdvanceTier and CaptureSnapshotAndSetTier, records final run seconds via CaptureFinalRunTimer, exposes TryGetRestoredLevel and TryGetRestoredSkills, and resets run state via ResetSession() and ResetSessionToTier(int).
  - TierVisualThemeController (implementing ITierVisualThemeController): Scene MonoBehaviour applying IRunSessionService.ActiveTierConfig.VisualTheme in Start(): swaps post-processing Volume.sharedProfile, RenderSettings.skybox (with DynamicGI.UpdateEnvironment()), directional light color/intensity/rotation (failing fast if _directionalLight is unassigned when OverrideDirectionalLight is true), and shared materials on _waterLargeRenderers and _waterSmallRenderers without mutating material assets on disk.
  - LoadingOverlayPresenter (implementing ILoadingOverlayPresenter): Persistent Boot-scene presenter bound into every scene container by BootLoader. Displays a high-priority Canvas (sortingOrder = 1000) with animated ellipsis dots ("Loading." -> "Loading.." -> "Loading..." or "Loading Tier {N}...") on OnStartLoadingScene and fades out one frame after OnSceneLoaded using unscaled DOTween.
  - DemoThankYouPresenter (implementing IDemoThankYouPresenter): Scene UI presenter opened by NextStagePortal when completing the final tier; hides active skill upgrades, saves a survived ScoreBoardRecord, displays final level, completion time, and SkillsStatsPresenter breakdown, hides pause, acquires InputContextScopeKind.Death, and calls IGameTimeService.Pause().
  - MenuButtonsFunctionality: Scene button helper injecting IGameSceneLoader and IRunSessionService. Calls IRunSessionService?.ResetSession() before OnTryAgainClicked() and OnSceneLoadClicked(string) transitions so retries and menu navigations always reset tier progression, snapshots, timer, and god mode.
- Key interfaces:
  - IGameSceneLoader: Contract for scene loading, reloading, IsLoading guard, current scene state, and load lifecycle events. Colocated in Assets/Scripts/GameFlow/GameSceneLoader.cs.
  - IGameTimeService: Contract for TargetTimeScale, IsPaused, Pause(), Resume(), SetTimeScale(float), and Reset(). Colocated in Assets/Scripts/GameFlow/GameTimeService.cs.
  - IRunSessionService exposes tier progression, owned build snapshots, elapsed time and run reset. IRunSkillRewardCarryover separately stores one SkillRewardCarryover made of queued types and active offer values. TakePendingSkillRewards consumes it once. Reset clears both forms of state. Both interfaces are colocated in Assets/Scripts/GameFlow/RunSessionService.cs.
  - ITierVisualThemeController: Contract exposing ApplyActiveTierTheme(). Colocated in Assets/Scripts/GameFlow/TierVisualThemeController.cs.
  - ILoadingOverlayPresenter: Contract exposing IsVisible and ShowImmediate(string). Colocated in Assets/Scripts/UI/Loading/LoadingOverlayPresenter.cs.
  - IDemoThankYouPresenter: Contract exposing EnableThankYouScreen(). Colocated in Assets/Scripts/UI/EndOfRun/DemoThankYouPresenter.cs.
  - IPlayerDeathPresenter: Contract exposing EnableDeathScreen() called by PlayerDeathHandler. Colocated in Assets/Scripts/UI/Death/PlayerDeathPresenter.cs.
- Centralized constants:
  - GameTimeConstants (Assets/Scripts/GameFlow/Constants/GameTimeConstants.cs):
    - DEFAULT_TIME_SCALE = 1f
    - PAUSED_TIME_SCALE = 0f
    - MIN_TIME_SCALE = 0.05f
    - MAX_TIME_SCALE = 100f
  - ProgressionConstants (Assets/Scripts/GameFlow/Constants/ProgressionConstants.cs):
    - DEFAULT_PORTAL_VORTEX_DURATION = 1.2f
    - DEFAULT_PORTAL_VORTEX_SPINS = 2.0f
    - DEFAULT_STATUE_PROGRESS_FORMAT = "Towers destroyed ({0}/{1})"
    - DEFAULT_STATUE_CHALLENGE_PROMPT = "Challenge first Titan"
    - DEFAULT_MAX_ENEMIES_IN_WAVE_CAP = 45
    - LOADING_OVERLAY_SORTING_ORDER = 1000
    - LOADING_FADE_OUT_DURATION = 0.35f
    - LOADING_DOTS_INTERVAL = 0.4f
    - DEFAULT_LOADING_TIER_FORMAT = "Loading Tier {0}"
    - DEFAULT_LOADING_TEXT = "Loading"
- Runtime flow:
  1. Project boot & container setup: Boot.unity initializes the Reflex project container from Assets/Resources/ProjectScope.prefab. ProjectInstaller validates required assets/config and registers project-scoped singletons, then spawns, injects, and activates a persistent DontDestroyOnLoad InputRuntimeDriver on OnContainerBuilt before any scene Awake executes.
  2. Boot handoff to Main Menu: BootLoader.Start validates _loadingOverlayPresenter, subscribes InstallExtra to SceneScope.OnSceneContainerBuilding, and waits one frame (WaitForEndOfFrame) before calling IGameSceneLoader.LoadNewSceneAsync(GameScene.MainMenu).
  3. Scene transition & scene container binding: GameSceneLoader checks IsLoading, starts single-mode SceneManager.LoadSceneAsync, and emits OnStartLoadingScene (LoadingOverlayPresenter covers the screen immediately; GameInputService resets active scopes/queues and locks scene readiness; SkillsStatsPresenter hides and detaches live stats). As the target scene container builds, BootLoader.InstallExtra updates DamageNumbersSpawner with MainCamera if DefaultGameplaySceneInstaller is found under scene roots and registers boot singletons into the scene container. Upon load completion, GameSceneLoader calls IGameTimeService.Reset(), updates CurrentLoadedScene, and emits OnSceneLoaded (LoadingOverlayPresenter yields one frame and fades out via unscaled DOTween; BackgroundAudioManager updates music; GameInputService clears loading lock).
  4. Dynamic gameplay prefab injection: Pooled and dynamically spawned prefabs with root [Inject] dependencies (Enemy in EnemiesSpawner, ExpParticle in ExpParticleSpawner, GolemBoss and NextStagePortal in BossEncounterService) are instantiated through ReflexPrefabInstantiator.InstantiateInjectedObject rather than prefab-attached GameObjectSelfInjector components. Spawned hierarchies with child [Inject] components (MapInteractablesSpawner) use GameObjectInjector.InjectRecursive.
  5. On gameplay startup, LevelController restores level and EXP in Awake, SkillsRegistry restores owned skills and their runtime stats in Start, and TimerPresenter seeds accumulated time. SkillUpgradePresenter takes pending rewards and rebinds them after a frame so the registry has restored. Tier-specific visuals, enemy spawning and bosses consume the active config.
  6. Required tower defeats unlock statue interaction. The awakening sequence spawns the Golem and its defeat creates the portal. Entering the portal hides skill rewards and acquires Dying while it pauses the timer, protects the player, disables skills and performs the vortex. On non-final completion the portal captures pending rewards, then snapshots the owned build and advances the tier before loading. Final completion captures elapsed time and opens the victory presenter.
  7. Pause & Dev Console flow: PausePresenter toggles pause UI and calls IGameTimeService.Pause() / Resume() (preserving any active TargetTimeScale multiplier set via the Dev Console timescale command). DevConsolePresenter records whether the game was already paused before opening, calls IGameTimeService.Pause() on Show(), and calls Resume() on Hide() only if the player is alive and the game was not paused prior to opening.
  8. Death VFX completion opens the death presenter. Final portal completion opens the victory presenter. Each compares elapsed time with the previous best for its outcome before saving, then takes terminal UI input and pause. The victory presenter supplies its own default focus. Try Again and Main Menu reset run and pending reward state before scene navigation.

## Rules and Invariants

- Critical behavior rules:
  - Explicit dependency injection via Reflex must be preserved; avoid direct GameObject.Find, FindAnyObjectByType, or static service locators.
  - Scene-specific bindings belong in DefaultGameplaySceneInstaller.cs, menu settings in MainMenuInstaller.cs, project-lifetime singletons in ProjectInstaller.cs, and cross-scene boot singletons in BootLoader.cs.
  - Do not attach Reflex.Components.GameObjectSelfInjector to prefabs. Use ReflexPrefabInstantiator.InstantiateInjectedObject (with a reusable inactive staging parent created via CreateInactiveStagingParent for object pools) so GameObjectInjector.InjectObject and any pre-activation configuration run deterministically before Awake() and OnEnable(). Use GameObjectInjector.InjectRecursive only when child GameObjects in a spawned hierarchy also carry [Inject] fields (such as MapInteractablesSpawner).
  - Required project assets (_inputActions, _inputGlyphCatalog, _inputRuntimeConfig, _progressionConfig with valid elite sources in ProjectInstaller), boot references (_loadingOverlayPresenter in BootLoader), menu input scope (_uiInputScope in MainMenuInstaller), and required gameplay scene services (_uiInputScope, _eliteEnemySpawner, _eliteSpawnConfig, _enemiesSpawner, _waveManager, _swarmSpawner, _mainCamera, _skillsStatsPresenter, _pausePresenter, _explosionVfxPool, _nukeEffectService, _timeFreezeService, _bubbleShieldService, _armorService, and _fireTailsService in DefaultGameplaySceneInstaller) must fail fast with InvalidOperationException if unassigned.
  - GameScene enum integer values (MainMenu = 1, RuinedBloodCity = 2) must match Unity Build Settings scene indices.
  - GameSceneLoader.LoadNewSceneAsync MUST guard overlapping load requests via IsLoading (returning _activeLoadOperation) and invoke IGameTimeService.Reset() upon completion so new or reloaded scenes start unpaused at 1x time scale.
  - Do not mutate Time.timeScale directly in UI or gameplay scripts; always inject and use IGameTimeService (Pause, Resume, SetTimeScale, Reset). SetTimeScale updates TargetTimeScale and only writes Time.timeScale immediately when !IsPaused, so changing timescale from the Dev Console never unpauses background simulation while paused.
  - Callers changing IRunSessionService.CurrentTierIndex before a scene reload (such as NextStagePortal or GameplayDevCommandsRegistrar.HandleLoadTierCommand) must update IRunSessionService BEFORE calling IGameSceneLoader.LoadNewSceneAsync / ReloadCurrentSceneAsync, because OnStartLoadingScene fires synchronously and LoadingOverlayPresenter reads CurrentTierIndex + 1 immediately.
  - Temporary combat state (player HP, Armor plates, active power-up timers, wave/swarm counters) resets naturally on tier reload, while player Level, EXP, initialized skills, upgraded stats, accumulated run timer, and dev-build god mode carry over across non-final tiers via IRunSessionService.
  - Logic or animations intended to run while paused or during loading transitions must use Time.unscaledDeltaTime, WaitForSecondsRealtime, or unscaled DOTween updates (SetUpdate(true)).
- Ordering or sequencing guarantees:
  - OnStartLoadingScene is emitted synchronously right after SceneManager.LoadSceneAsync starts.
  - OnSceneLoaded is emitted after scene loading finishes, IGameTimeService.Reset() executes, and CurrentLoadedScene updates.
  - LoadingOverlayPresenter yields one frame after OnSceneLoaded before starting its fade-out tween so scene Awake() and Start() initialization completes behind the opaque curtain.
  - BootLoader hooks SceneScope.OnSceneContainerBuilding in Start() and unhooks in OnDisable().
  - ReflexPrefabInstantiator runs GameObjectInjector.InjectObject and beforeActivate while the instance is parented under an inactive staging transform, strictly before reparenting triggers Awake() and OnEnable().
- Constraints contributors must preserve:
  - Installer classes should focus exclusively on dependency validation and registration, avoiding embedded gameplay or presentation logic.
  - Keep IGameTimeService, IGameSceneLoader, GameLoopProgressionConfigSO, and IRunSessionService bound as project-level singletons in ProjectInstaller.
  - Inject IGameSceneLoader for scene loading rather than calling SceneManager directly in domain code.
  - Ensure any new retry or quit-to-menu entry point calls IRunSessionService.ResetSession() so tier state never leaks into a fresh run.
  - Follow ADR-004 before editing .unity, .prefab, .asset, or .meta files directly.

## Extension Points

- Safe extension areas:
  - ProjectInstaller.cs: register new global services with scene-independent lifetimes.
  - DefaultGameplaySceneInstaller.cs: bind new gameplay-scoped services, UI presenters, or scene object references.
  - MainMenuInstaller.cs: bind menu-scoped settings or menu-only UI presenters.
  - BootLoader.cs (InstallExtra): register cross-scene MonoBehaviour services owned by the boot scene.
  - ReflexPrefabInstantiator.cs: use InstantiateInjectedObject (and optional beforeActivate callbacks) whenever instantiating pooled or dynamic prefabs that require [Inject] dependencies or config overrides prior to Awake() / OnEnable().
  - GameLoopProgressionConfigSO (Assets/ScriptableObjects/GameFlow/GameLoopProgressionConfig.asset): promote a future playable tier (e.g., Tier 3) by moving its config into _tiers with full playable data and authoring the following tier (e.g., Tier 4) in _eliteSourceTier so production always defines one more elite-source tier than playable stages.
  - GameScene enum and Unity Build Settings: add new scene entries with matching build indices.
  - Subscribe to IGameSceneLoader.OnStartLoadingScene or OnSceneLoaded for cross-scene cleanup or audio transitions.
  - Query IRunSessionService.ProgressionConfig.GetNextEliteRoster(CurrentTierIndex) for strict cross-tier elite roster lookups (never use the clamped GetTier method for elite sources).
- Required dependencies and contracts:
  - New Reflex bindings should prefer narrow colocated interfaces.
  - Scene navigation requests must use IGameSceneLoader; time scale and pause control must use IGameTimeService.
  - Tier-dependent gameplay systems must inject IRunSessionService and tolerate null or empty tier overrides in isolated test scenes by falling back to scene-authored defaults.
- Testing implications:
  - C# compile verification: dotnet build CarSurvivors.Runtime.csproj -p:BuildProjectReferences=false, dotnet build CarSurvivors.Editor.csproj -p:BuildProjectReferences=false, dotnet build CarSurvivors.Editor.Tests.csproj -p:BuildProjectReferences=false, and dotnet build CarSurvivors.PlayMode.Tests.csproj -p:BuildProjectReferences=false.
  - EditMode & PlayMode DI test harness patterns: see .agents/skills/unity-write-tests/references/car-survivors-test-harness.md, Assets/Scripts/Editor/Tests/SkillsTierCarryoverTests.cs, Assets/Scripts/Editor/Tests/TierConfigDrivenEnemySpawningTests.cs, Assets/Scripts/Editor/Tests/ScoreBoardDualSortTests.cs, Assets/Tests/PlayMode/PlayModeTestHarness.cs, and Assets/Tests/PlayMode/BootMainMenuGameplaySmokeTests.cs.
  - Manual Unity Play Mode verification: test Boot -> Main Menu -> Tier 1 -> GolemStatue -> Golem -> NextStagePortal -> Tier 2 -> DemoThankYouPresenter -> Main Menu ScoreBoard flow, pause/console time scale persistence, Death/Pause reloads, and Try Again session resets.

## Integration Notes

- Upstream dependencies:
  - Reflex DI package handles container construction, constructor injection, and attribute-based injection ([Inject]).
  - Unity SceneManager, Build Settings, RenderSettings, DynamicGI, Volume, and Time APIs.
  - DOTween for unscaled loading curtain fade-out and portal vortex transitions.
- Downstream consumers:
  - LoadingOverlayPresenter, BackgroundAudioManager, GameInputService, and SkillsStatsPresenter subscribe to IGameSceneLoader events.
  - PausePresenter, PlayerDeathPresenter, DemoThankYouPresenter, DevConsolePresenter, and GameplayDevCommandsRegistrar consume IGameTimeService.
  - LevelController, SkillsRegistry, TimerPresenter, PlayerDamagedHandler, TierVisualThemeController, EnemiesSpawner, EliteEnemySpawner, WaveManager, SwarmSpawner, BossEncounterService, GolemBoss, TowerBossBase, GolemStatue, NextStagePortal, MenuButtonsFunctionality, LoadingOverlayPresenter, and GameplayDevCommandsRegistrar consume IRunSessionService.
  - UI presenters, ScoreBoard components, audio managers, spawners, bosses, interactables, power-up services, and gameplay managers consume Reflex-bound services.
- Cross-system coupling risks:
  - Modifying BootLoader bindings or event subscriptions can break global audio management, loading curtain transitions, or damage number camera references across scene loads.
  - Pooled spawners creating inactive staging parents via ReflexPrefabInstantiator.CreateInactiveStagingParent must destroy the staging parent GameObject in OnDestroy() to avoid leaking empty staging transforms.
  - Setting Time.timeScale = 0f via IGameTimeService.Pause() stops all scaled-time systems (enemy movement, flow field updates, projectile motion); components executing during pause or loading must explicitly use unscaled updates.
  - Mutating ScriptableObject assets referenced by GameLoopProgressionConfigSO at runtime would corrupt asset state across runs; consumers must clone runtime data (EnemySpawnInfo.CreateRuntimeCopy() in EnemiesSpawner and DeepCopyUtility clones in SkillUpgradeableStatsConfig.ResetRuntimeState()).

## Known Risks and Open Questions

- Known limitations:
  - GameSceneLoader.CurrentLoadedScene defaults to GameScene.MainMenu before any scene loading operation completes (ReloadCurrentSceneAsync syncs CurrentLoadedScene from SceneManager.GetActiveScene().buildIndex when defined in GameScene).
  - BootLoader scans root scene objects via GetComponentInChildren<DefaultGameplaySceneInstaller>() during OnSceneContainerBuilding to forward MainCamera to DamageNumbersSpawner.
- Open design questions:
  - Should scene loading transition from integer enum indices to scene reference assets if additional map scenes are added?
  - Should entering NextStagePortal remain immediate when unspent level-up upgrades are pending, or auto-open/gate on remaining upgrade choices?
- Suggested follow-up tasks:
  - Audit scene container building to ensure no redundant lookups occur on scene loads.
  - Complete the dedicated Tier 2 visual art polish pass (post-processing grading, skybox, water shader tuning, and statue break / boss intro animations).
