# Navigation System Documentation

## Purpose

The Navigation system owns runtime 2D spatial grid management, player-centered chunk tracking, terrain cost and flow-field generation, ground-support and camera-visibility cell queries, and flow-field steering with local enemy separation in Car Survivors.

It combines two tightly coupled subsystems under Assets/Scripts/Navigation/:
- GridSystem: allocates `WorldGrid` and mobile `GridPlayerChunk`, maps world coordinates to cells, evaluates ground support and camera visibility, and runs occupancy-filtered placement queries.
- FlowFieldSystem: computes terrain costs (`CreateCostField`), cumulative path costs (`CreateIntegrationField`), and 8-neighbor flow vectors (`CreateFlowField`), and provides `FlowFieldMovementController` for entity steering and separation.

It is responsible for:
- Constructing fixed-dimension `WorldGrid` and player-centered `GridPlayerChunk` (`GridConfiguration` width, height, and cell size) via `GridManager` (`IGridManager`).
- Periodically recentering `GridPlayerChunk` over `WorldGrid` (sharing `Cell` references), predicting player target cells from car velocity, and updating chunk flow fields.
- Evaluating per-cell terrain costs (`TerrainLayers.All` and `GroundSupportQuery`) and computing cardinal integration costs plus corner-safe 8-direction flow vectors.
- Providing `IFlowFieldMovementController` (`FlowFieldMovementController`) to blend cell flow vectors with `EntityLayers.Enemies` separation and validate bounded local voluntary steps (`IsValidVoluntaryStep`).
- Providing spatial queries (`GridCellsNotVisibleByMainCamera`, `GroundSupportQuery`, `CellCameraVisibilityChecker`, `CellStatusDescriber`, `WorldPosToCellConverter`) for off-camera wave spawning, visible swarm placement, off-chunk teleportation, collectible drops, interactable spawning, and boss arena/telegraph checks.
- Providing `#if DEBUG` scene grid lines (`GridDebug`) and TMP cell labels (`FlowFieldDebug`).

It is not responsible for:
- Driving enemy state transitions, grounding/gravity, knockback, or death rules (`EnemyMovementController` and enemy components own those).
- Controlling EXP collection/shrink/payout (`ExpParticle` calls `MoveOnFlowFieldGrid` and owns pickup lifecycle).
- Deciding wave timing, spawn weights, or drop tables (`WaveManager`, `EnemiesSpawner`, `MapInteractablesSpawner`, `EnemyDropHandler`).
- Defining physics layers or collision matrices (Assets/Scripts/LayerMasks/ and Unity Project Settings).
- Persisting grid or flow-field data across scene loads.

## Reading Map

- Primary code locations:
  - Assets/Scripts/Navigation/Constants/GridConstants.cs
  - Assets/Scripts/Navigation/Constants/FlowFieldConstants.cs
  - Assets/Scripts/Navigation/GridSystem/GridManager.cs
  - Assets/Scripts/Navigation/GridSystem/Grid.cs
  - Assets/Scripts/Navigation/GridSystem/Cell.cs
  - Assets/Scripts/Navigation/GridSystem/GridDirection.cs
  - Assets/Scripts/Navigation/GridSystem/WorldPosToCellConverter.cs
  - Assets/Scripts/Navigation/GridSystem/GridCellsNotVisibleByMainCamera.cs
  - Assets/Scripts/Navigation/GridSystem/CellCameraVisibilityChecker.cs
  - Assets/Scripts/Navigation/GridSystem/CellStatusDescriber.cs
  - Assets/Scripts/Navigation/GridSystem/GroundSupportQuery.cs
  - Assets/Scripts/Navigation/GridSystem/GridDebug.cs
  - Assets/Scripts/Navigation/FlowFieldSystem/FlowField.cs
  - Assets/Scripts/Navigation/FlowFieldSystem/FlowFieldMovementController.cs
  - Assets/Scripts/Navigation/FlowFieldSystem/FlowFieldDebug.cs
- Editor tooling:
  - Assets/Scripts/Editor/GUI/GridManagerEditor.cs
