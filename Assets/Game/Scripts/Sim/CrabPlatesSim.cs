using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Crab plates: claws snap on a timer at every enemy touching the player.</summary>
    public sealed class CrabPlatesSim
    {
        readonly CrabPlatesMutationConfig cfg;
        readonly HordeSim horde;
        readonly List<int> hits = new();
        float timer;

        /// <summary>Player position at each claw snap that hit something. Cleared every tick.</summary>
        public readonly List<Vector3> SnapsThisTick = new();

        public CrabPlatesSim(CrabPlatesMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
        }

        /// <summary>Damage multiplier for the player at this level.</summary>
        public float DamageMultiplier(int level) => 1f - Mathf.Clamp01(MutationConfig.PerLevel(cfg.damageReduction, level));

        public void Tick(float dt, int level, in PlayerTarget player)
        {
            SnapsThisTick.Clear();
            if (level <= 0) return;

            timer -= dt;
            if (timer > 0f) return;
            timer = MutationConfig.PerLevel(cfg.clawInterval, level);

            horde.QueryRadius(player.position, player.radius + cfg.clawReach, hits);
            if (hits.Count == 0)
            {
                // Nothing in reach: stay primed so the claws snap the moment something touches.
                timer = 0f;
                return;
            }

            float damage = MutationConfig.PerLevel(cfg.clawDamage, level);
            foreach (int id in hits)
                if (!horde.Grabbed[id]) horde.Damage(id, damage, byPlayer: true);
            SnapsThisTick.Add(player.position);
        }
    }
}

