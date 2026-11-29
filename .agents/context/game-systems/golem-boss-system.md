# Golem Boss System Documentation

## Purpose

The Golem Boss system manages the multi-phase boss encounter for the Ancient Golem in Car Survivors. It is responsible for encounter lifecycle management, boss spawning and placement, swarm wave suppression, finite state machine execution, obstacle-sliding pursuit navigation, Mecanim animation bridging and event forwarding, detachable rocket arm projectile behaviors, dynamic linear attack wavefront collisions, ground telegraph indicators, multi-phase enrage progression, boss HUD presentation, and victory stage progression portal spawning.

It is not responsible for standard enemy wave timers and pooling, flow-field vector computation, player vehicle physics, or general UI layouts outside the Boss HUD contract.

## Reading Map

- Primary code locations:
  - Assets/Scripts/Enemies/Bosses/BossEncounterService.cs
  - Assets/Scripts/Enemies/Bosses/Constants/BossEncounterConstants.cs
  - Assets/Scripts/Enemies/Bosses/Golem/IGolemBoss.cs
  - Assets/Scripts/Enemies/Bosses/Golem/GolemBoss.cs
  - Assets/Scripts/Enemies/Bosses/Golem/Constants/GolemBossConstants.cs
  - Assets/Scripts/Enemies/Bosses/Golem/Movement/GolemMovementController.cs
  - Assets/Scripts/Enemies/Bosses/Golem/Animation/GolemAnimator.cs
  - Assets/Scripts/Enemies/Bosses/Golem/Animation/GolemAnimationEventsForwarder.cs
  - Assets/Scripts/Enemies/Bosses/Golem/Arms/GolemArmSocketController.cs
  - Assets/Scripts/Enemies/Bosses/Golem/Arms/GolemArmProjectile.cs
  - Assets/Scripts/Enemies/Bosses/Golem/Combat/GolemLinearAttackHitbox.cs
  - Assets/Scripts/Enemies/Bosses/Golem/Combat/GolemStompTrigger.cs
  - Assets/Scripts/Enemies/Bosses/Golem/StateMachine/IGolemState.cs
  - Assets/Scripts/Enemies/Bosses/Golem/StateMachine/GolemStateMachine.cs
  - Assets/Scripts/Enemies/Bosses/Golem/StateMachine/States/GolemPursuitState.cs
  - Assets/Scripts/Enemies/Bosses/Golem/StateMachine/States/GolemStompState.cs
  - Assets/Scripts/Enemies/Bosses/Golem/StateMachine/States/GolemLeapSlamState.cs
  - Assets/Scripts/Enemies/Bosses/Golem/StateMachine/States/GolemLinearFistState.cs
  - Assets/Scripts/Enemies/Bosses/Golem/StateMachine/States/GolemSkyBarrageState.cs
  - Assets/Scripts/Enemies/Bosses/Golem/StateMachine/States/GolemDeathState.cs
  - Assets/Scripts/Interactables/GolemStatue.cs
  - Assets/Scripts/Interactables/NextStagePortal.cs
  - Assets/Scripts/ReflexDI/ReflexPrefabInstantiator.cs
  - Assets/Scripts/Editor/Tests/BossDamageNumbersTests.cs
  - Assets/Scripts/Editor/Tests/BossEncounterServiceTests.cs
- Designer-authored data and prefabs:
  - Assets/ScriptableObjects/Enemy/Bosses/Golem/GolemBossConfigSO.cs
  - Assets/ScriptableObjects/Enemy/Bosses/Golem/GolemBossConfig.asset
  - Assets/ScriptableObjects/Enemy/Bosses/Golem/GolemBossConfig_Tier2.asset
  - Assets/ScriptableObjects/GameFlow/GameLoopProgressionConfig.asset
  - Assets/Prefabs/Enemies/Bosses/Golem/GolemBoss.prefab
  - Assets/Prefabs/Enemies/Bosses/Golem/Golem_L_Arm_Projectile.prefab
  - Assets/Prefabs/Enemies/Bosses/Golem/Golem_R_Arm_Projectile.prefab
  - Assets/Prefabs/Interactables/GolemStatue.prefab
  - Assets/Prefabs/NextStagePortal.prefab
  - Assets/Animations/Enemies/Bosses/Golem/GolemBossAnimationContoller.controller