- Automated tests:
  - Assets/Scripts/Editor/Tests/GridPrimitivesAndQueriesTests.cs
  - Assets/Scripts/Editor/Tests/GridCellsNotVisibleByMainCameraTests.cs
  - Assets/Scripts/Editor/Tests/GridManagerTests.cs
  - Assets/Scripts/Editor/Tests/FlowFieldTests.cs
  - Assets/Scripts/Editor/Tests/FlowFieldMovementControllerTests.cs
  - Assets/Tests/PlayMode/BootMainMenuGameplaySmokeTests.cs
  - Assets/Tests/PlayMode/LevelAndExpPlayModeTests.cs
- Related runtime integration:
  - Assets/Scripts/ReflexDI/DefaultGameplaySceneInstaller.cs
  - Assets/Scripts/LayerMasks/TerrainLayers.cs
  - Assets/Scripts/LayerMasks/EntityLayers.cs
  - Assets/Scripts/Enemies/Base/EnemyMovementController.cs
  - Assets/Scripts/Enemies/Base/EnemiesOutsidePlayerChunkTeleporter.cs
  - Assets/Scripts/Enemies/EnemyDropHandler.cs
  - Assets/Scripts/Spawners/Enemies/EnemiesSpawner.cs
  - Assets/Scripts/Spawners/Enemies/Elites/EliteEnemySpawner.cs
  - Assets/Scripts/Spawners/MapInteractablesSpawner.cs
  - Assets/Scripts/LevelSystem/Exp/ExpParticle.cs
  - Assets/Scripts/Enemies/Bosses/Golem/GolemBoss.cs
  - Assets/Scripts/Enemies/Bosses/Towers/TowerBossBase.cs
  - Assets/Scripts/Enemies/Bosses/Towers/MortarTower/MortarTowerBoss.cs
  - Assets/Scripts/Enemies/Bosses/Towers/RailgunTower/RailgunTowerBoss.cs
  - Assets/Scripts/Interactables/GolemStatue.cs
  - Assets/Scripts/Indicators/CircularTelegraphIndicator.cs
- Related docs:
  - .agents/context/adr/ADR-003-flowfield-navigation-and-grid.md
  - .agents/context/game-systems/enemies-system.md
  - .agents/context/game-systems/enemy-spawning-and-waves-system.md
  - .agents/context/game-systems/spawners-and-pooling-system.md
  - .agents/context/game-systems/interactables-system.md
  - .agents/context/game-systems/collectibles-system.md
  - .agents/context/game-systems/level-system.md
  - .agents/context/game-systems/golem-boss-system.md
  - .agents/context/game-systems/tower-boss-system.md
  - .agents/context/game-systems/collisions-and-physics-system.md
  - .agents/context/game-systems/di-and-game-flow-system.md
  - .agents/context/project-coding-standards.md
  - .agents/context/ai-game-dev-best-practices.md
- Related agents or instructions:
  - .agents/skills/di-integration/SKILL.md when altering `IGridManager`, `IFlowFieldMovementController`, or consumers.
  - .agents/skills/check-optimalization/SKILL.md before changing grid dimensions, chunk update intervals, physics query counts, or separation loops.
  - .agents/skills/unity-refactor-suggestions/SKILL.md for behavior-preserving refactors.

## Architecture and Data Flow

