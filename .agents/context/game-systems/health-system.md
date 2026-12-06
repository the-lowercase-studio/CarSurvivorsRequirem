# Health System Documentation

## Purpose

The Health system owns mutable health state, alive/dead state, health change events, optional regeneration for the player and combat drones, world-space health bars, and the armor plate UI on the player health bar.

It does not own damage calculation, target selection, enemy/player death presentation, armor state or absorption math, damage numbers, experience payout, VFX, audio, or pooling. Those systems consume IHealth, IHealthy, or IDamageable contracts and react to health events.

## Reading Map

- Primary code locations:
  - Assets/Scripts/HealthSystem/Health.cs
  - Assets/Scripts/HealthSystem/RegenativeHealth.cs
  - Assets/Scripts/HealthSystem/HealthBar.cs
  - Assets/Scripts/HealthSystem/ArmorPlatesView.cs
  - Assets/Scripts/HealthSystem/ArmorPlateItemView.cs
  - Assets/Scripts/HealthSystem/Constants/HealthConstants.cs
  - Assets/Scripts/Player/Constants/PlayerDamageConstants.cs
- Prefabs and authored assets:
  - Assets/Prefabs/UI/HealthBarCanvas.prefab
  - Assets/Prefabs/Player/Player.prefab
  - Assets/Prefabs/Skills/Drone/Drone.prefab
  - Assets/Prefabs/Collectibles/Armor.prefab
  - Assets/ScriptableObjects/Collectibles/PowerUps/ArmorConfig.asset
  - Assets/Imported/Images/UI/Health/HP_BAR_PLAYER.png
  - Assets/Imported/Images/UI/Health/HP_BAR_PLAYER_ARMOR.png
  - Assets/Imported/Images/UI/Health/PlayerHealthWithArmorsReference.png
- Editor tooling:
  - Assets/Scripts/Editor/Tools/ArmorWiringTool.cs
- Automated tests:
  - Assets/Scripts/Editor/Tests/HealthTests.cs
  - Assets/Scripts/Editor/Tests/RegenativeHealthTests.cs
  - Assets/Scripts/Editor/Tests/HealthBarAndArmorViewsTests.cs
  - Assets/Scripts/Editor/Tests/ArmorPowerUpAndDamagePipelineTests.cs
  - Assets/Scripts/Editor/Tests/HealthAssetsIntegrityTests.cs
- Main integration points:
  - Assets/Scripts/Enemies/Base/Enemy.cs
  - Assets/Scripts/Enemies/Base/EnemyDeathHandler.cs
  - Assets/Scripts/Player/PlayerManager.cs
  - Assets/Scripts/Player/PlayerDamagedHandler.cs
  - Assets/Scripts/Player/PlayerDeathHandler.cs
  - Assets/Scripts/Skills/PlayerSkills/Drone/CombatDrone.cs
  - Assets/Scripts/PowerUps/Shield/BubbleShieldService.cs
  - Assets/Scripts/PowerUps/Armor/ArmorService.cs
  - Assets/Scripts/PowerUps/Config/ArmorConfigSO.cs
  - Assets/Scripts/StatusEffects/IDamageable.cs
- Related systems:
  - Damage numbers: Assets/Scripts/DamageNumbers/
  - Power-ups (Bubble Shield and Armor): Assets/Scripts/PowerUps/
  - VFX: Assets/Scripts/VFX/
  - Experience payout: Assets/Scripts/LevelSystem/Exp/
  - Player death UI: Assets/Scripts/UI/Death/
- Related docs:
  - .agents/context/project-coding-standards.md
  - .agents/context/ai-game-dev-best-practices.md
  - .agents/context/game-systems/enemies-system.md
  - .agents/context/game-systems/drone-skill-system.md
  - .agents/context/game-systems/damage-numbers-system.md
  - .agents/context/game-systems/player-system.md
  - .agents/context/game-systems/power-ups-system.md
- Related agents or instructions:
  - .agents/skills/document-system/SKILL.md
  - .agents/skills/architecture-review/SKILL.md
  - .agents/skills/check-optimalization/SKILL.md

## Architecture and Data Flow

