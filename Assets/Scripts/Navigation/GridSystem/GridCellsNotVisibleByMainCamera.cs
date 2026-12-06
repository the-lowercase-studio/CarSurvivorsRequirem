using System.Collections.Generic;
using UnityEngine;
using Assets.Scripts.LayerMasks;
using Assets.Scripts.Navigation.Constants;

namespace Assets.Scripts.Navigation.GridSystem
{
    public static class GridCellsNotVisibleByMainCamera
    {
        private static readonly Collider[] _occupancyBuffer = new Collider[GridConstants.OCCUPANCY_BUFFER_SIZE];

        public static bool TryGetPlacement(Cell cell, Grid grid, Camera camera, int maxEnemiesPerCell, out Vector3 position)
        {
            return TryGetPlacement(cell, grid, camera, maxEnemiesPerCell, requireHiddenFromCamera: true, out position);
        }

        public static bool TryGetPlacement(
            Cell cell,
            Grid grid,
            Camera camera,
            int maxEnemiesPerCell,
            bool requireHiddenFromCamera,
            out Vector3 position,
            int reservedEnemyCount = 0)
        {
            position = default;
            if (cell == null || !CellStatusDescriber.IsWalkable(cell)
                || (requireHiddenFromCamera && CellCameraVisibilityChecker.IsCellVisibleFromCamera(cell.WorldPos, camera))
                || !ContainsCell(grid, cell)
                || !GroundSupportQuery.TryGetSupportedPosition(cell.WorldPos, out position))
            {
                return false;
            }

            return maxEnemiesPerCell <= 0
                || (reservedEnemyCount < maxEnemiesPerCell
                    && GetEnemyCountOnCell(cell, grid.CellSize, maxEnemiesPerCell) < maxEnemiesPerCell - reservedEnemyCount);
        }

        public static bool ContainsCell(Grid grid, Cell cell)
        {
            Vector2Int index = cell.ChunkGridPos;
            if (index.x >= 0 && index.y >= 0 && index.x < grid.Width && index.y < grid.Height
                && grid.Cells[index.x, index.y] == cell)
            {
                return true;
            }
            index = cell.WorldGridPos;
            return index.x >= 0 && index.y >= 0 && index.x < grid.Width && index.y < grid.Height
                && grid.Cells[index.x, index.y] == cell;
        }

        private static int GetEnemyCountOnCell(Cell cell, float cellSize, int maxEnemiesPerCell)
        {
            if (maxEnemiesPerCell <= 0)
            {
                return 0;
            }

            int count = Physics.OverlapBoxNonAlloc(
                cell.WorldPos,
                new Vector3(cellSize * 0.45f, 2f, cellSize * 0.45f),
                _occupancyBuffer,
                Quaternion.identity,
                EntityLayers.Enemies
            );

            for (int i = 0; i < count; i++)
            {
                _occupancyBuffer[i] = null;
            }

            return count;
        }

        public static IEnumerable<Cell> GetRandomWalkableCells(
            Grid grid,
            Camera camera,
            int count,
            int maxEnemiesPerCell = -1,
            bool includeRemainingCandidates = false,
            bool requireHiddenFromCamera = true)
        {
            List<Cell> cells = new List<Cell>();
            FillWalkableCells(grid, camera, cells, maxEnemiesPerCell, requireHiddenFromCamera);
            Shuffle(cells);

            int resultCount = includeRemainingCandidates ? cells.Count : Mathf.Min(count, cells.Count);
            for (int i = 0; i < resultCount; i++)
            {
                yield return cells[i];
            }
        }

        public static IEnumerable<Cell> GetRandomWalkableCellsOutsidePlayerChunk(
            Grid worldGrid,
            Grid playerChunk,
            Camera camera,
            int count,
            int outerSpawnBufferCells,
            int maxEnemiesPerCell,
            bool includeRemainingCandidates = false,
            IReadOnlyDictionary<Cell, int> reservedEnemySlots = null)
        {
            List<Cell> cells = new List<Cell>();
            FillRandomWalkableCellsOutsidePlayerChunk(
                worldGrid, playerChunk, camera, count, outerSpawnBufferCells, maxEnemiesPerCell, cells, reservedEnemySlots);

            int resultCount = includeRemainingCandidates ? cells.Count : Mathf.Min(count, cells.Count);
            for (int i = 0; i < resultCount; i++)
            {
                yield return cells[i];
            }
        }

        public static void FillRandomWalkableCellsOutsidePlayerChunk(
            Grid worldGrid,
            Grid playerChunk,
            Camera camera,
            int count,
            int outerSpawnBufferCells,
            int maxEnemiesPerCell,
            List<Cell> cells,
            IReadOnlyDictionary<Cell, int> reservedEnemySlots = null)
        {
            cells.Clear();
            if (count <= 0 || worldGrid == null || worldGrid.Cells == null
                || worldGrid.Width <= 0 || worldGrid.Height <= 0
                || !TryGetPlayerChunkBounds(playerChunk, out RectInt chunkBounds))
            {
                return;
            }

            int maxBuffer = Mathf.Max(worldGrid.Width, worldGrid.Height);
            int currentBuffer = Mathf.Clamp(outerSpawnBufferCells, 0, maxBuffer);
            RectInt scannedBounds = chunkBounds;

            while (true)
            {
                RectInt outerBounds = GetWorldClippedBounds(worldGrid, chunkBounds, currentBuffer);
                AppendWalkableCellsOutsideBounds(worldGrid, camera, outerBounds, scannedBounds,
                    maxEnemiesPerCell, reservedEnemySlots, cells);
                if (cells.Count >= count || (outerBounds.width == worldGrid.Width && outerBounds.height == worldGrid.Height))
                {
                    break;
                }

                if (currentBuffer == maxBuffer)
                {
                    break;
                }

                scannedBounds = outerBounds;
                currentBuffer = Mathf.Min(currentBuffer + 4, maxBuffer);
            }

            Shuffle(cells);
        }

