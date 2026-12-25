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
        GunConfig cfg;
        readonly HordeSim horde;
        readonly BulletSim bullets;
        float cooldown;
        readonly System.Random rng = new(77);   // its own, so a run's random numbers don't change with the gun
        float squeeze;       // 0 to 1
        bool squeezing, queued;

        public GunConfig Config => cfg;
        /// <summary>How ready the next shot is, 0 to 1.</summary>
        public float Ready01 => cfg.fireInterval > 0f ? 1f - Mathf.Clamp01(cooldown * Mathf.Max(0.1f, FireRateMultiplier) / cfg.fireInterval) : 1f;
        /// <summary>How far a held shot has been squeezed, 0 to 1.</summary>
        public float Squeeze01 => squeeze;
        /// <summary>Half the width of the cone a shot would have now, degrees.</summary>
        public float Spread => cfg.spin != null ? Mathf.Lerp(cfg.spin.spread.x, cfg.spin.spread.y, Spin.Heat) : Mathf.Lerp(cfg.spread, cfg.tightSpread, squeeze);

        /// <summary>The breath being drawn, for a gun that needs one.</summary>
        public BreathSim Breath { get; } = new();
        /// <summary>The burst under way, for a gun that fires in them.</summary>
        public BurstSim Burst { get; } = new();
        /// <summary>The rotor and its heat, for a heavy gun.</summary>
        public SpinSim Spin { get; } = new();
        int spun;
        /// <summary>The last shot was let go while the breath was held.</summary>
        public bool TimedShot { get; private set; }

        /// <summary>No waiting for the next shot.</summary>
        public void Ready() => cooldown = 0f;

        /// <summary>A friend's gun points where they say it does. Nothing ticks it, so it never fires by itself.</summary>
        public void PointAt(Vector3 at) => AimPoint = at;

        /// <summary>Swaps the gun. Aim and fire upgrades carry over.</summary>
        public void Use(GunConfig config)
        {
            if (config == null || config == cfg) return;
            cfg = config;
            cooldown = squeeze = 0f;
            Breath.Drop();
            Burst.Stop();
            Spin.Reset();
            squeezing = queued = false;
        }

        /// <summary>The gun picks its own target: the enemy nearest the player in range.</summary>
        public bool AutoAim { get; set; }
        /// <summary>It doesn't pick anything that's minding its own business.</summary>
        public bool AutoLeavesCalm { get; set; }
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

        /// <summary>Whatever shot was being held back is off.</summary>
        public void Forget()
        {
            squeezing = queued = false;
            squeeze = 0f;
            Breath.Drop();
            Burst.Stop();
        }

        /// <param name="holderPosition">The player's feet. AutoAim picks targets by distance from here.</param>
        /// <param name="muzzle">Where bullets leave the gun.</param>
        public void Tick(float dt, bool canFire, Vector3 holderPosition, Vector3 muzzle, GunInput input)
        {
            Target = -1;
            PipActing = false;
            // Frozen behind a menu: the finger is off the trigger, but that isn't letting go of a shot.
            if (dt <= 0f) Forget();
            if (canFire)
            {
                // By himself he doesn't waste any on what the water won't get to.
                if (AutoAim) Target = horde.FindNearest(holderPosition, AutoLeavesCalm && cfg.jet != null ? Mathf.Min(cfg.range, cfg.jet.range) : cfg.range, awakeOnly: AutoLeavesCalm);
                else if (input.trigger || squeezing || queued)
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
            if (cfg.spores != null) return;   // the feed has the trigger (see SporeFeedSim)

            cooldown -= dt;
            bool held = canFire && input.trigger;
            bool pulled = held;
            if ((cfg.squeezeSeconds > 0f || cfg.breath != null) && !AutoAim)
            {
                // Held: the cone closes, or a breath is drawn. Let go: it fires. A tap while it's still recovering fires as soon as it can.
                bool letGo = squeezing && !held && canFire;
                if (held && cooldown <= 0f)
                {
                    if (cfg.breath != null) Breath.Draw(cfg.breath, dt);
                    else squeeze = Mathf.Min(1f, squeeze + dt / cfg.squeezeSeconds);
                }
                else if (!letGo && !queued)
                {
                    squeeze = 0f;
                    Breath.Drop();
                }
                squeezing = held;
                if (letGo) queued = true;
                if (!canFire) queued = false;
                pulled = queued;
                hasAim |= queued;
            }

            bool wantFire = canFire && (pulled || PipActing || (AutoFire && (Target >= 0 || input.aimEnemy >= 0)));
            if (cfg.burst != null)
            {
                // The burst keeps its own time, and finishes once it's started.
                if (!canFire) Burst.Stop();
                else wantFire = Burst.Tick(dt, cfg.burst, wantFire, Mathf.Max(0.1f, FireRateMultiplier));
                hasAim |= wantFire;
                cooldown = 0f;
            }
            int volley = 1;
            if (cfg.spin != null)
            {
                // It turns and cools whatever the trigger is doing.
                volley = Spin.Tick(dt, cfg.spin, wantFire, Mathf.Max(0.1f, FireRateMultiplier));
                wantFire = volley > 0;
                cooldown = 0f;
            }

            if (wantFire && hasAim && cooldown <= 0f)
            {
                cooldown = cfg.fireInterval / Mathf.Max(0.1f, FireRateMultiplier);
                Vector3 to = aimAt - muzzle;
                Vector3 dir = to.sqrMagnitude > 1e-6f ? to.normalized : Vector3.forward;
                var shot = cfg.breath != null && queued ? Breath.Release(cfg.breath) : new BreathSim.Shot { damage = 1f };
                TimedShot = shot.timed;
                if (shot.wobble > 0f) dir = Off(dir, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * shot.wobble);
                float life = cfg.bulletLifetime * Mathf.Lerp(1f, cfg.squeezedReach, squeeze);
                bool lead = cfg.payload == null && cfg.jet == null;   // RunSim lobs or blasts the others
                for (int v = 0; v < volley && lead; v++)
                {
                    // A heavy gun's rounds each go their own way, and only some set off things like Bomb Sacs.
                    bool minor = cfg.spin != null && spun++ % cfg.spin.procEvery != 0;
                    Vector3 way = cfg.spin != null ? Off(dir, (float)rng.NextDouble() * 360f, Spread * Mathf.Sqrt((float)rng.NextDouble())) : dir;
                    for (int i = 0; i < Mathf.Max(1, cfg.pellets); i++)
                        bullets.Fire(muzzle, InCone(way, i) * cfg.bulletSpeed, cfg.bulletDamage * DamageMultiplier * shot.damage, cfg.bulletRadius, life,
                            isSecondary: i > 0 || minor, push: cfg.pelletPush, pierce: shot.pierce, pierceKeeps: shot.keeps, pastArmour: shot.pastArmour);
                }
                squeeze = 0f;
                Breath.Drop();
                queued = false;
                Fired?.Invoke();
            }
            else if (cooldown < 0f)
            {
                cooldown = 0f;
            }
        }

        // The first pellet goes straight; the rest share the cone out evenly, each a little off its place.
        Vector3 InCone(Vector3 dir, int i)
        {
            float spread = Spread;
            if (i == 0 || spread <= 0f) return dir;
            float around = 360f * (i - 1f) / Mathf.Max(1, cfg.pellets - 1) + ((float)rng.NextDouble() - 0.5f) * 40f;
            // Alternate rings, so the middle isn't empty.
            float off = spread * (i % 2 == 0 ? 0.55f : 1f) * (0.75f + 0.25f * (float)rng.NextDouble());
            return Off(dir, around, off);
        }

        // A direction bent this many degrees away, on that side.
        static Vector3 Off(Vector3 dir, float around, float degrees)
        {
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            return Quaternion.AngleAxis(around, dir) * Quaternion.AngleAxis(degrees, side) * dir;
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
