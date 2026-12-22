using UnityEngine;

namespace Roguelike
{
    /// <summary>Lightning: a jagged glowing line that keeps changing shape, throws off forks, thins out and vanishes. Purely visual.</summary>
    public sealed class BoltRenderer
    {
        const int MostPieces = 12, Forks = 2;

        readonly Vector3[] from, to;
        readonly float[] age;
        readonly SlotPool pool;
        readonly InstancedBatch batch;
        readonly float width, duration;
        float time;

        public BoltRenderer(int capacity, Color color, float boltWidth, float boltDuration, MaterialFactory mats)
        {
            from = new Vector3[capacity];
            to = new Vector3[capacity];
            age = new float[capacity];
            pool = new SlotPool(capacity);
            width = boltWidth;
            duration = boltDuration;
            batch = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Glow(color), capacity * (MostPieces + Forks * 3), castShadows: false);
        }

        public void Add(Vector3 a, Vector3 b)
        {
            int id = pool.Allocate();
            if (id < 0) return;
            from[id] = a;
            to[id] = b;
            age[id] = 0f;
        }

        public void Tick(float dt)
        {
            time += dt;
            int[] live = pool.Live;
            for (int k = pool.Count - 1; k >= 0; k--)
            {
                int id = live[k];
                age[id] += dt;
                if (age[id] >= duration) pool.Release(id);
            }
        }

        static float Noise(int seed, int i) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f + i * 78.233f) * 43758.547f, 1f) * 2f - 1f;

        void Piece(Vector3 a, Vector3 b, float w)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            // A bit long, so the pieces meet at the corners.
            if (len > 1e-3f) batch.Add(Matrix4x4.TRS(a + d * 0.5f, Quaternion.LookRotation(d / len), new Vector3(w, w, len * 1.25f)));
        }

        public void Render()
        {
            batch.Clear();
            int[] live = pool.Live;
            for (int k = 0; k < pool.Count; k++)
            {
                int id = live[k];
                Vector3 d = to[id] - from[id];
                float len = d.magnitude;
                if (len < 1e-3f) continue;
                Vector3 dir = d / len, side = Vector3.Cross(Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.right, dir).normalized, up = Vector3.Cross(dir, side);
                int pieces = Mathf.Clamp(Mathf.RoundToInt(len / 0.45f), 3, MostPieces), seed = id * 131 + Mathf.FloorToInt(time * 24f);
                float w = width * (1f - age[id] / duration), off = Mathf.Min(0.4f, len * 0.09f);
                Vector3 last = from[id];
                for (int i = 1; i <= pieces; i++)
                {
                    float t = i / (float)pieces;
                    Vector3 at = from[id] + d * t;
                    if (i < pieces) at += side * (Noise(seed, i) * off) + up * (Noise(seed, i + 40) * off);
                    Piece(last, at, w * Mathf.Lerp(1f, 0.7f, t));
                    if (i < pieces && i % Mathf.Max(2, pieces / (Forks + 1)) == 0 && i / Mathf.Max(2, pieces / (Forks + 1)) <= Forks)
                    {
                        // A fork that goes nowhere.
                        Vector3 b = at, step = (dir + side * Noise(seed, i + 80) + up * Noise(seed, i + 90)) * Mathf.Min(0.4f, len * 0.08f);
                        for (int f = 0; f < 3; f++)
                        {
                            Vector3 next = b + step + (side * Noise(seed, i * 7 + f + 100) + up * Noise(seed, i * 7 + f + 120)) * (off * 0.5f);
                            Piece(b, next, w * (0.5f - 0.13f * f));
                            b = next;
                        }
                    }
                    last = at;
                }
            }
            batch.Draw();
        }
    }
}