- Related systems:
  - UI HUD: Assets/Scripts/UI/HUD/BossHUDPresenter.cs
  - Swarm suppression: Assets/Scripts/Spawners/Swarm/SwarmSpawner.cs (ISwarmFreezer)
  - Ground telegraphs: Assets/Scripts/Indicators/CircularTelegraphIndicator.cs, Assets/Scripts/Indicators/RectangularTelegraphIndicator.cs
  - Health and damage: Assets/Scripts/HealthSystem/Health.cs, Assets/Scripts/DamageNumbers/DamageNumbersSpawner.cs
  - Experience reward: Assets/Scripts/LevelSystem/Exp/ExpParticleSpawner.cs
  - VFX: Assets/Scripts/VFX/VFXPlayer.cs
  - Audio: Assets/Scripts/Audio/AudioClipPlayer.cs
  - DI installer: Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs
- Related docs:
  - .agents/context/game-systems/tower-boss-system.md
  - .agents/context/game-systems/drone-skill-system.md
  - .agents/context/game-systems/enemies-system.md
  - .agents/context/game-systems/enemy-spawning-and-waves-system.md
  - .agents/context/game-systems/health-system.md
  - .agents/context/game-systems/ui-system.md
  - .agents/context/game-systems/vfx-system.md
  - .agents/context/game-systems/audio-system.md
  - .agents/context/game-systems/dev-console-system.md
- Related agents or instructions:
  - .agents/skills/document-system/SKILL.md
  - .agents/skills/architecture-review/SKILL.md
  - .agents/skills/di-integration/SKILL.md
  - .agents/skills/unity-root-cause/SKILL.md

## Architecture and Data Flow

