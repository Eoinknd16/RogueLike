using UnityEngine;

namespace Roguelike
{
    /// <summary>The gun's firing: targets the enemy nearest the player and shoots on a timer. No visuals.</summary>
    public sealed class GunSim
    {
        readonly GunConfig cfg;
        readonly HordeSim horde;
        readonly BulletSim bullets;
        float cooldown;

        /// <summary>Enemy currently targeted, or -1.</summary>
        public int Target { get; private set; } = -1;

        /// <summary>Raised on every shot, so the view can make the gun spit.</summary>
        public event System.Action Fired;

        public GunSim(GunConfig config, HordeSim hordeSim, BulletSim bulletSim)
        {
            cfg = config;
            horde = hordeSim;
            bullets = bulletSim;
        }

        /// <param name="holderPosition">The player's feet. Targets are picked by distance from here.</param>
        /// <param name="muzzle">Where bullets leave the gun.</param>
        public void Tick(float dt, bool canFire, Vector3 holderPosition, Vector3 muzzle)
        {
            Target = canFire ? horde.FindNearest(holderPosition, cfg.range) : -1;

            cooldown -= dt;
            if (Target >= 0 && cooldown <= 0f)
            {
                cooldown = cfg.fireInterval;
                Vector3 dir = (horde.Center(Target) - muzzle).normalized;
                bullets.Fire(muzzle, dir * cfg.bulletSpeed, cfg.bulletDamage, cfg.bulletRadius, cfg.bulletLifetime);
                Fired?.Invoke();
            }
            else if (cooldown < 0f)
            {
                cooldown = 0f;
            }
        }
    }
}
