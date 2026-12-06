# Tower Boss System Documentation

## Purpose

Use this document when changing Mortar Tower or Railgun Tower combat, arena engagement and reset, tower navigation footprints, or the tower defeat handoff to the Golem statue. The authored tower prefabs and tier configs are the starting point for combat tuning.

## Reading Map

- Tower lifecycle, health, tier overrides, telegraphs, and footprints
  - Assets/Scripts/Enemies/Bosses/Towers/TowerBossBase.cs
  - Assets/Scripts/Enemies/Bosses/IBossCombatTarget.cs
  - Assets/Scripts/Enemies/Bosses/IBossHUDSource.cs
  - Assets/Scripts/Navigation/GridSystem/Cell.cs
- Arena, progression, and presentation
  - Assets/Scripts/Enemies/Bosses/Towers/Arena/EncounterArenaController.cs
  - Assets/Scripts/Enemies/Bosses/BossEncounterService.cs
  - Assets/Scripts/Interactables/GolemStatue.cs
  - Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs
  - Assets/Scripts/UI/HUD/BossHUDPresenter.cs
  - Assets/Scripts/UI/HUD/BossLocationIndicatorsPresenter.cs
  - Assets/Scripts/UI/HUD/ArenaLeashWarningPresenter.cs
  - Assets/Scripts/Camera/CinemachineCombatFollowOffsetController.cs
- Attacks and feedback
  - Assets/Scripts/Enemies/Bosses/Towers/MortarTower/
  - Assets/Scripts/Enemies/Bosses/Towers/MortarTower/Combat/MortarBoulderHitbox.cs
  - Assets/Scripts/Enemies/Bosses/Towers/RailgunTower/
  - Assets/Scripts/Enemies/Bosses/Towers/RailgunTower/StateMachine/States/RailgunChasingLaserState.cs
  - Assets/Scripts/Indicators/
  - Assets/Scripts/PowerUps/Freeze/
  - Assets/Scripts/StatusEffects/EntityManipulationHelper.cs
  - Assets/Scripts/DamageNumbers/DamageNumbersSpawner.cs
- Designer-authored scene, prefabs, and config
  - Assets/Scenes/RuinedBloodCity.unity
  - Assets/Prefabs/Enemies/Bosses/Towers/Mortal/
  - Assets/Prefabs/Enemies/Bosses/Towers/Railgun/
  - Assets/ScriptableObjects/Enemies/Bosses/TowerBossConfigSO.cs
  - Assets/ScriptableObjects/Enemies/Bosses/MortarTowerConfigSO.cs
  - Assets/ScriptableObjects/Enemies/Bosses/RailgunTowerConfigSO.cs
  - Assets/ScriptableObjects/Enemy/Towers/
  - Assets/ScriptableObjects/GameFlow/GameLoopProgressionConfig.asset

## Architecture and Data Flow

1. TowerBossBase resolves scene services and the co-located Health and arena. It applies TierBossConfig.MortarTowerConfigOverride or RailgunTowerConfigOverride in Awake and OnEnable when configured. Enable initializes the state machine to Idle, clears the enrage latch, and applies optional tier baseline tint. TowerBossConfigSO and its subclasses define health, enrage, EXP, arena, cooldowns, and attacks.
2. EncounterArenaController registers its arena with BossEncounterService on enable and retries registration at Start. It uses XZ distance from the player car, synced to the boss config, to detect entry and exit. Hitting an idle tower can engage it from outside the circle. The arena starts the first attack, forwards the tower and authored title to the encounter service, and expands the perimeter and changes the combat camera offset. BossEncounterService shows the single HUD for a source and suppresses swarms through ISwarmFreezer. An arena with no boss can engage and suppress swarms without presenting a HUD source.
3. TowerBossBase routes ordinary and positional TakeDamage to the same path. It initiates an idle encounter, spawns a boss-style damage popup if the spawner is available, then decreases health. Railgun places the popup over the nearest oriented leg collider, using the supplied impact position or the player's position for leg selection. An alive tower latches enrage at or below the configured health ratio, updates its material property blocks and feedback, then publishes OnPresentationChanged for the HUD. Knockback is a no-op.
4. Leaving an active arena starts a scaled-time leash countdown. Returning clears the warning. Expiry clears arena engagement and its presentation, restores the camera, then calls ResetEncounter. The tower restores health and baseline materials, clears recoil and telegraphs, returns active attack objects, and returns to Idle. The arena stays registered.
5. Lethal damage transitions to the defeated state for attack cleanup, plays death feedback and spawns configured EXP where available, then raises OnBossDefeated before deactivating the tower. The arena marks itself completed and calls NotifyTowerDefeated. BossEncounterService deduplicates the defeat, disengages the HUD/swarm presentation, and raises OnTowerDefeated. It retains defeated arena registrations to preserve the progression count. The scene is authored with required count 2. When any arenas are registered, RequiredTowersCount is the smaller of the configured count and the registered count. GolemStatue unlocks its interaction at the threshold and calls SpawnGolemBoss after the player starts and completes the awakening sequence. BossEncounterService handles the later portal spawn on Golem defeat.

