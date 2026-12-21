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
            public float radius, damagePerSecond, timeLeft;
        }

        readonly SporeCapMutationConfig cfg;
        readonly HordeSim horde;
        readonly List<Cloud> clouds = new();
        readonly List<int> inside = new();
        float timer;

        /// <summary>Position, radius and duration of each cloud dropped this tick. Cleared every tick.</summary>
        public readonly List<(Vector3 at, float radius, float duration)> DroppedThisTick = new();
        public int CloudCount => clouds.Count;

        public SporeCapSim(SporeCapMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
        }

        public void Tick(float dt, int level, Vector3 playerFeet)
        {
            DroppedThisTick.Clear();

            // Clouds already out keep working even if the level drops (debug keys).
            for (int c = clouds.Count - 1; c >= 0; c--)
            {
                var cloud = clouds[c];
                horde.QueryRadius(cloud.at, cloud.radius, inside);
                float damage = cloud.damagePerSecond * Mathf.Min(dt, cloud.timeLeft);
                foreach (int id in inside)
                    if (!horde.Grabbed[id]) horde.Damage(id, damage, byPlayer: true, flash: false);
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
                damagePerSecond = MutationConfig.PerLevel(cfg.damagePerSecond, level),
                timeLeft = MutationConfig.PerLevel(cfg.duration, level),
            };
            if (drop.radius <= 0f || drop.timeLeft <= 0f) return;
            clouds.Add(drop);
            DroppedThisTick.Add((drop.at, drop.radius, drop.timeLeft));
        }
    }
}
