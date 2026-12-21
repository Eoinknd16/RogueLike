using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Shock tentacle: on a timer, lightning leaves the gun, strikes the enemy nearest the player
    /// and jumps to the nearest enemy it hasn't hit yet, up to the level's chain count.
    /// </summary>
    public sealed class ShockTentacleSim
    {
        readonly ShockTentacleMutationConfig cfg;
        readonly HordeSim horde;
        readonly List<int> near = new();
        readonly List<int> chain = new();
        float timer;

        /// <summary>Start and end of every bolt fired this tick. Cleared every tick.</summary>
        public readonly List<(Vector3 from, Vector3 to)> BoltsThisTick = new();
        /// <summary>Enemies hit by the last strike, in chain order. For tests.</summary>
        public IReadOnlyList<int> LastChain => chain;

        public ShockTentacleSim(ShockTentacleMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
        }

        public void Tick(float dt, int level, Vector3 origin, Vector3 playerFeet)
        {
            BoltsThisTick.Clear();
            if (level <= 0) return;

            timer -= dt;
            if (timer > 0f) return;

            int first = horde.FindNearest(playerFeet, MutationConfig.PerLevel(cfg.range, level));
            if (first < 0)
            {
                // Nothing in range: stay primed so it strikes the moment something comes close.
                timer = 0f;
                return;
            }
            timer = MutationConfig.PerLevel(cfg.interval, level);

            chain.Clear();
            chain.Add(first);
            BoltsThisTick.Add((origin, horde.Center(first)));

            int jumps = Mathf.RoundToInt(MutationConfig.PerLevel(cfg.chains, level));
            int current = first;
            for (int j = 0; j < jumps; j++)
            {
                int next = NearestUnhit(current);
                if (next < 0) break;
                BoltsThisTick.Add((horde.Center(current), horde.Center(next)));
                chain.Add(next);
                current = next;
            }

            // Damage last, so kills can't disturb the chain search.
            float damage = MutationConfig.PerLevel(cfg.damage, level);
            foreach (int id in chain) horde.Damage(id, damage, byPlayer: true);
        }

        int NearestUnhit(int from)
        {
            Vector3 p = horde.Position[from];
            horde.QueryRadius(p, cfg.chainRange, near);
            int best = -1;
            float bestSq = float.MaxValue;
            foreach (int id in near)
            {
                if (horde.Grabbed[id] || chain.Contains(id)) continue;
                float sq = (horde.Position[id] - p).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = id;
                }
            }
            return best;
        }
    }
}
