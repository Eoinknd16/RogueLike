using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The scavenger's own graft (campaign only; survival never makes one). Plain C# like the gun's
    /// mutations: braces hits, drops and sets off dodge mines, and staggers on a hard landing.
    /// </summary>
    public sealed class BodyGraftSim
    {
        public struct Mine
        {
            public Vector3 at;
            public float age;
        }

        readonly HordeSim horde;
        readonly List<Mine> mines = new();
        readonly List<int> near = new();
        float braceLeft;

        public GraftConfig Graft { get; private set; }
        public int Rank { get; private set; }
        public IReadOnlyList<Mine> Mines => mines;
        /// <summary>True on the tick a hit was braced.</summary>
        public bool BracedThisTick { get; private set; }
        /// <summary>That braced hit shouldn't shove the player either.</summary>
        public bool FirmThisTick { get; private set; }
        /// <summary>0 when ready to brace, else the share of the wait left.</summary>
        public float BraceWait01 => Has(BodyTrait.Brace) ? Mathf.Clamp01(braceLeft / Mathf.Max(0.01f, MutationConfig.PerLevel(Graft.braceCooldown, Rank))) : 0f;

        public BodyGraftSim(HordeSim hordeSim) => horde = hordeSim;

        public bool Has(BodyTrait trait) => Graft != null && Rank > 0 && Graft.trait == trait;
        public int AirJumps => Has(BodyTrait.SecondJump) ? GraftConfig.PerRank(Graft.airJumps, Rank) : 0;
        public float AirJumpHeight => Has(BodyTrait.SecondJump) ? MutationConfig.PerLevel(Graft.airJumpHeight, Rank) : 0f;

        /// <summary>Fits a body graft, or none (null or rank 0).</summary>
        public void Set(GraftConfig graft, int rank)
        {
            if (graft == Graft && rank == Rank) return;
            Graft = rank > 0 ? graft : null;
            Rank = Graft != null ? rank : 0;
            mines.Clear();
            braceLeft = 0f;
        }

        /// <summary>Cuts this tick's damage when a brace is ready.</summary>
        public float Brace(float dt, float damage)
        {
            BracedThisTick = FirmThisTick = false;
            braceLeft = Mathf.Max(0f, braceLeft - dt);
            if (damage <= 0f || braceLeft > 0f || !Has(BodyTrait.Brace)) return damage;
            BracedThisTick = true;
            FirmThisTick = Graft.braceFirmRank > 0 && Rank >= Graft.braceFirmRank;
            braceLeft = MutationConfig.PerLevel(Graft.braceCooldown, Rank);
            return damage * (1f - Mathf.Clamp01(MutationConfig.PerLevel(Graft.braceReduction, Rank)));
        }

        /// <summary>The scavenger dodged from here.</summary>
        public void Dodged(Vector3 feet)
        {
            if (!Has(BodyTrait.DodgeMine)) return;
            int max = Mathf.Max(1, GraftConfig.PerRank(Graft.mineCount, Rank));
            while (mines.Count >= max) mines.RemoveAt(0);
            mines.Add(new Mine { at = feet });
        }

        /// <summary>Touched down. True when it staggered the ground around.</summary>
        public bool Landed(Vector3 feet, float fallSpeed, out float radius)
        {
            radius = Has(BodyTrait.SecondJump) ? MutationConfig.PerLevel(Graft.stompRadius, Rank) : 0f;
            if (radius <= 0f || fallSpeed < Graft.stompMinFall) return false;
            horde.QueryRadius(feet, radius, near);
            foreach (int id in near) horde.Stun(id, Graft.stompStun);
            return true;
        }

        public void Tick(float dt, in PlayerTarget player)
        {
            if (!Has(BodyTrait.DodgeMine)) return;
            for (int i = mines.Count - 1; i >= 0; i--)
            {
                var m = mines[i];
                m.age += dt;
                mines[i] = m;
                if (m.age >= Graft.mineLife) { mines.RemoveAt(i); continue; }
                if (m.age < Graft.mineArmTime || !Triggered(m.at)) continue;
                mines.RemoveAt(i);
                horde.Explode(m.at, MutationConfig.PerLevel(Graft.mineRadius, Rank), MutationConfig.PerLevel(Graft.mineDamage, Rank), 0f, true, player);
            }
        }

        bool Triggered(Vector3 at)
        {
            horde.QueryRadius(at, Graft.mineTrigger, near);
            foreach (int id in near)
                // Calm creatures wandering home don't waste it, and neither do ones it can't hurt.
                if (horde.Awake[id] && horde.Hostile(id)) return true;
            return false;
        }
    }
}
