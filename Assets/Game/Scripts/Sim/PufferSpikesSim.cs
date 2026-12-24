using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Puffer spikes: bullet hits burst into rings of spines. From level 2 rings also fire from the
    /// player on a timer (early when surrounded); at level 3 a spinning barrage sprays spines non-stop.
    /// Spines are secondary bullets, so they never burst again.
    /// </summary>
    public sealed class PufferSpikesSim
    {
        readonly PufferSpikesMutationConfig cfg;
        readonly HordeSim horde;
        readonly BulletSim bullets;
        readonly List<int> near = new();
        float burstTimer, sinceBurst = 999f, barrageAngle, barrageOwed;

        public bool Campaign { get; set; }
        float Hurts(int level) => MutationConfig.PerLevel(cfg.spineDamage, level) * cfg.Share(Campaign, level);

        /// <summary>Rings fired from the player this tick. For the gun's twitch.</summary>
        public int BurstsThisTick { get; private set; }

        public PufferSpikesSim(PufferSpikesMutationConfig config, HordeSim hordeSim, BulletSim bulletSim)
        {
            cfg = config;
            horde = hordeSim;
            bullets = bulletSim;
        }

        /// <summary>A bullet hit an enemy of this radius at <paramref name="at"/>.</summary>
        public void OnHit(Vector3 at, float enemyRadius, int level)
        {
            if (level <= 0) return;
            int count = Mathf.RoundToInt(MutationConfig.PerLevel(cfg.spineCount, level));
            // Start just outside the enemy that was hit so the ring doesn't all land on it.
            Ring(at, enemyRadius + cfg.spineRadius, count, Hurts(level), horde.NextRandom() * Mathf.PI * 2f);
        }

        public void Tick(float dt, int level, in PlayerTarget player)
        {
            BurstsThisTick = 0;
            sinceBurst += dt;
            if (level <= 0) return;
            float damage = Hurts(level);
            Vector3 from = player.position + Vector3.up * cfg.burstHeight;
            float start = player.radius + cfg.spineRadius;

            float interval = MutationConfig.PerLevel(cfg.burstInterval, level);
            if (interval > 0f)
            {
                burstTimer -= dt;
                bool surrounded = false;
                if (sinceBurst >= cfg.burstMinGap)
                {
                    horde.QueryRadius(player.position, cfg.surroundRadius, near);
                    int hostile = 0;
                    foreach (int id in near) if (horde.Hostile(id)) hostile++;
                    surrounded = hostile >= cfg.surroundCount;
                }
                if (burstTimer <= 0f || surrounded)
                {
                    burstTimer = interval;
                    sinceBurst = 0f;
                    BurstsThisTick++;
                    int count = Mathf.RoundToInt(MutationConfig.PerLevel(cfg.burstSpines, level));
                    Ring(from, start, count, damage, horde.NextRandom() * Mathf.PI * 2f);
                }
            }

            float rate = MutationConfig.PerLevel(cfg.barrageRate, level);
            if (rate > 0f)
            {
                barrageOwed += rate * dt;
                barrageAngle = Mathf.Repeat(barrageAngle + cfg.barrageSpin * Mathf.Deg2Rad * dt, Mathf.PI * 2f);
                // Two opposite streams, so it reads as a spinning sprinkler.
                for (int shot = 0; barrageOwed >= 1f; shot++)
                {
                    barrageOwed -= 1f;
                    Ring(from, start, 2, damage, barrageAngle + shot * 0.4f);
                }
            }
            else barrageOwed = 0f;
        }

        void Ring(Vector3 at, float start, int count, float damage, float turn)
        {
            for (int i = 0; i < count; i++)
            {
                float a = turn + i * Mathf.PI * 2f / count;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                bullets.Fire(at + dir * start, dir * cfg.spineSpeed, damage, cfg.spineRadius, cfg.spineLifetime, isSecondary: true);
            }
        }
    }
}