- Core components:
  - BossEncounterService: Scene-level service implementing IBossEncounterService. Injected with IBossHUDPresenter, ISwarmFreezer, IPlayerManager, IRunSessionService, and Reflex.Core.Container. Tracks landmark tower encounters (defaulting to BossEncounterConstants.DEFAULT_REQUIRED_TOWERS = 2, authored as 2 in RuinedBloodCity.unity) and GolemStatue (RegisterGolemStatue, UnregisterGolemStatue), exposes IsPositionWithinAnyTowerArena(Vector3 worldPosition, float extraBuffer = 0f) for map interactable exclusion, and emits OnTowerDefeated(DefeatedTowersCount, RequiredTowersCount) so GolemStatue unlocks its capture ring once all required towers are defeated. When the player completes GolemStatue awakening (or via dev console commands golem or spawn golem, which call DismissForExternalSpawn() on the registered statue), BossEncounterService instantiates GolemBoss (using TierBossConfig.GolemPrefabOverride if set, else _golemBossPrefab) under an inactive staging parent via ReflexPrefabInstantiator.InstantiateInjectedObject (InjectObject scope, without GameObjectSelfInjector), calls _activeGolemInstance.ApplyTierOverride(configOverride, tierBossConfig), freezes active swarm waves during the encounter via ISwarmFreezer.IsSuppressed, initializes the Boss HUD display, listens to OnBossDefeated, restores swarm spawning on victory, and instantiates a ground-snapped NextStagePortal prefab via ReflexPrefabInstantiator at the defeat location (raycasting against TerrainLayers.Walkable using BossEncounterConstants.PORTAL_SPAWN_RAYCAST_HEIGHT = 25f and PORTAL_SPAWN_RAYCAST_DISTANCE = 60f).
  - GolemBoss: Root aggregate entity implementing IGolemBoss, IDamageable, IKnockable, and IDeathVolumeRecoverable. Requires a Health component. Injected through Reflex with IPlayerManager, IGridManager, IRunSessionService, damage number spawner, and EXP particle spawner. In Awake() and OnEnable(), resolves active tier overrides from IRunSessionService.ActiveBossConfig (GolemConfigOverride and optional ApplyBaselineBossTint) and synchronizes Health.MaxHealth and refills CurrentHealth via SynchronizeHealthWithConfig() before subscribing Health.OnHealthChanged so Tier 2 HP overrides (9500 HP in GolemBossConfig_Tier2.asset vs 4000 HP on the prefab) never trigger premature Phase 2 Enrage on spawn. In TakeDamage, passes isBoss: true to DamageNubmersSpawnerConfig (1.8x white-to-gold popups above head via DamageNumberYOffset = 4.5f). Exposes phase-scaled multipliers CurrentDamageMultiplier, CurrentAttackSizeMultiplier, and CurrentWarningDurationMultiplier, manages two-phase progression (normal phase 1, enraged phase 2), enrage visual state via MaterialPropertyBlock, knockback immunity, active telegraph tracking and cleanup, linear attack hitbox deactivation, state machine updates, and defeat event emission (OnBossDefeated).
  - GolemStateMachine: Discrete state machine coordinating active IGolemState instances and ticking individual cooldown timers (LeapCooldownTimer, StompCooldownTimer, LinearFistCooldownTimer, SkyBarrageCooldownTimer). Cooldown timers initialize with staggered values (GolemBossConstants.INITIAL_*_COOLDOWN) to ensure an opening pursuit phase.
  - GolemPursuitState: Primary navigation state. On Enter(), explicitly calls _boss.Movement.SetKinematic(false) before setting CanMove = true (and GolemBoss.prefab authors root Rigidbody.isKinematic = false) so the Golem begins moving immediately upon spawn rather than remaining immobilized until its first attack state exit. Coordinates GolemMovementController to follow PlayerPosition strictly while IsMovingAnimationPlaying is true. Checks attack priorities when arms are docked and executes immediate melee stomps when within StompRadius * CurrentAttackSizeMultiplier or anti-kiting leap slams when distance exceeds LeapTriggerMaxDistance.
  - GolemStompState: Dedicated melee stomp attack state. Sets movement kinematic and locks position, triggers the Stomp animation, handles damage application through TriggerStompDamage (scaling StompRadius by CurrentAttackSizeMultiplier and StompDamage by CurrentDamageMultiplier, with dual-path trigger via animation event or STOMP_IMPACT_DELAY fallback), and returns smoothly to the calling state (GolemPursuitState or GolemSkyBarrageState) after STOMP_TOTAL_DURATION.
  - GolemLeapSlamState: Anti-kiting and rotational AOE attack state. Locks movement, sets Rigidbody to kinematic, rotates toward target, spawns a grid-snapped CircularTelegraphIndicator at the player position (scaling LeapSlamRadius by CurrentAttackSizeMultiplier and warning duration by CurrentWarningDurationMultiplier), triggers LeapTakeoff animation, executes a parabolic DOTween arc to the apex and snapped landing point over LeapAirTime, snaps to exact landing coordinates via SetPosition, restores non-kinematic physics, plays LeapLand animation and GolemSlam SFX, applies area capsule damage (LeapSlamDamage * CurrentDamageMultiplier), and transitions back to pursuit after LeapLandingDuration.
  - GolemLinearFistState: Horizontal rocket punch state. Halts movement, locks kinematic mode, rotates to face the player, displays a RectangularTelegraphIndicator (scaling LinearFistWidth by CurrentAttackSizeMultiplier and warning duration by CurrentWarningDurationMultiplier), plays LinearFist animation, activates GolemLinearAttackHitbox to sweep the lane synchronously with arms via DOTween (dealing LinearFistDamage * CurrentDamageMultiplier), detaches both GolemArmProjectile visual entities, and transitions back to pursuit once both arms dock.
  - GolemLinearAttackHitbox: Indicator-synchronized attack wavefront controller implementing IGolemLinearAttackHitbox. Dynamically configures a trigger BoxCollider with kinematic Rigidbody to LinearFistWidth * CurrentAttackSizeMultiplier, LinearFistHitboxHeight, and LinearFistHitboxDepth, translates forward synchronously with flying arms via DOTween, deduplicates player and drone colliders per thrust pass using a reusable HashSet and zero-alloc overlap box checks, and deactivates on reaching maximum range or state exit.
  - GolemSkyBarrageState: Detached mortar bombardment state. Halts boss movement and sets kinematic mode during the initial launch phase, playing SkyBarrage animation and GolemRoar SFX. Once arms launch into flight, the boss body resumes standard pursuit and can execute localized foot stomps when within StompRadius * CurrentAttackSizeMultiplier without interrupting active aerial bombardments. In the sky, each arm independently executes multi-cycle drops on randomized circular telegraph positions around the player (scaling SkyArmImpactRadius by CurrentAttackSizeMultiplier, warning duration by CurrentWarningDurationMultiplier, and SkyArmDamage by CurrentDamageMultiplier), dealing capsule damage on impact. Upon completing all phase cycles, arms dock via ReturnAndDock and the boss resumes standard pursuit.
  - GolemDeathState: Terminal state triggered on Health.OnNoHealth. Halts movement and animations, dismisses active telegraphs, docks all arms, plays GolemDeath SFX, plays death VFX, spawns EXP particles, and triggers OnBossDefeated.
  - GolemMovementController: Implements IGolemMovementController. Drives a Rigidbody with frozen rotation, supports kinematic mode switching (SetKinematic) for scripted aerial trajectories, resets velocities on SetPosition, and calculates smooth sliding directions around impassable obstacles using Physics.SphereCast against TerrainLayers.Impassable and Vector3.ProjectOnPlane.
  - GolemArmSocketController: Implements IGolemArmSocketController. Manages Left and Right arm projectile pairing, socket transforms, and toggles between rigged mesh visuals (docked) and detached projectile gameObjects (airborne).
  - GolemArmProjectile: Standalone visual projectile controller for each detached arm. Implements GolemArmState lifecycle (Docked, LinearThrust, SkyAirborne, SkyDropping, Returning) driven by DOTween sequences, managing trail renderers, impact VFX, and OverlapCapsule damage on sky landing. Contains no physical colliders.
  - GolemAnimator: Implements IGolemAnimator. Bridges Mecanim Animator triggers and parameters via cached string hashes. Exposes IsMovingAnimationPlaying (verifies current or transitioning state is Walking) and IsAttackAnimationPlaying. Exposes animation event callbacks for attack release and landing timing.
  - GolemAnimationEventsForwarder: Helper component attached alongside Animator clips to forward Unity Animation Events (Call_OnLinearFistRelease, Call_OnSkyBarrageRelease, Call_OnLeapTakeoffComplete, Call_OnLeapLandComplete, Call_OnStompImpact) to GolemAnimator.
  - GolemStompTrigger: Optional leg trigger component. Tracks overlapping player and drone colliders via OnTriggerEnter/Exit and applies stomp damage, with a Physics.OverlapBox fallback.
  - GolemBossConfigSO: ScriptableObject holding combat balance parameters: health, movement and rotation speed, body contact damage, EXP reward, phase multipliers (including _phase2DamageMultiplier, _phase2AttackSizeMultiplier, and _phase2WarningDurationMultiplier), leap slam timings/ranges, stomp timings/ranges, linear fist dimensions/speeds, sky barrage cycles/radii, and enrage colors. Tier 2 uses Assets/ScriptableObjects/Enemy/Bosses/Golem/GolemBossConfig_Tier2.asset (9500 HP, 900 EXP, Phase 1 starting at Tier 1 Enrage intensity, and Phase 2 Enrage+ at <= 40% HP with Gold MaterialPropertyBlock tinting).
  - BossHUDPresenter: Binds IBossHUDSource and the existing health instance, selects the authored Golem view by BossHealthBarKind, displays the designer name, and derives both phase-range fills from one interpolated HP ratio. BossHealthBarView owns the scaled enraged punch. Death or source disable hides immediately.
