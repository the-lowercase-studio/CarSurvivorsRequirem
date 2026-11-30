# Collisions and Physics System Documentation

## Purpose

The Collisions and Physics system manages collision detection, physics layer masks, trigger-based damage and environmental volume mechanics, and entity collision queries across gameplay entities.

It is responsible for:

- Caching and exposing physics layer masks for entities (`EntityLayers`) and terrain (`TerrainLayers`).
- Defining generic collision contracts (`ICollisionsController` and `CollisionEventArgs`) for entity interaction.
- Executing periodic collision detection for enemies (`EnemyCollisionsController`) via physics queries.
- Handling instant death and object recycling volumes (`DeathVolume`).
- Standardizing trigger contact behaviors for projectiles, melee saw blades, landmine traps, crates, and experience particles.

It is not responsible for:

- Physics-based vehicle movement or driving physics forces (owned by Player Car system).
- Flow field grid generation or pathfinding algorithms (owned by Grid and Flow Field systems, though they query `TerrainLayers`).
- Health reduction or damage calculations (owned by Health system).

## Reading Map

- Primary code locations:
  - Assets/Scripts/Collisions/ICollisionsController.cs
  - Assets/Scripts/Collisions/CollisionEventArgs.cs
  - Assets/Scripts/Enemies/Base/EnemyCollisionsController.cs
  - Assets/Scripts/LayerMasks/EntityLayers.cs
  - Assets/Scripts/LayerMasks/TerrainLayers.cs
  - Assets/Scripts/LayerMasks/Constants/LayerMaskConstants.cs
  - Assets/Scripts/Volumes/DeathVolume.cs
  - Assets/Scripts/Skills/PlayerSkills/Saw/SawBlade.cs
  - Assets/Scripts/Skills/PlayerSkills/LandmineTrap/Landmine.cs
  - Assets/Scripts/Skills/ObjectsImpactingSkills/Crate/SkillCrate.cs
  - Assets/Scripts/PowerUps/Collectibles/PowerUpCollectible.cs
  - Assets/Scripts/LevelSystem/Exp/ExpParticle.cs
- Designer-authored data:
  - Physics collision matrix settings in Unity Project Settings (`Physics.matrix`).
  - ProjectSettings/TagManager.asset defines the layers, including Drone at index 19.
  - Assets/Prefabs/Skills/Drone/Drone.prefab uses a trigger capsule on the Drone layer.
  - Trigger colliders configured on enemy objects, player vehicles, weapons, and pickup items.
- Related docs:
  - .agents/context/game-systems/enemies-system.md
  - .agents/context/game-systems/player-system.md
  - .agents/context/game-systems/health-system.md
  - .agents/context/game-systems/skills-system.md
  - .agents/context/game-systems/drone-skill-system.md
  - .agents/context/game-systems/interactables-system.md
  - .agents/context/game-systems/navigation-system.md
  - .agents/context/project-coding-standards.md

## Architecture and Data Flow

- Core components:
  - EntityLayers caches individual masks for Enemy, Boss, Player, and Drone. Enemies combines Enemy and Boss. PlayerAndAllies combines Player and Drone. All includes all four.
  - TerrainLayers caches Impassable, Rough (RoughTerrain), and Ground. Walkable combines Ground and RoughTerrain. All also includes Impassable.
  - EnemyCollisionsController polls Physics.OverlapSphereNonAlloc against PlayerAndAllies with QueryTriggerInteraction.Collide and a 32-entry buffer. It skips materializing enemies and filters its own trigger colliders. The existing OnCollisionWithPlayer event reports both player and drone contacts. Listeners check whether the collider is eligible for an attack.
  - DeathVolume checks capabilities on the entering collider's own object. It requests IDeathVolumeRecoverable first, otherwise applies IDamageable.TakeFullHpDamage, otherwise calls IPoolable.ReturnToPool. Hit-position damage helpers use parent lookup separately for child hurtboxes.
  - Contact & Trigger Mechanics:
    - `SawBlade`: Rotating skill collider triggering `IDamageable.TakeDamage` (and `IPositionalDamageable`) on contact with enemy entities.
    - `Landmine`: Trap trigger invoking explosion damage on nearby entities when stepped on.
    - `SkillCrate`, `PowerUpCollectible`, & `ExpParticle`: Detect player contact via `OnTriggerEnter` to award skill upgrades, power-ups, or EXP.
