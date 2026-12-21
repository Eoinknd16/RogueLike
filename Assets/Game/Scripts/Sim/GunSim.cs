using UnityEngine;

namespace Roguelike
{
    /// <summary>What the player is doing with the gun this tick.</summary>
    public struct GunInput
    {
        /// <summary>Fire button held.</summary>
        public bool trigger;
        /// <summary>World point under the crosshair. Shots go from the muzzle to here.</summary>
        public Vector3 aimPoint;
        /// <summary>Enemy under the crosshair, or -1.</summary>
        public int aimEnemy;

        public static GunInput None => new() { aimEnemy = -1 };
    }

    /// <summary>
    /// The gun's firing. By default the player aims and pulls the trigger. AutoAim (the gun picks the
    /// enemy nearest the player) and AutoFire (it shoots whenever it has something to shoot at) are
    /// upgrades. No visuals.
    /// </summary>
    public sealed class GunSim
    {
        readonly GunConfig cfg;
        readonly HordeSim horde;
        readonly BulletSim bullets;
        float cooldown;

        /// <summary>The gun picks its own target: the enemy nearest the player in range.</summary>
        public bool AutoAim { get; set; }
        /// <summary>The gun fires on its own whenever it has a target, or an enemy is under the crosshair.</summary>
        public bool AutoFire { get; set; }

        /// <summary>Enemy the gun picked itself (AutoAim only), or -1.</summary>
        public int Target { get; private set; } = -1;
        /// <summary>True while the gun is being aimed by hand this tick: the trigger is held.</summary>
        public bool ManualAiming { get; private set; }
        /// <summary>Where the last tick's shots were aimed.</summary>
        public Vector3 AimPoint { get; private set; }

        /// <summary>Raised on every shot, so the view can make the gun spit.</summary>
        public event System.Action Fired;

        public GunSim(GunConfig config, HordeSim hordeSim, BulletSim bulletSim)
        {
            cfg = config;
            horde = hordeSim;
            bullets = bulletSim;
            AutoAim = cfg.startAutoAim;
            AutoFire = cfg.startAutoFire;
        }

        /// <param name="holderPosition">The player's feet. AutoAim picks targets by distance from here.</param>
        /// <param name="muzzle">Where bullets leave the gun.</param>
        public void Tick(float dt, bool canFire, Vector3 holderPosition, Vector3 muzzle, GunInput input)
        {
            Target = canFire && AutoAim ? horde.FindNearest(holderPosition, cfg.range) : -1;
            ManualAiming = canFire && input.trigger && Target < 0;

            bool hasAim;
            Vector3 aimAt;
            if (Target >= 0) { hasAim = true; aimAt = horde.Center(Target); }
            else { hasAim = input.trigger || input.aimEnemy >= 0; aimAt = input.aimPoint; }
            AimPoint = aimAt;

            bool wantFire = canFire && (input.trigger || (AutoFire && (Target >= 0 || input.aimEnemy >= 0)));

            cooldown -= dt;
            if (wantFire && hasAim && cooldown <= 0f)
            {
                cooldown = cfg.fireInterval;
                Vector3 to = aimAt - muzzle;
                Vector3 dir = to.sqrMagnitude > 1e-6f ? to.normalized : Vector3.forward;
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
