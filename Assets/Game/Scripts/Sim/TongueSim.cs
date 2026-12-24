using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The frog tongue. Every few seconds it grabs the nearest enemy in reach, pulls it to the
    /// gun's mouth and eats it, which counts toward that enemy's family. With the tongue + bomb
    /// sacs combo, the eaten enemy detonates at the mouth. Higher levels lash faster and further,
    /// and level 3 grows extra tongues, each hunting its own prey. Tongue 0 is the gun's own.
    /// </summary>
    public sealed class TongueSim
    {
        sealed class Lash
        {
            public int grabbed = -1, reaching = -1, grabbedGeneration, reachingGeneration;
            public float cooldown, reachLength;
            public Vector3 tip;
        }

        readonly TongueMutationConfig cfg;
        readonly HordeSim horde;
        readonly List<Lash> lashes = new() { new Lash() };
        readonly List<int> near = new();
        /// <summary>Scales the cooldown between lashes (Pip's hunger makes it lash more often).</summary>
        public float CooldownMultiplier { get; set; } = 1f;
        /// <summary>How much further than usual it reaches. 1: as usual.</summary>
        public float ReachMultiplier { get; set; } = 1f;
        /// <summary>The campaign's own numbers: it only swallows what's small, or hurt enough.</summary>
        public bool Campaign { get; set; }

        float Wait(int level) => MutationConfig.PerLevel(Campaign && cfg.campaignCooldown.Length > 0 ? cfg.campaignCooldown : cfg.cooldown, level);
        /// <summary>The most health it can swallow at this level.</summary>
        public float Swallows(int level) => Campaign && cfg.campaignSwallows.Length > 0 ? MutationConfig.PerLevel(cfg.campaignSwallows, level) : float.MaxValue;

        public TongueSim(TongueMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
        }

        /// <summary>Enemy currently on the main tongue, or -1.</summary>
        public int Grabbed => lashes[0].grabbed;
        public bool IsPulling => Grabbed >= 0;
        /// <summary>Enemy the main tongue is shooting out towards (not caught yet), or -1.</summary>
        public int Reaching => lashes[0].reaching;
        /// <summary>True while the main tongue is out of the mouth: reaching or pulling.</summary>
        public bool IsOut => IsOutAt(0);
        /// <summary>Where the main tongue's tip is, for drawing.</summary>
        public Vector3 Tip => lashes[0].tip;
        public TongueMutationConfig Config => cfg;

        /// <summary>How many tongues exist right now (1 below level 3).</summary>
        public int Count => lashes.Count;
        public bool IsOutAt(int i) => lashes[i].grabbed >= 0 || lashes[i].reaching >= 0;
        public Vector3 TipAt(int i) => lashes[i].tip;
        public int GrabbedAt(int i) => lashes[i].grabbed;

        /// <param name="level">Current tongue level. 0 means the tongue doesn't exist yet.</param>
        /// <param name="combo">Tongue + bomb sacs combo settings, or null when the combo isn't active.</param>
        public void Tick(float dt, int level, Vector3 mouth, Vector3 playerPos, TongueBombComboConfig combo, in PlayerTarget player)
        {
            if (level <= 0)
            {
                Release();
                return;
            }

            int want = Mathf.Max(1, Mathf.RoundToInt(MutationConfig.PerLevel(cfg.tongues, level)));
            while (lashes.Count < want)
            {
                // A new tongue waits a beat, so the tongues fall out of step with each other.
                float cd = Wait(level) * lashes.Count / want;
                lashes.Add(new Lash { cooldown = cd, tip = mouth });
            }
            while (lashes.Count > want) { Drop(lashes[^1]); lashes.RemoveAt(lashes.Count - 1); }

            float speed = MutationConfig.PerLevel(cfg.speedMultiplier, level);
            if (speed <= 0f) speed = 1f;
            foreach (var lash in lashes) TickLash(lash, dt, level, speed, mouth, playerPos, combo, player);
        }

        void TickLash(Lash l, float dt, int level, float speed, Vector3 mouth, Vector3 playerPos, TongueBombComboConfig combo, in PlayerTarget player)
        {
            if (l.grabbed >= 0) { Pull(l, dt, level, speed, mouth, combo, player); return; }
            if (l.reaching >= 0) { Reach(l, dt, level, speed, mouth, playerPos); return; }
            l.tip = mouth;

            l.cooldown -= dt;
            if (l.cooldown > 0f) return;

            int target = FindPrey(playerPos, MutationConfig.PerLevel(cfg.range, level) * ReachMultiplier, Swallows(level));
            if (target < 0) return;

            if (cfg.lashSpeed <= 0f)
            {
                Grab(l, target);
                return;
            }
            l.reaching = target;
            l.reachingGeneration = horde.Generation[target];
            l.reachLength = 0f;
            Reach(l, dt, level, speed, mouth, playerPos);
        }

        // Nearest hostile non-elder (too big to reel in) that no other tongue is already after.
        int FindPrey(Vector3 playerPos, float range, float most)
        {
            if (lashes.Count == 1 && most == float.MaxValue) return horde.FindNearest(playerPos, range, includeElders: false);
            horde.QueryRadius(playerPos, range, near);
            int best = -1;
            float bestSq = range * range;
            foreach (int id in near)
            {
                if (!horde.Hostile(id) || horde.IsElder(id) || horde.Health[id] > most || Claimed(id)) continue;
                Vector3 d = horde.Position[id] - playerPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq <= bestSq) { bestSq = sq; best = id; }
            }
            return best;
        }

        bool Claimed(int id)
        {
            foreach (var l in lashes) if (l.reaching == id || l.grabbed == id) return true;
            return false;
        }

        // The tip travels out from the mouth; the enemy keeps moving until the tip catches it.
        void Reach(Lash l, float dt, int level, float speed, Vector3 mouth, Vector3 playerPos)
        {
            int id = l.reaching;
            float maxRange = MutationConfig.PerLevel(cfg.range, level) * ReachMultiplier;
            bool gone = !horde.IsAlive(id) || horde.Generation[id] != l.reachingGeneration || !horde.Hostile(id);
            if (gone || (horde.Position[id] - playerPos).sqrMagnitude > maxRange * maxRange * 2.25f)
            {
                // Missed: snap back and try again on the next tick.
                l.reaching = -1;
                l.tip = mouth;
                return;
            }

            Vector3 to = horde.Center(id) - mouth;
            float dist = to.magnitude;
            l.reachLength += cfg.lashSpeed * speed * dt;
            if (l.reachLength >= dist)
            {
                l.reaching = -1;
                Grab(l, id);
                return;
            }
            l.tip = mouth + to * (l.reachLength / Mathf.Max(dist, 1e-4f));
        }

        void Grab(Lash l, int target)
        {
            l.grabbed = target;
            l.grabbedGeneration = horde.Generation[target];
            horde.Grabbed[target] = true;
            l.tip = horde.Center(target);
        }

        void Pull(Lash l, float dt, int level, float speed, Vector3 mouth, TongueBombComboConfig combo, in PlayerTarget player)
        {
            int id = l.grabbed;
            // Something else killed it while it was on the tongue.
            if (!horde.IsAlive(id) || horde.Generation[id] != l.grabbedGeneration)
            {
                l.grabbed = -1;
                l.cooldown = Wait(level) * CooldownMultiplier;
                return;
            }

            float r = horde.Radius(id);
            Vector3 center = Vector3.MoveTowards(horde.Center(id), mouth, cfg.pullSpeed * speed * dt);
            horde.Position[id] = center - Vector3.up * r;
            l.tip = center;

            if ((center - mouth).sqrMagnitude > cfg.eatDistance * cfg.eatDistance) return;

            l.grabbed = -1;
            horde.Kill(id, byPlayer: true, swallowed: true);
            if (combo != null)
                horde.Explode(mouth, Campaign && combo.campaignRadius > 0f ? combo.campaignRadius : combo.radius, Campaign && combo.campaignDamage > 0f ? combo.campaignDamage : combo.damage, 0f, byPlayer: true, player);
            l.cooldown = Wait(level) * CooldownMultiplier;
        }

        void Drop(Lash l)
        {
            if (l.grabbed >= 0 && horde.IsAlive(l.grabbed) && horde.Generation[l.grabbed] == l.grabbedGeneration)
                horde.Grabbed[l.grabbed] = false;
            l.grabbed = -1;
            l.reaching = -1;
        }

        public void Release()
        {
            foreach (var l in lashes) Drop(l);
        }
    }
}