- Core components:
  - `GridConfiguration`: Serializable class holding `Width`, `Height`, and `CellSize`.
  - `Grid`: Runtime container holding `Width`, `Height`, `CellSize`, and `Cell[,] Cells`. Supports allocating a fresh world matrix (centered at `(i * CellSize + 0.5f * CellSize, 0f, j * CellSize + 0.5f * CellSize)`) or wrapping an existing `Cell[,]` slice (`GridPlayerChunk`).
  - Cell keeps world and chunk indices, terrain cost, integration cost, direction and a navigation-blocker count. Cost reads as 255 while any blocker exists. Its setter, IncreaseCost and the terrain part of ResetCosts change underlying terrain cost. ResetCosts clears integration and direction while preserving blockers.
  - `GridDirection`: Immutable value wrapper over `Vector2Int` (`None`, 4 `CardinalDirections`, 8 `CardinalAndIntercardinalDirections`, and 9 `AllDirections` with `None` first) plus `GetDirectionFromV2I`.
  - `GridManager`: Scene `MonoBehaviour` implementing `IGridManager`, bound as a singleton in `DefaultGameplaySceneInstaller`. Injects `IPlayerManager`, owns `WorldGrid`, `GridPlayerChunk`, `DestinationCell`, and a `FlowField` instance, and drives periodic chunk updates.
  - `FlowField`: Pure C# pathfield solver instantiated by `GridManager`. Reuses a 16-element `Collider[]` buffer and a `Queue<Cell>` across updates. Also provides static `CanTraverse(Grid, Cell from, Cell to)` for corner-safe step validation.
  - `FlowFieldMovementController`: `MonoBehaviour` implementing `IFlowFieldMovementController`, attached to `Enemy` and `ExpParticle` prefabs. Injects `IGridManager`, caches `GetComponent<Collider>()`, computes local enemy separation in `FixedUpdate`, blends desired flow direction, moves via `MoveOnFlowFieldGrid`, and validates local steps via `IsValidVoluntaryStep`.
  - Spatial query helpers:
    - `WorldPosToCellConverter.GetCellFromGridByWorldPos`: maps XZ world coordinates into normalized `[0, 1]` clamped grid indices `[0, Width - 1]` x `[0, Height - 1]`.
    - `GroundSupportQuery`: validates half-open world bounds (`IsWithinWorldBounds`) and vertical support (`TryGetSupportedPosition`).
    - `CellStatusDescriber.IsWalkable`: returns `cell.Cost < byte.MaxValue`.
    - `CellCameraVisibilityChecker.IsCellVisibleFromCamera`: checks `camera.WorldToViewportPoint` (`0 <= x <= 1`, `0 <= y <= 1`, `z > 0`).
    - `GridCellsNotVisibleByMainCamera`: samples walkable supported cells (with optional camera-visibility and `EntityLayers.Enemies` occupancy filtering) inside a grid or in an expanding buffer ring outside `GridPlayerChunk`. Exposes `FillRandomWalkableCellsOutsidePlayerChunk(..., List<Cell> cells, ...)` for caller-owned zero-allocation candidate buffers (wrapped by `GetRandomWalkableCellsOutsidePlayerChunk` and consumed by `EnemiesSpawner.CollectCandidates` / `EliteEnemySpawner`).
  - Debug helpers (`#if DEBUG`): `GridDebug` draws `Debug.DrawLine` cell borders (world grid at Y = 0, player chunk at Y = `0.2f`, blocked cells highlighted); `FlowFieldDebug` creates and reuses `TextMeshPro` cell labels under `_debugInfoHolder` for `CostField`, `IntegrationField`, and `FlowField` modes.
- Key interfaces:
  - `IGridManager` (colocated in GridManager.cs): exposes `DestinationCell`, `GridPlayerChunk`, and `WorldGrid`.
  - `IFlowFieldMovementController` (colocated in FlowFieldMovementController.cs): exposes `CalculateDesiredMovementDirection()`, `GetFlowDirection()`, `IsValidVoluntaryStep(Vector3 from, Vector3 to)`, `ResetAfterRelocation()`, and `MoveOnFlowFieldGrid(float movementSpeed)`.
