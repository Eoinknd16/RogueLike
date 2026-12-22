using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Stone plates: damage resistance, knockback immunity from level 2, and at level 3 a ground slam
    /// when the scavenger lands hard.
    /// </summary>
    public sealed class StonePlatesSim
    {
        readonly StonePlatesMutationConfig cfg;
        readonly HordeSim horde;
        readonly List<int> scratch = new();
        readonly List<int> caught = new();
        float cooldown;

        /// <summary>Slams since the last BeginTick: where, and how wide.</summary>
        public readonly List<(Vector3 at, float radius)> Slams = new();
        /// <summary>Slams so far this run.</summary>
        public int TotalSlams { get; private set; }

        public StonePlatesSim(StonePlatesMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
        }

        public float DamageMultiplier(int level) => level > 0 ? MutationConfig.PerLevel(cfg.damageMultiplier, level) : 1f;
        public bool KnockbackImmune(int level) => MutationConfig.PerLevel(cfg.knockbackImmune, level) >= 0.5f;

        public void BeginTick() => Slams.Clear();

        public void Tick(float dt) => cooldown = Mathf.Max(0f, cooldown - dt);

        /// <summary>The scavenger touched down at <paramref name="feet"/>, falling at <paramref name="fallSpeed"/> m/s. True if it slammed.</summary>
        public bool Land(Vector3 feet, float fallSpeed, int level)
        {
            float damage = MutationConfig.PerLevel(cfg.slamDamage, level);
            float radius = MutationConfig.PerLevel(cfg.slamRadius, level);
            if (damage <= 0f || radius <= 0f || cooldown > 0f || fallSpeed < cfg.slamMinFallSpeed) return false;
            cooldown = cfg.slamCooldown;
            TotalSlams++;

            horde.QueryRadius(feet, radius, scratch);
            caught.Clear();
            caught.AddRange(scratch);
            horde.Blast(feet, radius, damage, null);
            foreach (int id in caught)
            {
                if (!horde.IsAlive(id) || !horde.Hostile(id) || horde.IsElder(id)) continue;
                Vector3 away = horde.Position[id] - feet;
                away.y = 0f;
                away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
                horde.Throw(id, away * cfg.slamPush + Vector3.up * cfg.slamLift, 0f, 0f, cfg.slamGravity);
            }
            Slams.Add((feet, radius));
            return true;
        }
    }
}