- Core components:
  - Health is the base MonoBehaviour implementation of IHealth. It stores MaxHealth, CurrentHealth, alive state (_isAlive), and the events used by gameplay and UI.
  - RegenativeHealth inherits Health and adds timed automatic healing through Update and AdvanceRegeneration(float deltaTime) when current health is below max health. It heals the owning health component. ArmorService owns player armor plates.
  - HealthBar requires a Unity Slider, reads a serialized Health reference, synchronizes slider max/value from MaxHealth/CurrentHealth and applies the base-health gradient via SyncHealthDisplay() in both OnEnable and UpdateSlider_OnHealthChanged, tints optional _iconImage and _frameImage targets alongside _fillImage (on Assets/Prefabs/UI/HealthBarCanvas.prefab, the base-health gradient transitions white at full HP -> yellow midpoint -> red at zero HP; non-player callers such as Drone leave _iconImage and _frameImage unassigned), supports external fill-only color overrides (SetColorOverride and ClearColorOverride used by BubbleShieldService, leaving _iconImage and _frameImage on the base-health gradient), and shakes on health decrease through DOTween using HealthConstants.
  - ArmorPlatesView is attached to the player's world-space Assets/Prefabs/UI/HealthBarCanvas.prefab alongside HealthBar. It validates exactly ArmorConstants.MAX_ARMOR_LEVEL (3) distinct, non-null authored ArmorPlateItemView references ordered screen-left-to-right in Awake(), configures each socket slider's capacity and armor color in Initialize(ArmorConfigSO), updates slider values via UpdatePlates(currentLevel, plateHealth) while keeping empty sockets active (0 fill over the shared housing cutouts), and triggers DOTween position shake feedback on armor hits. All socket positions, housing proportions, and draw order are prefab-authored rather than procedurally positioned at runtime.
  - ArmorPlateItemView requires a same-object read-only Unity Slider and an explicitly assigned horizontal Filled _fillImage (validated against _slider.fillRect in Initialize). It configures _slider.maxValue = capacity and _fillImage.color = color once, then updates fill via _slider.SetValueWithoutNotify(currentHealth) without mutating armor state or firing slider callbacks.
  - IHealthy is a narrow provider interface for objects that expose an IHealth reference.
  - IDamageable is the status-affectable contract used by attackers and helpers. Its implementations decide how incoming damage maps to shields, armor, health, VFX, audio, and presentation.
- Key interfaces:
  - IHealth exposes CurrentHealth, mutable MaxHealth, health change events (OnHealthChanged, OnHealthDecreased, OnHealthIncreased, OnNoHealth), DecreaseHealth, IncreaseHealth, and IsAlive.
  - IRegenativeHealth extends IHealth with regeneration amount and delay state.
  - IHealthy exposes an IHealth Health property. Enemy, PlayerManager, and CombatDrone implement it.
  - IDamageable exposes TakeDamage and TakeFullHpDamage; current player and enemy implementations reduce health through their owned IHealth.
- Centralized constants:
  - HealthConstants (Assets/Scripts/HealthSystem/Constants/HealthConstants.cs):
    - HEALTH_BAR_SHAKE_DURATION = 0.1f
    - HEALTH_BAR_SHAKE_STRENGTH = 0.14f
    - HEALTH_BAR_SHAKE_RANDOMNESS = 90f
    - HEALTH_BAR_SHAKE_VIBRATO = 3
    - HEALTH_BAR_SHAKE_SNAPPING = false
    - HEALTH_BAR_SHAKE_FADE_OUT = true
