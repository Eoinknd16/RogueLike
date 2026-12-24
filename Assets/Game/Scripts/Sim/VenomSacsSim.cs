using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Venom sacs: bullet hits poison. From level 2 poisoned creatures leave acid puddles when they die,
    /// and anything in a puddle is poisoned. At level 3 poison spreads from creature to creature.
    /// </summary>
    public sealed class VenomSacsSim
    {
        struct Puddle
        {
            public Vector3 at;
            public float radius, timeLeft;
        }

        readonly VenomSacsMutationConfig cfg;
        readonly HordeSim horde;
        readonly List<Puddle> puddles = new();
        readonly List<int> inside = new();
        readonly List<(int id, float dps, float time)> spreads = new();
        int level;
        float spreadTimer;
        public bool Campaign { get; set; }
        float Dps(int at) => MutationConfig.PerLevel(cfg.damagePerSecond, at) * cfg.Share(Campaign, at);

        /// <summary>Puddles that appeared this tick: position, radius, duration.</summary>
        public readonly List<(Vector3 at, float radius, float duration)> PuddlesThisTick = new();
        /// <summary>Creatures the poison spread to this tick.</summary>
        public readonly List<int> SpreadThisTick = new();
        public int PuddleCount => puddles.Count;

        public VenomSacsSim(VenomSacsMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
            horde.Killed += OnKilled;
        }

        /// <summary>A bullet hit this enemy.</summary>
        public void OnHit(int enemy, int currentLevel)
        {
            if (currentLevel <= 0) return;
            horde.Poison(enemy, Dps(currentLevel), MutationConfig.PerLevel(cfg.duration, currentLevel));
        }

        void OnKilled(int family, Vector3 at, bool byPlayer)
        {
            if (level <= 0 || !horde.KillPoisoned) return;
            float r = MutationConfig.PerLevel(cfg.puddleRadius, level);
            float t = MutationConfig.PerLevel(cfg.puddleDuration, level);
            if (r <= 0f || t <= 0f) return;
            puddles.Add(new Puddle { at = at, radius = r, timeLeft = t });   // at the feet
            PuddlesThisTick.Add((at, r, t));
        }

        /// <summary>Call before the horde and bullets tick, so puddles from this tick's kills show up next tick.</summary>
        public void BeginTick() => PuddlesThisTick.Clear();

        public void Tick(float dt, int currentLevel)
        {
            level = currentLevel;
            SpreadThisTick.Clear();
            float dps = level > 0 ? Dps(level) : 0f;
            float time = level > 0 ? MutationConfig.PerLevel(cfg.duration, level) : 0f;

            // Puddles fade out on their own; with no venom left (debug keys) they just stop poisoning.
            for (int i = puddles.Count - 1; i >= 0; i--)
            {
                var p = puddles[i];
                horde.QueryRadius(p.at, p.radius, inside);
                foreach (int id in inside)
                    if (horde.Hostile(id)) horde.Poison(id, dps, time);
                p.timeLeft -= dt;
                if (p.timeLeft <= 0f) puddles.RemoveAt(i);
                else puddles[i] = p;
            }

            float spread = level > 0 ? MutationConfig.PerLevel(cfg.spreadRadius, level) : 0f;
            if (spread <= 0f) return;
            spreadTimer -= dt;
            if (spreadTimer > 0f) return;
            spreadTimer = cfg.spreadInterval;

            // Gather first, then poison, so poison caught this round doesn't hop again until the next.
            spreads.Clear();
            int[] live = horde.Live;
            for (int k = 0; k < horde.Count; k++)
            {
                int src = live[k];
                if (horde.PoisonLeft[src] <= 0f) continue;
                horde.QueryRadius(horde.Position[src], spread, inside);
                foreach (int id in inside)
                    if (id != src && horde.Hostile(id) && horde.PoisonLeft[id] <= 0f)
                        spreads.Add((id, horde.PoisonDps[src], time * cfg.spreadDurationShare));
            }
            foreach (var (id, d, t) in spreads)
            {
                if (horde.PoisonLeft[id] > 0f) continue;
                horde.Poison(id, d, t);
                SpreadThisTick.Add(id);
            }
        }
    }
}
