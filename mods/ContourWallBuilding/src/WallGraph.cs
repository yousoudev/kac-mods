using UnityEngine;

namespace ContourWallBuilding
{
    internal sealed class WallGraph : IWallGraph<Cell>
    {
        internal static bool IsBrush(Building b)
        {
            return b != null && (b.uniqueNameHash == World.castleblockHash ||
                                 b.uniqueNameHash == World.woodcastleblockHash);
        }

        private static Building Support(Cell cell)
        {
            if (cell == null) return null;
            for (int i = cell.OccupyingStructure.Count - 1; i >= 0; i--)
            {
                Building b = cell.OccupyingStructure[i];
                if (b.categoryHash == World.castleblockHash || b.categoryHash == World.gateHash)
                    return b;
            }
            return null;
        }

        public bool IsWall(Cell cell) { return Support(cell) != null; }

        internal static bool CanRaise(Cell cell, Building brush, int height)
        {
            // PlaceInternal replaces wooden layers when stone is selected.
            return Support(cell) != null && cell.CurrentStackHeight() == height &&
                !(brush.uniqueNameHash == World.castleblockHash &&
                  cell.StructureCompareUniqueNameAll(World.woodcastleblockHash));
        }

        public void Neighbors(Cell cell, Cell[] result)
        {
            World.inst.GetNeighborCells(cell, ref result);
            for (int i = 0; i < result.Length; i++)
                if (!Connected(cell, result[i])) result[i] = null;
        }

        internal static bool Connected(Cell from, Cell to)
        {
            if (to == null || Mathf.Abs(from.x - to.x) + Mathf.Abs(from.z - to.z) != 1)
                return false;
            bool alongX = from.x != to.x;
            return Joins(Support(from), alongX) && Joins(Support(to), alongX);
        }

        private static bool Joins(Building support, bool alongX)
        {
            if (support == null) return false;
            if (support.categoryHash != World.gateHash) return true;
            // Gate.UpdateNeighborBlocks uses local X for the wall and local Z
            // for traffic. Once a regular block tops the gate it joins all sides.
            Vector3 axis = support.transform.GetChild(0).right;
            return alongX == (Mathf.Abs(axis.x) > Mathf.Abs(axis.z));
        }
    }
}
