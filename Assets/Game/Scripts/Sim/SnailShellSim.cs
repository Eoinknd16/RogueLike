using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The snail shell's shield: it soaks up hits before health, refills after a quiet spell, and at
    /// level 3 throws bites back at the biter.
    /// </summary>
    public sealed class SnailShellSim
    {
        readonly SnailShellMutationConfig cfg;
        readonly HordeSim horde;
        float sinceHit;
        public bool Campaign { get; set; }
        float Of(float[] here, float[] usual, int level) => MutationConfig.PerLevel(Campaign && here.Length > 0 ? here : usual, level);

        public float Shield { get; private set; }
        public float MaxShield { get; private set; }
        public float Shield01 => MaxShield > 0f ? Shield / MaxShield : 0f;
        /// <summary>1 the moment the shield takes a hit, falling to 0.</summary>
        public float Flash01 { get; private set; }
        /// <summary>The shield ran out during the last Absorb.</summary>
        public bool BrokeThisTick { get; private set; }
        /// <summary>Creatures whose bite was thrown back during the last Absorb.</summary>
        public readonly List<int> ReflectedThisTick = new();

        public SnailShellSim(SnailShellMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
        }

        public void Tick(float dt, int level)
        {
            float max = Of(cfg.campaignShield, cfg.shield, level);
            // A new or bigger shield arrives topped up by the difference.
            if (max > MaxShield) Shield += max - MaxShield;
            MaxShield = max;
            Shield = Mathf.Clamp(Shield, 0f, max);
            sinceHit += dt;
            if (max > 0f && sinceHit >= Of(cfg.campaignDelay, cfg.rechargeDelay, level))
                Shield = Mathf.Min(max, Shield + Of(cfg.campaignRate, cfg.rechargeRate, level) * dt);
            Flash01 = cfg.hitFlash > 0f ? Mathf.Max(0f, Flash01 - dt / cfg.hitFlash) : 0f;
        }

        /// <summary>Takes this tick's hits on the shield first. Returns the damage that gets through.</summary>
        public float Absorb(List<PlayerHit> hits, Vector3 playerFeet, int level)
        {
            BrokeThisTick = false;
            ReflectedThisTick.Clear();
            float through = 0f;
            float reflect = MutationConfig.PerLevel(cfg.reflectDamage, level) * cfg.Share(Campaign, level);
            foreach (var hit in hits)
            {
                float d = hit.damage;
                if (Shield > 0f && d > 0f)
                {
                    float soak = Mathf.Min(Shield, d);
                    Shield -= soak;
                    d -= soak;
                    sinceHit = 0f;
                    Flash01 = 1f;
                    if (Shield <= 0f) BrokeThisTick = true;
                    if (reflect > 0f && !hit.blast && hit.id >= 0) Reflect(hit.id, playerFeet, reflect);
                }
                through += d;
            }
            return through;
        }

        void Reflect(int id, Vector3 playerFeet, float damage)
        {
            if (!horde.IsAlive(id)) return;
            ReflectedThisTick.Add(id);
            if (horde.Damage(id, damage, byPlayer: true) || horde.IsElder(id)) return;
            Vector3 away = horde.Position[id] - playerFeet;
            away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
            horde.Throw(id, away * cfg.reflectPush + Vector3.up * cfg.reflectLift, 0f, 0f, cfg.reflectGravity);
        }
    }
}
