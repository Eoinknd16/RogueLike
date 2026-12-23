using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Something friends can be at together. Everybody's machine runs the whole of it, so it looks right and dodging's
    /// fair however far off the host is: each says only whether its own player was hit. What's decided is the host's to
    /// decide, and the rest follow.
    /// </summary>
    public abstract class SharedSim : IShared
    {
        // Further behind the host than this isn't behind, it's lost. Seconds, and messages when it's ahead.
        const float Lost = 0.6f;
        const int LostAhead = 4;
        // Further from where the host has it than this, and it's moved. Further than the second, it jumps. Metres.
        const float Astray = 1.5f, Leap = 6f;

        [Own] bool heard;
        [Own] float owed;
        [Own] int early;
        [Own] Vector3 slip;
        int nth, before;
        bool ranOut;
        /// <summary>The number of whoever it's after.</summary>
        protected int prey;

        public event Action<int, int, Vector3, string> Tell;
        public Queue<Action> Waiting { get; } = new();
        public abstract Vector3 Middle { get; }
        public abstract bool Busy { get; }
        public Headline Headline => new() { nth = nth, doing = Doing, before = before, ranOut = ranOut, at = Spot };

        /// <summary>The host runs this one, and it's only followed here.</summary>
        protected abstract bool Following { get; }
        /// <summary>What it's doing, as a number.</summary>
        protected abstract int Doing { get; }
        /// <summary>Seconds left of that.</summary>
        public abstract float Left { get; }
        /// <summary>Where it is now, if it moves.</summary>
        protected virtual Vector3 Spot { get => Middle; set { } }
        /// <summary>A step out of turn, to catch up with the host. Gives the damage done to the player here.</summary>
        protected abstract float Again(float dt);
        /// <summary>The host's version is about to be laid over this one.</summary>
        protected virtual void Before(in Headline theirs) { }
        /// <summary>Some of its creatures may be dead there. They die here too, while it still knows what it was doing.</summary>
        protected virtual void Fall(IReadOnlyList<float> shares) { }
        /// <summary>How its creatures are: the share of its health each has, or below 0 if it's dead.</summary>
        protected abstract void Heal(IReadOnlyList<float> shares);
        /// <summary>The host's version is in: say out loud what's changed.</summary>
        /// <param name="was">What it was doing here until now.</param>
        /// <param name="anew">Something's begun that hadn't here.</param>
        protected abstract void Caught(int was, bool anew);
        /// <summary>A friend did something to it that isn't damage. Only on the host.</summary>
        public abstract void Told(int slot, int what, int which, Vector3 way, string text);

        /// <summary>Asks something of the host.</summary>
        protected void Ask(int what, int which = 0, Vector3 way = default, string text = null) => Tell?.Invoke(what, which, way, text);

        protected static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;

        /// <summary>It's about to do something else. Call before it does.</summary>
        /// <param name="ran">What it was doing ran its course.</param>
        protected void Next(bool ran)
        {
            (before, ranOut) = (Doing, ran);
            nth++;
        }

        /// <summary>The start of every step. Gives the damage owed from catching up.</summary>
        protected float Hear(float dt)
        {
            while (Waiting.Count > 0) Waiting.Dequeue()();
            if (slip != Vector3.zero)
            {
                Vector3 by = slip * (1f - Mathf.Exp(-7f * dt));
                slip = (slip - by).sqrMagnitude < 1e-4f ? Vector3.zero : slip - by;
                Spot -= by;
            }
            float hurt = owed;
            owed = 0f;
            return hurt;
        }

        public void Lay(in Headline theirs, IReadOnlyList<float> shares, Action<bool> read)
        {
            heard &= !theirs.first;
            // It ran its course there, so it does here, before anything else happens.
            if (heard && theirs.ranOut && theirs.nth == nth + 1 && theirs.before == Doing && Left < Lost) owed += Again(Left + 1e-4f);
            // This machine's a moment ahead. The host will be along.
            if (heard && theirs.nth < nth && theirs.doing != Doing && early < LostAhead) { early++; Heal(shares); return; }
            early = 0;
            bool anew = !heard || theirs.nth != nth || theirs.doing != Doing;
            bool fresh = anew || Flat(theirs.at - Spot) > Astray;
            int was = Doing;
            Before(theirs);
            Fall(shares);
            Vector3 had = Spot;
            read(fresh);
            if (fresh)
            {
                slip = heard && Flat(Spot - had) < Leap ? had - Spot : Vector3.zero;
                slip.y = 0f;
                Spot += slip;
            }
            heard = true;
            Heal(shares);
            Caught(was, anew);
        }
    }
}
