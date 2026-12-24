using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Spore cap: drops a cloud at the player's feet on a timer. Clouds hurt every enemy inside them.</summary>
    public sealed class SporeCapSim
    {
        struct Cloud
        {
            public Vector3 at;
            public float radius, damagePerSecond, timeLeft, charmChance;
        }

        readonly SporeCapMutationConfig cfg;
        readonly HordeSim horde;
        readonly List<Cloud> clouds = new();
        readonly List<int> inside = new();
        readonly HashSet<int> done = new();
        /// <summary>The campaign's own rule: clouds don't add up.</summary>
        public bool Campaign { get; set; }
        float timer;

        /// <summary>Position, radius and duration of each cloud dropped this tick. Cleared every tick.</summary>
        public readonly List<(Vector3 at, float radius, float duration)> DroppedThisTick = new();
        public int CloudCount => clouds.Count;
        /// <summary>Creatures the spores turned this tick.</summary>
        public readonly List<int> CharmedThisTick = new();

        public SporeCapSim(SporeCapMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
        }

        public void Tick(float dt, int level, Vector3 playerFeet)
        {
            DroppedThisTick.Clear();
            CharmedThisTick.Clear();

            done.Clear();
            // Clouds already out keep working even if the level drops (debug keys).
            for (int c = clouds.Count - 1; c >= 0; c--)
            {
                var cloud = clouds[c];
                horde.QueryRadius(cloud.at, cloud.radius, inside);
                float damage = cloud.damagePerSecond * Mathf.Min(dt, cloud.timeLeft);
                foreach (int id in inside)
                {
                    if (!horde.Hostile(id) || Campaign && cfg.campaignOneCloud && !done.Add(id)) continue;
                    if (cloud.charmChance > 0f && !horde.IsElder(id) && horde.NextRandom() < cloud.charmChance * dt)
                    {
                        horde.Charm(id, cfg.allyTime, cfg.allyBite, cfg.allyBursts);
                        CharmedThisTick.Add(id);
                        continue;
                    }
                    horde.Damage(id, damage, byPlayer: true, flash: false);
                }
                cloud.timeLeft -= dt;
                if (cloud.timeLeft <= 0f) clouds.RemoveAt(c);
                else clouds[c] = cloud;
            }

            if (level <= 0) return;
            timer -= dt;
            if (timer > 0f) return;
            timer = MutationConfig.PerLevel(cfg.interval, level);

            var drop = new Cloud
            {
                at = new Vector3(playerFeet.x, 0f, playerFeet.z),
                radius = MutationConfig.PerLevel(cfg.radius, level),
                damagePerSecond = MutationConfig.PerLevel(cfg.damagePerSecond, level) * cfg.Share(Campaign, level),
                timeLeft = MutationConfig.PerLevel(cfg.duration, level),
                charmChance = MutationConfig.PerLevel(cfg.charmChance, level) * cfg.Share(Campaign, level),
            };
            if (drop.radius <= 0f || drop.timeLeft <= 0f) return;
            clouds.Add(drop);
            DroppedThisTick.Add((drop.at, drop.radius, drop.timeLeft));
        }
    }
}
