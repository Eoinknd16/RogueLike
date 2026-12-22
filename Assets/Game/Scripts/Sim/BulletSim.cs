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
        readonly int[] bouncesLeft, lastHit;
        readonly float[] bounceRange, push;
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
            bouncesLeft = new int[capacity];
            lastHit = new int[capacity];
            bounceRange = new float[capacity];
            push = new float[capacity];
            pool = new SlotPool(capacity);
            arenaHalf = arenaHalfExtent;
        }

        /// <summary>The map's ground, or null for the flat arena at y = 0. Bullets that hit it stop.</summary>
        public GroundMap Ground { get; set; }

        public int Count => pool.Count;
        public int[] Live => pool.Live;

        /// <param name="isSecondary">Secondary bullets (spines) don't set off on-hit effects that make more bullets.</param>
        /// <param name="bounces">Ricochets: after a hit it flies on to the nearest other creature within <paramref name="bounceSearch"/> metres, this many times.</param>
        public void Fire(Vector3 from, Vector3 velocity, float dmg, float radius, float lifetime, bool isSecondary = false, int bounces = 0, float bounceSearch = 0f, float push = 0f)
        {
            int id = pool.Allocate();
            if (id < 0) return;
            Position[id] = from;
            Velocity[id] = velocity;
            Radius[id] = radius;
            damage[id] = dmg;
            life[id] = lifetime;
            secondary[id] = isSecondary;
            bouncesLeft[id] = bounces;
            bounceRange[id] = bounceSearch;
            this.push[id] = push;
            lastHit[id] = -1;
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
                    if (e == lastHit[id] || horde.Flying[e] || horde.CharmLeft[e] > 0f || horde.Burrow[e] >= 0.5f) continue;   // flies over thrown creatures, allies and burrowers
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
                Hit?.Invoke(p, target, secondary[id]);
                if (push[id] > 0f && horde.IsAlive(target) && !horde.IsElder(target)) horde.Nudge(target, Velocity[id].normalized * push[id]);
                if (bouncesLeft[id] > 0 && Ricochet(id, p, target, horde)) continue;
                pool.Release(id);
            }
        }

        // Sends a bullet on from the creature it just hit to the nearest other one. False if there's none in range.
        bool Ricochet(int id, Vector3 at, int hit, HordeSim horde)
        {
            horde.QueryRadius(at, bounceRange[id], hits);
            int best = -1;
            float bestSq = float.MaxValue;
            foreach (int e in hits)
            {
                if (e == hit || !horde.Hostile(e)) continue;
                float sq = (horde.Center(e) - at).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = e; }
            }
            if (best < 0) return false;
            float speed = Velocity[id].magnitude;
            Velocity[id] = (horde.Center(best) - at).normalized * speed;
            lastHit[id] = hit;
            bouncesLeft[id]--;
            return true;
        }
    }
}