- Key interfaces:
  - `ICollisionsController`: Exposes `OnCollisionWithPlayer` event.
  - `IDamageable`: Consumed by collision volume triggers (`DeathVolume`, weapons, projectiles) to apply damage.
  - `IPoolable`: Consumed by volume triggers to return objects to pools upon out-of-bounds contact.

## Rules and Invariants

- Critical behavior rules:
  - Keep layer names in LayerMaskConstants aligned with ProjectSettings/TagManager.asset. EXP, skill crates, power-up pickups, and stage portals use EntityLayers.Player. Contact and area queries that include drone hurtboxes must include the Drone layer and admit triggers.
  - EnemyCollisionsController filters its cached child triggers before dispatching contacts.
  - Author DeathVolume's BoxCollider as a trigger. For multi-collider entities, verify the collider that enters the volume exposes the intended local recovery, damage, or pool capability.
- Ordering or sequencing guarantees:
  - `EnemyCollisionsController` uses `InvokeRepeating` starting at `0f` with an interval of `_collisionCheckDelay` (default 0.05s).
  - Physics trigger events (`OnTriggerEnter`) fire during Unity's internal physics simulation step prior to `Update`.
- Constraints contributors must preserve:
  - Maintain physics layer assignments on prefabs and scene geometry.
  - Preserve interface checking (`TryGetComponent<IDamageable>`, `TryGetComponent<IPoolable>`) inside collision handlers rather than hardcoding concrete component types.

## Extension Points

- Safe extension areas:
  - Adding new entity or terrain layers by declaring static properties in `EntityLayers` or `TerrainLayers`.
  - Creating new volume hazard scripts (e.g., slow zones, poison areas) following `DeathVolume` pattern using `OnTriggerEnter` and interface detection.
  - Implementing `ICollisionsController` on custom entity types.
- Required dependencies and contracts:
  - New physics layers must be created in Unity Project Settings before referencing in `LayerMask.GetMask()`.
- Testing implications:
  - C# compile check: `dotnet build CarSurvivors.Runtime.csproj -p:BuildProjectReferences=false`.
  - Manual Play Mode checks cover player and drone combat contacts, pickup and portal filtering, weapon hit detection, and DeathVolume recycling.

## Integration Notes

- Upstream dependencies:
  - Unity 3D physics queries, trigger events, and LayerMask.GetMask.
  - Unity Project Physics Layer setup.
- Downstream consumers:
  - `EnemyAttackController` (listens to `OnCollisionWithPlayer` from `ICollisionsController`).
  - `GridSystem` & `FlowFieldSystem` (query `TerrainLayers` for obstacle and path cost evaluation).
  - Health owns health state and events. Enemy, player damage handler and boss components implement damage reception. Keep owner resolution and attack-level hit deduplication with the emitting attack.
  - `PoolingSystem` (`IPoolable` interface implementation).
- Cross-system coupling risks:
  - Renaming or deleting physics layers in Unity Editor without updating `EntityLayers`/`TerrainLayers` will cause `LayerMask.GetMask` to return 0 (empty mask), silently disabling collision filtering across combat, spawning, and navigation.

## Known Risks and Open Questions

- Known limitations:
  - EnemyCollisionsController reuses its query array and creates CollisionEventArgs for dispatched contacts. A full buffer can omit additional matches.
  - `1 << collider.gameObject.layer == EntityLayers.Enemy` checks equality against a layer mask value. Bitwise AND comparison `((1 << layer) & mask) != 0` is recommended if multi-layer masks are evaluated.