- Centralized constants:
  - `GridConstants` (Assets/Scripts/Navigation/Constants/GridConstants.cs):
    - `DEFAULT_FIELD_COST = 1`
    - `OCCUPANCY_BUFFER_SIZE = 32`
    - `GROUND_PROBE_ORIGIN_HEIGHT = 1.5f`
    - `GROUND_PROBE_DISTANCE = 3.5f`
    - `ROOT_GROUND_CLEARANCE = 0.02f`
    - `MIN_SUPPORT_NORMAL_Y = 0.01f`
    - `INVALID_CHUNK_GRID_POS = (-1, -1)`
    - `#if DEBUG` internal constants: `PLAYER_CHUNK_DRAW_Y_OFFSET = 0.2f`, `DRAW_TIME_OFFSET = 0.02f`
  - `FlowFieldConstants` (Assets/Scripts/Navigation/Constants/FlowFieldConstants.cs):
    - `MAX_LOCAL_TRAVERSAL_STEPS = 64`
    - `IMPASSABLE_COST = 255`
    - `ROUGH_TERRAIN_COST = 3` (added to default cost `1`, yielding total cell `Cost = 4`)
    - `DEFAULT_FIELD_COST = 1`
    - `TERRAIN_COLLIDER_BUFFER_SIZE = 16`
    - `SEPARATION_COLLIDER_BUFFER_SIZE = 32`
    - `EDGES_OFFSET = 0.0f`
    - `QUERY_BOX_VERTICAL_HALF_EXTENT = 1.0f`
    - `DESTINATION_ARRIVAL_DISTANCE = 0.35f` / `DESTINATION_ARRIVAL_DISTANCE_SQR = 0.1225f`
    - `MIN_MOVEMENT_SPEED_THRESHOLD = 0.05f`