- Key interfaces:
  - IBossEncounterService: Central encounter coordination contract for boss lifecycle, tower tracking, and active status query.
  - IGolemBoss: Aggregates subsystem access (Movement, Arms, LinearAttackHitbox, Animator, AudioClipPlayer, WorldGrid, Transform, Config, Phase multipliers, player distance/direction properties) and telegraph helper methods.
  - IGolemLinearAttackHitbox: Controls activation, dynamic sizing, forward wavefront translation, and deactivation for linear attack hitbox.
  - IGolemMovementController: Controls navigation enable/disable, kinematic toggling (SetKinematic), movement targeting, position snapping (SetPosition), and obstacle sliding.
  - IGolemArmSocketController: Controls arm projectiles, docking states, and socket initialization.
  - IGolemAnimator: Controls animation trigger and parameter updates, exposing IsMovingAnimationPlaying.
  - IGolemState: State lifecycle contract (Enter, Update, FixedUpdate, Exit).
  - IBossHUDPresenter: UI contract for showing and hiding the boss health bar.
  - ISwarmFreezer: Service contract to suppress swarm spawns during boss combat.
- Runtime flow:
  - Spawn & Initialization: BossEncounterService instantiates GolemBoss prefab, subscribes to OnBossDefeated, sets ISwarmFreezer.IsSuppressed = true, and displays the boss health bar via IBossHUDPresenter.
  - State Loop & Pacing: GolemStateMachine updates the active state in Update() and FixedUpdate(), ticking attack cooldown timers.
  - Pursuit & Attack Priority: GolemPursuitState tracks the player with GolemMovementController strictly while walking animations play. Attack selection follows strict conditions:
    - Melee Stomp: Checked continuously during pursuit and sky barrage whenever the player enters StompRadius, transitioning into GolemStompState which locks movement for the stomp duration.
    - Anti-Kiting Leap Slam: Triggered immediately if the player is beyond LeapTriggerMaxDistance, launching the boss along a kinematic parabolic arc to land precisely at the circular telegraph center.
    - Linear Rocket Fists: Initiated when Arms.AreBothArmsDocked is true, cooldown <= 0, and player is within LinearFistMaxDistance * 1.3f. Both arms detach and thrust forward along a rectangular telegraph lane while GolemLinearAttackHitbox sweeps the corridor dealing single-pass damage, then retract and dock.
    - Sky Arm Barrage: Highest priority arm attack when Arms.AreBothArmsDocked is true. Both arms launch skyward while the body holds still during the launch phase, then the body resumes pursuit and executes localized melee stomps while arms execute staggered multi-cycle bombardments on circular ground telegraphs around the player before returning to dock.
  - Damage & Phase Enrage: Living HP at or below Config.Phase2HealthPercent (0.4 in authored data and defaults) commits phase 2 and enrage once. There is no intermediate phase or third-phase configuration. The former phase 3 tuning is retained in phase 2: cooldown 0.4, movement 1.35, arm speed 1.6. The authored asset uses five barrage cycles; new configurations default to three. An active barrage retains its attack-entry cycle count. Healing does not clear the latch. Presentation notification follows the existing roar, VFX and material feedback.
  - Defeat & Stage Progression: On Health.OnNoHealth, GolemDeathState cleans up active telegraphs and resets arms. EXP particles and death VFX spawn, BossEncounterService restores swarm spawning, hides the HUD, and instantiates the next stage progression portal.

