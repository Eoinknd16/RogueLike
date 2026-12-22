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

        /// <summary>Pip's hunger: multiplies bullet damage and fire rate.</summary>
        public float DamageMultiplier { get; set; } = 1f;
        public float FireRateMultiplier { get; set; } = 1f;
        /// <summary>Pip's hunger: while the trigger is held, shots bend to an enemy within this many degrees of the crosshair.</summary>
        public float AssistAngle { get; set; }
        /// <summary>Pip's hunger: with the trigger up, the gun shoots creatures within this many metres on its own. 0: never.</summary>
        public float AutoFireRadius { get; set; }
        /// <summary>Pip's hunger: the gun's own shooting also goes for calm creatures.</summary>
        public bool AutoFireCalm { get; set; }
        /// <summary>Pip's hunger: with the trigger held, any creature within this many metres takes the shot instead. 0: never.</summary>
        public float HijackRadius { get; set; }
        /// <summary>True when Pip chose this tick's target himself, against or without the player's aim.</summary>
        public bool PipActing { get; private set; }

        /// <param name="holderPosition">The player's feet. AutoAim picks targets by distance from here.</param>
        /// <param name="muzzle">Where bullets leave the gun.</param>
        public void Tick(float dt, bool canFire, Vector3 holderPosition, Vector3 muzzle, GunInput input)
        {
            Target = -1;
            PipActing = false;
            if (canFire)
            {
                if (AutoAim) Target = horde.FindNearest(holderPosition, cfg.range);
                else if (input.trigger)
                {
                    if (HijackRadius > 0f)
                    {
                        Target = horde.FindNearest(holderPosition, Mathf.Min(HijackRadius, cfg.range));
                        PipActing = Target >= 0;
                    }
                    if (Target < 0 && AssistAngle > 0f && input.aimEnemy < 0) Target = Assist(muzzle, input.aimPoint);
                }
                else if (AutoFireRadius > 0f)
                {
                    Target = horde.FindNearest(holderPosition, Mathf.Min(AutoFireRadius, cfg.range), awakeOnly: !AutoFireCalm);
                    PipActing = Target >= 0;
                }
            }
            ManualAiming = canFire && input.trigger && !PipActing && !AutoAim;

            bool hasAim;
            Vector3 aimAt;
            if (Target >= 0) { hasAim = true; aimAt = horde.Center(Target); }
            else { hasAim = input.trigger || input.aimEnemy >= 0; aimAt = input.aimPoint; }
            AimPoint = aimAt;

            bool wantFire = canFire && (input.trigger || PipActing || (AutoFire && (Target >= 0 || input.aimEnemy >= 0)));

            cooldown -= dt;
            if (wantFire && hasAim && cooldown <= 0f)
            {
                cooldown = cfg.fireInterval / Mathf.Max(0.1f, FireRateMultiplier);
                Vector3 to = aimAt - muzzle;
                Vector3 dir = to.sqrMagnitude > 1e-6f ? to.normalized : Vector3.forward;
                bullets.Fire(muzzle, dir * cfg.bulletSpeed, cfg.bulletDamage * DamageMultiplier, cfg.bulletRadius, cfg.bulletLifetime);
                Fired?.Invoke();
            }
            else if (cooldown < 0f)
            {
                cooldown = 0f;
            }
        }

        // The enemy closest to the crosshair's line within AssistAngle and range, or -1.
        int Assist(Vector3 muzzle, Vector3 aimPoint)
        {
            Vector3 aim = aimPoint - muzzle;
            if (aim.sqrMagnitude < 1e-6f) return -1;
            aim.Normalize();
            float bestCos = Mathf.Cos(AssistAngle * Mathf.Deg2Rad);
            float rangeSq = cfg.range * cfg.range;
            int best = -1;
            int[] live = horde.Live;
            for (int k = 0; k < horde.Count; k++)
            {
                int id = live[k];
                if (!horde.Hostile(id)) continue;
                Vector3 to = horde.Center(id) - muzzle;
                float sq = to.sqrMagnitude;
                if (sq > rangeSq || sq < 1e-4f) continue;
                float cos = Vector3.Dot(to / Mathf.Sqrt(sq), aim);
                if (cos > bestCos) { bestCos = cos; best = id; }
            }
            return best;
        }
    }
}