- Runtime flow:
  1. Initialization (`GridManager.Awake` and `OnEnable`):
     - `Awake` creates `WorldGrid`, allocates `_playerChunkCells`, wraps them in `GridPlayerChunk`, creates `FlowField`, and under `#if DEBUG` assigns `_flowFieldDebugConfiguration.Grid = WorldGrid` when configured.
     - OnEnable builds the initial WorldGrid terrain cost field and schedules StepPlayerChunkFlowField at the configured chunk cadence. Integration and direction fields are computed for the player chunk. OnDisable cancels invokes and clears DestinationCell.
  2. Chunk recentering and target prediction (`GridManager.StepPlayerChunkFlowField`):
     - Maps the player car's position to `cellClosestToPlayer` on `WorldGrid`, computes `minGridX`/`minGridY` clamped to `[0, Mathf.Max(0, WorldGrid.Width - chunkWidth)]` and `[0, Mathf.Max(0, WorldGrid.Height - chunkHeight)]`.
     - `ClearDepartingChunkCells` resets departing cells (`ChunkGridPos = (-1, -1)`, `BestCost = ushort.MaxValue`, `BestDirection = GridDirection.None`, nulls `_playerChunkCells[x, y]`), then writes shared `WorldGrid.Cells[worldX, worldY]` references into `_playerChunkCells` and updates `cell.ChunkGridPos` (nulling slots if chunk dimensions exceed `WorldGrid`).
     - Reads `_playerManager.CarController.GetMovementVelocity()`; when `speed > 0.1f`, leads the destination by `velocity.normalized * Mathf.Clamp(speed * _flowFieldTargetPredictionTime, 0f, _maxFlowFieldTargetOffset)` (defaults `0.25s`, `6f`).
     - StepPlayerChunkFlowField recomputes chunk cost, accepts the predicted target only if valid, walkable and in the chunk, and otherwise chooses the nearest walkable chunk cell by squared XZ distance, with traversal order breaking ties. It then builds the integration and direction fields.
  3. Flow-field generation (`FlowField`):
     - `CreateCostField(grid)`: resets terrain cost to 1 and keeps existing navigation blockers and checks `Physics.OverlapBoxNonAlloc` with half-extents `(CellSize * 0.49f, 1.0f, CellSize * 0.49f)` against `TerrainLayers.All` (`QueryTriggerInteraction.Ignore`), plus `GroundSupportQuery.TryGetSupportedPosition(cell.WorldPos, out _, out support)`. Sets `Cost = 255` (`+255`) if an `Impassable` collider overlaps, the 16-collider buffer saturates, or center ground support fails (void, steep slope, or embedded probe origin); otherwise adds `ROUGH_TERRAIN_COST` (`3`, yielding `Cost = 4`) if any overlapped collider or the support collider is on `TerrainLayers.Rough`.
     - `CreateIntegrationField(grid, destinationCell)`: aborts without mutating the grid if inputs are null, `destinationCell` does not belong to `grid`, or `destinationCell.Cost >= 255`. Otherwise resets `BestCost = ushort.MaxValue` across valid cells, sets `destinationCell.BestCost = 0` (preserving `Cost`), and runs SPFA-style queue relaxation over `GridDirection.CardinalDirections` whenever `neighbor.Cost + current.BestCost < neighbor.BestCost`.
     - `CreateFlowField(grid)`: for each walkable cell, checks `GridDirection.AllDirections` via `CanTraverse` and points `BestDirection` toward the neighbor with strictly lower `BestCost` (or `GridDirection.None` for blocked/destination/local-minimum/unreachable cells).
  4. Entity steering and separation (`FlowFieldMovementController`):
     - `FixedUpdate` calls `StepSeparation()`: `Physics.OverlapSphereNonAlloc` (`_separationRadius = 1.2f`, 32-collider buffer, `EntityLayers.Enemies`) excluding `_selfCollider`, summing normalized inverse-distance horizontal vectors (`away.normalized / distance`) averaged over hits and scaled by `_separationStrength` (`0.5f`).
     - `GetFlowDirection()` returns `Vector3.zero` if `WorldGrid` or `DestinationCell` is null or entity is outside `GroundSupportQuery.IsWithinWorldBounds`. Otherwise follows this hierarchy:
       1. On `DestinationCell`: aims directly toward `DestinationCell.WorldPos` in XZ if squared distance > `0.1225f` (`0.35f` radius), else `Vector3.zero`.
       2. Current chunk member with walkable cost and valid BestDirection: returns normalized horizontal `(BestDirection.x, 0, BestDirection.y)`.
       3. Missing or blocked direction fallback: checks traversable neighbors that belong to the current chunk for the lowest finite BestCost (`TryGetBorderNeighborDirection`), steering toward that neighbor's `WorldPos`.
       4. Unintegrated outer-grid fallback: picks the single `CanTraverse`-valid neighbor closest in XZ to `DestinationCell.WorldPos` (returns `Vector3.zero` if surrounded).
     - `CalculateDesiredMovementDirection()` returns `(gridDir + _separationVector).normalized` when `gridDir != Vector3.zero`, `_separationVector * 0.1f` when `gridDir == Vector3.zero` and separation is non-zero, or `Vector3.zero`.
     - `ExpParticle` moves directly via `MoveOnFlowFieldGrid(speed)`. `EnemyMovementController` uses `CalculateDesiredMovementDirection()`, applies enemy acceleration/multipliers, and validates grounded movement inside world bounds with `IsValidVoluntaryStep`, falling back to `GetFlowDirection()` or halting horizontally on invalid internal steps.
  5. Placement and spatial queries:
     - EnemiesSpawner and EliteEnemySpawner (via IStandardWavePlacement.CollectCandidates / FillRandomWalkableCellsOutsidePlayerChunk) ask for hidden candidates in clipped expanding rings outside the chunk for standard and elite waves. Each newly expanded ring is scanned once. A cell can contribute multiple free occupancy slots. Placement revalidates walkability, grid membership, exact support, and occupancy including pending swarm reservations. Swarms use inside-chunk queries and allow visible cells.
     - `EnemiesOutsidePlayerChunkTeleporter` checks corner-cell `GridPlayerChunk` XZ bounds (`Cells[0, 0]` and `Cells[Width - 1, Height - 1]` expanded by `CellSize * 0.5f`) and relocates eligible enemies to hidden supported chunk cells.
     - `MapInteractablesSpawner`, `EnemyDropHandler`, `GolemBoss` (`DeathVolume` recovery), `MortarTowerBoss`, `RailgunTowerBoss`, `GolemStatue`, and `CircularTelegraphIndicator` query `IGridManager.WorldGrid`, `WorldPosToCellConverter`, `CellStatusDescriber`, and `GroundSupportQuery`.

