using Assets.Scripts.Navigation.Constants;
using UnityEngine;

namespace Assets.Scripts.Navigation.GridSystem
{
    public class Cell
    {
        private byte _terrainCost = GridConstants.DEFAULT_FIELD_COST;
        private int _navigationBlockers;

        public Vector3 WorldPos { get; private set; }
        public Vector2Int WorldGridPos { get; private set; }
        public Vector2Int ChunkGridPos { get; set; }
        public byte Cost
        {
            get { return _navigationBlockers > 0 ? (byte)FlowFieldConstants.IMPASSABLE_COST : _terrainCost; }
            set { _terrainCost = value; }
        }
        public ushort BestCost { get; set; }
        public GridDirection BestDirection { get; set; } = GridDirection.None;

        public Cell(Vector3 worldPos, Vector2Int gridPos, Vector2Int chunkGridPos)
        {
            WorldPos = worldPos;
            WorldGridPos = gridPos;
            ChunkGridPos = chunkGridPos;
            BestCost = ushort.MaxValue;
            BestDirection = GridDirection.None;
        }

        public void IncreaseCost(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            if (amount < byte.MaxValue - _terrainCost)
            {
                _terrainCost += (byte)amount;
            }
            else
            {
                _terrainCost = byte.MaxValue;
            }
        }

        public void ResetCosts()
        {
            _terrainCost = GridConstants.DEFAULT_FIELD_COST;
            BestCost = ushort.MaxValue;
            BestDirection = GridDirection.None;
        }

        internal void AddNavigationBlocker()
        {
            _navigationBlockers++;
            BestCost = ushort.MaxValue;
            BestDirection = GridDirection.None;
        }

        internal void RemoveNavigationBlocker()
        {
            _navigationBlockers--;
        }
    }
}
