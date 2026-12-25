using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What the bar at the top says about one of the big ones.</summary>
    public struct FoeBar
    {
        public string name, hint;
        public float health01, notchAt;
        /// <summary>It's past the notch, and it's open: hit it now.</summary>
        public bool passed, open;
        public Color color;
    }

    /// <summary>
    /// One of the big ones, alone or with friends. Everybody's machine runs the whole fight, so it looks right and
    /// dodging's fair however far off the host is: each says only whether its own player was hit. What comes next, who
    /// it's after, and whether it wakes, gives up or dies, are the host's to say, and the rest follow.
    /// </summary>
    public abstract class Fight : SharedSim
    {
        protected readonly HordeSim horde;
        protected readonly Dice rng;
        protected readonly Vector3 home;
        readonly int family;
        readonly float scale, health, leaveRange;

        [Body] protected int id = -1;
        [Own] int generation;
        [Own] PlayerTarget me;
        [Own] bool meAlive;
        float max, awayFor;

        /// <summary>Seconds into the current move, and 0 to 1 through it.</summary>
        public float MoveTime { get; private set; }
        protected float Length { get; private set; }
        public float T => Length > 0f ? Mathf.Clamp01(MoveTime / Length) : 1f;
        /// <summary>Seconds left of the move.</summary>
        public override float Left => Mathf.Max(0f, Length - MoveTime);
        public Vector3 Position { get; protected set; }
        public Vector3 Facing { get; protected set; } = Vector3.forward;
        public float Radius { get; }
        public bool Alive => id >= 0 && horde.IsAlive(id) && horde.Generation[id] == generation;
        public float Health01 => Alive ? Mathf.Clamp01(horde.Health[id] / max) : 0f;
        public bool Fighting => Alive && !Resting;
        /// <summary>It's on, and the player here is there for it.</summary>
        public bool Joined => Fighting && Flat(me.position - home) < leaveRange * 1.2f;
        public float HitFlash => Alive ? horde.HitFlash[id] : 0f;
        public readonly List<GroundWarning> Warnings = new();

        protected override bool Following => horde.Visiting;
        /// <summary>The player at this machine: the only one who can be hurt here.</summary>
        protected ref readonly PlayerTarget Me => ref me;
        protected bool MeAlive => meAlive;
        /// <summary>It's after the player at this machine.</summary>
        protected bool AfterMe => prey == horde.MySlot;
        /// <summary>The number of whoever it's after.</summary>
        protected int Prey => prey;
        /// <summary>Hurt since it was last whole.</summary>
        protected bool Hurt => horde.Health[id] < max - 0.01f;

        public override Vector3 Middle => home;
        public override bool Busy => Fighting;
        protected override Vector3 Spot { get => Position; set => Position = value; }
        protected override float Again(float dt) => Step(dt);

        protected Fight(HordeSim hordeSim, int familyIndex, float radius, float size, float wholeHealth, float leaves, Vector3 middle, int seed)
        {
            horde = hordeSim;
            family = familyIndex;
            (scale, health, leaveRange) = (size, wholeHealth, leaves);
            max = wholeHealth;
            Radius = radius;
            rng = new Dice(seed);
            home = Ground(middle);
        }

        /// <summary>There's more of it the more people there are.</summary>
        protected virtual bool Grows => true;

        /// <summary>How it's doing, for the bar at the top. Null: it has one of its own, or there's nothing to say.</summary>
        public virtual FoeBar? Bar => null;

        /// <summary>It hasn't noticed anybody.</summary>
        protected abstract bool Resting { get; }
        /// <summary>One step of the fight. Gives the damage done to the player here.</summary>
        protected abstract float Step(float dt);

        /// <summary>One step. Returns the damage it did to the player, which is also in the horde's list of hits.</summary>
        public float Tick(float dt, in PlayerTarget player, bool playerAlive)
        {
            (me, meAlive) = (player, playerAlive);
            float owed = Hear(dt);
            // Somebody's come to help. It never gets easier because one of them's down.
            if (!Following && Fighting && Grows && health * horde.Tougher > max + 0.5f) Rouse();
            return owed + Step(dt);
        }

        protected Vector3 Ground(Vector3 p)
        {
            p.y = horde.Ground != null ? horde.Ground.Height(p) : 0f;
            return p;
        }

        /// <summary>Time goes by in this move.</summary>
        protected void Pass(float dt) => MoveTime += dt;

        /// <summary>Another move, for this long.</summary>
        protected void Next(float seconds)
        {
            Next(T >= 1f);
            (MoveTime, Length) = (0f, seconds);
        }

        // ---------- who it's after ----------

        /// <summary>Where whoever it's after is. False if there's nobody left to be after.</summary>
        protected bool Seek(out PlayerTarget target)
        {
            if (horde.Someone(prey, me, meAlive, out target)) return true;
            int other = Following ? -1 : horde.Whoever(Position, me, meAlive, out target);
            if (other >= 0) { prey = other; return true; }
            target = me;
            return false;
        }

        /// <summary>Goes for whoever's nearest, or now and then somebody else who's here.</summary>
        protected void Pick()
        {
            if (horde.Quarries.Count == 0) { prey = horde.MySlot; return; }
            int near = -1, others = 0;
            float best = float.MaxValue;
            void Weigh(int slot, Vector3 at)
            {
                if (Flat(at - home) > leaveRange) return;
                others++;
                float far = Flat(at - Position);
                if (far < best) (best, near) = (far, slot);
            }
            if (meAlive) Weigh(horde.MySlot, me.position);
            foreach (var q in horde.Quarries) Weigh(q.slot, q.target.position);
            if (near < 0) return;
            prey = near;
            if (others < 2 || rng.NextDouble() >= horde.Strays) return;
            int skip = rng.Next(others - 1);
            if (meAlive && near != horde.MySlot && Flat(me.position - home) <= leaveRange && skip-- == 0) { prey = horde.MySlot; return; }
            foreach (var q in horde.Quarries)
                if (q.slot != near && Flat(q.target.position - home) <= leaveRange && skip-- == 0) { prey = q.slot; return; }
        }

        /// <summary>Whether anybody at all is this near it.</summary>
        protected bool Anybody(float within)
        {
            if (meAlive && Flat(me.position - Position) <= within) return true;
            foreach (var q in horde.Quarries) if (Flat(q.target.position - Position) <= within) return true;
            return false;
        }

        /// <summary>Everybody's been gone this long, so it's over.</summary>
        protected bool Deserted(float dt, float seconds)
        {
            if (Following) return false;
            bool here = meAlive && Flat(me.position - home) <= leaveRange;
            foreach (var q in horde.Quarries) here |= Flat(q.target.position - home) <= leaveRange;
            awayFor = here ? 0f : awayFor + dt;
            if (awayFor <= seconds) return false;
            awayFor = 0f;
            return true;
        }

        // ---------- its body ----------

        /// <summary>Whose body its is, by its place in the list of families.</summary>
        protected int Family => family;

        /// <summary>Somebody else altogether, with a body of their own.</summary>
        protected void Reborn(float size, float whole)
        {
            max = whole;
            if (Alive) { horde.Health[id] = horde.SpawnHealth[id] = max; return; }
            id = horde.SpawnDriven(family, Position, size, max);
            generation = id >= 0 ? horde.Generation[id] : 0;
        }

        /// <summary>Whole again, with a body if it hasn't one.</summary>
        protected virtual void Restore()
        {
            max = health;
            if (Alive) { horde.Health[id] = horde.SpawnHealth[id] = max; return; }
            id = horde.SpawnDriven(family, home, scale, max);
            generation = id >= 0 ? horde.Generation[id] : 0;
        }

        /// <summary>It's noticed them. The more there are, the more of it there is.</summary>
        protected void Rouse()
        {
            float share = Health01;
            max = health * horde.Tougher;
            horde.SpawnHealth[id] = max;
            horde.Health[id] = max * share;
        }

        // ---------- following the host ----------

        protected override void Heal(IReadOnlyList<float> shares)
        {
            float share = shares.Count > 0 ? shares[0] : -1f;
            if (share >= 0f && !Alive) Restore();
            if (!Alive || share < 0f) return;
            horde.SpawnHealth[id] = max;
            horde.HeardHealth(id, Mathf.Max(0.001f, share) * max);
        }

        /// <summary>It's gone, and nobody killed it: its body goes with it.</summary>
        public void Leave() { if (Alive) horde.Release(id); }

        /// <summary>The host says it's dead.</summary>
        protected void Drop() { if (Alive) horde.Kill(id, byPlayer: true); }
    }
}
