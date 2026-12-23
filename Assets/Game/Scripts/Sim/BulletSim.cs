using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Gun bullets as flat arrays. Each bullet hits the first enemy it overlaps, unless it's made to go through them.</summary>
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
        readonly int[] pierceLeft;
        readonly float[] pierceKeep;
        readonly bool[] pastArmour;
        readonly List<int>[] wentThrough;   // made when a slot first needs one
        /// <summary>Which way of drawing bullets this one's drawn. 0 is the player's own gun.</summary>
        public readonly int[] Look;
        readonly bool[] harmless;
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
        /// <summary>A friend's shot, which hurts nothing here, is over: where, and how it was drawn.</summary>
        public event System.Action<Vector3, int> Spent;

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
            pierceLeft = new int[capacity];
            pierceKeep = new float[capacity];
            pastArmour = new bool[capacity];
            wentThrough = new List<int>[capacity];
            Look = new int[capacity];
            harmless = new bool[capacity];
            pool = new SlotPool(capacity);
            arenaHalf = arenaHalfExtent;
        }

        /// <summary>The map's ground, or null for the flat arena at y = 0. Bullets that hit it stop.</summary>
        public GroundMap Ground { get; set; }

        public int Count => pool.Count;
        public int[] Live => pool.Live;

        /// <param name="isSecondary">Secondary bullets (spines) don't set off on-hit effects that make more bullets.</param>
        /// <param name="bounces">Ricochets: after a hit it flies on to the nearest other creature within <paramref name="bounceSearch"/> metres, this many times.</param>
        /// <param name="pierce">Goes through this many creatures before stopping in one, with <paramref name="pierceKeeps"/> of its damage left after each.</param>
        /// <param name="pastArmour">Armour doesn't soften it.</param>
        public void Fire(Vector3 from, Vector3 velocity, float dmg, float radius, float lifetime, bool isSecondary = false, int bounces = 0, float bounceSearch = 0f, float push = 0f,
            int pierce = 0, float pierceKeeps = 1f, bool pastArmour = false)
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
            pierceLeft[id] = pierce;
            pierceKeep[id] = pierceKeeps;
            this.pastArmour[id] = pastArmour;
            if (pierce > 0) wentThrough[id] ??= new List<int>(8);
            wentThrough[id]?.Clear();
            Look[id] = 0;
            harmless[id] = false;
        }

        /// <summary>A friend's shot: it flies and stops like any other, but it's on their machine that it hurts.</summary>
        public void FireForShow(Vector3 from, Vector3 velocity, float radius, float lifetime, int look)
        {
            int id = pool.Allocate();
            if (id < 0) return;
            (Position[id], Velocity[id], Radius[id], life[id]) = (from, velocity, radius, lifetime);
            (damage[id], push[id], bounceRange[id], pierceKeep[id]) = (0f, 0f, 0f, 1f);
            (bouncesLeft[id], pierceLeft[id], lastHit[id]) = (0, 0, -1);
            (secondary[id], pastArmour[id], harmless[id], Look[id]) = (true, false, true, look);
            wentThrough[id]?.Clear();
        }

        public void Clear() => pool.Clear();

        /// <summary>The damage bullet <paramref name="id"/> will deal.</summary>
        public float DamageOf(int id) => damage[id];

        // A fast bullet is moved in steps no longer than this, so it can't jump over a creature or a wall. Metres.
        const float LongestStep = 0.75f;

        public void Tick(float dt, HordeSim horde)
        {
            int[] live = pool.Live;
            // Backwards, so releasing the current bullet never skips one.
            for (int k = pool.Count - 1; k >= 0; k--)
            {
                int id = live[k];
                life[id] -= dt;
                int steps = Mathf.Max(1, Mathf.CeilToInt(Velocity[id].magnitude * dt / LongestStep));
                bool flying = true;
                for (int s = 0; s < steps && flying; s++) flying = Step(id, dt / steps, horde);
                if (flying && life[id] > 0f) continue;
                if (harmless[id]) Spent?.Invoke(Position[id], Look[id]);
                pool.Release(id);
            }
        }

        // Moves one bullet a little and hits what it touches. False when that's the end of it.
        bool Step(int id, float dt, HordeSim horde)
        {
            Vector3 p = Position[id] + Velocity[id] * dt;
            Position[id] = p;
            bool solid = Ground != null ? Ground.Solid(p) : p.y < 0f;
            if (solid) HitWall?.Invoke(p - Velocity[id] * dt);
            if (solid || Mathf.Abs(p.x) > arenaHalf || Mathf.Abs(p.z) > arenaHalf) return false;

            if (harmless[id]) return Touching(id, p, horde) < 0;
            while (Touching(id, p, horde) is var target && target >= 0)
            {
                horde.Damage(target, damage[id], byPlayer: true, pastArmour: pastArmour[id]);
                Hit?.Invoke(p, target, secondary[id]);
                if (push[id] > 0f && horde.IsAlive(target) && !horde.IsElder(target)) horde.Nudge(target, Velocity[id].normalized * push[id]);
                if (pierceLeft[id] > 0)
                {
                    pierceLeft[id]--;
                    damage[id] *= pierceKeep[id];
                    wentThrough[id].Add(target);
                    continue;
                }
                return bouncesLeft[id] > 0 && Ricochet(id, p, target, horde);
            }
            return true;
        }

        // A creature this bullet is in and hasn't already been through, or -1.
        int Touching(int id, Vector3 p, HordeSim horde)
        {
            horde.QueryRadius(p, Radius[id], hits);
            var through = wentThrough[id];
            foreach (int e in hits)
            {
                if (e == lastHit[id] || horde.Flying[e] || horde.CharmLeft[e] > 0f || horde.Burrow[e] >= 0.5f) continue;   // flies over thrown creatures, allies and burrowers
                if (through != null && through.Contains(e)) continue;
                // Vertical check too, so bullets pass over enemies they're clearly above.
                float r = Radius[id] + horde.Radius(e);
                if ((horde.Center(e) - p).sqrMagnitude <= r * r) return e;
            }
            return -1;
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
