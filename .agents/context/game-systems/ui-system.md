# UI System Documentation

## Purpose

Use this guide when changing gameplay HUDs, menu focus, rewards, pause, terminal screens, or the persistent loading overlay. Presenters render state and route UI actions through the owning services. Read the linked system files before changing gameplay, input, scoring, or settings contracts.

## Reading Map

| Area | Primary source and authored references |
| --- | --- |
| Pause and terminal views | Assets/Scripts/UI/Pause/PausePresenter.cs, Assets/Scripts/UI/Death/PlayerDeathPresenter.cs, Assets/Scripts/UI/EndOfRun/DemoThankYouPresenter.cs, Assets/Scripts/Player/PlayerDeathHandler.cs, Assets/Scripts/Interactables/NextStagePortal.cs |
| Focus and prompts | Assets/Scripts/UI/Input/, Assets/Scripts/Input/GameInputService.cs, Assets/ScriptableObjects/Input/InputGlyphCatalog.asset |
| Time and level | Assets/Scripts/UI/HUD/TimerPresenter.cs, Assets/Scripts/UI/Level/PlayerLevelPresenter.cs, Assets/Scripts/LevelSystem/LevelController.cs |
| Skill choices and stats | Assets/Scripts/UI/Skills/, Assets/Scripts/Skills/UpgradeFlow/, Assets/Scripts/UI/HUD/PlayerSkillsHUDPresenter.cs, Assets/Prefabs/UI/SkillStatsPresenter/SkillStatRow.prefab |
| Encounter HUD | Assets/Scripts/UI/HUD/BossHUDPresenter.cs, Assets/Scripts/UI/HUD/BossHealthBarView.cs, Assets/Scripts/UI/HUD/BossLocationIndicatorsPresenter.cs, Assets/Scripts/UI/HUD/ArenaLeashWarningPresenter.cs, Assets/Scripts/UI/HUD/SwarmNotificationPresenter.cs, Assets/Scripts/Enemies/Bosses/BossEncounterService.cs, Assets/Imported/Images/UI/Boss/BossLocationTower.png, Assets/Imported/Images/UI/Boss/BossLocationStatue.png, Assets/Imported/Images/UI/Boss/BossLocationChevron.png |
| Loading and menu actions | Assets/Scripts/UI/Loading/LoadingOverlayPresenter.cs, Assets/Scripts/UI/Common/MenuButtonsFunctionality.cs, Assets/Scripts/GameFlow/GameSceneLoader.cs, Assets/Scripts/ReflexDI/BootLoader.cs, Assets/Scenes/Boot.unity |
| Scene layout and settings | Assets/Scenes/RuinedBloodCity.unity, Assets/Scenes/MainMenu.unity, Assets/Prefabs/UI/PausePresenter.prefab, Assets/Prefabs/UI/PlayerDeathPresenter.prefab, Assets/Scripts/UI/Common/ResponsiveUniformRectScaler.cs, Assets/Scripts/UI/Settings/ |

## Architecture and Data Flow

### Scene bindings and loading

- DefaultGameplaySceneInstaller binds scene presenter instances and UiInputScope, and creates the scene's ISkillUpgradeFlow. MainMenuInstaller binds its own UiInputScope and settings contracts. BootLoader.InstallExtra exposes the persistent ILoadingOverlayPresenter from the boot scene to subsequently built scene containers.
- LoadingOverlayPresenter listens for OnStartLoadingScene and OnSceneLoaded. It blocks raycasts immediately, titles gameplay loads with CurrentTierIndex + 1, animates dots in unscaled time, and starts the unscaled fade one frame after the completed load event. Fade completion releases raycasts. Preserve setting the target run tier before requesting a load.
- MenuButtonsFunctionality resets the run session before its scene-load or retry calls. The portal and tier commands own their transition state and invoke IGameSceneLoader.

### Pause, death, and demo completion

- PausePresenter opens only for a living player. It acquires Pause, shows its visual, pauses IGameTimeService, and opens the live skill stats view. UiCancel closes pause only from the Pause context after widget cancellation has had a chance to consume it. Closing resumes time and consumes held controls until release. HideForDeath hides pause and releases its scope without resuming time. Keep the legacy ToogleActivation callback compatible with authored buttons.
- GameplayInputCoordinator acquires Dying on player death. PlayerDeathHandler hides the car, disables non-wheel colliders, and invokes EnableDeathScreen only when death VFX completes. PlayerDeathPresenter sets final labels, saves the died score, hides pause, enables the death visual and acquires Death, switches music mode, pauses time, and freezes skill stats.
- NextStagePortal freezes the timer during its vortex and opens EnableThankYouScreen at final-tier completion. DemoThankYouPresenter hides rewards, sets labels, saves the survived score, hides pause, activates its visual, sets UiInputScope.TerminalDefault, acquires Death, pauses time, and freezes skill stats. It clears its own terminal default on destruction. The victory MainMenu button is assigned to the required selectable in the current RuinedBloodCity scene YAML.
- Both terminal presenters compare with the stored best for their outcome before saving. First records qualify for the marker, failed runs must be strictly longer, and completed runs must be strictly shorter. Tied records leave the marker absent. TimerPresenter starts from accumulated run seconds and exposes SetPaused for portal and dev-command transitions.

