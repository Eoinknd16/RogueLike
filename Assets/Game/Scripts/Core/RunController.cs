using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The live game's view of a run. All gameplay lives in <see cref="RunSim"/>; this ticks it with the
    /// real player and gun positions, then draws it: enemies, bullets, effects, the gun and its tongue,
    /// plus game feel (sparks, shards, shake, kicks).
    /// </summary>
    public partial class RunController : MonoBehaviour
    {
        // Effect slots are purely visual, so these are safe ceilings, not tuning values.
        const int FxCapacity = 1024;
        const int BoltCapacity = 128;

        GameConfig config;
        PlayerController player;
        Camera cam;
        GunController gun;

        HordeRenderer hordeRenderer;
        MorselRenderer morselRenderer;
        FxRenderer fxRenderer;
        BoltRenderer boltRenderer;
        TongueRenderer tongueRenderer;
        int[] deathPopColor;
        int explosionColor, clawColor, sporeColor, sparkColor;
        FeelConfig feel;
        int crabIndex = -1, shockIndex = -1, sporeIndex = -1, pufferIndex = -1, venomIndex = -1;
        int venomColor, allyColor;
        int shellIndex = -1, wingsIndex = -1, thornsIndex = -1, jawsIndex = -1, platesIndex = -1;
        int featherColor, jawsColor, slamColor, shieldColor;
        ShieldRenderer shieldRenderer;
        float vacuumFxIn;
        MaterialFactory materials;
        float slowMoLeft;
        ThirdPersonCamera follow;
        // Visual-only randomness, kept apart from the sim's seeded RNG so effects never change a replay.
        readonly System.Random fxRng = new();
        System.Func<Vector3, bool> isVisible;

        public RunSim Sim { get; private set; }
        int maxTotalLevels;
        public HordeSim Horde => Sim.Horde;
        public BulletSim Bullets => Sim.Bullets;
        public SpawnerSim Spawner => Sim.Spawner;
        public EatingTracker Eating => Sim.Eating;
        public MutationSystem Mutations => Sim.Mutations;
        public FxSim Fx { get; private set; }
        public GunController Gun => gun;
        public GameConfig Config => config;
        public PlayerHealth PlayerHealth => Sim.Health;
        public bool TongueBombComboActive => Sim.TongueBombComboActive;
        public PlayerTarget PlayerTarget => Sim.PlayerAt(player.transform.position);
        public PlayerController Player => player;
        /// <summary>The map this run is on (null on the plain arena).</summary>
        public MapInstance Map { get; set; }

        public void Init(GameConfig gameConfig, PlayerController playerController, PlayerHealth health, Camera camera, MaterialFactory mats, GroundMap ground = null, bool territories = true, bool visiting = false)
        {
            config = gameConfig;
            materials = mats;
            player = playerController;
            cam = camera;
            isVisible = IsOnScreen;
            baseHealth = health.Max;

            Sim = new RunSim(config, health, ground: ground, territories: territories, visiting: visiting);
            Fx = new FxSim(FxCapacity) { Ground = Horde.Ground };

            // Visuals.
            hordeRenderer = new HordeRenderer(Horde, config.horde, mats, config.venomSacs, config.sporeCap);
            if (Sim.Morsels != null) morselRenderer = new MorselRenderer(Sim.Morsels, config, mats);
            // The gun gulps whenever something actually goes down its throat: a morsel, or a tongue catch.
            Sim.Eating.Eaten += (family, count) => { if (feel != null) gun.Gulp(feel.gulpScale, feel.gulpDuration); };
            Sim.Health.Damaged += taken =>
            {
                gun.Flinch();
                Vector3 from = Horde.PlayerHits.Count > 0 ? Horde.PlayerHits[0].from : player.transform.position + player.transform.forward;
                if (BodyMotion != null) BodyMotion.Jolt(from, taken / Mathf.Max(1f, Sim.Health.Max) * 4f);
            };
            Sim.Health.Died += Slump;
            Sim.Health.WentDown += Slump;
            for (int m = 0; m < Mutations.Count; m++) maxTotalLevels += Mutations.Config(m).MaxLevel;
            fxRenderer = new FxRenderer(Bullets, config.gun.bulletColor, config.gun.bulletCapacity, Fx, FxCapacity, mats, config.horde.effectOpacity);
            deathPopColor = new int[config.families.Count];
            for (int f = 0; f < deathPopColor.Length; f++)
                deathPopColor[f] = fxRenderer.ColorIndex(config.families[f].uiColor);
            explosionColor = fxRenderer.ColorIndex(config.horde.explosionColor);
            clawColor = fxRenderer.ColorIndex(config.crabPlates.clawFxColor);
            if (config.sporeCap != null) sporeColor = fxRenderer.ColorIndex(config.sporeCap.cloudColor);
            if (config.shockTentacle != null)
                boltRenderer = new BoltRenderer(BoltCapacity, config.shockTentacle.boltColor, config.shockTentacle.boltWidth, config.shockTentacle.boltDuration, mats);

            var gunGo = new GameObject("Gun");
            gunGo.transform.SetParent(transform, false);
            gun = gunGo.AddComponent<GunController>();
            GunInUse = config.gun;
            gun.Init(config.gun, Horde, Sim.Gun, player.transform, mats);
            Sim.Gun.Fired += gun.OnFired;
            Sim.SporeFeed.Thrown += gun.OnFired;
            Sim.SporeFeed.Thrown += () => { if (GunInUse.shotShake > 0f) follow?.AddShake(GunInUse.shotShake); };
            Sim.SporeFeed.Sprayed += () => gun.Kick(GunInUse.spores != null ? GunInUse.spores.sprayKick : 0f);
            Sim.SporeFeed.Burst += OnCloud;
            Sim.Gun.Fired += LeaveTrail;
            Sim.Gun.Spin.Overheat += () => gun.Hurt(GunInUse.spin.burn);
            Sim.Gun.Burst.Released += () => flare = 1f;
            payloadRenderer = new PayloadRenderer(Sim.Payloads, mats);
            Sim.Jet.Blasted += OnInk;
            sporeRenderer = new SporeRenderer(Sim.SporeFeed, GroundUnder, mats);
            Sim.Gun.Fired += () => { if (GunInUse.shotShake > 0f) follow?.AddShake(Sim.Gun.TimedShot ? GunInUse.breath.timedShake : GunInUse.shotShake); };
            gun.ApplyMutations(Mutations);  // Hides module meshes that aren't unlocked yet.

            tongueRenderer = new TongueRenderer(config.tongue, mats, 8);
            Sim.Frame.LuckyShot += () =>
            {
                int gold = fxRenderer.ColorIndex(new Color(1f, 0.82f, 0.3f));
                Fx.Spawn(gun.MuzzlePosition, 0.2f, 1.1f, 0.18f, gold);
                for (int i = 0; i < 7; i++) Fx.SpawnShard(gun.MuzzlePosition, Random.onUnitSphere * 3f + gun.transform.forward * 4f, 8f, 0.07f, 0.45f, gold);
                follow?.AddShake(0.12f);
            };
            Sim.Frame.Drew += () =>
            {
                Fx.Spawn(gun.MuzzlePosition, 0.3f, 1.4f, 0.25f, fxRenderer.ColorIndex(new Color(0.5f, 0.95f, 1f)));
                gun.Startle();
            };
            Sim.Frame.Snapped += at =>
            {
                Fx.Spawn(at, 0.4f, 2f, 0.2f, fxRenderer.ColorIndex(new Color(1f, 0.93f, 0.8f)));
                gun.Gulp(1.35f, 0.3f, true);
                follow?.AddShake(0.18f);
                if (GameSettings.Gore) gore?.Spray(at, Vector3.up, 8, 3f, 0.6f);
            };

            Horde.Killed += OnEnemyKilled;
            if (config.territory != null)
            {
                int wakeColor = fxRenderer.ColorIndex(config.territory.alertColor);
                // A flash over its head the moment a calm creature notices you.
                slamWarnings = new SlamWarningRenderer(Horde, config.territory.slamWarningColor, mats);
                Horde.Woke += id =>
                {
                    Vector3 head = Horde.Center(id) + Vector3.up * (Horde.Radius(id) * 1.6f);
                    if (IsOnScreen(head)) Fx.Spawn(head, config.territory.alertFxSize * 0.3f, config.territory.alertFxSize, config.territory.alertFxDuration, wakeColor);
                };
            }
            Horde.Exploded += Boom;
            Mutations.LevelChanged += OnMutationLevelChanged;
            crabIndex = config.crabPlates != null ? Mutations.IndexOf(config.crabPlates) : -1;
            shockIndex = config.shockTentacle != null ? Mutations.IndexOf(config.shockTentacle) : -1;
            sporeIndex = config.sporeCap != null ? Mutations.IndexOf(config.sporeCap) : -1;
            pufferIndex = config.pufferSpikes != null ? Mutations.IndexOf(config.pufferSpikes) : -1;
            venomIndex = config.venomSacs != null ? Mutations.IndexOf(config.venomSacs) : -1;
            if (config.venomSacs != null) venomColor = fxRenderer.ColorIndex(config.venomSacs.poisonColor);
            if (config.sporeCap != null) allyColor = fxRenderer.ColorIndex(config.sporeCap.allyColor);
            InitNewMutations();
            InitGore();

            // Game feel.
            feel = config.feel;
            follow = cam.GetComponent<ThirdPersonCamera>();
            if (feel != null)
            {
                sparkColor = fxRenderer.ColorIndex(feel.hitSparkColor);
                Sim.BulletHit += at =>
                {
                    Fx.Spawn(at, feel.hitSparkSize * 0.3f, feel.hitSparkSize, feel.hitSparkDuration, sparkColor);
                    LastHitTime = Time.time;
                };
                int wallColor = fxRenderer.ColorIndex(feel.wallHitColor);
                Bullets.HitWall += at => Fx.Spawn(at, feel.wallHitSize * 0.3f, feel.wallHitSize, feel.hitSparkDuration * 1.5f, wallColor);
                if (follow != null)
                {
                    follow.SetFeel(feel);
                    player.Dashed += () => follow.KickFov(feel.dashFovKick);
                    player.Slid += () => follow.KickFov(feel.slideFovKick);
                    health.Damaged += taken => follow.AddShake(taken * feel.shakePerDamage);
                    Horde.Exploded += ShakeForExplosion;
                }
            }
        }

        // Snail shell, razor wings, cactus thorns, sandworm jaws and stone plates: their effects and the
        // player moves they add.
        void InitNewMutations()
        {
            int Index(MutationConfig m) => m != null ? Mutations.IndexOf(m) : -1;
            int FamilyColor(MutationConfig m)
            {
                int f = m != null ? config.families.IndexOf(m.family) : -1;
                return f >= 0 ? deathPopColor[f] : explosionColor;
            }
            shellIndex = Index(config.snailShell);
            wingsIndex = Index(config.razorWings);
            thornsIndex = Index(config.cactusThorns);
            jawsIndex = Index(config.sandwormJaws);
            platesIndex = Index(config.stonePlates);
            jawsColor = FamilyColor(config.sandwormJaws);
            slamColor = FamilyColor(config.stonePlates);
            shieldColor = FamilyColor(config.snailShell);
            if (config.razorWings != null) featherColor = fxRenderer.ColorIndex(config.razorWings.featherColor);

            if (config.snailShell != null) shieldRenderer = new ShieldRenderer(config.snailShell, materials);

            var motor = player.Motor;
            if (motor == null) return;
            ApplyWings();
            Mutations.LevelChanged += (m, level) => ApplyWings();
            motor.AirJumped += () =>
            {
                Vector3 feet = player.transform.position;
                Fx.Spawn(feet + Vector3.up * 0.2f, 0.3f, 1.6f, 0.35f, featherColor, 0.25f);
                gun.OnMutationActed(wingsIndex);
            };
            motor.Dashed += () =>
            {
                if (Sim.Body == null) return;
                Vector3 feet = player.transform.position;
                float jolt = Sim.Body.Dodged(feet);
                if (jolt > 0f) Fx.Spawn(feet + Vector3.up * 0.4f, jolt * 0.4f, jolt * 2f, 0.3f, Sim.Body.FxColor(BodyTrait.DodgeStun, fxRenderer.ColorIndex), 0.25f);
            };
            motor.Jumped += () =>
            {
                if (Sim.Body == null || motor.JumpScale <= 1f) return;
                Vector3 feet = player.transform.position;
                float spines = Sim.Body.Sprang(feet);
                Fx.Spawn(feet + Vector3.up * 0.1f, 0.4f, Mathf.Max(1.6f, spines * 2f), 0.3f, Sim.Body.FxColor(BodyTrait.SlopeSpring, fxRenderer.ColorIndex), 0.12f);
            };
            motor.Landed += fall =>
            {
                Vector3 feet = player.transform.position;
                if (Sim.Body != null && Sim.Body.Landed(feet, fall, out float stomp))
                {
                    Fx.Spawn(feet + Vector3.up * 0.05f, stomp * 0.4f, stomp * 2f, 0.4f, explosionColor, 0.06f);
                    if (follow != null && feel != null) follow.AddShake(feel.shakeExplosion * 0.5f);
                }
                if (!Sim.PlayerLanded(feet, fall)) return;
                float radius = MutationConfig.PerLevel(config.stonePlates.slamRadius, Mutations.Level(config.stonePlates));
                Fx.Spawn(feet + Vector3.up * 0.05f, radius * 0.4f, radius * 2f, 0.4f, slamColor, 0.06f);
                gun.OnMutationActed(platesIndex);
                if (follow != null && feel != null) follow.AddShake(feel.shakeExplosion);
            };
        }

        // An explosion: a flash, fire thrown out along the ground, smoke that climbs, and burning bits.
        void Boom(Vector3 at, float radius)
        {
            if (Horde.BlastIsSlam) { Slam(at, radius); return; }
            float Next() => (float)fxRng.NextDouble();
            var h = config.horde;
            int fire = fxRenderer.SoftIndex(h.explosionFire, h.explosionEmber), flash = fxRenderer.SoftIndex(h.explosionFlash, h.explosionFire), smoke = fxRenderer.SoftIndex(h.explosionSmoke);
            float last = Mathf.Max(0.25f, h.explosionFxDuration);
            Vector3 mid = at + Vector3.up * (radius * 0.25f);
            Fx.Spawn(mid, radius * 0.9f, radius * 1.7f, last * 0.45f, flash);
            for (int i = 0; i < 11; i++)
            {
                float a = (i + Next() * 0.7f) * Mathf.PI * 2f / 11f, up = 0.1f + 0.7f * Next(), out01 = radius * (1.1f + 0.8f * Next()) / last;
                Vector3 dir = new Vector3(Mathf.Cos(a), up, Mathf.Sin(a)).normalized;
                Fx.SpawnShard(mid + dir * (radius * 0.2f), dir * out01, 0f, radius * (0.45f + 0.35f * Next()), last * (0.7f + 0.5f * Next()), fire);
                if (i % 2 == 0) Fx.SpawnShard(mid + dir * (radius * 0.35f), dir * (out01 * 0.35f) + Vector3.up * (0.8f + Next()), -1.2f, radius * (0.45f + 0.4f * Next()), last * 2.2f + 0.5f * Next(), smoke);
                Fx.SpawnShard(mid, dir * (radius * (3f + 3f * Next())) + Vector3.up * 3f, 16f, 0.07f + 0.09f * Next(), 0.6f + 0.4f * Next(), explosionColor);
            }
        }

        // Something heavy hits the ground: a ring of dust rolls out to the edge and stones jump.
        void Slam(Vector3 at, float radius)
        {
            float Next() => (float)fxRng.NextDouble();
            int dust = fxRenderer.SoftIndex(config.horde.slamDust), stones = fxRenderer.ColorIndex(config.horde.slamStones);
            const int puffs = 26;
            for (int i = 0; i < puffs; i++)
            {
                float a = (i + Next()) * Mathf.PI * 2f / puffs, last = 0.55f + 0.35f * Next();
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 from = at + dir * (radius * (0.25f + 0.3f * Next()));
                Fx.SpawnShard(OnFloor(from) + Vector3.up * 0.35f, dir * (radius * 0.55f / last) + Vector3.up * (0.5f + 1.2f * Next()), 0f, radius * (0.16f + 0.14f * Next()), last, dust);
            }
            for (int i = 0; i < 34; i++)
            {
                float a = Next() * Mathf.PI * 2f, out01 = Mathf.Sqrt(Next());
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Fx.SpawnShard(OnFloor(at + dir * (radius * out01)) + Vector3.up * 0.1f, dir * (2f * Next()) + Vector3.up * (3f + 4f * Next()), 16f, 0.08f + 0.2f * Next(), 0.9f, stones);
            }
        }

        /// <summary>Dust and stones, for something heavy coming down. Looks only.</summary>
        public void Rubble(Vector3 at, float radius) => Slam(at, radius);

        Vector3 OnFloor(Vector3 p)
        {
            if (Horde.Ground != null) p.y = Horde.Ground.Height(p);
            return p;
        }

        /// <summary>The gun Pip is in.</summary>
        public GunConfig GunInUse { get; private set; }
        /// <summary>The frame it's in (campaign). Null: none.</summary>
        public GunFrame FrameInUse { get; private set; }

        SporeRenderer sporeRenderer;
        PayloadRenderer payloadRenderer;

        // The squid's ink: a cloud of it thrown out along the blast, and drops that fall.
        void OnInk(Vector3 from, Vector3 dir)
        {
            if (GunInUse.jet != null) Ink(GunInUse.jet, from, dir);
        }

        void Ink(JetConfig jet, Vector3 from, Vector3 dir)
        {
            int cloud = fxRenderer.SoftIndex(jet.ink), drops = fxRenderer.LiquidIndex(jet.drops);
            float Next() => (float)fxRng.NextDouble();
            for (int i = 0; i < jet.puffs * 2; i++)
            {
                var off = Quaternion.AngleAxis(Next() * 360f, dir) * Quaternion.AngleAxis(Next() * jet.angle * 0.9f, Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.right)) * dir;
                float speed = jet.range * (0.7f + 1.3f * Next());
                if (i < jet.puffs) Fx.SpawnShard(from + dir * 0.2f, off * speed, 1.5f, 0.35f + 0.75f * Next(), 0.3f + 0.35f * Next(), cloud);
                else Fx.SpawnShard(from + dir * 0.2f, off * (speed * 1.2f), 14f, 0.06f + 0.1f * Next(), 0.7f, drops);
            }
        }

        // A cloud opens: a pop of spores thrown out and up.
        void OnCloud(Vector3 at, float radius)
        {
            if (GunInUse.spores == null) return;
            int color = fxRenderer.ColorIndex(GunInUse.spores.sporeColor);
            Fx.Spawn(at + Vector3.up * 0.5f, radius * 0.4f, radius * 2.1f, 0.3f, color, 0.5f);
            for (int i = 0; i < 22; i++)
            {
                float a = (float)fxRng.NextDouble() * Mathf.PI * 2f, speed = radius * (1f + (float)fxRng.NextDouble());
                Fx.SpawnShard(at + Vector3.up * 0.4f, new Vector3(Mathf.Cos(a) * speed, 2f + 4f * (float)fxRng.NextDouble(), Mathf.Sin(a) * speed), 9f, 0.12f, 0.7f, color);
            }
        }

        // A timed shot leaves a line of bone dust hanging where it went.
        void LeaveTrail()
        {
            if (!Sim.Gun.TimedShot || GunInUse.breath is not { } b || b.trailEvery <= 0f) return;
            Vector3 from = gun.MuzzlePosition, along = Sim.Gun.AimPoint - from;
            if (along.sqrMagnitude < 0.01f) return;
            along.Normalize();
            float length = GunInUse.range;
            if (Physics.Raycast(from, along, out var hit, length, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(player.transform)) length = hit.distance;
            int color = fxRenderer.ColorIndex(b.trailColor);
            Fx.Spawn(from + along * 0.15f, 0.1f, b.trailSize.y * 3f, b.trailSeconds * 0.4f, color);
            for (float d = b.trailEvery * 0.5f; d < length; d += b.trailEvery)
                Fx.Spawn(from + along * d, b.trailSize.x, b.trailSize.y, b.trailSeconds, color);
        }

        // A clean release flares the wings, and they settle again.
        float Flare(float dt)
        {
            flare = Mathf.Max(0f, flare - dt / GunInUse.burst.flareSeconds);
            return Mathf.Sin(flare * Mathf.PI);
        }
        float flare;

        // The rotor's speed and glow, and steam while it's too hot to fire.
        void Turn(float dt)
        {
            gun.Turning = GunInUse.spin != null ? Sim.Gun.Spin.Speed : 0f;
            gun.Heat = GunInUse.spin != null ? Sim.Gun.Spin.Heat : 0f;
            if (GunInUse.spin == null || !Sim.Gun.Spin.Overheated || (steamIn -= dt) > 0f) return;
            var spin = GunInUse.spin;
            steamIn = 0.06f;
            Vector3 off = new Vector3((float)fxRng.NextDouble() - 0.5f, (float)fxRng.NextDouble(), (float)fxRng.NextDouble() - 0.5f);
            int steam = fxRenderer.SoftIndex(spin.steamColor);
            Fx.SpawnShard(gun.MuzzlePosition + new Vector3(off.x, 0f, off.z) * 0.2f, new Vector3(off.x * 0.8f, 1.1f + off.y, off.z * 0.8f), -0.6f, spin.steamSize * (0.5f + 0.5f * off.y), 0.8f, steam);
        }
        float steamIn;

        float zoomLeft;

        // A drawn breath narrows the view and slows the walk. The view stays a moment after the shot.
        void Steady(float dt)
        {
            var b = GunInUse.breath;
            bool drawing = b != null && Sim.Gun.Breath.Drawing;
            zoomLeft = drawing ? b.zoomStays : b == null ? 0f : zoomLeft - dt;
            var heavy = GunInUse.spin;
            // It weighs nothing while it's stood on legs of its own.
            player.Motor.Pace = Sim.GunStand != null ? 1f : drawing ? b.pace : heavy != null ? Mathf.Lerp(1f, Eased(heavy.pace), Sim.Gun.Spin.Speed) : GunInUse.payload != null && aimFaceLeft > 0f ? Eased(GunInUse.payload.pace) : 1f;
            // Shooting plants the feet a bit: it's damage or distance, not both.
            if (GunInput.trigger) player.Motor.Pace = Mathf.Min(player.Motor.Pace, player.FiringPace);
            if (Burden < 1f) player.Motor.Pace = Mathf.Min(player.Motor.Pace, Burden);
            if (Hobble < 1f) player.Motor.Pace = Mathf.Min(player.Motor.Pace, Hobble);
            player.Motor.Pace *= WadePace;
            if (Flask != null)
            {
                Flask.Tick(dt);
                player.Drinking = Flask.Drinking;
                if (player.ControlEnabled && player.Input != null && player.Input.FlaskPressed && Flask.Drink()) gun.Gulp(1.1f, 0.5f, true);
                if (Flask.Drinking)
                {
                    player.Motor.Pace = Mathf.Min(player.Motor.Pace, FlaskPace);
                    // Something green and warm going down.
                    if ((float)fxRng.NextDouble() < dt * 22f)
                    {
                        float a = (float)fxRng.NextDouble() * Mathf.PI * 2f;
                        Fx.SpawnShard(player.transform.position + new Vector3(Mathf.Cos(a) * 0.45f, 0.3f + 0.8f * (float)fxRng.NextDouble(), Mathf.Sin(a) * 0.45f), Vector3.up * 1.4f, 0f, 0.09f, 0.7f, fxRenderer.LiquidIndex(new Color(0.45f, 1f, 0.5f)));
                    }
                }
            }
            if (follow == null) return;
            follow.ZoomTo = zoomLeft > 0f ? b.zoom : 1f;
            if (b != null) follow.ZoomSharpness = b.zoomSharpness;
        }

        // Strength carries part of a heavy gun's weight.
        float Eased(float pace) => Mathf.Min(0.999f, Mathf.Lerp(pace, 1f, Sim.Stats.heavyPace));

        /// <summary>How far the view has narrowed for a steadied shot, 0 to 1.</summary>
        public float Zoomed => follow != null && GunInUse.breath != null ? Mathf.InverseLerp(1f, GunInUse.breath.zoom, follow.Zoom) : 0f;

        void UseGun(GunConfig next)
        {
            if (next == null || next == GunInUse) return;
            GunInUse = next;
            Sim.Gun.Use(next);
            Sim.SporeFeed.LetGo();
            fxRenderer.SetBullets(next.bulletColor, next.bulletStreak, config.gun.bulletCapacity);
            sporeRenderer.Use(next.spores);
            payloadRenderer.Use(next.payload);
            gun.Use(next);
        }

        /// <summary>False until there's a living gun to fire (the campaign's opening).</summary>
        public bool Armed { get; private set; } = true;
        /// <summary>What something else is having creatures do, on top of what they do by themselves, by their number.</summary>
        public Dictionary<int, PetPose> Posed => hordeRenderer.Posed;

        /// <summary>Campaign opening: what the scavenger is holding. Creatures leave them alone until it's alive.</summary>
        public void SetAssembly(GunController.Assembly assembly)
        {
            Armed = assembly == GunController.Assembly.Complete;
            Horde.Peaceful = !Armed;
            gun.SetAssembly(assembly);
            gun.ApplyMutations(Mutations, settled: true);
        }

        /// <summary>True while a whole build is being put on (surgery, loading), so nothing celebrates it.</summary>
        public bool Quiet { get; private set; }

        /// <summary>Campaign: fits a build on Pip and the scavenger, with the parts fully grown.</summary>
        public void ApplyBuild(Campaign.BuildRecord build, CampaignConfig campaign)
        {
            Quiet = true;
            try
            {
                UseGun(campaign.Pattern(build.pattern)?.gun ?? config.gun);
                Sim.Frame.Use(campaign.Frame(build.frame));
                gun.Dress(campaign.Frame(build.frame));
                FrameInUse = campaign.Frame(build.frame);
                foreach (var id in Campaign.Surgery.Apply(build, Sim, campaign))
                    Debug.LogWarning($"The save has a graft this version doesn't know: {id}. It's kept in the save but not fitted.");
                ApplyWings();
                gun.ApplyMutations(Mutations, settled: true);
                if (Sim.Body != null) Worn?.Show(Sim.Body.All);
            }
            finally { Quiet = false; }
        }

        float baseHealth;

        /// <summary>Campaign: puts the character's level and attribute points on the run.</summary>
        public void ApplyStats(Campaign.CharacterStats stats)
        {
            Sim.Stats = stats;
            Sim.Health.Resize(baseHealth + stats.health);
            Horde.PlayerQuiet = 1f - stats.quiet;
            var motor = player.Motor;
            if (motor == null) return;
            motor.SetStats(stats.stamina, stats.sprintSpeed, stats.dodgeCost);
            motor.AirSteps = Mathf.RoundToInt(Sim.Perks.Amount(Perk.AirStep));
            motor.FreeSprint = Sim.Perks.Get(Perk.LightStart)?.seconds ?? 0f;
            motor.FreeSlide = Sim.Perks.Amount(Perk.FreeSlide);
            motor.DodgeOpening = 1f + Sim.Perks.Amount(Perk.LongDodge);
        }

        /// <summary>What moves the player's body. Null: nothing does.</summary>
        public CharacterAnimator BodyMotion { get; set; }
        /// <summary>The creature parts showing on the player's body.</summary>
        public WornParts Worn { get; set; }

        public int FxColor(Color color) => fxRenderer.ColorIndex(color);

        MineRenderer mineRenderer;
        SlamWarningRenderer slamWarnings;
        float mendFxIn;

        // The body graft: dodge mines on the ground and a flash when a hit is braced.
        void UpdateBody()
        {
            var body = Sim.Body;
            if (body == null) return;
            if (body.BracedThisTick) Worn?.Kick(BodyTrait.Brace);
            if (body.QuillsThisTick > 0f) Worn?.Kick(BodyTrait.Quills);
            if (body.GuardedThisTick) Worn?.Kick(BodyTrait.RearGuard);
            if (body.BracedThisTick)
            {
                Vector3 mid = player.transform.position + Vector3.up * (config.player.capsuleHeight * 0.5f);
                Fx.Spawn(mid, 0.8f, 2.2f, 0.25f, clawColor);
            }
            Vector3 chest = player.transform.position + Vector3.up * (config.player.capsuleHeight * 0.5f);
            if (body.QuillsThisTick > 0f) Fx.Spawn(chest, 0.6f, body.QuillsThisTick * 2f, 0.25f, body.FxColor(BodyTrait.Quills, fxRenderer.ColorIndex), 0.4f);
            if (body.GuardedThisTick) Fx.Spawn(chest - player.transform.forward * 0.5f, 0.5f, 1.5f, 0.25f, body.FxColor(BodyTrait.RearGuard, fxRenderer.ColorIndex));
            mendFxIn -= Time.deltaTime;
            if (body.Mending && mendFxIn <= 0f)
            {
                // Motes drifting up round the body as it knits together.
                float a = (float)fxRng.NextDouble() * Mathf.PI * 2f;
                Vector3 beside = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.55f;
                Fx.SpawnShard(player.transform.position + beside + Vector3.up * (0.2f + 0.5f * (float)fxRng.NextDouble()), new Vector3(0f, 0.9f, 0f), 0f, 0.07f + 0.06f * (float)fxRng.NextDouble(), 0.9f, body.FxColor(BodyTrait.Mend, fxRenderer.LiquidIndex));
                mendFxIn = 0.12f;
            }
        }

        void DrawMines()
        {
            if (Sim.Body == null || Sim.Body.Mines.Count == 0) return;
            var graft = Sim.Body.Graft(BodyTrait.DodgeMine);
            if (graft == null) return;
            mineRenderer ??= new MineRenderer(graft, materials);
            mineRenderer.Render(Sim.Body.Mines, Time.time, player.transform.position);
        }

        // Wings set the motor's air moves from the current level.
        void ApplyWings()
        {
            var motor = player.Motor;
            var w = config.razorWings;
            int level = w != null ? Mutations.Level(w) : 0;
            motor.AirJumps = w != null ? Mathf.RoundToInt(MutationConfig.PerLevel(w.airJumps, level)) : 0;
            motor.AirDashes = w != null ? Mathf.RoundToInt(MutationConfig.PerLevel(w.airDashes, level)) : 0;
            motor.FlightSeconds = w != null ? MutationConfig.PerLevel(w.flightSeconds, level) : 0f;
            motor.AirJumpHeight = w != null ? w.airJumpHeight : 0f;
            motor.FlightLift = w != null ? w.flightLift : 0f;
            if (Sim.Body != null && Sim.Body.AirJumps > 0)
            {
                motor.AirJumps += Sim.Body.AirJumps;
                motor.AirJumpHeight = Mathf.Max(motor.AirJumpHeight, Sim.Body.AirJumpHeight);
            }
        }

        void UpdateNewMutations(float dt)
        {
            if (Sim.Knockback != Vector3.zero) player.Motor?.Push(Sim.Knockback);
            Vector3 kick = Sim.TakeRecoil();
            if (kick != Vector3.zero && player.ControlEnabled) player.Motor?.Push(kick);

            if (Sim.Shell != null)
            {
                var s = Sim.Shell;
                if (s.BrokeThisTick)
                {
                    // Every plate shatters where it was.
                    Vector3 feet = player.transform.position;
                    int bits = fxRenderer.ColorIndex(config.snailShell.shieldColor);
                    for (int i = 0; i < shieldRenderer.Plates * 4; i++)
                    {
                        Vector3 from = shieldRenderer.PlateAt(i % shieldRenderer.Plates, feet, Time.time), off = from - feet;
                        off.y = 0f;
                        Fx.SpawnShard(from, off * (2f + 4f * (float)fxRng.NextDouble()) + Vector3.up * (2f + 3f * (float)fxRng.NextDouble()), 14f, 0.08f + 0.12f * (float)fxRng.NextDouble(), 0.9f, bits);
                    }
                }
                foreach (int id in s.ReflectedThisTick)
                {
                    if (Horde.IsAlive(id)) Fx.Spawn(Horde.Center(id), Horde.Radius(id), Horde.Radius(id) * 2.5f, 0.25f, shieldColor);
                    gun.OnMutationActed(shellIndex);
                }
            }
            if (Sim.Thorns != null && (Sim.Thorns.SplitsThisTick > 0 || Sim.Thorns.VolleysThisTick.Count > 0)) gun.OnMutationActed(thornsIndex);
            if (Sim.Jaws != null)
            {
                foreach (var at in Sim.Jaws.SwallowedThisTick)
                {
                    Fx.Spawn(at, 0.4f, 1.4f, 0.25f, jawsColor);
                    gun.OnMutationActed(jawsIndex);
                    if (feel != null) gun.Gulp(feel.gulpScale, feel.gulpDuration);
                }
                // The vacuum: rings that shrink into the mouth.
                vacuumFxIn -= dt;
                if (Sim.Jaws.Vacuuming && vacuumFxIn <= 0f)
                {
                    float r = MutationConfig.PerLevel(config.sandwormJaws.vacuumRadius, Mutations.Level(config.sandwormJaws));
                    Fx.Spawn(gun.MuzzlePosition, r * 1.2f, 0.3f, 0.45f, jawsColor, 0.04f);
                    vacuumFxIn = 0.3f;
                }
            }
        }

        readonly List<GroundWarning> warnings = new();
        HostileShotRenderer hostileRenderer;

        void OnHostileShot(Vector3 at, float burst, Color color)
        {
            int c = fxRenderer.ColorIndex(color);
            if (burst <= 0f) { Fx.Spawn(at, 0.15f, 0.7f, 0.18f, c); return; }
            Fx.Spawn(at + Vector3.up * 0.3f, burst * 0.5f, burst * 2f, 0.3f, fxRenderer.SoftIndex(color));
            for (int i = 0; i < 10; i++)
            {
                float a = (i + (float)fxRng.NextDouble()) * Mathf.PI * 0.2f;
                Fx.SpawnShard(at + Vector3.up * 0.2f, new Vector3(Mathf.Cos(a), 0.9f, Mathf.Sin(a)) * (burst * 2.4f), 14f, 0.1f + 0.08f * (float)fxRng.NextDouble(), 0.5f, c);
            }
            ShakeForExplosion(at, burst);
        }

        /// <summary>The healing flask (campaign). Null without one.</summary>
        public FlaskSim Flask { get; set; }
        /// <summary>Carrying something in both hands: no shooting, and this share of walking speed. 1: free.</summary>
        public float Burden { get; set; } = 1f;

        /// <summary>Share of walking speed, and no sprinting, but with both hands free. 1: as usual.</summary>
        public float Hobble { get; set; } = 1f;

        /// <summary>Stands the gun somewhere to shoot by itself, or gives it back (null).</summary>
        public void StandGun(Vector3? at)
        {
            Sim.GunStand = at;
            Sim.Gun.AutoAim = at != null || config.gun.startAutoAim;
            Sim.Gun.AutoFire = at != null || config.gun.startAutoFire;
            Sim.Gun.AutoLeavesCalm = at != null;
            Sim.Gun.Forget();   // a shot half squeezed when he left their hand isn't let off when he's back in it
        }

        /// <summary>A soft puff's colour, for SpawnShard.</summary>
        public int SoftFx(Color color) => fxRenderer.SoftIndex(color);

        /// <summary>Share of walking speed while drinking from it.</summary>
        public float FlaskPace { get; set; } = 1f;
        /// <summary>Speed through whatever they're standing in.</summary>
        public float WadePace { get; set; } = 1f;

        /// <summary>A few drops of blood from somewhere. Looks only.</summary>
        public void Drip(Vector3 at, int drops)
        {
            if (GameSettings.Gore && gore != null) gore.Spray(at, Vector3.up * 0.2f, drops, 1.2f, 0.8f, 0.7f);
        }

        /// <summary>Slows time for a moment, in real seconds.</summary>
        public void SlowTime(float seconds) => slowMoLeft = Mathf.Max(slowMoLeft, seconds);

        /// <summary>A very big body comes apart. Looks only.</summary>
        public void BurstOpen(Vector3 middle, float size)
        {
            if (config.gore != null)
            {
                int red = fxRenderer.SoftIndex(new Color(config.gore.blood.r, config.gore.blood.g, config.gore.blood.b, 0.75f));
                for (int i = 0; i < 14; i++)
                {
                    Vector3 way = Random.onUnitSphere;
                    Fx.SpawnShard(middle + way * (size * 0.3f), way * (size * (1.6f + Random.value)), 1.5f, size * (0.7f + 0.6f * Random.value), 0.5f + 0.4f * Random.value, red);
                }
            }
            follow?.AddShake(feel != null ? feel.unlockShake * 3f : 1f);
            if (GameSettings.Gore && gore != null) BurstGore(middle, size);
        }

        void OnEnemyKilled(int family, Vector3 at, bool byPlayer)
        {
            if (Horde.KillDriven) { if (byPlayer) LastKillTime = Time.time; return; }   // a warden dies in her own time
            float r = Horde.KillRadius;   // the creature's own size (elders are big)
            Fx.Spawn(at + Vector3.up * r, r, r * config.horde.deathPopScale, config.horde.deathPopDuration, deathPopColor[family]);
            if (feel == null) return;
            if (byPlayer) LastKillTime = Time.time;
            if (Horde.KillElder >= 0) follow?.AddShake(feel.unlockShake * 1.5f);
            for (int i = 0; i < feel.deathShards; i++)
            {
                float a = (float)fxRng.NextDouble() * Mathf.PI * 2f;
                float speed = feel.shardSpeed * (0.5f + 0.5f * (float)fxRng.NextDouble());
                var v = new Vector3(Mathf.Cos(a) * speed, feel.shardLift * (0.5f + (float)fxRng.NextDouble()), Mathf.Sin(a) * speed);
                Fx.SpawnShard(at + Vector3.up * r, v, feel.shardGravity, r * feel.shardSize, feel.shardDuration, deathPopColor[family]);
            }
        }

        // A mutation gained a level: the part grows in on the gun (GunController), the gun gulps
        // hard, a burst of the family's colour pops off the part and time slows for a beat.
        void OnMutationLevelChanged(int m, int level)
        {
            if (Quiet) return;   // ApplyBuild updates the gun once at the end
            if (!gun.ApplyMutations(Mutations) || feel == null) return;
            gun.Startle();
            gun.Gulp(feel.unlockGulpScale, feel.unlockGulpDuration, force: true);
            int family = config.families.IndexOf(Mutations.Config(m).family);
            int color = family >= 0 ? deathPopColor[family] : sparkColor;
            Vector3 at = gun.PartCenter(m);
            Fx.Spawn(at, feel.unlockBurstSize * 0.2f, feel.unlockBurstSize, feel.unlockBurstDuration, color);
            for (int i = 0; i < feel.unlockShards; i++)
            {
                var dir = new Vector3((float)fxRng.NextDouble() * 2f - 1f, (float)fxRng.NextDouble(), (float)fxRng.NextDouble() * 2f - 1f).normalized;
                float speed = feel.unlockShardSpeed * (0.5f + 0.5f * (float)fxRng.NextDouble());
                Fx.SpawnShard(at, dir * speed, feel.shardGravity, feel.unlockShardSize, feel.unlockBurstDuration * 1.5f, color);
            }
            if (follow != null)
            {
                follow.AddShake(feel.unlockShake);
                follow.KickFov(feel.unlockFovKick);
            }
            slowMoLeft = feel.unlockSlowMoSeconds;
        }

        // Unlock slow-mo, in real seconds: holds for the first half, then eases back to full speed.
        void UpdateSlowMo()
        {
            if (slowMoLeft <= 0f || GameMenu.Frozen) return;   // a menu owns the time scale while it's up
            if (Coop.Together)
            {
                // Everybody shares the one clock.
                slowMoLeft = 0f;
                Time.timeScale = 1f;
                return;
            }
            slowMoLeft -= Time.unscaledDeltaTime;
            float total = Mathf.Max(1e-3f, feel.unlockSlowMoSeconds);
            Time.timeScale = slowMoLeft <= 0f ? 1f : Mathf.Lerp(1f, feel.unlockSlowMo, Mathf.Clamp01(slowMoLeft / total * 2f));
        }

        readonly List<int> stood = new();

        // What killed them crowds round, but not through.
        void ClearBody(float dt)
        {
            Vector3 feet = player.transform.position, along = player.transform.forward * config.player.capsuleHeight;
            Horde.QueryRadius(feet + along * 0.5f, config.player.capsuleHeight * 0.5f + 1.5f, stood);
            foreach (int id in stood)
            {
                if (Horde.Driven[id]) continue;
                Vector3 p = Horde.Position[id] - feet;
                Vector3 off = p - along * Mathf.Clamp01(Vector3.Dot(p, along) / Mathf.Max(0.01f, along.sqrMagnitude));
                off.y = 0f;
                float want = Horde.Radius(id) + config.player.capsuleRadius + 0.1f, far = off.magnitude;
                if (far >= want) continue;
                Vector3 way = far > 0.02f ? off / far : player.transform.right;
                Horde.Nudge(id, way * Mathf.Min(want - far, 4f * dt));
            }
        }

        /// <summary>The player's been killed: it lands, and everything nearby takes a moment over it.</summary>
        void Slump()
        {
            SlowTime(feel != null ? feel.deathSlowSeconds : 0.5f);
            follow?.AddShake(feel != null ? feel.unlockShake * 2f : 0.6f);
            gun.Startle();
        }

        void OnDestroy()
        {
            tongueRenderer?.Dispose();
            if (slowMoLeft > 0f && !GameMenu.Frozen) Time.timeScale = 1f;
        }

        /// <summary>This frame's trigger and crosshair. The HUD tints the crosshair when an enemy is under it.</summary>
        public GunInput GunInput { get; private set; } = GunInput.None;
        /// <summary>Time.time of the last bullet hit and the last kill by the player, for the HUD's hit markers.</summary>
        public float LastHitTime { get; private set; } = -100f;
        /// <summary>The awake elder nearest the player within the territory's bar range, for the HUD's boss bar, or -1.</summary>
        public int BossBarElder { get; private set; } = -1;

        int FindBossBarElder()
        {
            if (Horde.Territory == null) return -1;
            int best = -1; float bestSq = config.territory.elderBarRange * config.territory.elderBarRange;
            void Look(int id)
            {
                if (!Horde.IsAlive(id) || Horde.Elder[id] < 0 || !Horde.Awake[id]) return;
                float sq = (Horde.Position[id] - player.transform.position).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = id; }
            }
            if (Sim.Territory != null) foreach (int id in Sim.Territory.ElderIds) Look(id);
            else for (int k = 0; k < Horde.Count; k++) Look(Horde.Live[k]);   // the host's, as they come into sight
            return best;
        }
        public float LastKillTime { get; private set; } = -100f;
        /// <summary>Another player's dead, and it was this one's doing.</summary>
        public void GotOne() => LastKillTime = Time.time;
        /// <summary>True when the player aims by hand (no autopilot, alive), so the crosshair is drawn.</summary>
        public bool ShowCrosshair => Armed && player.Autopilot == null && !Sim.Health.IsDead && !(Sim.Gun.AutoAim && Sim.Gun.AutoFire);
        float aimFaceLeft;
        readonly RaycastHit[] aimHits = new RaycastHit[16];

        // Over-the-shoulder aiming: a ray from the middle of the screen. The aim point is the first
        // enemy or piece of map it meets past the player, or the end of the gun's range.
        GunInput BuildGunInput()
        {
            var gi = GunInput.None;
            follow.OnTarget = 0f;
            if (!Armed || !player.ControlEnabled || player.Autopilot != null || player.Input == null) return gi;
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            bool padTrigger = pad != null && pad.rightTrigger.isPressed;
            // A click that captures the mouse isn't a shot.
            gi.trigger = player.Input.FireHeld && (locked || padTrigger) && Burden >= 1f && Sim.GunStand == null;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 chest = player.transform.position + Vector3.up * (config.player.capsuleHeight * 0.6f);
            // Start level with the player, so nothing between the camera and the player is aimed at.
            float start = Mathf.Max(0f, Vector3.Dot(chest - ray.origin, ray.direction));
            float end = start + GunInUse.range;
            float dist = end;
            int n = Physics.RaycastNonAlloc(ray.origin + ray.direction * start, ray.direction, aimHits, end - start, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = aimHits[i];
                if (h.collider.transform.IsChildOf(player.transform)) continue;
                dist = Mathf.Min(dist, start + h.distance);
            }
            if (Buttons.Pad && GameSettings.AimHelp) follow.OnTarget = Horde.NearLine(ray.origin, ray.direction, start, end, follow.SlowsWithin);
            int enemy = Horde.Raycast(ray.origin, ray.direction, start, dist, out float enemyDist);
            if (enemy >= 0) dist = enemyDist;
            // Stood on his legs, Pip picks for himself, whatever they're looking at.
            gi.aimEnemy = Sim.GunStand == null ? enemy : -1;
            gi.aimPoint = ray.origin + ray.direction * dist;
            return gi;
        }

        void ShakeForExplosion(Vector3 at, float radius)
        {
            float dist = Vector3.Distance(at, player.transform.position);
            follow.AddShake(feel.shakeExplosion * (1f - Mathf.Clamp01(dist / feel.shakeExplosionRange)));
        }

        bool IsOnScreen(Vector3 world)
        {
            Vector3 v = cam.WorldToViewportPoint(world);
            return v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
        }

        /// <summary>Debug: spawns enemies right away around the player.</summary>
        public void SpawnBurst(int count) => Sim.SpawnBurst(count, player.transform.position, isVisible);

        void Update()
        {
            if (config == null) return;
            UpdateSlowMo();
            BossBarElder = FindBossBarElder();
            float dt = Time.deltaTime;

            GunInput = BuildGunInput();
            aimFaceLeft = GunInput.trigger ? GunInUse.aimFaceHold : Mathf.Max(0f, aimFaceLeft - dt);
            bool aiming = aimFaceLeft > 0f && !Sim.Health.IsDead;
            player.FaceAim = aiming;
            gun.AimAtCrosshair = aiming;

            if (Sim.Body != null)
            {
                Vector3 facing = player.transform.forward;
                facing.y = 0f;
                Sim.Body.State = new BodyState { facing = facing.normalized, speed = player.Motor.Speed, airborne = player.Motor.Airborne, firing = GunInput.trigger };
                player.Motor.JumpScale = Sim.Body.JumpScale(player.GroundSlope);
            }
            Sim.Sprinting = player.Motor.Sprinting;
            Sim.Tick(dt, player.transform.position, gun.MuzzlePosition, isVisible, GunInput);

            gun.UpdateAim(dt);
            gun.Pressure = GunInUse.breath != null ? Sim.Gun.Breath.Air : GunInUse.burst != null ? Flare(dt) : GunInUse.payload != null || GunInUse.jet != null ? Sim.Gun.Ready01 : Sim.SporeFeed.Pressure;
            Steady(dt);
            Turn(dt);
            // Pip's eyes go wilder as he gets hungrier (or, without hunger, as the gun grows).
            gun.Crazed = Sim.Hunger != null ? Sim.Hunger.Fraction : maxTotalLevels > 0 ? (float)Mutations.TotalLevels / maxTotalLevels : 0f;
            gun.SetTongue(Sim.Tongue.IsOut, Sim.Tongue.Tip, Sim.Tongue.Reaching >= 0);   // the gun's rig applies it in LateUpdate
            foreach (var at in Sim.CrabPlates.SnapsThisTick)
            {
                float reach = (config.player.capsuleRadius + config.crabPlates.clawReach) * 2f;
                Fx.Spawn(at + Vector3.up * 0.3f, reach * 0.6f, reach, config.crabPlates.clawFxDuration, clawColor);
                gun.OnMutationActed(crabIndex);
            }
            if (Sim.Shock != null)
                foreach (var (a, b) in Sim.Shock.BoltsThisTick) { boltRenderer.Add(a, b); gun.OnMutationActed(shockIndex); }
            if (Sim.Spores != null)
                foreach (var (at, radius, duration) in Sim.Spores.DroppedThisTick)
                {
                    Fx.Spawn(at, radius, radius * 2f, duration, sporeColor, config.sporeCap.cloudHeight);
                    gun.OnMutationActed(sporeIndex);
                }

            if (Sim.Puffer != null && Sim.Puffer.BurstsThisTick > 0) gun.OnMutationActed(pufferIndex);
            if (Sim.Venom != null)
            {
                foreach (var (at, radius, duration) in Sim.Venom.PuddlesThisTick)
                {
                    Fx.Spawn(at + Vector3.up * 0.05f, radius, radius * 2f, duration, venomColor, config.venomSacs.puddleHeight);
                    gun.OnMutationActed(venomIndex);
                }
                foreach (int id in Sim.Venom.SpreadThisTick)
                    Fx.Spawn(Horde.Center(id), Horde.Radius(id), Horde.Radius(id) * 2.2f, config.horde.deathPopDuration, venomColor);
            }
            if (Sim.Spores != null)
                foreach (int id in Sim.Spores.CharmedThisTick)
                    Fx.Spawn(Horde.Center(id), Horde.Radius(id), Horde.Radius(id) * 3f, config.horde.deathPopDuration * 1.5f, allyColor);
            foreach (int id in Sim.CrabPlates.ThrownThisTick) gun.OnMutationActed(crabIndex);
            UpdateNewMutations(dt);
            UpdateBody();

            Fx.Tick(dt);
            if (Sim.Health.IsDead) ClearBody(dt);
            TickGore(dt);
            boltRenderer?.Tick(dt);
        }

        void LateUpdate()
        {
            if (config == null) return;
            hordeRenderer.Render(Time.time, cam);
            morselRenderer?.Render(Time.time);
            if (Sim.Shell != null) shieldRenderer?.Render(player.transform.position, Sim.Shell, !Sim.Health.IsDead, Time.time, Time.deltaTime);
            fxRenderer.Render(Time.time);
            DrawGore();
            sporeRenderer.Render(Time.time);
            payloadRenderer.Render(Time.time, player.transform.position);
            boltRenderer?.Render();
            DrawMines();
            warnings.Clear();
            if (Sim.Toad != null) warnings.AddRange(Sim.Toad.Warnings);
            if (Sim.Brassback != null) warnings.AddRange(Sim.Brassback.Warnings);
            if (Sim.Thief != null) warnings.AddRange(Sim.Thief.Warnings);
            foreach (var b in Sim.Bosses) warnings.AddRange(b.Warnings);
            foreach (var r in Sim.Roads) warnings.AddRange(r.Warnings);
            if (Sim.Elites != null) warnings.AddRange(Sim.Elites.Warnings);
            if (Sim.Shots != null)
            {
                if (hostileRenderer == null)
                {
                    hostileRenderer = new HostileShotRenderer(Sim.Shots, materials);
                    Sim.Shots.Ended += OnHostileShot;
                }
                warnings.AddRange(Sim.Shots.Warnings);
                hostileRenderer.Render(Time.time);
            }
            foreach (var v in Sim.Vaults) if (v.Here) warnings.AddRange(v.Warnings);
            if (PartySite.Current is { } party && party.Fence is { } fence) warnings.Insert(0, fence);
            slamWarnings?.Render(Time.time, warnings);
            UpdateTongueVisual();
        }

        // A rigged gun model stretches its own first tongue. These are the rest.
        void UpdateTongueVisual()
        {
            tongueRenderer.Clear();
            var t = Sim.Tongue;
            for (int i = gun.HasTongueRig ? 1 : 0; i < t.Count; i++)
                if (t.IsOutAt(i)) tongueRenderer.Add(gun.MuzzlePosition, t.TipAt(i), Time.time + i * 1.7f);
            tongueRenderer.Draw();
        }
    }
}