- Runtime flow:
  - Aggregate Event Forwarding Chain: Health.OnEnable subscribes InvokeOnHealthChanged to its own narrow events: OnHealthDecreased, OnHealthIncreased, and OnNoHealth. Raising any of these narrow events automatically invokes OnHealthChanged to notify general observers (such as HealthBar). These subscriptions are unsubscribed in OnDisable to avoid duplicate forwarding across re-enable cycles of pooled objects.
  - Health.DecreaseHealth exits when already dead or when incoming damage is non-positive or non-finite (<= 0, NaN, Infinity). If remaining health is greater than incoming damage, it subtracts the value and raises OnHealthDecreased; otherwise it sets health to zero, marks dead (_isAlive = false), and raises OnNoHealth.
  - Health.IncreaseHealth exits when dead, when incoming heal is non-positive or non-finite (<= 0, NaN, Infinity), or when CurrentHealth >= MaxHealth. Otherwise it clamps the resulting health to MaxHealth and, when health increases, raises OnHealthIncreased (which forwards OnHealthChanged).
  - Health.UpdateMaxHealth(float newMaxHealth, bool adjustCurrentByDelta = true) accepts a finite positive maximum. For living entities it adds a positive max-health increase to CurrentHealth when requested and clamps CurrentHealth to the new maximum. It raises OnHealthChanged directly after an accepted update. Dead entities stay dead.
  - Health.ResetToFullHealth() sets alive state and CurrentHealth to MaxHealth and raises OnHealthChanged directly. The RegenativeHealth override restores the regeneration amount and delay before calling the base method.
  - RegenativeHealth.OnEnable resets regeneration amount and delay from serialized values after base health reset. ConfigureRegeneration(float maxRegenerationAmount, float startRegenerationDelay) accepts finite nonnegative values and updates the live amount. It restarts an expired timer or clamps the remaining delay to the new interval.
  - RegenativeHealth.Update calls AdvanceRegeneration(float deltaTime) with Time.deltaTime. The timer advances only on a finite positive step for an enabled owner with health above zero and below max, and with a finite positive heal amount and interval. The timer grants no progress while ineligible or paused.
  - Regeneration heals on the step that reaches the deadline. It carries overshoot across up to MAX_REGENERATION_TICKS_PER_UPDATE (8) heals, then skips other overdue ticks while preserving interval phase. Each heal delivers the configured amount through IncreaseHealth, which can synchronously notify observers. Disable or a callback that replaces the countdown stops the current catch-up. After a heal, if the owner is no longer eligible, regeneration resets to a full interval and stops processing.
  - Enemy.SetBaseConfig / ApplyRuntimeConfig / OnGet set Health.MaxHealth from EnemyConfigSO.MaxHealth before or upon activation so Health.OnEnable resets CurrentHealth to the configured max health.
  - Enemy.TakeDamage spawns a damage number, decreases health, and only plays blood VFX when Health.IsAlive() remains true.
  - EnemyDeathHandler listens to Health.OnNoHealth, disables physical interaction and visuals, plays death feedback, spawns experience, and completes the pool-release sequence after VFX and audio finish.
  - PlayerManager.Awake caches IHealth from the player object. Player damage and death handlers use the injected IPlayerManager.Health reference.
  - CombatDrone updates max health with delta adjustment, preserving a living drone's damage deficit on an increase. Its regen config update clamps the live delay to the new interval when needed. Deployment and respawn reset health and regen at current stats before enabling the view and hurtbox. Drone damage uses its own health after its targetability gate.
  - PlayerDamagedHandler.TakeDamage evaluates combat protection in strict priority order:
    1. If _isPortalTransitionInvulnerable is true (during NextStagePortal or loadtier transition), returns immediately.
    2. If IBubbleShield.IsActive is true, calls _bubbleShield.NotifyDamageAbsorbed() and returns immediately.
    3. If IArmorService.HasArmor is true, calls damage = _armorService.AbsorbDamage(damage), which depletes active armor plates from highest level downward and shakes ArmorPlatesView.
    4. If remaining damage <= 0f, float.IsNaN(damage), or !_playerManager.Health.IsAlive(), returns before reducing base health.
    5. Reduces base player health via ApplyHealthDamage(damage) (which calls _playerManager.Health.DecreaseHealth(damage) normally, or clamps health reduction to Mathf.Min(PlayerDamageConstants.GOD_MODE_MIN_HEALTH, MaxHealth) = 1f when IRunSessionService.IsGodModeEnabled is true), plays damage audio/VFX, and shakes the car visual scale.
  - PlayerDamagedHandler.TakeFullHpDamage respects portal invulnerability. Otherwise it clears armor immediately when present and applies MaxHealth damage directly, bypassing shield and god mode. ArmorService removes pickup and death subscriptions and clears plates on disable. Re-enable restores subscriptions after initial Start setup.
  - Player Health Bar and Armor Socket Presentation Flow:
    1. Assets/Prefabs/UI/HealthBarCanvas.prefab authors the fixed layout using slices from Assets/Imported/Images/UI/Health/HP_BAR_PLAYER_ARMOR.png (neutral housing slice HP_BAR_PLAYER_BACKROUND [exact imported spelling] and three socket fill slices HP_BAR_PLAYER_ARMOR_PLATE_1..3) above the base HP assembly from Assets/Imported/Images/UI/Health/HP_BAR_PLAYER.png (HP_BAR_PLAYER_ICON engine icon, HP_BAR_PLAYER_BACKGROUND frame, neutral HP_BAR_PLAYER_FILL_BACKGROUND empty track, and HP_BAR_PLAYER_FILL).
    2. The prefab's visual subhierarchy compensates for FaceMainCameraDirection billboard orientation so the engine icon renders upright on screen-left, armor sockets fill 1 -> 2 -> 3 screen-left-to-right, and all four non-interactable, handle-free, non-raycast horizontal Filled sliders recede screen-right-to-left as damage is taken.
    3. ArmorService.Start() calls ArmorPlatesView.Initialize(ArmorConfigSO) to set each socket's capacity (40 HP each; 120 HP cumulative) and dark-blue plate color, then calls UpdatePlates(0, _currentPlateHealth) so all three empty sockets stay visible with zero fill.
    4. HealthBar applies the white -> yellow -> red gradient to _iconImage, _frameImage, and _fillImage; BubbleShieldService overrides and blinks _fillImage only while _iconImage, _frameImage, and armor sliders retain their own tints. Clearing the shield override restores _fillImage to the current base-health gradient.
  - PlayerDeathHandler listens to Health.OnNoHealth, hides the player visual, disables non-wheel colliders, plays death VFX, then enables the death screen after the VFX finishes.

