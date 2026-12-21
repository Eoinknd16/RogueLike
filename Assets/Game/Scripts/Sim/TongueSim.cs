using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The frog tongue. Every few seconds it grabs the nearest enemy in reach, pulls it to the
    /// gun's mouth and eats it, which counts toward that enemy's family. With the tongue + bomb
    /// sacs combo, the eaten enemy detonates at the mouth.
    /// </summary>
    public sealed class TongueSim
    {
        readonly TongueMutationConfig cfg;
        readonly HordeSim horde;
        float cooldown;
        /// <summary>Scales the cooldown between lashes (Pip's hunger makes it lash more often).</summary>
        public float CooldownMultiplier { get; set; } = 1f;
        int grabbedGeneration;

        public TongueSim(TongueMutationConfig config, HordeSim hordeSim)
        {
            cfg = config;
            horde = hordeSim;
        }

        /// <summary>Enemy currently on the tongue, or -1.</summary>
        public int Grabbed { get; private set; } = -1;
        public bool IsPulling => Grabbed >= 0;
        /// <summary>Enemy the tongue is shooting out towards (not caught yet), or -1.</summary>
        public int Reaching { get; private set; } = -1;
        /// <summary>True while the tongue is out of the mouth: reaching or pulling.</summary>
        public bool IsOut => Grabbed >= 0 || Reaching >= 0;
        /// <summary>Where the tongue tip is, for drawing.</summary>
        public Vector3 Tip { get; private set; }
        public TongueMutationConfig Config => cfg;

        int reachingGeneration;
        float reachLength;

        /// <param name="level">Current tongue level. 0 means the tongue doesn't exist yet.</param>
        /// <param name="combo">Tongue + bomb sacs combo settings, or null when the combo isn't active.</param>
        public void Tick(float dt, int level, Vector3 mouth, Vector3 playerPos, TongueBombComboConfig combo, in PlayerTarget player)
        {
            if (level <= 0)
            {
                Release();
                return;
            }

            if (Grabbed >= 0)
            {
                Pull(dt, level, mouth, combo, player);
                return;
            }

            if (Reaching >= 0)
            {
                Reach(dt, level, mouth, playerPos);
                return;
            }

            cooldown -= dt;
            if (cooldown > 0f) return;

            int target = horde.FindNearest(playerPos, MutationConfig.PerLevel(cfg.range, level), includeElders: false);   // too big to reel in
            if (target < 0) return;

            if (cfg.lashSpeed <= 0f)
            {
                Grab(target);
                return;
            }
            Reaching = target;
            reachingGeneration = horde.Generation[target];
            reachLength = 0f;
            Reach(dt, level, mouth, playerPos);
        }

        // The tip travels out from the mouth; the enemy keeps moving until the tip catches it.
        void Reach(float dt, int level, Vector3 mouth, Vector3 playerPos)
        {
            int id = Reaching;
            float maxRange = MutationConfig.PerLevel(cfg.range, level);
            bool gone = !horde.IsAlive(id) || horde.Generation[id] != reachingGeneration || horde.Grabbed[id];
            if (gone || (horde.Position[id] - playerPos).sqrMagnitude > maxRange * maxRange * 2.25f)
            {
                // Missed: snap back and try again on the next tick.
                Reaching = -1;
                Tip = mouth;
                return;
            }

            Vector3 to = horde.Center(id) - mouth;
            float dist = to.magnitude;
            reachLength += cfg.lashSpeed * dt;
            if (reachLength >= dist)
            {
                Reaching = -1;
                Grab(id);
                return;
            }
            Tip = mouth + to * (reachLength / Mathf.Max(dist, 1e-4f));
        }

        void Grab(int target)
        {
            Grabbed = target;
            grabbedGeneration = horde.Generation[target];
            horde.Grabbed[target] = true;
            Tip = horde.Center(target);
        }

        void Pull(float dt, int level, Vector3 mouth, TongueBombComboConfig combo, in PlayerTarget player)
        {
            int id = Grabbed;
            // Something else killed it while it was on the tongue.
            if (!horde.IsAlive(id) || horde.Generation[id] != grabbedGeneration)
            {
                Grabbed = -1;
                cooldown = MutationConfig.PerLevel(cfg.cooldown, level) * CooldownMultiplier;
                return;
            }

            float r = horde.Radius(id);
            Vector3 center = Vector3.MoveTowards(horde.Center(id), mouth, cfg.pullSpeed * dt);
            horde.Position[id] = center - Vector3.up * r;
            Tip = center;

            if ((center - mouth).sqrMagnitude > cfg.eatDistance * cfg.eatDistance) return;

            Grabbed = -1;
            horde.Kill(id, byPlayer: true, swallowed: true);
            if (combo != null)
                horde.Explode(mouth, combo.radius, combo.damage, 0f, byPlayer: true, player);
            cooldown = MutationConfig.PerLevel(cfg.cooldown, level) * CooldownMultiplier;
        }

        public void Release()
        {
            if (Grabbed >= 0 && horde.IsAlive(Grabbed) && horde.Generation[Grabbed] == grabbedGeneration)
                horde.Grabbed[Grabbed] = false;
            Grabbed = -1;
            Reaching = -1;
        }
    }
}


