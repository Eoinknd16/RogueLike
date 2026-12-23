using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// One of the big ones, alone or with friends. Everybody's machine runs the whole fight, so it looks right and
    /// dodging's fair however far off the host is: each says only whether its own player was hit. What comes next, who
    /// it's after, and whether it wakes, gives up or dies, are the host's to say, and the rest follow.
    /// </summary>
    public abstract class Fight : IShared
    {
        // Further behind the host than this isn't behind, it's lost. Seconds, and messages when it's ahead.
        const float Lost = 0.6f;
        const int LostAhead = 4;
        // Further from where the host has it than this, and it's moved. Further than the second, it jumps. Metres.
        const float Astray = 1.5f, Leap = 6f;

        protected readonly HordeSim horde;
        protected readonly Dice rng;
        protected readonly Vector3 home;
        readonly int family;
        readonly float scale, health, leaveRange;

        [Body] protected int id = -1;
        [Own] int generation;
        [Own] PlayerTarget me;
        [Own] bool meAlive, heard;
        [Own] float owed;
        [Own] int early;
        [Own] Vector3 slip;
        float max, awayFor;
        int prey, nth, before;
        bool ranOut;

        /// <summary>Seconds into the current move, and 0 to 1 through it.</summary>
        public float MoveTime { get; private set; }
        protected float Length { get; private set; }
        public float T => Length > 0f ? Mathf.Clamp01(MoveTime / Length) : 1f;
        /// <summary>Seconds left of the move.</summary>
        public float Left => Mathf.Max(0f, Length - MoveTime);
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

        /// <summary>The host runs this one, and it's only followed here.</summary>
        protected bool Following => horde.Visiting;
        /// <summary>The player at this machine: the only one who can be hurt here.</summary>
        protected ref readonly PlayerTarget Me => ref me;
        protected bool MeAlive => meAlive;
        /// <summary>It's after the player at this machine.</summary>
        protected bool AfterMe => prey == horde.MySlot;
        /// <summary>The number of whoever it's after.</summary>
        protected int Prey => prey;
        /// <summary>Hurt since it was last whole.</summary>
        protected bool Hurt => horde.Health[id] < max - 0.01f;

        public event Action<int, int, Vector3, string> Tell;
        public Queue<Action> Waiting { get; } = new();
        public Vector3 Middle => home;
        public bool Busy => Fighting;
        public Headline Headline => new() { nth = nth, doing = Doing, before = before, ranOut = ranOut, at = Position };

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

        /// <summary>What it's doing, as a number.</summary>
        protected abstract int Doing { get; }
        /// <summary>It hasn't noticed anybody.</summary>
        protected abstract bool Resting { get; }
        /// <summary>One step of the fight. Gives the damage done to the player here.</summary>
        protected abstract float Step(float dt);
        /// <summary>The host's version is in: say out loud what's changed.</summary>
        /// <param name="was">What it was doing here until now.</param>
        /// <param name="anew">A move's begun that hadn't here.</param>
        protected abstract void Caught(int was, bool anew);
        /// <summary>A friend did something to it that isn't damage. Only on the host.</summary>
        public abstract void Told(int slot, int what, int which, Vector3 way, string text);

        /// <summary>One step. Returns the damage it did to the player, which is also in the horde's list of hits.</summary>
        public float Tick(float dt, in PlayerTarget player, bool playerAlive)
        {
            (me, meAlive) = (player, playerAlive);
            while (Waiting.Count > 0) Waiting.Dequeue()();
            if (slip != Vector3.zero)
            {
                Vector3 by = slip * (1f - Mathf.Exp(-7f * dt));
                slip = (slip - by).sqrMagnitude < 1e-4f ? Vector3.zero : slip - by;
                Position -= by;
            }
            // Somebody's come to help. It never gets easier because one of them's down.
            if (!Following && Fighting && health * horde.Tougher > max + 0.5f) Rouse();
            float hurt = owed + Step(dt);
            owed = 0f;
            return hurt;
        }

        protected Vector3 Ground(Vector3 p)
        {
            p.y = horde.Ground != null ? horde.Ground.Height(p) : 0f;
            return p;
        }

        protected static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;

        /// <summary>Asks something of the host.</summary>
        protected void Ask(int what, int which = 0, Vector3 way = default, string text = null) => Tell?.Invoke(what, which, way, text);

        /// <summary>Time goes by in this move.</summary>
        protected void Pass(float dt) => MoveTime += dt;

        /// <summary>Another move, for this long.</summary>
        protected void Next(float seconds)
        {
            (before, ranOut) = (Doing, T >= 1f);
            nth++;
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

        /// <summary>Whole again, with a body if it hasn't one.</summary>
        protected void Restore()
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

        public void Lay(in Headline theirs, IReadOnlyList<float> shares, Action<bool> read)
        {
            float share = shares.Count > 0 ? shares[0] : -1f;
            heard &= !theirs.first;
            // It ran its course there, so it does here, before anything else happens.
            if (heard && theirs.ranOut && theirs.nth == nth + 1 && theirs.before == Doing && Left < Lost) owed += Step(Left + 1e-4f);
            // This machine's a moment ahead. The host will be along.
            if (heard && theirs.nth < nth && theirs.doing != Doing && early < LostAhead) { early++; Whole(share); return; }
            early = 0;
            bool anew = !heard || theirs.nth != nth || theirs.doing != Doing;
            bool fresh = anew || Flat(theirs.at - Position) > Astray;
            int was = Doing;
            Vector3 had = Position;
            read(fresh);
            if (fresh)
            {
                slip = heard && Flat(Position - had) < Leap ? had - Position : Vector3.zero;
                slip.y = 0f;
                Position += slip;
            }
            heard = true;
            if (share >= 0f && !Alive) Restore();
            Whole(share);
            Caught(was, anew);
        }

        void Whole(float share)
        {
            if (!Alive || share < 0f) return;
            horde.SpawnHealth[id] = max;
            horde.HeardHealth(id, Mathf.Max(0.001f, share) * max);
        }

        /// <summary>The host says it's dead.</summary>
        protected void Drop() { if (Alive) horde.Kill(id, byPlayer: true); }
    }
}