## Rules and Invariants

- Critical behavior rules:
  - Coordinate convention: grid `(x, y)` maps to world `(X, Z)` with cell centers at `(index * CellSize + 0.5f * CellSize, 0, ...)`.
  - Shared cell reference model: `GridPlayerChunk` holds references to `WorldGrid.Cells`, never copies. Cost, `BestCost`, `BestDirection`, and `ChunkGridPos` mutations affect the shared cell instances.
  - Walkability threshold: `CellStatusDescriber.IsWalkable` is true iff `cell.Cost < byte.MaxValue` (`255`).
  - Corner-cutting prevention: `CreateIntegrationField` expands strictly along cardinal neighbors; `CanTraverse` and `CreateFlowField` allow diagonal steps only when both adjacent cardinal cells exist and have `Cost < 255`.
  - Ground support probing (`GroundSupportQuery.TryGetSupportedPosition`): starts at `candidate.y + 1.5f`, rejects origins embedded inside `TerrainLayers.All` (`CheckSphere` radius `0.02f`, triggers ignored), raycasts `3.5f` down against `TerrainLayers.Walkable` (`Ground | RoughTerrain`, triggers ignored) requiring `normal.y > 0.01f`, and returns `hit.point.y + 0.02f`. Missing center support blocks the cell in `CreateCostField` even if floor overlaps elsewhere in the cell.
  - Bounds semantics: `GroundSupportQuery.IsWithinWorldBounds` checks half-open XZ bounds `[0, Width * CellSize) x [0, Height * CellSize)` without clamping; `WorldPosToCellConverter` always clamps positions into `[0, Width - 1] x [0, Height - 1]`.
  - Placement validation: `GridCellsNotVisibleByMainCamera.TryGetPlacement` revalidates walkability, optional camera visibility (`0 <= x <= 1`, `0 <= y <= 1`, `z > 0`), grid membership (`ContainsCell`), `GroundSupportQuery.TryGetSupportedPosition`, and `EntityLayers.Enemies` box occupancy (`(CellSize * 0.45f, 2f, CellSize * 0.45f)`, buffer `32`) before spawning or teleporting.
  - Chunk exclusion derives a half-open RectInt from the center cell and exact dimensions. It avoids excluding neighboring rows or columns for even dimensions.
  - Voluntary step validation: `IsValidVoluntaryStep` requires both endpoints inside world bounds, at most `MAX_LOCAL_TRAVERSAL_STEPS` (64) sub-steps of `CellSize * 0.25f`, and every sub-step cell pair passing `FlowField.CanTraverse`.
- Ordering or sequencing guarantees:
  - GridManager.Awake allocates grids before OnEnable computes world cost and schedules chunk recomputation. The world-grid delay field now controls debug drawing cadence.
  - StepPlayerChunkFlowField runs cost generation before destination selection, then integration and direction generation.
  - TowerBossBase owns one navigation blocker per registered footprint cell. Disable or destroy removes only that tower's blockers, while terrain cost recomputation preserves all active blockers. The Golem statue uses the terrain-cost path.
  - `EnemiesOutsidePlayerChunkTeleporter` and `EnemiesSpawner` call `ResetAfterRelocation()` after moving/spawning entities so stale `_separationVector` is cleared immediately.
- Constraints contributors must preserve:
  - Keep `IGridManager` and `IFlowFieldMovementController` accessed via Reflex DI (`DefaultGameplaySceneInstaller` and `GetComponent<IFlowFieldMovementController>`); never reintroduce singletons or `FindAnyObjectByType`.
  - Do not break shared `Cell` references between `WorldGrid` and `GridPlayerChunk`, `GridDirection` vector mappings, or `GridManagerEditor` serialized fields/foldout groupings.
  - Preserve `QueryTriggerInteraction.Ignore` on terrain and ground-support queries so trigger volumes (`DeathVolume`, pickup triggers) never mark cells impassable or walkable.
  - Do not alter cost constants, chunk update delays, or visibility margins without auditing spawners, teleporter, drops, EXP attraction, and boss footprints.

