using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Cactus thorns: bullet hits split into needles (secondary bullets, so they never split again), which
    /// ricochet at level 2, and at level 3 the gun fires a fan of needles every few shots.
    /// </summary>
    public sealed class CactusThornsSim
    {
        readonly CactusThornsMutationConfig cfg;
        readonly HordeSim horde;
        readonly BulletSim bullets;
        int shots;
        public bool Campaign { get; set; }

        /// <summary>Where volleys left from this tick, for the gun's flinch.</summary>
        public readonly List<Vector3> VolleysThisTick = new();
        /// <summary>Hits that split this tick.</summary>
        public int SplitsThisTick { get; private set; }

        public CactusThornsSim(CactusThornsMutationConfig config, HordeSim hordeSim, BulletSim bulletSim)
        {
            cfg = config;
            horde = hordeSim;
            bullets = bulletSim;
        }

        public void BeginTick()
        {
            VolleysThisTick.Clear();
            SplitsThisTick = 0;
        }

        /// <summary>A gun bullet hit <paramref name="enemy"/> at <paramref name="at"/>, travelling along <paramref name="dir"/>.</summary>
        public void OnHit(Vector3 at, Vector3 dir, int enemy, int level)
        {
            int n = Mathf.RoundToInt(MutationConfig.PerLevel(cfg.needles, level));
            if (n <= 0) return;
            SplitsThisTick++;
            // Start past the creature, so the needles carry on through the crowd behind it.
            float past = horde.IsAlive(enemy) ? horde.Radius(enemy) * 2f : 0.5f;
            Fan(at + Flat(dir) * past, Flat(dir), n, cfg.splitSpread, level);
        }

        /// <summary>The gun fired from <paramref name="muzzle"/> toward <paramref name="aim"/>.</summary>
        public void OnFired(Vector3 muzzle, Vector3 aim, int level)
        {
            int every = Mathf.RoundToInt(MutationConfig.PerLevel(cfg.volleyEvery, level));
            if (every <= 0) return;
            if (++shots % every != 0) return;
            int n = Mathf.RoundToInt(MutationConfig.PerLevel(cfg.volleyNeedles, level));
            if (n <= 0) return;
            Fan(muzzle, aim.sqrMagnitude > 1e-6f ? aim.normalized : Vector3.forward, n, cfg.volleySpread, level);
            VolleysThisTick.Add(muzzle);
        }

        // n needles spread evenly across ±spread degrees of yaw around dir.
        void Fan(Vector3 from, Vector3 dir, int n, float spread, int level)
        {
            float damage = MutationConfig.PerLevel(cfg.needleDamage, level) * cfg.Share(Campaign, level);
            int bounces = Mathf.RoundToInt(MutationConfig.PerLevel(cfg.ricochets, level));
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 0.5f : i / (n - 1f);
                float yaw = Mathf.Lerp(-spread, spread, t) + (horde.NextRandom() - 0.5f) * spread * 0.2f;
                Vector3 d = Quaternion.AngleAxis(yaw, Vector3.up) * dir;
                bullets.Fire(from, d * cfg.needleSpeed, damage, cfg.needleRadius, cfg.needleLifetime, isSecondary: true, bounces, cfg.ricochetRange);
            }
        }

        // Keeps a little of the climb or drop, so needles off a high shot don't bury themselves at once.
        static Vector3 Flat(Vector3 v)
        {
            v.y *= 0.3f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }
}