## Rules and Invariants

- Critical behavior rules:
  - Health.OnEnable resets health and alive state on pooled or re-enabled objects. Use ResetToFullHealth for explicit lifecycle resets on already-enabled components.
  - OnNoHealth is raised once per alive lifetime because _isAlive is set false before the event is invoked.
  - OnHealthChanged is forwarded from OnHealthDecreased, OnHealthIncreased, and OnNoHealth and also raised directly by max-health updates and full resets. Subscribe to a narrow event for damage, healing, or death specifically.
  - IncreaseHealth and regeneration preserve the dead state. CombatDrone explicitly resets health at respawn.
  - Enemy health max is configured from EnemyConfigSO.MaxHealth on pool get. Player health and regeneration values are configured on the player RegenativeHealth component.
  - HealthBar depends on a concrete serialized Health reference, not IHealth, because Unity serializes the component reference.
  - ArmorPlatesView must fail fast in Awake() with InvalidOperationException if _plateViews does not contain exactly ArmorConstants.MAX_ARMOR_LEVEL (3) distinct non-null ArmorPlateItemView references; ArmorPlateItemView.Initialize fails fast if _fillImage is null or does not match _slider.fillRect.
  - All four player health/armor Sliders must remain non-interactable, handle-free, excluded from UI navigation, and raycastTarget == false; empty armor sockets stay active with value 0 rather than toggling GameObject activity.
  - Both HealthBar and ArmorPlatesView must kill active DOTween shake tweens in OnDisable() and OnDestroy().
- Ordering or sequencing guarantees:
  - Enemy damage feedback requests a popup before applying health loss. Blood VFX follows only while the enemy remains alive. Health validates finite positive deltas, while the player sends normal incoming damage through shield and armor before reaching that guard.
  - For player combat damage, Bubble Shield is checked before Armor, and Armor absorbs damage before base IHealth is reduced.
  - Death handlers are event subscribers to OnNoHealth; they do not poll health.
  - OnNoHealth also raises OnHealthChanged through the internal subscription created in Health.OnEnable.
  - Health.OnDisable removes internal event forwarding subscriptions to avoid duplicate forwarding across re-enable cycles.
  - Regeneration starts after StartRegenerationDelay, then repeats after each delay while health remains below max.
- Constraints contributors must preserve:
  - Preserve OnNoHealth as the authoritative death trigger for enemies and players unless the death flow is intentionally redesigned.
  - Do not bypass health events by mutating CurrentHealth directly; it has a protected setter for this reason.
  - Treat changes to clamping, event firing, death state, regeneration timing, or max-health reset as player-facing gameplay changes.
  - Preserve serialized fields on health, health bar, and armor plate view components so existing prefabs and scene references remain intact.
  - Keep damage application through explicit contracts such as IDamageable, IHealthy, and IHealth; do not add singleton access or broad scene searches.

## Extension Points

- Safe extension areas:
  - Add new health consumers by depending on IHealthy or IHealth and subscribing to lifecycle-matched events.
  - Add new damage producers through IDamageable.TakeDamage rather than calling concrete player or enemy implementations directly.
  - Add local UI reactions by subscribing to OnHealthChanged, OnHealthDecreased, or OnHealthIncreased.
  - Add specialized health behavior by deriving from Health only when the existing reset and event semantics remain valid.
  - Validate the authored HealthBarCanvas prefab and wire scene ArmorService / DefaultGameplaySceneInstaller / GameplayDevCommandsRegistrar references in the Unity Editor using Tools/Armor/Wire Armor Power-Up in Assets/Scripts/Editor/Tools/ArmorWiringTool.cs (validates ArmorPlatesView, HealthBar, _iconImage/_frameImage sprites, 3 distinct ArmorPlateItemView sockets, and horizontal Filled Slider fill wiring without rebuilding legacy procedural overlays).
