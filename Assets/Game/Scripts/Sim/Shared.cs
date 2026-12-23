using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Part of something shared that each machine keeps for itself: whether this player's been hit by this swing, and the
    /// like. Everything else in it is the host's to say.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Class)]
    public sealed class OwnAttribute : Attribute { }

    /// <summary>Taken from the host when a move begins, and counted here from then on. Numbers with a fraction all are.</summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public sealed class AtStartAttribute : Attribute { }

    /// <summary>The number of a creature that's part of something shared. Each machine has its own, but they share its health.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class BodyAttribute : Attribute { }

    /// <summary>The gist of something shared, read before the rest of it.</summary>
    public struct Headline
    {
        /// <summary>How many moves there have been, what it's doing, and what it was doing before that.</summary>
        public int nth, doing, before;
        /// <summary>That one ended because its time was up.</summary>
        public bool ranOut;
        /// <summary>The first this machine's heard of it: whatever it was doing here, it wasn't this.</summary>
        public bool first;
        public Vector3 at;
    }

    /// <summary>Something friends can be in together. Everybody's machine runs it, and the host's word is final.</summary>
    public interface IShared
    {
        /// <summary>Where it is, for telling those near it more often.</summary>
        Vector3 Middle { get; }
        /// <summary>Something's going on, so it's worth telling often.</summary>
        bool Busy { get; }
        Headline Headline { get; }
        /// <summary>To be done at the start of its next step.</summary>
        Queue<Action> Waiting { get; }
        /// <summary>A guest's: something was done to it here that the host should know. What, which, which way, and a word.</summary>
        event Action<int, int, Vector3, string> Tell;
        /// <summary>The host's side of that. Which player did it is first.</summary>
        void Told(int slot, int what, int which, Vector3 way, string text);
        /// <summary>The host's version has come.</summary>
        /// <param name="shares">The health of each creature in it, 0 to 1. Below 0: that one's dead.</param>
        /// <param name="read">Lays the rest over this one: all of it, or only what's been decided.</param>
        void Lay(in Headline theirs, IReadOnlyList<float> shares, Action<bool> read);
    }
}