### Level and reward presentation

- PlayerLevelPresenter seeds its slider and label from current LevelData. It queues every level-up and coalesces EXP into the latest update, applying that update when its level matches the visible level and queued level-ups are clear. Normal level-up animation updates the display before signaling OnExpSliderVisualEndValueReached. FastForward stops animations, emits each pending level-up including an in-flight one, and synchronizes the final display to the controller.
- SkillUpgradePresenter queues earned level rewards on ILevelController.OnLvlUp. The slider completion signal advances the visible-level gate in ISkillUpgradeFlow. A collected skill crate can queue an immediate upgrade independently of this gate. The flow owns queued reward selection and option construction. The presenter owns the active request, choice sections, previews, and input.
- LiveReward exposes only displayed choice slots and leaves driving active. The presenter handles hotkeys and clicks, consumes held controls when applying a choice, and uses a frame guard against duplicate application. Carry each option's rarity and icon through ClickableButtonData into SkillUpgradeButton. Skill previews map SkillInfoSO.Name to authored GameObject names.
- HideForStageTransition clears visuals and releases LiveReward while retaining the active request for capture. The non-final portal and carry-over tier jump capture active and queued rewards before taking the run snapshot. The new presenter takes the stored rewards once and waits one frame for skill registry initialization before restoring them. Final victory only dismisses the reward presentation.

### HUD and skill stats

- PlayerSkillsHUDPresenter seeds slots from initialized skills and listens for additional acquisitions. Keep each slot background visible and render the skill icon in the separate foreground image.
- SkillsStatsPresenter uses Hidden, Pause, and terminal Death modes. It waits one frame to prepare rows and read initialized runtime skill data. Pause subscribes to registry acquisition and displayed stat changes. Death freezes the groups, drops live subscriptions, and takes precedence over pause requests. Disable preserves a captured terminal snapshot. Scene loading clears it.
- Keep the prewired column count aligned with SkillConstants.MAX_ACTIVE_SKILLS and row capacity with SkillsStatsConstants.MAX_STATS_PER_SKILL. SkillStatsGroupView.Clear hides its icon, label, and rows while keeping the empty socket visible. Use ResponsiveUniformRectScaler to fit the left menus and right stats panel, preserving clearance below the top HUD.
- BossEncounterService forwards the active IBossHUDSource to the single BossHUDPresenter. An arena encounter with a null source still suppresses swarms. Explicit Show owns the binding, and the source's BossHealthBarKind selects the authored Tower or Golem view independently of the title. Validate both layouts, including their sprite, tint, fill, aspect and raycast settings.
- BossHUDPresenter snapshots the source on Show, then uses a single scaled health ratio tween. BossHealthBarView derives the normal fill above the configured threshold and the enraged fill below it. The enraged fill stays full until the source latches enrage. Each view owns its enraged motion sequence. Hide, source invalidation, disable, and destroy detach callbacks and clear the relevant tweens. Re-enabling the presenter requires an explicit Show.
- ArenaLeashWarningPresenter displays the encounter countdown. SwarmNotificationPresenter owns incoming, ongoing, and exit text tweens, plus optional post-process gamma. Hide cancels existing text tweens before the exit animation and starts the gamma return. Disable stops animations and restores the captured gamma value.
- BossLocationIndicatorsPresenter is a scene-local MonoBehaviour with DefaultExecutionOrder(110) (running after CinemachineBrain LateUpdate order 100) that consumes injected Camera, IBossEncounterService, and IInputContexts directly without a scene presenter binding. Under MainCanvas in Assets/Scenes/RuinedBloodCity.unity, BossLocationIndicators sits as the first child (below existing HUD and modals) with three initially inactive reusable views (MortarTower, RailgunTower, GolemStatue) using non-raycast upright pictograms and rotating chevrons, targeting scene-instance BossMarkerAnchor children on MortalTower (local Y 4.8), RailgunTower (6.7), and GolemStatue (2.8).
- BossLocationIndicatorsPresenter validates distinct non-null anchors, views, parent hierarchy, sprites, and raycastTarget == false fail-fast in Awake(). In LateUpdate (zero steady-state GC allocations), it draws only when IInputContexts.EffectiveContext is None or LiveReward and the camera/placement rect are usable (suppressing markers in Pause, DevConsole, Dying, Death, and Loading). Each tower slot is eligible while its anchor is active in hierarchy (retired when TowerBossBase deactivates on defeat); the statue slot requires an active anchor and DefeatedTowersCount >= RequiredTowersCount (matching GolemStatue) and retires on awakening completion or external dismissal without tracking the spawned Golem.
- BossLocationIndicatorsPresenter hides any target whose Camera.WorldToViewportPoint falls within [0, 1] x [0, 1] and [nearClipPlane, farClipPlane] inclusive. For off-screen anchors, it derives screen bearing from camera-space lateral offset projected at nearClipPlane + 1f (avoiding behind-camera perspective inversion), retains the last usable bearing (reset to Vector2.down on OnDisable), intersects the HUD-cleared inset rectangle (authored clearances 12 left/right, 140 bottom, 190 top; 8 minimum gap; inset further by the largest marker footprint radius), and separates two visible markers along the inset perimeter with straight-line chord compensation across corners.