## Rules and Invariants

### DeathVolume Recovery

- GolemBoss implements the colocated IDeathVolumeRecoverable contract. DeathVolume dispatches to it on the entering collider and returns before damage/pooling, including ignored dead or duplicate requests. Only the root participates; child hitbox parents are not searched.
- A living enabled boss latches recovery and advances OperationGeneration before exiting its current state. Hitboxes, owned attack sequences, arms, warnings, and body movement are interrupted; health, phase, HUD, encounter ownership, and swarm suppression are retained.
- GolemStateMachine supports explicit same-state restart and Shutdown. Disable/death invalidates recovery and restores animator playback; obsolete callbacks cannot return the boss to pursuit.
- Landing search expands deterministic square rings around a snapshot of the clamped player grid index, across the world. At most 64 candidates are evaluated per frame. Each candidate validates root-capsule footprint support and a nonallocating static body/descent corridor. Root Y derives from surface height and scaled collider bottom offset, never the fallen root height.
- With no landing, the kinematic boss stays harmlessly above grid height plus LeapMaxHeight, logs once per episode, and retries after one scaled second. A cached safe fallback is physically revalidated. Holding does not cause an impact or defeat.
- Recovery shares GolemLeapSlamState impact/completion. It teleports directly above the supported landing and immediately descends with Ease.InQuad over LeapTakeoffDuration + LeapAirTime / 2. The circular warning uses exact surface placement; normal telegraph snapping and ordinary leap timing are preserved.
- GolemAnimator.HoldLeapAirbornePose samples Base Layer.JumpAttack at normalized time 0.5 and holds playback until impact. Playback is restored on impact, interruption, death, and disable. Existing controller/clips remain unchanged pending visual verification.
- Static support/clearance is checked again immediately before impact. An invalid landing restarts search and gives a fresh full warning. Dynamic players/enemies do not force retargeting. Impact damage/sound and landing completion are guarded once; completion resets only the leap cooldown using the current phase multiplier and resumes pursuit.
- Asset integration requires InstantKill inclusion on the root Golem CapsuleCollider through Unity Editor, preserving the globally disabled Boss/InstantKill pair and tower exclusion. This edit and Play Mode validation are pending while the live Editor main thread is unavailable; runtime dispatch alone does not enable trigger contact.