- Required dependencies and contracts:
  - Objects exposing IHealthy must have a component that implements IHealth available when their aggregate Awake runs.
  - Player setup currently requires RegenativeHealth through PlayerManager.
  - Enemy prefabs are expected to provide an IHealth component so Enemy.Awake can cache it.
  - HealthBar needs a valid Slider, serialized Health, fill Image, and gradient (plus _iconImage and _frameImage on Assets/Prefabs/UI/HealthBarCanvas.prefab).
  - ArmorPlatesView requires 3 distinct ArmorPlateItemView references (each with a same-object Slider wired to a horizontal Filled _fillImage) authored on Assets/Prefabs/UI/HealthBarCanvas.prefab.
  - DOTween is required for health bar and armor plate shake behavior.
- Testing implications:
  - Targeted compilation uses dotnet build CarSurvivors.Runtime.csproj -p:BuildProjectReferences=false.
  - Existing EditMode coverage under the test execution policy in AGENTS.md
    - Assets/Scripts/Editor/Tests/HealthTests.cs covers initialization, clamping, events, dead-state guards, input validation, and live max-health changes.
    - Assets/Scripts/Editor/Tests/RegenativeHealthTests.cs covers healing on exact deadline crossing, repeated ticks, clamping, dead-state guards, and live regeneration reconfiguration.
    - Assets/Scripts/Editor/Tests/HealthBarAndArmorViewsTests.cs (immediate OnEnable gradient color initialization across fill/icon/frame, fill-only shield color overrides, slider binding, and ArmorPlatesView/ArmorPlateItemView 3-socket validation and value updates).
    - Assets/Scripts/Editor/Tests/ArmorPowerUpAndDamagePipelineTests.cs (ArmorService 40/40/40 plate math and PlayerDamagedHandler priority pipeline).
    - Assets/Scripts/Editor/Tests/HealthAssetsIntegrityTests.cs (prefab and ScriptableObject asset wiring validation).
  - In Unity Play Mode, verify player death screen timing, enemy death VFX/audio completion, experience spawn, pooled enemy health reset, white-to-yellow-to-red health bar updates across icon/frame/fill, Bubble Shield fill-only color override/expiry, and full Armor pickup, partial/multi-plate damage, and restart scenarios on the 3 fixed 40 HP sockets (full interactive pickup/damage/expiry/restart pass remains pending Play Mode verification).

## Integration Notes

- Upstream dependencies:
  - Enemy configuration provides EnemyConfigSO.MaxHealth.
  - Enemy attacks, helper utilities, projectiles, skills, and other combat producers reach health through IDamageable implementations.
  - Player and enemy managers cache IHealth from components on their own GameObjects.
  - BubbleShieldService drives HealthBar.SetColorOverride and ClearColorOverride.
  - ArmorService drives ArmorPlatesView.Initialize, UpdatePlates, and PlayDamageShake using ArmorConfigSO.
  - Unity lifecycle order matters for pooled enemies because Enemy.OnGet sets max health before activation resets current health.
- Downstream consumers:
  - EnemyDeathHandler consumes OnNoHealth for death sequence, experience payout, and pool release completion.
  - PlayerDeathHandler and ArmorService consume OnNoHealth for death cleanup.
  - HealthBar consumes OnHealthChanged and optionally OnHealthDecreased for UI updates.
  - CombatDrone consumes OnNoHealth for drone deactivation and the respawn countdown.
  - Damage numbers are currently produced by Enemy.TakeDamage, not by Health itself.
- Cross-system coupling risks:
  - Changing when OnHealthChanged fires can break UI updates and any future aggregate health observers.
  - Changing death event timing affects enemy pool release, experience payout, player death UI, armor clearing, and VFX/audio sequencing.
  - Moving enemy max-health assignment after activation would prevent pooled enemies from resetting to the intended configured health.
  - Replacing HealthBar's concrete Health serialized reference with an interface would require a Unity-serializable pattern.

## Known Risks and Open Questions

- Known limitations:
  - RegenativeHealth is misspelled in the type and filename; renaming it would require Unity serialization and reference migration care.
  - Taking damage does not restart an in-progress regeneration interval. Capped-player comparisons of heal counts and timestamps at equal scaled time, including pause and a hitch near full health, remain pending.
- Open design questions:
  - Should regeneration be interrupted or its delay reset by taking damage?
  - Should HealthBar depend on a component type that implements IHealth through an adapter-friendly serialized reference pattern?
- Suggested follow-up tasks:
  - Consider a dedicated serialization-safe cleanup for the RegenativeHealth spelling if the project can tolerate asset migration.