## Attack Ownership

- Both tower state machines call Exit before entering a new state. StartEncounter opens with attack one and resets the cooldown counter to zero. The first cooldown therefore picks attack one again before rotating through the others. Cooldown duration is selected from the current phase's configured range.
- Mortar Tower
  - MortarClusterBurstState lands a warning-marked center shell and fans out configurable concentric rings of sub-shells. MortarDiagonalBounceState launches a center shell and four parallel diagonal rays with configurable bounce steps and salvos. MortarRollingBoulderState shows a drop circle and roll lane, then starts MortarBoulderHitbox on landing.
  - MortarShellPool supplies MortarShellProjectile with its pool and the tower's ITimeFreezeState. Shells use a parabolic or authored height curve, detonate with a trigger-inclusive overlap, and return after the impact feedback delay. Shell flight and the scaled pool-return delay are tagged freezable. A shell pauses either tween when created during an active freeze and subscribes to thaw, because TimeFreezeService takes its playing-tween snapshot at freeze entry. Tween cleanup removes the thaw subscription.
  - Diagonal Bounce gates salvo entry, the center landing, and bounce completion on thaw. Its inter-salvo gap uses UnfrozenTime, with Time.time as the fallback when no freeze state is passed. Exit stops both the salvo and ray routines. Reset and defeat return active shells and stop the rolling boulder.
- Railgun Tower
  - RailgunLaserSweepState warns in an arc, then advances a radial damage band from the tower with synchronized beam and barrel pitch. Damage is deduplicated per receiver per pass.
  - RailgunChasingLaserState locks a position, then moves a clamped circle at a configured fraction of player forward speed. The chase center holds after reaching the player until the car leaves the circle. The first tick runs when the lock-on warning ends, with no warning overshoot credited to the chase. Periodic ticks use the interval selected at state entry. A nonpositive or nonfinite effective interval leaves only the first tick. The last movement step and elapsed time are clipped to the chase end. A tick scheduled exactly at that boundary can run before cooldown. Each step queries damage against current geometry at most once and skips additional overdue slots. Hits deduplicate by damage receiver per tick. Zero scaled delta does not advance or deliver a tick.
  - RailgunExplosiveCrossBurstState samples spaced landings inside the arena and sorts by turret-relative yaw for staggered fire. Each orb resolves a center overlap first. If the overlap resolves at least one player or drone damage receiver, it damages each unique receiver and ends that impact. Otherwise, it leases a single RailgunLinearWaveHitbox for both opposing wavefronts. The two halves share a hit set and use swept segment overlap checks as they travel.
  - Railgun owns reusable sweep and chase indicators, an arc beam, and separate orb and wave pools. Reset, defeat, and disable stop active state visuals and return leased orbs and waves. Cross-burst coroutine timing advances only while unfrozen. The reusable circular chase indicator detaches while active and restores its parent through HideReusable after deactivation.

## Rules and Invariants