- Critical behavior rules:
  - Knockback immunity: GolemBoss implements IKnockable but ignores knockback force to preserve heavy boss presence.
  - Kinematic locking during attack stances: Non-walking animations and attack stances (Stomp, Linear Fist charge, Sky Barrage launch, Leap Slam jump, Death) lock boss movement in place using SetKinematic(true) to eliminate physics jitter and collision drift. FixedUpdate navigation only drives movement when walking and CanMove is true.
  - Kinematic leap trajectory & exact landing: During Leap Slam, the Rigidbody is set to kinematic during DOTween flight, and SetPosition(snappedTarget) is executed on impact to guarantee landing at the exact center of the circular ground telegraph.
  - Stomp state delegation & return preservation: Melee stomps during pursuit or airborne Sky Barrage delegate to GolemStompState with SetReturnState, ensuring clean return to the caller state without breaking active aerial barrage sequences.
  - Arm availability constraint: Detached arm attacks (Linear Fist, Sky Barrage) can only initiate when Arms.AreBothArmsDocked is true.
  - Staggered dual-arm Sky Barrage: Left and right arms execute independent drop sequences with staggered initial launch timing (SkyArmInitialStaggerDelay), allowing asynchronous impact and repositioning.
  - Body mobility during Sky Barrage: The boss body remains active, continuing pursuit and executing foot stomps once the initial launch animation phase completes and arms are in flight.
  - Telegraph safety: All active telegraph indicators are tracked in _activeTelegraphs and dismissed cleanly upon state transitions, boss defeat, or component deactivation.
  - Initial cooldown stagger: Cooldowns initialize with non-zero delays (GolemBossConstants.INITIAL_*_COOLDOWN) to ensure an initial pursuit phase before attack execution.
  - Swarm suppression: Swarm waves must remain suppressed while IsBossActive is true.
- Ordering or sequencing guarantees:
  - Rigged arm mesh is hidden and projectile GameObject activated on detachment; projectile GameObject is deactivated and rigged mesh restored upon docking.
  - MaterialPropertyBlock is used for Enrage tinting to avoid creating runtime material instance leaks.
  - Telegraph indicators snap to the WorldGrid to match arena geometry.
