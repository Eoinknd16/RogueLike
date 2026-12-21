using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Uniform grid on the XZ plane over the arena, rebuilt every tick with a counting sort.
    /// Gives cheap neighbour and radius queries with no allocations.
    /// </summary>
    public sealed class SpatialGrid
    {
        readonly float originX, originZ, invCell;
        readonly int[] cellStart;   // W*H + 1 entries; items of cell c are items[cellStart[c] .. cellStart[c+1])
        readonly int[] cellCursor;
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
            cellStart = new int[Width * Height + 1];
            cellCursor = new int[Width * Height];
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
            end = cellStart[c + 1];
        }

        public int Item(int k) => items[k];

        /// <param name="ids">Ids to insert; positions[id] gives each one's position.</param>
        public void Build(Vector3[] positions, int[] ids, int count)
        {
            Array.Clear(cellStart, 0, cellStart.Length);
            for (int k = 0; k < count; k++)
            {
                Vector3 p = positions[ids[k]];
                int c = CellZ(p.z) * Width + CellX(p.x);
                itemCell[k] = c;
                cellStart[c + 1]++;
            }
            for (int c = 0; c < Width * Height; c++)
            {
                cellStart[c + 1] += cellStart[c];
                cellCursor[c] = cellStart[c];
            }
            for (int k = 0; k < count; k++)
                items[cellCursor[itemCell[k]]++] = ids[k];
        }
    }
}