## Rules and Invariants

- Keep modal tokens and time ownership with the presenter or transition that acquired them. UiInputScope applies module and selection policy, coordinators resolve panel defaults, and GameInputService owns context priority. Death uses a valid TerminalDefault if set, otherwise the authored death first selectable. Check gamepad focus after a mouse input switch.
- Keep authored references explicit. For pause and terminal layouts, preserve the separate visual container and left navigation space. Keep boss view roots and read-only HUD Images (including BossLocationIndicatorsPresenter pictograms and chevrons) from taking input focus or raycasts.
- Preserve BossLocationIndicatorsPresenter execution order strictly after CinemachineBrain (110 > 100) and keep scene-only BossMarkerAnchor transforms parented to static landmark roots rather than rotating turrets or shaking statue rigs.
- Preserve settings option listener symmetry. ResolutionOption refreshes its available resolutions and populates its dropdown on load, sets selection without notifying, and saves the resolution at the selected index. AudioVolumeOption operates on a whole-percent slider, with focused gamepad hold acceleration and conversion to persisted decibels.
- PlayerLevelPresenter and SkillUpgradePresenter bind level and reward signals for the scene lifetime. Revisit subscriptions and pending work before supporting temporary disable/re-enable of the presenter roots.

## Extension Points

- Bind a gameplay presenter interface in DefaultGameplaySceneInstaller when another system needs to invoke that presenter. Keep settings persistence and application in the injected setting.
- Add glyphs through Assets/ScriptableObjects/Input/InputGlyphCatalog.cs and the catalog asset. Reuse InputPromptView for device-aware text fallback and prompts.
- Update skill upgrade rarity backgrounds through Assets/ScriptableObjects/UI/SkillUpgradeRaritySpriteMapping.cs and the button prefab references. The current background is retained when a mapping or sprite is missing.
- Reuse Assets/Scripts/Effects/SelectableOutlineHighlight.cs and Assets/Scripts/Effects/UISpriteSilhouetteOutline.cs for authored selection highlights. Menu scene actions belong in MenuButtonsFunctionality, with gameplay state transitions routed through their owner.

## Integration Notes

- Input focus and context rules are in .agents/context/game-systems/input-system.md. Boot, scene and tier state are in .agents/context/game-systems/di-and-game-flow-system.md and .agents/context/game-systems/interactables-system.md.
- Reward eligibility, level progression, drop pickup, and the dev console are in .agents/context/game-systems/skills-system.md, .agents/context/game-systems/level-system.md, .agents/context/game-systems/collectibles-system.md, and .agents/context/game-systems/dev-console-system.md.
- Score and settings ownership are in .agents/context/game-systems/scoreboard-system.md and .agents/context/game-systems/settings-system.md. Encounter callers are covered in .agents/context/game-systems/tower-boss-system.md, .agents/context/game-systems/golem-boss-system.md, and .agents/context/game-systems/enemy-spawning-and-waves-system.md.

## Known Risks and Validation

- Verify level-up and crate ordering across portal reloads with an active offer. Include auto-advance during an in-flight level animation and a defeated run that ties its previous best.
- Check terminal focus on both the death and victory screens, death VFX timing, pause child and dropdown cancellation, and return to MainMenu. Confirm authored controls and modal layering at 16:9, 16:10, 4:3, and 21:9 in Unity. Source and scene YAML establish the wiring intent. Runtime focus, visuals, and timing still need Play Mode checks.
- Exercise Tower-to-Golem HUD replacement, threshold/enrage transitions, and a swarm hide during an incoming animation when changing those presenters. Verify scene and prefab references in the Inspector for changes to layout or sprites. For BossLocationIndicatorsPresenter, single-anchor visibility does not detect 3D occlusion, and an end-to-end physical mouse/gamepad gameplay pass including the final victory overlay remains follow-up verification.
- For C# changes, the runtime compile reference is dotnet build CarSurvivors.Runtime.csproj -p:BuildProjectReferences=false. Existing cases for authorized test runs include Assets/Scripts/Editor/Tests/SkillsUITests.cs, Assets/Scripts/Editor/Tests/PlayerLevelPresenterTests.cs, and Assets/Scripts/Editor/Tests/SwarmNotificationPresenterTests.cs.