## Extension Points

- Safe extension areas:
  - Spatial queries: add pure static helpers over `Grid` and `Cell` under Assets/Scripts/Navigation/GridSystem/ (reusing `GroundSupportQuery`, `CellStatusDescriber`, and `WorldPosToCellConverter`).
  - Terrain layers / costs: extend `FlowField.CreateCostField` and `FlowFieldConstants` for new terrain masks, keeping `Cost < 255` semantics consistent.
  - Entity steering: extend `FlowFieldMovementController` or add an archetype config wrapper while preserving `IFlowFieldMovementController` behavior for `EnemyMovementController` and `ExpParticle`.
  - Debug modes: add visualization modes to `FlowFieldDebug.DisplayMode` or overlays in `GridDebug` under `#if DEBUG`.
  - Inspector tuning: extend `GridManagerEditor` when adding serialized fields to `GridManager`.
- Required dependencies and contracts:
  - `GridManager` requires `IPlayerManager` (`GameObject.transform.position` and `CarController.GetMovementVelocity()`) and scene binding in `DefaultGameplaySceneInstaller`.
  - `FlowFieldMovementController` requires `IGridManager` via Reflex and an optional `Collider` on the same GameObject for self-exclusion during separation.
- Testing implications:
  - Compile C# changes: `dotnet build CarSurvivors.Runtime.csproj -p:BuildProjectReferences=false`, `dotnet build CarSurvivors.Editor.csproj -p:BuildProjectReferences=false`, and `dotnet build CarSurvivors.Editor.Tests.csproj -p:BuildProjectReferences=false`.
  - Existing EditMode tests (run only on explicit user request or git-commit): Assets/Scripts/Editor/Tests/GridPrimitivesAndQueriesTests.cs, Assets/Scripts/Editor/Tests/GridCellsNotVisibleByMainCameraTests.cs, Assets/Scripts/Editor/Tests/GridManagerTests.cs, Assets/Scripts/Editor/Tests/FlowFieldTests.cs, and Assets/Scripts/Editor/Tests/FlowFieldMovementControllerTests.cs.
  - Run `check-optimalization` skill before increasing grid/chunk dimensions, enlarging `TERRAIN_COLLIDER_BUFFER_SIZE` / `OCCUPANCY_BUFFER_SIZE`, or reducing `_delayBetweenPlayerChunkGridUpdate`.
  - Manual Unity Editor Play Mode checks (unverified by source inspection alone):
    - Verify chunk alignment and destination fallback when driving to all four world borders/corners at high speed.
    - Verify off-camera enemy spawning and `EnemiesOutsidePlayerChunkTeleporter` placement across camera zoom levels and aspect ratios.
    - Verify `ExpParticle` homing and enemy crowd flow across rough terrain, impassable obstacles (including `MortarTowerBoss`, `RailgunTowerBoss` central arch, and `GolemStatue` before/after awakening), and unsupported ledges.

## Integration Notes

- Upstream dependencies:
  - `IPlayerManager` (`PlayerManager` and `ICarController.GetMovementVelocity()`) drives chunk centering and velocity target prediction.
  - `Camera` (passed to `GridCellsNotVisibleByMainCamera` and `CellCameraVisibilityChecker`) drives frustum culling.
  - `TerrainLayers` (`Impassable`, `Rough`, `Ground`, `Walkable`, `All`) and `EntityLayers.Enemies` (`Enemy | Boss`) drive physics queries.
  - `DefaultGameplaySceneInstaller` registers `GridManager` as `IGridManager`.
