using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Crab plates: claws snap on a timer at every enemy touching the player. From level 2 each snap
    /// also grabs enemies (up to the level's count) and holds them at the player's side, squeezing;
    /// when the hold ends they're dropped, or at level 3 thrown at the nearest other enemy.
    /// </summary>
    public sealed class CrabPlatesSim
    {
        struct Held
        {
            public int id, generation;
            public Vector3 side;   // flat unit direction from the player
            public float timeLeft;
        }

        readonly CrabPlatesMutationConfig cfg;
        readonly HordeSim horde;
        readonly List<int> hits = new();
        readonly List<Held> held = new();
        float timer;

        /// <summary>Player position at each claw snap that hit something. Cleared every tick.</summary>
        public readonly List<Vector3> SnapsThisTick = new();
        /// <summary>Enemies thrown this tick. Cleared every tick.</summary>
        public readonly List<int> ThrownThisTick = new();
        public int HeldCount => held.Count;

        public CrabPlatesSim(CrabPlatesMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
        }

        /// <summary>Damage multiplier for the player at this level.</summary>
        public float DamageMultiplier(int level) => 1f - Mathf.Clamp01(MutationConfig.PerLevel(Campaign && cfg.campaignReduction.Length > 0 ? cfg.campaignReduction : cfg.damageReduction, level));
        public bool Campaign { get; set; }

        public bool IsHolding(int id)
        {
            foreach (var h in held) if (h.id == id && horde.Generation[id] == h.generation) return true;
            return false;
        }

        public void Tick(float dt, int level, in PlayerTarget player)
        {
            SnapsThisTick.Clear();
            ThrownThisTick.Clear();
            UpdateHeld(dt, level, player);
            if (level <= 0) return;

            timer -= dt;
            if (timer > 0f) return;
            timer = MutationConfig.PerLevel(Campaign && cfg.campaignInterval.Length > 0 ? cfg.campaignInterval : cfg.clawInterval, level);

            horde.QueryRadius(player.position, player.radius + cfg.clawReach, hits);
            for (int k = hits.Count - 1; k >= 0; k--) if (!horde.Hostile(hits[k])) hits.RemoveAt(k);
            if (hits.Count == 0)
            {
                // Nothing in reach: stay primed so the claws snap the moment something touches.
                timer = 0f;
                return;
            }

            float damage = MutationConfig.PerLevel(cfg.clawDamage, level) * cfg.Share(Campaign, level);
            int canHold = Mathf.RoundToInt(MutationConfig.PerLevel(Campaign && cfg.campaignGrabs.Length > 0 ? cfg.campaignGrabs : cfg.grabCount, level));
            foreach (int id in hits)
            {
                Vector3 at = horde.Position[id];
                if (horde.Damage(id, damage, byPlayer: true)) continue;
                if (held.Count >= canHold || horde.IsElder(id)) continue;
                Vector3 side = at - player.position;
                side.y = 0f;
                horde.Grabbed[id] = true;
                held.Add(new Held
                {
                    id = id,
                    generation = horde.Generation[id],
                    side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.forward,
                    timeLeft = cfg.holdTime,
                });
            }
            SnapsThisTick.Add(player.position);
        }

        void UpdateHeld(float dt, int level, in PlayerTarget player)
        {
            float squeeze = level > 0 ? MutationConfig.PerLevel(cfg.squeezeDamage, level) * cfg.Share(Campaign, level) * dt : 0f;
            float throwDamage = level > 0 ? MutationConfig.PerLevel(cfg.throwDamage, level) * cfg.Share(Campaign, level) : 0f;
            for (int i = held.Count - 1; i >= 0; i--)
            {
                var h = held[i];
                if (!horde.IsAlive(h.id) || horde.Generation[h.id] != h.generation)
                {
                    held.RemoveAt(i);
                    continue;
                }
                // Dangling at the player's side, off the ground.
                float r = horde.Radius(h.id);
                Vector3 at = player.position + h.side * (player.radius + r + cfg.holdGap);
                at.y = player.position.y + cfg.holdHeight - r;
                horde.Position[h.id] = at;
                horde.Facing[h.id] = -h.side;

                h.timeLeft -= dt;
                if (squeeze > 0f && horde.Damage(h.id, squeeze, byPlayer: true, flash: false))
                {
                    held.RemoveAt(i);
                    continue;
                }
                if (h.timeLeft > 0f && level > 0)
                {
                    held[i] = h;
                    continue;
                }

                held.RemoveAt(i);
                if (throwDamage > 0f)
                {
                    int target = horde.FindNearest(player.position, cfg.throwRange);
                    Vector3 dir = h.side;
                    if (target >= 0)
                    {
                        Vector3 to = horde.Position[target] - at;
                        to.y = 0f;
                        if (to.sqrMagnitude > 1e-4f) dir = to.normalized;
                    }
                    horde.Throw(h.id, dir * cfg.throwSpeed + Vector3.up * cfg.throwLift, throwDamage, cfg.throwRadius, cfg.throwGravity);
                    ThrownThisTick.Add(h.id);
                }
                else
                {
                    horde.Grabbed[h.id] = false;
                    horde.Position[h.id] = new Vector3(at.x, player.position.y, at.z);
                }
            }
        }
    }
}
