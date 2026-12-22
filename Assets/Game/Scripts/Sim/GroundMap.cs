using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Where enemies can walk on a map: a grid of ground heights and walkable cells on the XZ plane.
    /// Enemies follow the height, can only step between cells whose heights are close (so they don't
    /// climb walls or cliffs), and slide along anything they can't enter. Only cells connected to the
    /// player's start are walkable, so nothing spawns on a mesa it can never leave.
    /// Plain C#: built from the physics scene by MapBuilder, or by hand in tests.
    /// </summary>
    public sealed class GroundMap
    {
        public float OriginX { get; }
        public float OriginZ { get; }
        public float CellSize { get; }
        public int Width { get; }
        public int Depth { get; }
        public float MaxStep { get; }

        readonly float[] heights;
        readonly bool[] walkable;
        readonly float invCell;

        /// <summary>Largest |x| or |z| the grid covers, for sizing grids centred on the origin.</summary>
        public float MaxExtent => Mathf.Max(Mathf.Max(Mathf.Abs(OriginX), Mathf.Abs(OriginX + Width * CellSize)),
                                            Mathf.Max(Mathf.Abs(OriginZ), Mathf.Abs(OriginZ + Depth * CellSize)));

        public int WalkableCount { get; private set; }

        /// <param name="heights">Ground height per cell, row by row along X (index = z * width + x).</param>
        /// <param name="walkable">Cells with walkable ground and room to stand. Copied, then trimmed to what connects to <paramref name="seed"/>.</param>
        /// <param name="seed">A point on the ground the walkable area must connect to, e.g. the player's start.</param>
        /// <param name="alsoFrom">Places cut off from there that should be walkable too, like rooms behind doors.</param>
        public GroundMap(float originX, float originZ, float cellSize, int width, int depth,
                         float[] heights, bool[] walkable, float maxStep, Vector3 seed, IReadOnlyList<Vector3> alsoFrom = null)
        {
            if (heights.Length != width * depth || walkable.Length != width * depth)
                throw new ArgumentException("Heights and walkable must have width * depth entries.");
            OriginX = originX; OriginZ = originZ; CellSize = cellSize;
            Width = width; Depth = depth; MaxStep = maxStep;
            invCell = 1f / cellSize;
            this.heights = heights;
            this.walkable = (bool[])walkable.Clone();
            KeepConnected(seed, alsoFrom);
        }

        /// <summary>True if cell (cx, cz) exists and enemies can stand in it.</summary>
        /// <summary>
        /// Stands something solid on the ground (a wall, a bench): the cells under the box stop being walkable
        /// up to <paramref name="top"/>, for creatures, bullets and sight. Call the result to take it away again.
        /// </summary>
        public Action Block(Vector3 center, float halfX, float halfZ, float top)
        {
            var before = new System.Collections.Generic.List<(int cell, float height, bool walk)>();
            for (int cz = CellZ(center.z - halfZ); cz <= CellZ(center.z + halfZ); cz++)
            for (int cx = CellX(center.x - halfX); cx <= CellX(center.x + halfX); cx++)
            {
                if (!Inside(cx, cz)) continue;
                int i = cz * Width + cx;
                before.Add((i, heights[i], walkable[i]));
                heights[i] = Mathf.Max(heights[i], top);
                walkable[i] = false;
            }
            return () =>
            {
                foreach (var (cell, height, walk) in before) { heights[cell] = height; walkable[cell] = walk; }
            };
        }

        public bool WalkableCell(int cx, int cz) => Inside(cx, cz) && walkable[cz * Width + cx];
        public float CellHeight(int cx, int cz) => heights[cz * Width + cx];

        public int CellX(float x) => (int)Mathf.Floor((x - OriginX) * invCell);
        public int CellZ(float z) => (int)Mathf.Floor((z - OriginZ) * invCell);
        bool Inside(int cx, int cz) => cx >= 0 && cz >= 0 && cx < Width && cz < Depth;

        public Vector3 CellCenter(int cx, int cz) =>
            new(OriginX + (cx + 0.5f) * CellSize, heights[cz * Width + cx], OriginZ + (cz + 0.5f) * CellSize);

        /// <summary>
        /// Line of sight between two points: false if any cell under the line rises above it (a rock,
        /// cliff, wall or hill). Off-map cells don't block.
        /// </summary>
        public bool LineClear(Vector3 a, Vector3 b)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            int steps = Mathf.CeilToInt(len / (CellSize * 0.5f));
            for (int i = 1; i < steps; i++)
            {
                float t = (float)i / steps;
                int cx = CellX(a.x + dx * t), cz = CellZ(a.z + dz * t);
                if (!Inside(cx, cz)) continue;
                if (heights[cz * Width + cx] > Mathf.Lerp(a.y, b.y, t)) return false;
            }
            return true;
        }

        /// <summary>A random walkable spot (a cell centre), or false after maxTries misses.</summary>
        public bool TryRandomWalkable(Func<float> random01, int maxTries, out Vector3 found)
        {
            for (int i = 0; i < maxTries; i++)
            {
                int cx = Mathf.Min(Width - 1, (int)(random01() * Width));
                int cz = Mathf.Min(Depth - 1, (int)(random01() * Depth));
                if (!walkable[cz * Width + cx]) continue;
                found = CellCenter(cx, cz);
                return true;
            }
            found = default;
            return false;
        }

        /// <summary>
        /// True if p is inside the ground or inside a rock, cliff or wall: an unwalkable cell counts as
        /// solid up to the top of whatever stands in it. Off the map is never solid.
        /// </summary>
        public bool Solid(Vector3 p)
        {
            int cx = CellX(p.x), cz = CellZ(p.z);
            if (!Inside(cx, cz)) return false;
            int i = cz * Width + cx;
            return walkable[i] ? p.y < Height(p) : p.y < heights[i];
        }

        public bool Walkable(Vector3 p)
        {
            int cx = CellX(p.x), cz = CellZ(p.z);
            return Inside(cx, cz) && walkable[cz * Width + cx];
        }

        /// <summary>
        /// Ground height under <paramref name="p"/>, blended between neighbouring walkable cells on the
        /// same level, so enemies glide over slopes instead of stepping cell by cell.
        /// </summary>
        public float Height(Vector3 p)
        {
            float fx = (p.x - OriginX) * invCell - 0.5f, fz = (p.z - OriginZ) * invCell - 0.5f;
            int x0 = (int)Mathf.Floor(fx), z0 = (int)Mathf.Floor(fz);
            float tx = fx - x0, tz = fz - z0;

            // Reference: the cell p is in.
            int rx = Mathf.Clamp(CellX(p.x), 0, Width - 1), rz = Mathf.Clamp(CellZ(p.z), 0, Depth - 1);
            float reference = heights[rz * Width + rx];

            float sum = 0f, weight = 0f;
            Add(x0, z0, (1f - tx) * (1f - tz));
            Add(x0 + 1, z0, tx * (1f - tz));
            Add(x0, z0 + 1, (1f - tx) * tz);
            Add(x0 + 1, z0 + 1, tx * tz);
            return weight > 1e-5f ? sum / weight : reference;

            void Add(int cx, int cz, float w)
            {
                if (!Inside(cx, cz)) return;
                int i = cz * Width + cx;
                if (!walkable[i] || Mathf.Abs(heights[i] - reference) > MaxStep) return;
                sum += heights[i] * w;
                weight += w;
            }
        }

        /// <summary>
        /// Moves from <paramref name="from"/> towards <paramref name="to"/> on the XZ plane without
        /// entering anything unwalkable: blocked moves slide along the edge on one axis, or stay put.
        /// Something already off the walkable area (knocked or pulled there) moves freely until it's back on.
        /// </summary>
        public Vector3 Move(Vector3 from, Vector3 to)
        {
            if (!Walkable(from)) return to;
            if (CanStep(from, to)) return to;
            var alongX = new Vector3(to.x, to.y, from.z);
            if (CanStep(from, alongX)) return alongX;
            var alongZ = new Vector3(from.x, to.y, to.z);
            if (CanStep(from, alongZ)) return alongZ;
            return new Vector3(from.x, to.y, from.z);
        }

        bool CanStep(Vector3 a, Vector3 b)
        {
            int bx = CellX(b.x), bz = CellZ(b.z);
            if (!Inside(bx, bz) || !walkable[bz * Width + bx]) return false;
            int ax = CellX(a.x), az = CellZ(a.z);
            if (ax == bx && az == bz) return true;
            return Mathf.Abs(heights[bz * Width + bx] - heights[az * Width + ax]) <= MaxStep;
        }

        /// <summary>Nearest walkable cell centre to <paramref name="p"/>, searching outwards ring by ring.</summary>
        public bool TryNearestWalkable(Vector3 p, int maxRings, out Vector3 found)
        {
            int cx = CellX(p.x), cz = CellZ(p.z);
            for (int r = 0; r <= maxRings; r++)
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                int x = cx + dx, z = cz + dz;
                if (Inside(x, z) && walkable[z * Width + x]) { found = CellCenter(x, z); return true; }
            }
            found = p;
            return false;
        }

        // Flood fill from the seed over steppable neighbours; everything it doesn't reach is unwalkable.
        void KeepConnected(Vector3 seed, IReadOnlyList<Vector3> alsoFrom)
        {
            var reached = new bool[walkable.Length];
            var queue = new Queue<int>();
            StartFrom(seed);
            if (alsoFrom != null) foreach (var s in alsoFrom) StartFrom(s);

            void StartFrom(Vector3 from)
            {
                int sx = Mathf.Clamp(CellX(from.x), 0, Width - 1), sz = Mathf.Clamp(CellZ(from.z), 0, Depth - 1);
                int start = -1;
                // It may sit on a prop; start from the nearest walkable cell.
                for (int r = 0; r <= 8 && start < 0; r++)
                for (int dz = -r; dz <= r && start < 0; dz++)
                for (int dx = -r; dx <= r && start < 0; dx++)
                {
                    int x = sx + dx, z = sz + dz;
                    if (Inside(x, z) && walkable[z * Width + x]) start = z * Width + x;
                }
                if (start >= 0 && !reached[start]) { reached[start] = true; queue.Enqueue(start); }
            }

            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % Width, z = i / Width;
                Visit(x + 1, z); Visit(x - 1, z); Visit(x, z + 1); Visit(x, z - 1);

                void Visit(int nx, int nz)
                {
                    if (!Inside(nx, nz)) return;
                    int n = nz * Width + nx;
                    if (reached[n] || !walkable[n] || Mathf.Abs(heights[n] - heights[i]) > MaxStep) return;
                    reached[n] = true;
                    queue.Enqueue(n);
                }
            }

            int count = 0;
            for (int i = 0; i < walkable.Length; i++)
            {
                walkable[i] = reached[i];
                if (reached[i]) count++;
            }
            WalkableCount = count;
        }
    }
}
