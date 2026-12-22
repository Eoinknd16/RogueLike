using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Uniform grid on the XZ plane over the arena, rebuilt every tick with a counting sort. Only cells that
    /// hold something are touched, so the cost follows the number of creatures, not the size of the map.
    /// Gives cheap neighbour and radius queries with no allocations.
    /// </summary>
    public sealed class SpatialGrid
    {
        readonly float originX, originZ, invCell;
        readonly int[] cellStart, cellEnd;   // items of cell c are items[cellStart[c] .. cellEnd[c])
        readonly int[] used;   // cells with something in them
        int usedCount;
        readonly int[] items;
        readonly int[] itemCell;

        public int Width { get; }
        public int Height { get; }
        public float CellSize { get; }

        public SpatialGrid(float halfExtent, float cellSize, int capacity)
        {
            CellSize = cellSize;
            invCell = 1f / cellSize;
            originX = -halfExtent;
            originZ = -halfExtent;
            Width = Height = Mathf.Max(1, Mathf.CeilToInt(halfExtent * 2f * invCell));
            cellStart = new int[Width * Height];
            cellEnd = new int[Width * Height];
            used = new int[capacity];
            items = new int[capacity];
            itemCell = new int[capacity];
        }

        public int CellX(float x) => Mathf.Clamp((int)((x - originX) * invCell), 0, Width - 1);
        public int CellZ(float z) => Mathf.Clamp((int)((z - originZ) * invCell), 0, Height - 1);

        /// <summary>Range into Item() for the cell at (cx, cz).</summary>
        public void CellRange(int cx, int cz, out int start, out int end)
        {
            int c = cz * Width + cx;
            start = cellStart[c];
            end = cellEnd[c];
        }

        public int Item(int k) => items[k];

        /// <param name="ids">Ids to insert; positions[id] gives each one's position.</param>
        public void Build(Vector3[] positions, int[] ids, int count)
        {
            for (int u = 0; u < usedCount; u++) cellStart[used[u]] = cellEnd[used[u]] = 0;
            usedCount = 0;
            for (int k = 0; k < count; k++)
            {
                Vector3 p = positions[ids[k]];
                int c = CellZ(p.z) * Width + CellX(p.x);
                itemCell[k] = c;
                if (cellEnd[c]++ == 0) used[usedCount++] = c;   // counts first, turned into ranges below
            }
            int next = 0;
            for (int u = 0; u < usedCount; u++)
            {
                int c = used[u], held = cellEnd[c];
                cellStart[c] = cellEnd[c] = next;
                next += held;
            }
            for (int k = 0; k < count; k++)
                items[cellEnd[itemCell[k]]++] = ids[k];
        }
    }
}