        public static void FillWalkableCells(
            Grid grid,
            Camera camera,
            List<Cell> results,
            int maxEnemiesPerCell = -1,
            bool requireHiddenFromCamera = true)
        {
            results.Clear();
            Cell[,] cells = grid.Cells;
            float cellSize = grid.CellSize;

            for (int x = 0; x < grid.Width; x++)
            {
                for (int y = 0; y < grid.Height; y++)
                {
                    Cell cell = cells[x, y];
                    if (IsCellCandidateForPlacement(cell, camera, requireHiddenFromCamera))
                    {
                        AddCellOccupancySlots(cell, cellSize, maxEnemiesPerCell, results);
                    }
                }
            }
        }

        private static bool IsCellCandidateForPlacement(Cell cell, Camera camera, bool requireHiddenFromCamera)
        {
            return cell != null
                && CellStatusDescriber.IsWalkable(cell)
                && (!requireHiddenFromCamera || !CellCameraVisibilityChecker.IsCellVisibleFromCamera(cell.WorldPos, camera))
                && GroundSupportQuery.TryGetSupportedPosition(cell.WorldPos, out _);
        }

        private static void AddCellOccupancySlots(
            Cell cell, float cellSize, int maxEnemiesPerCell, List<Cell> results, int reservedEnemyCount = 0)
        {
            int currentEnemies = GetEnemyCountOnCell(cell, cellSize, maxEnemiesPerCell) + reservedEnemyCount;
            int slots = maxEnemiesPerCell > 0 ? Mathf.Max(0, maxEnemiesPerCell - currentEnemies) : 1;
            for (int i = 0; i < slots; i++)
            {
                results.Add(cell);
            }
        }

        public static void FillWalkableCellsOutsidePlayerChunk(
            Grid worldGrid,
            Grid playerChunk,
            Camera camera,
            int outerSpawnBufferCells,
            int maxEnemiesPerCell,
            List<Cell> results)
        {
            results.Clear();
            if (!TryGetPlayerChunkBounds(playerChunk, out RectInt chunkBounds))
            {
                return;
            }

            int buffer = Mathf.Clamp(outerSpawnBufferCells, 0, Mathf.Max(worldGrid.Width, worldGrid.Height));
            RectInt outerBounds = GetWorldClippedBounds(worldGrid, chunkBounds, buffer);
            AppendWalkableCellsOutsideBounds(worldGrid, camera, outerBounds, chunkBounds, maxEnemiesPerCell, null, results);
        }

        private static bool TryGetPlayerChunkBounds(Grid playerChunk, out RectInt bounds)
        {
            bounds = default;
            if (playerChunk == null || playerChunk.Cells == null || playerChunk.Width <= 0 || playerChunk.Height <= 0)
            {
                return false;
            }

            Cell centerCell = playerChunk.Cells[playerChunk.Width / 2, playerChunk.Height / 2];
            if (centerCell == null)
            {
                return false;
            }

            bounds = new RectInt(
                centerCell.WorldGridPos.x - playerChunk.Width / 2,
                centerCell.WorldGridPos.y - playerChunk.Height / 2,
                playerChunk.Width,
                playerChunk.Height);
            return true;
        }

        private static RectInt GetWorldClippedBounds(Grid worldGrid, RectInt bounds, int buffer)
        {
            int minX = Mathf.Max(0, bounds.xMin - buffer);
            int maxX = Mathf.Min(worldGrid.Width, bounds.xMax + buffer);
            int minY = Mathf.Max(0, bounds.yMin - buffer);
            int maxY = Mathf.Min(worldGrid.Height, bounds.yMax + buffer);
            return new RectInt(minX, minY, maxX - minX, maxY - minY);
        }

        private static void AppendWalkableCellsOutsideBounds(
            Grid worldGrid,
            Camera camera,
            RectInt searchBounds,
            RectInt excludedBounds,
            int maxEnemiesPerCell,
            IReadOnlyDictionary<Cell, int> reservedEnemySlots,
            List<Cell> results)
        {
            for (int x = searchBounds.xMin; x < searchBounds.xMax; x++)
            {
                for (int y = searchBounds.yMin; y < searchBounds.yMax; y++)
                {
                    if (excludedBounds.Contains(new Vector2Int(x, y)))
                    {
                        continue;
                    }

                    Cell cell = worldGrid.Cells[x, y];
                    if (IsCellCandidateForPlacement(cell, camera, requireHiddenFromCamera: true))
                    {
                        int reserved = 0;
                        reservedEnemySlots?.TryGetValue(cell, out reserved);
                        AddCellOccupancySlots(cell, worldGrid.CellSize, maxEnemiesPerCell, results, reserved);
                    }
                }
            }
        }

        private static void Shuffle(List<Cell> cells)
        {
            for (int i = cells.Count - 1; i > 0; i--)
            {
                int randomIndex = UnityEngine.Random.Range(0, i + 1);
                (cells[i], cells[randomIndex]) = (cells[randomIndex], cells[i]);
            }
        }
    }
}