- Constraints contributors must preserve:
  - Keep BossEncounterService bound as a singleton through Reflex DI in DefaultGameplaySceneInstaller.
  - Preserve designer configuration values in GolemBossConfigSO rather than hardcoding combat values.
  - Ensure any new attacks or state transitions properly clean up DOTween sequences in Exit().

## Extension Points

- Safe extension areas:
  - Adding new boss attacks: Create a new IGolemState class in Assets/Scripts/Enemies/Bosses/Golem/StateMachine/States/, add a cooldown timer to GolemStateMachine, add animation triggers to GolemAnimator and GolemBossConstants, and configure balance parameters in GolemBossConfigSO.
  - Tuning combat balance: Modify GolemBossConfig.asset in the Unity Inspector to adjust health, movement speed, cooldowns, telegraph warning times, damage, and phase multipliers without touching code.
  - Expanding multi-boss encounters: Extend IBossEncounterService to accept specific boss prefab IDs or configurations.
  - Multi-stage tower boss progression: In the unified boss progression loop, the Golem Boss encounter is triggered automatically by BossEncounterService after the required number of stationary Tower Bosses are defeated (with adaptive count matching registered towers).
- Required dependencies and contracts:
  - GolemBoss requires Health, Rigidbody, Collider, GolemMovementController, GolemArmSocketController, GolemAnimator, AudioClipPlayer, and telegraph indicator references on its prefab hierarchy.
  - GolemBoss requires Reflex dependency injection for IPlayerManager, IGridManager, IInWorldSpaceSpawner<DamageNumbersSpawner, DamageNubmersSpawnerConfig>, and IInWorldSpaceSpawner<ExpParticleSpawner, float>.
- Testing implications:
  - Debug spawning can be triggered using the developer console (`golem` or `spawn golem`) in gameplay scenes.
  - Compile changes via:
    dotnet build CarSurvivors.Runtime.csproj -p:BuildProjectReferences=false

## Integration Notes

- Upstream dependencies:
  - Reflex DI: Injects scene services (IPlayerManager, IGridManager, spawners, IBossHUDPresenter, ISwarmFreezer).
  - DOTween: Drives projectile trajectories, leap jump arcs, returning arm motions, and HUD health-ratio interpolation and enraged fill punches.
  - PlayerPosition drives pursuit and attack selection. Stomp, linear fists, detached arm impacts, and leap-slam area damage include drone hurtboxes through EntityLayers.PlayerAndAllies. Movement obstacle checks use TerrainLayers.Impassable.
  - Indicators: Spawns CircularTelegraphIndicator and RectangularTelegraphIndicator for combat feedback.
- Downstream consumers:
  - BossEncounterService listens to OnBossDefeated to trigger stage progression portal instantiation and clear swarm suppression.
  - DroneTargetCoordinator receives the engaged Golem through IBossEncounterService and uses a single boss target.
  - IGolemBoss inherits IBossHUDSource. BossHUDPresenter subscribes directly to Health.OnHealthChanged, Health.OnNoHealth and OnPresentationChanged. Enable/disable and committed enrage publish presentation changes; DeathVolume recovery does not invalidate the binding.
- Cross-system coupling risks:
  - Prefab instantiation: Dynamically instantiated GolemBoss instances require Reflex container injection (via GameObjectInjector or Dynamic DI component) to resolve injected fields at runtime.

## Known Risks and Open Questions

- Known limitations:
  - Encounter Coordination: BossEncounterService coordinates active tower encounters and dynamic GolemBoss spawning. Bypassing towers with dev console command `golem` logs an explicit QA warning.
  - Tween lifecycle: Rapid scene unload or sudden boss deactivation requires strict killing of active DOTween sequences across arm projectiles and states to prevent orphaned tweens.
- Open design questions:
  - Portal interaction: The stage progression portal currently spawns at the defeat position; future mechanics may require custom entrance animations or player proximity triggers.
- Suggested follow-up tasks:
  - Monitor frame rate during multi-cycle Sky Barrage when combined with active particle effects.
