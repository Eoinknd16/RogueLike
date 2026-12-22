using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Gun bullets as flat arrays. Each bullet hits the first enemy it overlaps.</summary>
    public sealed class BulletSim
    {
        public readonly Vector3[] Position;
        public readonly Vector3[] Velocity;
        public readonly float[] Radius;
        readonly float[] damage;
        readonly float[] life;
        readonly bool[] secondary;
        readonly SlotPool pool;
        readonly float arenaHalf;
        readonly List<int> hits = new();

        /// <summary>
        /// Impact position, enemy id hit, and whether the bullet was secondary (a spine from another hit).
        /// Raised after the damage is applied, so the enemy may already be dead.
        /// </summary>
        public event System.Action<Vector3, int, bool> Hit;
        /// <summary>A bullet hit the ground or a rock, cliff or wall here (just before it went in).</summary>
        public event System.Action<Vector3> HitWall;

        public BulletSim(int capacity, float arenaHalfExtent)
        {
            Position = new Vector3[capacity];
            Velocity = new Vector3[capacity];
            Radius = new float[capacity];
            damage = new float[capacity];
            life = new float[capacity];
            secondary = new bool[capacity];
            pool = new SlotPool(capacity);
            arenaHalf = arenaHalfExtent;
        }

        /// <summary>The map's ground, or null for the flat arena at y = 0. Bullets that hit it stop.</summary>
        public GroundMap Ground { get; set; }

        public int Count => pool.Count;
        public int[] Live => pool.Live;

        /// <param name="isSecondary">Secondary bullets (spines) don't set off on-hit effects that make more bullets.</param>
        public void Fire(Vector3 from, Vector3 velocity, float dmg, float radius, float lifetime, bool isSecondary = false)
        {
            int id = pool.Allocate();
            if (id < 0) return;
            Position[id] = from;
            Velocity[id] = velocity;
            Radius[id] = radius;
            damage[id] = dmg;
            life[id] = lifetime;
            secondary[id] = isSecondary;
        }

        public void Clear() => pool.Clear();

        /// <summary>The damage bullet <paramref name="id"/> will deal.</summary>
        public float DamageOf(int id) => damage[id];

        public void Tick(float dt, HordeSim horde)
        {
            int[] live = pool.Live;
            // Backwards, so releasing the current bullet never skips one.
            for (int k = pool.Count - 1; k >= 0; k--)
            {
                int id = live[k];
                Vector3 p = Position[id] + Velocity[id] * dt;
                Position[id] = p;
                life[id] -= dt;

                bool solid = Ground != null ? Ground.Solid(p) : p.y < 0f;
                if (solid) HitWall?.Invoke(Position[id] - Velocity[id] * dt);
                if (life[id] <= 0f || solid || Mathf.Abs(p.x) > arenaHalf || Mathf.Abs(p.z) > arenaHalf)
                {
                    pool.Release(id);
                    continue;
                }

                horde.QueryRadius(p, Radius[id], hits);
                int target = -1;
                foreach (int e in hits)
                {
                    if (horde.Flying[e] || horde.CharmLeft[e] > 0f) continue;   // flies over thrown creatures and allies
                    // Vertical check too, so bullets pass over enemies they're clearly above.
                    float r = Radius[id] + horde.Radius(e);
                    if ((horde.Center(e) - p).sqrMagnitude <= r * r)
                    {
                        target = e;
                        break;
                    }
                }
                if (target < 0) continue;

                horde.Damage(target, damage[id], byPlayer: true);
                pool.Release(id);
                Hit?.Invoke(p, target, secondary[id]);
            }
        }
    }
}
