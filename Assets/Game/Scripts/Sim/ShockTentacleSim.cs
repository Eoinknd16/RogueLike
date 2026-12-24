using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Shock tentacle: on a timer, lightning leaves the gun, strikes the enemy nearest the player
    /// and jumps to the nearest enemy it hasn't hit yet, up to the level's chain count. From level 2 the
    /// lightning stuns what it hits; at level 3 storms of bolts also fall on random enemies nearby.
    /// </summary>
    public sealed class ShockTentacleSim
    {
        readonly ShockTentacleMutationConfig cfg;
        readonly HordeSim horde;
        readonly List<int> near = new();
        readonly List<int> chain = new();
        float timer, stormTimer;
        public bool Campaign { get; set; }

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

            Storm(dt, level, playerFeet);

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
            float damage = MutationConfig.PerLevel(cfg.damage, level) * cfg.Share(Campaign, level);
            float stun = MutationConfig.PerLevel(cfg.stunDuration, level);
            foreach (int id in chain) horde.Stun(id, stun);
            foreach (int id in chain) horde.Damage(id, damage, byPlayer: true);
        }

        // Level 3: every so often, lightning falls from the sky on random enemies around the player.
        void Storm(float dt, int level, Vector3 playerFeet)
        {
            float interval = MutationConfig.PerLevel(cfg.stormInterval, level);
            if (interval <= 0f) return;
            stormTimer -= dt;
            if (stormTimer > 0f) return;

            horde.QueryRadius(playerFeet, cfg.stormRadius, near);
            for (int k = near.Count - 1; k >= 0; k--) if (!horde.Hostile(near[k])) near.RemoveAt(k);
            if (near.Count == 0) { stormTimer = 0f; return; }
            stormTimer = interval;

            int bolts = Mathf.RoundToInt(MutationConfig.PerLevel(cfg.stormBolts, level));
            float damage = MutationConfig.PerLevel(cfg.stormDamage, level) * cfg.Share(Campaign, level);
            float stun = MutationConfig.PerLevel(cfg.stunDuration, level);
            StormStrikes.Clear();
            for (int b = 0; b < bolts && near.Count > 0; b++)
            {
                int pick = Mathf.Min(near.Count - 1, (int)(horde.NextRandom() * near.Count));
                int id = near[pick];
                near.RemoveAt(pick);
                Vector3 c = horde.Center(id);
                BoltsThisTick.Add((c + Vector3.up * cfg.stormHeight, c));
                StormStrikes.Add(id);
            }
            foreach (int id in StormStrikes)
            {
                horde.Stun(id, stun);
                horde.Damage(id, damage, byPlayer: true);
            }
        }

        /// <summary>Enemies the last storm struck. For tests.</summary>
        public readonly List<int> StormStrikes = new();

        int NearestUnhit(int from)
        {
            Vector3 p = horde.Position[from];
            horde.QueryRadius(p, cfg.chainRange, near);
            int best = -1;
            float bestSq = float.MaxValue;
            foreach (int id in near)
            {
                if (!horde.Hostile(id) || chain.Contains(id)) continue;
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
