using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Bomb sacs: every bullet hit explodes. From level 2 the blast scatters bomblets that pop a moment
    /// later around it; at level 3 anything a bomb-sac blast kills explodes in turn.
    /// </summary>
    public sealed class BombSacsSim
    {
        struct Pending
        {
            public Vector3 at;
            public float radius, damage, wait;
        }

        readonly BombSacsMutationConfig cfg;
        readonly HordeSim horde;
        readonly List<Pending> pending = new();
        readonly List<Pending> due = new();
        readonly List<Vector3> killed = new();
        int level;
        float saved = float.MaxValue;

        /// <summary>The campaign's own numbers: so many blasts a second, however fast the gun is.</summary>
        public bool Campaign { get; set; }
        float[] Damages => Campaign && cfg.campaignDamage.Length > 0 ? cfg.campaignDamage : cfg.damage;
        float[] BombletDamages => Campaign && cfg.campaignBombletDamage.Length > 0 ? cfg.campaignBombletDamage : cfg.bombletDamage;

        public BombSacsSim(BombSacsMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
        }

        /// <summary>Blasts waiting to go off (bomblets and chain explosions). For tests.</summary>
        public int PendingCount => pending.Count;

        /// <summary>A bullet hit at <paramref name="at"/>.</summary>
        public void OnHit(Vector3 at, int currentLevel)
        {
            level = currentLevel;
            if (level <= 0) return;
            if (Campaign && cfg.campaignGap > 0f)
            {
                saved = Mathf.Min(saved, cfg.campaignSaves);
                if (saved < 1f) return;
                saved -= 1f;
            }
            Blast(at, MutationConfig.PerLevel(cfg.radius, level), MutationConfig.PerLevel(Damages, level));

            int count = Mathf.RoundToInt(MutationConfig.PerLevel(cfg.bomblets, level));
            float damage = MutationConfig.PerLevel(BombletDamages, level);
            for (int i = 0; i < count; i++)
            {
                float a = horde.NextRandom() * Mathf.PI * 2f;
                float r = Mathf.Sqrt(horde.NextRandom()) * cfg.bombletSpread;
                pending.Add(new Pending
                {
                    at = at + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r),
                    radius = cfg.bombletRadius,
                    damage = damage,
                    wait = cfg.bombletDelay + horde.NextRandom() * cfg.bombletJitter,
                });
            }
        }

        public void Tick(float dt, int currentLevel)
        {
            level = currentLevel;
            if (Campaign && cfg.campaignGap > 0f) saved = Mathf.Min(cfg.campaignSaves, saved + dt / cfg.campaignGap);
            due.Clear();
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var p = pending[i];
                p.wait -= dt;
                if (p.wait <= 0f) { due.Add(p); pending.RemoveAt(i); }
                else pending[i] = p;
            }
            foreach (var p in due) Blast(p.at, p.radius, p.damage);
        }

        // A blast; at level 3 every kill queues its own explosion.
        void Blast(Vector3 at, float radius, float damage)
        {
            killed.Clear();
            horde.Blast(at, radius, damage, killed);
            float chain = level > 0 ? MutationConfig.PerLevel(cfg.chainRadius, level) : 0f;
            if (chain <= 0f) return;
            float chainDamage = MutationConfig.PerLevel(cfg.chainDamage, level) * cfg.Share(Campaign, level);
            foreach (var k in killed)
                pending.Add(new Pending { at = k, radius = chain, damage = chainDamage, wait = cfg.chainDelay });
        }
    }
}