- Downstream consumers:
  - EnemyMovementController and ExpParticle consume IFlowFieldMovementController. When chasing a drone, EnemyMovementController chooses the pursuit direction directly and still validates grounded in-bounds steps using IGridManager.WorldGrid and IsValidVoluntaryStep. After knockback ends on grounded impassable cells, EnemyMovementController searches GridDirection.CardinalDirections up to 3 cells along WorldGrid using WorldPosToCellConverter and GroundSupportQuery.TryGetSupportedPosition to walk out cleanly without turning corners (see .agents/context/game-systems/enemies-system.md).
  - `EnemiesSpawner` queries `IGridManager.WorldGrid`, `GridPlayerChunk`, `GridCellsNotVisibleByMainCamera`, `CellStatusDescriber`, and `GroundSupportQuery`.
  - `EnemiesOutsidePlayerChunkTeleporter` reads `IGridManager.GridPlayerChunk` bounds and hidden walkable cells.
  - `EnemyDropHandler` queries `IGridManager.WorldGrid`, `WorldPosToCellConverter`, and `CellStatusDescriber`.
  - `MapInteractablesSpawner` queries `IGridManager.WorldGrid`, `GridPlayerChunk`, `WorldPosToCellConverter`, and `CellStatusDescriber`.
  - `MortarTowerBoss`, `RailgunTowerBoss`, `GolemStatue`, `GolemBoss`, and `CircularTelegraphIndicator` read `IGridManager.WorldGrid`, `WorldPosToCellConverter`, `GroundSupportQuery`, and `CellStatusDescriber`.
- Cross-system coupling risks:
  - Drone flight uses its own three-dimensional obstacle sweeps at hover altitude. An impassable grid cell can contain a low obstacle that the drone capsule clears. See .agents/context/game-systems/drone-skill-system.md.
  - Leaving `GridPlayerChunk` clears `ChunkGridPos` (`-1, -1`), `BestCost` (`ushort.MaxValue`), and `BestDirection` (`GridDirection.None`) on departing cells; consumers outside the chunk rely on `FlowFieldMovementController` border/local fallbacks or handle `GridDirection.None`.
  - `GridManager.UpdateFlowField` invokes `FlowField.CreateCostField` on every chunk update (`0.32s`), calling `cell.ResetCosts()` before re-querying `TerrainLayers.All` and `GroundSupportQuery`. Any obstacle marked impassable solely by mutating `cell.Cost = 255` (without an active `TerrainLayers.Impassable` collider or missing ground support) will be reset if covered by a chunk update.
  - `FlowFieldMovementController.StepSeparation` and `GridCellsNotVisibleByMainCamera` share `EntityLayers.Enemies`, so `Boss`-layer colliders also count toward enemy cell occupancy and separation repulsion.

## Known Risks and Open Questions

- Known limitations:
  - `FlowField.CreateCostField` uses a fixed 16-element `_terrainColliderBuffer` per cell; dense decorative `Ground` collider clusters saturate the buffer and conservatively mark the cell impassable.
  - `GridCellsNotVisibleByMainCamera` shuffling uses static `UnityEngine.Random`, requiring `UnityEngine.Random.InitState` in deterministic tests.
  - `WorldPosToCellConverter` clamps out-of-bounds world positions to edge cells instead of returning null.
  - Predicted or fallback `DestinationCell` near unsupported terrain can diverge from the player's physical position; crowd convergence and EXP homing near ledges require Play Mode verification.
  - `GridManager` inspector values in Assets/Scenes/RuinedBloodCity.unity and `FlowFieldMovementController` prefab separation values are editor-authored and not runtime-verified by source inspection alone.
- Open design questions:
  - Should `IGridManager` expose a read-only grid/cell view so downstream consumers cannot mutate shared `Cell` state accidentally?
  - Should `FlowField` be registered as an injected service (`IFlowFieldGenerator`), and should entity separation move to a centralized spatial hash to reduce per-entity `OverlapSphereNonAlloc` calls in `FixedUpdate`?
  - Should camera visibility helpers consume an injected camera provider instead of requiring `Camera` arguments?
- Suggested follow-up tasks:
  - Profile `Physics.OverlapSphereNonAlloc` separation overhead and `Physics.OverlapBoxNonAlloc` spawn occupancy checks during 300+ active enemy swarms.
  - Verify `GridManager` scene configuration and `FlowFieldMovementController` prefab tuning in Unity Editor Play Mode.
