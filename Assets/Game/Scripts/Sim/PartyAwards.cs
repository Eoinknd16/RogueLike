using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Something they've counted during a match.</summary>
    public enum PartyCount : byte { Held, Killed, Died, Ripped, Fed, Parts }

    /// <summary>A title for whoever did the most of something, or the least.</summary>
    [Serializable]
    public class PartyAward
    {
        [Tooltip("Which games it's given in.")]
        public bool hotPip = true, organGrinder = true, lastCamp = true;
        public PartyCount count;
        [Tooltip("For the least of it, not the most.")]
        public bool least;
        [Tooltip("The most has to be at least this. The least has to be at most this.")]
        [Min(0)] public float atLeast = 1f;
        [Tooltip("Whoever won can have it too.")]
        public bool winnerToo = true;
        public string title;

        public bool In(PartyGame game) => game switch { PartyGame.HotPip => hotPip, PartyGame.OrganGrinder => organGrinder, _ => lastCamp };
    }

    /// <summary>
    /// What everybody's called at the end of a match. It only looks at what everybody's been told already, so every
    /// machine comes to the same thing by itself.
    /// </summary>
    public static class PartyAwards
    {
        public static float Of(PartySeat s, PartyCount count) => count switch
        {
            PartyCount.Held => s.held, PartyCount.Killed => s.kills, PartyCount.Died => s.deaths,
            PartyCount.Ripped => s.rips, PartyCount.Fed => s.fed, _ => s.Parts,
        };

        /// <summary>One title for each seat, in the seats' order. In the order they're listed, and nobody gets two.</summary>
        public static string[] Give(IReadOnlyList<PartyAward> awards, IReadOnlyList<string> otherwise, PartyGame game, IReadOnlyList<PartySeat> seats, int winner)
        {
            var titles = new string[seats.Count];
            foreach (var a in awards)
            {
                if (!a.In(game) || string.IsNullOrEmpty(a.title)) continue;
                // The most or the least of everybody, and by themselves. If they've something better already, nobody gets it.
                int best = -1;
                bool level = false;
                for (int i = 0; i < seats.Count; i++)
                {
                    if (!a.winnerToo && seats[i].slot == winner) continue;
                    float by = best < 0 ? 1f : (Of(seats[i], a.count) - Of(seats[best], a.count)) * (a.least ? -1f : 1f);
                    if (by > 0f) (best, level) = (i, false);
                    else if (by == 0f) level = true;
                }
                if (best < 0 || level || titles[best] != null) continue;
                float n = Of(seats[best], a.count);
                if (a.least ? n > a.atLeast : n < a.atLeast) continue;
                titles[best] = a.title;
            }
            // Everybody else was there as well.
            int next = 0;
            foreach (var s in seats) next += s.kills + s.deaths * 3 + s.fed;
            for (int i = 0; i < titles.Length; i++) if (titles[i] == null && otherwise.Count > 0) titles[i] = otherwise[next++ % otherwise.Count];
            return titles;
        }

        /// <summary>The slot of whoever's won more than anybody else, or -1: nobody has, or it's level.</summary>
        public static int Champion(IReadOnlyList<PartySeat> seats)
        {
            int most = 0, who = -1;
            foreach (var s in seats)
            {
                if (s.wins > most) (most, who) = (s.wins, s.slot);
                else if (s.wins == most) who = -1;
            }
            return who;
        }
    }
}