- TowerBossBase registers each footprint cell once in Start and re-registers after a later enable. Release runs on disable and destroy. Cell.AddNavigationBlocker and RemoveNavigationBlocker preserve the underlying terrain cost and other blockers. The Mortar footprint is a bounded 5-by-5 square. Railgun uses the padded bounds of each oriented leg box, leaving the central arch open. ResetEncounter keeps the active footprint.
- Aim uses the player car. Tower area attacks query EntityLayers.PlayerAndAllies and include triggers for drone hurtboxes. Mortar shells apply damage per overlap collider. MortarBoulderHitbox checks the starting box, uses BoxCastNonAlloc along the actual segment (including elevation), and checks endpoint overlap before teardown. Its sweep, overlap, and trigger fallback share one hit per collider per roll. Stop clears the previous center and hit set and kills the movement and spin tweens. Railgun attack paths deduplicate by damage receiver within their own pass, tick, or impact.
- TowerBossBase gates state-machine Update and FixedUpdate on freeze. Attack tweens and supported telegraphs use AsFreezable or SetFreezable. The arena leash, perimeter, and camera have separate timing. Preserve their existing cleanup and the difference between scaled pause and Freeze Timer behavior.
- Keep one encounter source on the HUD. IBossHUDSource supplies actual IHealth, the Tower layout kind, enrage threshold, latched enrage state, and active state. BossHUDPresenter listens to health and presentation events. Title text comes from the arena. BossEncounterService also exposes engaged combat targets separately for drones and Nuke. In Assets/Scenes/RuinedBloodCity.unity, each tower root carries a scene-only BossMarkerAnchor child (local Y 4.8 on MortalTower, 6.7 on RailgunTower) tracked by BossLocationIndicatorsPresenter while active until TowerBossBase deactivates on defeat (see .agents/context/game-systems/ui-system.md).
- Configure required Railgun leg colliders, rig, pools, beams, and telegraphs on the prefab. RailgunTowerBoss validates them during initialization, and RailgunLinearWaveHitbox validates both pairs of wave visual and telegraph references. MortarTowerBoss needs its authored shell pool to initialize.

## Extension Points and Integration

- Reuse TowerBossBase and TowerBossConfigSO for another stationary tower. Keep type-specific states, pools, hitboxes, and attack tuning with the concrete tower. Apply per-tier overrides through TierBossConfig in Assets/Scripts/GameFlow/Config/GameLoopProgressionConfigSO.cs.
- Keep an arena's config and camera framing tied to the boss. Choose separated circles to avoid overlapping encounter ownership. MapInteractablesSpawner consults IsPositionWithinAnyTowerArena for placement exclusion.
- Railgun exposes enabled leg colliders through IBossAttackPointsProvider. DroneTargetCoordinator can assign drones to different legs. BossEncounterService lists the tower as one combat target, including for Nuke.
- Related docs
  - .agents/context/game-systems/golem-boss-system.md
  - .agents/context/game-systems/interactables-system.md
  - .agents/context/game-systems/enemy-spawning-and-waves-system.md
  - .agents/context/game-systems/navigation-system.md
  - .agents/context/game-systems/health-system.md
  - .agents/context/game-systems/damage-numbers-system.md
  - .agents/context/game-systems/status-effects-system.md
  - .agents/context/game-systems/drone-skill-system.md
  - .agents/context/game-systems/power-ups-system.md
  - .agents/context/game-systems/ui-system.md

## Known Risks and Validation

- Engagement state for HUD and swarm suppression is shared across arenas. Check arena separation when changing radii or placing towers. Defeat progress is scene-local.
- The authored scene contains both tower prefab instances and scene bindings for encounter, HUD, leash, and freeze. Play Mode verification of prefabs, combat timing, and wiring remains pending.
- Manual checks cover direct engagement from outside the boundary, leash return versus timeout reset, footprint release on defeat, Freeze Timer during Mortar shell flight and between salvos, Railgun center-hit versus paired-wave impact, Drone hits on each leg, and statue awakening after both towers are defeated.
- An isolated boulder geometry probe confirmed that the cast hits a stationary collider between missed endpoints. Moving crossings, near misses, teardown, and reactivation still need encounter checks. Freeze Timer pauses roll movement, but a target entering the stationary trigger can still take contact damage.
- Capped-player checks remain pending for Railgun chase tick counts in normal and enraged phases, the warning and final-tick boundaries during pause or freeze, and whether a moving target can receive stacked damage on a hitch.
- Existing automated coverage for user-requested runs or commit validation
  - Assets/Scripts/Editor/Tests/BossEncounterServiceTests.cs
  - Assets/Scripts/Editor/Tests/BossDamageNumbersTests.cs
  - Assets/Scripts/Editor/Tests/DroneCombatAndTargetingTests.cs
