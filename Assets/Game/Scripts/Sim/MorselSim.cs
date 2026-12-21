using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Meat dropped by kills. Morsels pop out of the body, land, and rot after a while. Any within reach
    /// of the gun's mouth are sucked in and eaten. Plain C#, no visuals.
    /// </summary>
    public sealed class MorselSim
    {
        public readonly Vector3[] Position;
        public readonly Vector3[] Velocity;
        public readonly int[] Family;
        /// <summary>How many eaten counts the morsel is worth (1 for a normal kill).</summary>
        public readonly int[] Worth;
        /// <summary>Whole mutation levels the morsel grants (an elder's), on top of its worth.</summary>
        public readonly int[] Levels;
        public readonly float[] Life;
        public readonly bool[] Slurping;

        readonly EatingConfig cfg;
        readonly SlotPool pool;
        readonly float[] born;
        float time;

        /// <summary>family, worth, levels granted, where it was eaten</summary>
        public event Action<int, int, int, Vector3> Eaten;

        public GroundMap Ground { get; set; }
        public int Count => pool.Count;
        public int[] Live => pool.Live;
        public EatingConfig Config => cfg;

        public MorselSim(EatingConfig config)
        {
            cfg = config;
            int n = cfg.capacity;
            Position = new Vector3[n];
            Velocity = new Vector3[n];
            Family = new int[n];
            Worth = new int[n];
            Levels = new int[n];
            Life = new float[n];
            Slurping = new bool[n];
            born = new float[n];
            pool = new SlotPool(n);
        }

        public float Size(int id) => cfg.size + cfg.sizePerWorth * (Worth[id] - 1) + cfg.sizePerLevel * Levels[id];

        /// <param name="random01">For the throw direction. Pass the horde's seeded random so runs replay.</param>
        /// <param name="levels">Whole mutation levels it grants when eaten (an elder's morsel).</param>
        public int Drop(int family, Vector3 at, int worth, Func<float> random01, int levels = 0)
        {
            int id = pool.Allocate();
            if (id < 0)
            {
                // Full: the oldest morsel rots early to make room.
                int oldest = -1; float first = float.MaxValue;
                for (int k = 0; k < pool.Count; k++)
                {
                    int m = pool.Live[k];
                    if (born[m] < first) { first = born[m]; oldest = m; }
                }
                if (oldest < 0) return -1;
                pool.Release(oldest);
                id = pool.Allocate();
            }
            float a = random01() * Mathf.PI * 2f;
            Position[id] = at;
            Velocity[id] = new Vector3(Mathf.Cos(a) * cfg.popSpeed * 0.35f, cfg.popSpeed, Mathf.Sin(a) * cfg.popSpeed * 0.35f);
            Family[id] = family;
            Worth[id] = Mathf.Max(1, worth);
            Levels[id] = Mathf.Max(0, levels);
            Life[id] = levels > 0 ? cfg.elderLifetime : cfg.lifetime;
            Slurping[id] = false;
            born[id] = time;
            return id;
        }

        /// <param name="mouth">The gun's mouth. Morsels within reach of it are sucked in.</param>
        /// <param name="reach">Slurp radius this tick, metres.</param>
        public void Tick(float dt, Vector3 mouth, float reach)
        {
            time += dt;
            float reachSq = reach * reach;
            int[] live = pool.Live;
            for (int k = pool.Count - 1; k >= 0; k--)
            {
                int id = live[k];
                Vector3 p = Position[id];
                Vector3 toMouth = mouth - p;

                if (!Slurping[id] && toMouth.sqrMagnitude <= reachSq)
                {
                    Slurping[id] = true;
                    Velocity[id] = toMouth.normalized * cfg.slurpSpeed;
                }

                if (Slurping[id])
                {
                    float dist = toMouth.magnitude;
                    if (dist <= cfg.eatDistance)
                    {
                        int fam = Family[id], worth = Worth[id], levels = Levels[id];
                        pool.Release(id);
                        Eaten?.Invoke(fam, worth, levels, mouth);
                        continue;
                    }
                    // Homes in on the mouth, speeding up, so it can't orbit.
                    float speed = Velocity[id].magnitude + cfg.slurpAcceleration * dt;
                    Velocity[id] = toMouth / dist * speed;
                    float step = speed * dt;
                    Position[id] = step >= dist ? mouth : p + Velocity[id] * dt;
                    continue;
                }

                Life[id] -= dt;
                if (Life[id] <= 0f)
                {
                    pool.Release(id);
                    continue;
                }

                // Falls and lands on the ground, sliding to a stop.
                Vector3 v = Velocity[id];
                v.y -= cfg.gravity * dt;
                p += v * dt;
                float floor = (Ground != null ? Ground.Height(p) : 0f) + Size(id) * 0.5f;
                if (p.y <= floor)
                {
                    p.y = floor;
                    v = new Vector3(v.x * 0.5f, 0f, v.z * 0.5f);
                    if (v.sqrMagnitude < 0.01f) v = Vector3.zero;
                }
                Position[id] = p;
                Velocity[id] = v;
            }
        }

        public void Clear() => pool.Clear();
    }
}
