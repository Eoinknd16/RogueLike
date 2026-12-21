using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Which way to walk to reach a target on a GroundMap, around cliffs and rocks. Finds the shortest
    /// walking distance to the target from every cell in a square window around it, then points each
    /// cell at its closest neighbour. Plain C#; rebuilt a few times a second as the target moves.
    /// </summary>
    public sealed class FlowField
    {
        const float Diagonal = 1.41421356f;
        static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] Dz = { 0, 0, 1, -1, 1, -1, 1, -1 };

        readonly GroundMap ground;
        readonly int size;          // window is size x size cells
        readonly int radius;
        readonly float[] dist;
        readonly Vector2[] flow;    // unit XZ direction per window cell, zero where unreached
        readonly int[] heap;
        readonly int[] heapPos;     // index in heap, or -1
        int heapCount;
        int baseX, baseZ;           // map cell of window (0, 0)

        public bool Valid { get; private set; }

        /// <param name="radiusMetres">How far from the target the field reaches. Beyond it, enemies walk straight.</param>
        public FlowField(GroundMap groundMap, float radiusMetres)
        {
            ground = groundMap;
            radius = Mathf.Max(2, Mathf.CeilToInt(radiusMetres / ground.CellSize));
            size = radius * 2 + 1;
            int n = size * size;
            dist = new float[n];
            flow = new Vector2[n];
            heap = new int[n];
            heapPos = new int[n];
        }

        /// <summary>Rebuilds the field towards <paramref name="target"/>. False if the target isn't near any walkable cell.</summary>
        public bool Build(Vector3 target)
        {
            Valid = false;
            int tx = ground.CellX(target.x), tz = ground.CellZ(target.z);
            if (!ground.WalkableCell(tx, tz))
            {
                // The target may be standing on a prop or mid-jump: start from the nearest walkable cell.
                if (!ground.TryNearestWalkable(target, 4, out var near)) return false;
                tx = ground.CellX(near.x);
                tz = ground.CellZ(near.z);
            }
            baseX = tx - radius;
            baseZ = tz - radius;

            for (int i = 0; i < dist.Length; i++) { dist[i] = float.PositiveInfinity; heapPos[i] = -1; flow[i] = Vector2.zero; }
            heapCount = 0;
            int start = radius * size + radius;
            dist[start] = 0f;
            Push(start);

            // Dijkstra over 8 neighbours. Diagonals only when both sides are open, so paths don't cut corners.
            while (heapCount > 0)
            {
                int i = Pop();
                int wx = i % size, wz = i / size;
                int cx = baseX + wx, cz = baseZ + wz;
                float h = ground.CellHeight(cx, cz);
                for (int d = 0; d < 8; d++)
                {
                    int nx = wx + Dx[d], nz = wz + Dz[d];
                    if (nx < 0 || nz < 0 || nx >= size || nz >= size) continue;
                    if (!Steppable(cx, cz, h, Dx[d], Dz[d])) continue;
                    if (d >= 4 && (!Steppable(cx, cz, h, Dx[d], 0) || !Steppable(cx, cz, h, 0, Dz[d]))) continue;
                    int ni = nz * size + nx;
                    float nd = dist[i] + (d >= 4 ? Diagonal : 1f);
                    if (nd >= dist[ni]) continue;
                    dist[ni] = nd;
                    // Walk from the neighbour back towards this cell.
                    flow[ni] = new Vector2(-Dx[d], -Dz[d]).normalized;
                    if (heapPos[ni] < 0) Push(ni); else Up(heapPos[ni]);
                }
            }

            Valid = true;
            return true;
        }

        bool Steppable(int cx, int cz, float h, int dx, int dz)
        {
            int nx = cx + dx, nz = cz + dz;
            return ground.WalkableCell(nx, nz) && Mathf.Abs(ground.CellHeight(nx, nz) - h) <= ground.MaxStep;
        }

        /// <summary>
        /// Walking direction (XZ, unit or zero) from <paramref name="p"/> towards the target, blended
        /// between neighbouring cells so turns are smooth. Zero when outside the field or unreachable.
        /// </summary>
        public Vector3 Direction(Vector3 p)
        {
            if (!Valid) return Vector3.zero;
            float fx = (p.x - ground.OriginX) / ground.CellSize - 0.5f - baseX;
            float fz = (p.z - ground.OriginZ) / ground.CellSize - 0.5f - baseZ;
            int x0 = Mathf.FloorToInt(fx), z0 = Mathf.FloorToInt(fz);
            float tx = fx - x0, tz = fz - z0;
            Vector2 v = Sample(x0, z0) * ((1f - tx) * (1f - tz)) + Sample(x0 + 1, z0) * (tx * (1f - tz))
                      + Sample(x0, z0 + 1) * ((1f - tx) * tz) + Sample(x0 + 1, z0 + 1) * (tx * tz);
            float m = v.magnitude;
            return m > 1e-3f ? new Vector3(v.x / m, 0f, v.y / m) : Vector3.zero;
        }

        /// <summary>Walking distance to the target in metres, or infinity outside the field.</summary>
        public float Distance(Vector3 p)
        {
            if (!Valid) return float.PositiveInfinity;
            int wx = ground.CellX(p.x) - baseX, wz = ground.CellZ(p.z) - baseZ;
            if (wx < 0 || wz < 0 || wx >= size || wz >= size) return float.PositiveInfinity;
            return dist[wz * size + wx] * ground.CellSize;
        }

        Vector2 Sample(int wx, int wz) =>
            wx < 0 || wz < 0 || wx >= size || wz >= size ? Vector2.zero : flow[wz * size + wx];

        // Binary min-heap on dist.
        void Push(int i) { heap[heapCount] = i; heapPos[i] = heapCount; Up(heapCount++); }

        int Pop()
        {
            int top = heap[0];
            heapPos[top] = -1;
            if (--heapCount > 0) { heap[0] = heap[heapCount]; heapPos[heap[0]] = 0; Down(0); }
            return top;
        }

        void Up(int k)
        {
            while (k > 0)
            {
                int parent = (k - 1) >> 1;
                if (dist[heap[parent]] <= dist[heap[k]]) break;
                Swap(k, parent);
                k = parent;
            }
        }

        void Down(int k)
        {
            while (true)
            {
                int l = k * 2 + 1, r = l + 1, m = k;
                if (l < heapCount && dist[heap[l]] < dist[heap[m]]) m = l;
                if (r < heapCount && dist[heap[r]] < dist[heap[m]]) m = r;
                if (m == k) return;
                Swap(k, m);
                k = m;
            }
        }

        void Swap(int a, int b)
        {
            (heap[a], heap[b]) = (heap[b], heap[a]);
            heapPos[heap[a]] = a;
            heapPos[heap[b]] = b;
        }
    }
}
