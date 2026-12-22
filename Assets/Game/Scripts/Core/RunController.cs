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
        Transform tongueVisual;
        int[] deathPopColor;
        int explosionColor, clawColor, sporeColor, sparkColor;
        FeelConfig feel;
        int crabIndex = -1, shockIndex = -1, sporeIndex = -1, pufferIndex = -1, venomIndex = -1;
        int venomColor, allyColor;
        int shellIndex = -1, wingsIndex = -1, thornsIndex = -1, jawsIndex = -1, platesIndex = -1;
        int featherColor, jawsColor, slamColor, shieldColor;
        Transform shieldBubble;
        Material shieldMaterial;
        float vacuumFxIn;
        readonly List<Transform> extraTongues = new();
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

        public void Init(GameConfig gameConfig, PlayerController playerController, PlayerHealth health, Camera camera, MaterialFactory mats, GroundMap ground = null, bool territories = true)
        {
            config = gameConfig;
            materials = mats;
            player = playerController;
            cam = camera;
            isVisible = IsOnScreen;

            Sim = new RunSim(config, health, ground: ground, territories: territories);
            Fx = new FxSim(FxCapacity) { Ground = Horde.Ground };

            // Visuals.
            hordeRenderer = new HordeRenderer(Horde, config.horde, mats, config.venomSacs, config.sporeCap);
            if (Sim.Morsels != null) morselRenderer = new MorselRenderer(Sim.Morsels, config, mats);
            // The gun gulps whenever something actually goes down its throat: a morsel, or a tongue catch.
            Sim.Eating.Eaten += (family, count) => { if (feel != null) gun.Gulp(feel.gulpScale, feel.gulpDuration); };
            Sim.Health.Damaged += taken => gun.Flinch();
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

            tongueVisual = mats.Primitive(PrimitiveType.Cube, config.tongue.tongueColor, transform, "Tongue", keepCollider: false).transform;
            tongueVisual.gameObject.SetActive(false);

            Horde.Killed += OnEnemyKilled;
            if (config.territory != null)
            {
                int wakeColor = fxRenderer.ColorIndex(config.territory.alertColor);
                // A flash over its head the moment a calm creature notices you.
                int slamColor = fxRenderer.ColorIndex(config.territory.slamWarningColor);
                // A flat ring on the ground that grows to where an elder's slam will land, over its wind-up.
                Horde.SlamStarted += (id, radius, windup) =>
                    Fx.Spawn(Horde.Position[id] + Vector3.up * 0.1f, radius * 0.3f, radius * 2f, windup, slamColor, 0.03f);
                Horde.Woke += id =>
                {
                    Vector3 head = Horde.Center(id) + Vector3.up * (Horde.Radius(id) * 1.6f);
                    if (IsOnScreen(head)) Fx.Spawn(head, config.territory.alertFxSize * 0.3f, config.territory.alertFxSize, config.territory.alertFxDuration, wakeColor);
                };
            }
            Horde.Exploded += (at, radius) =>
                Fx.Spawn(at, radius * 0.5f, radius * 2f, config.horde.explosionFxDuration, explosionColor);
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

            if (config.snailShell != null)
            {
                shieldBubble = materials.Primitive(PrimitiveType.Sphere, Color.white, transform, "Shield", keepCollider: false).transform;
                shieldMaterial = new Material(materials.GetTransparent(config.snailShell.shieldColor));
                var r = shieldBubble.GetComponent<Renderer>();
                r.sharedMaterial = shieldMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shieldBubble.gameObject.SetActive(false);
            }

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

        /// <summary>The gun Pip is in.</summary>
        public GunConfig GunInUse { get; private set; }

        SporeRenderer sporeRenderer;
        PayloadRenderer payloadRenderer;

        // The squid's ink: a cloud of it thrown out along the blast, and drops that fall.
        void OnInk(Vector3 from, Vector3 dir)
        {
            var jet = GunInUse.jet;
            if (jet == null) return;
            int cloud = fxRenderer.SoftIndex(jet.ink, jet.puffShader), drops = fxRenderer.ColorIndex(jet.drops);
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
            int steam = fxRenderer.SoftIndex(spin.steamColor, spin.puffShader);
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
            player.Motor.Pace = drawing ? b.pace : heavy != null ? Mathf.Lerp(1f, heavy.pace, Sim.Gun.Spin.Speed) : GunInUse.payload != null && aimFaceLeft > 0f ? GunInUse.payload.pace : 1f;
            if (follow == null) return;
            follow.ZoomTo = zoomLeft > 0f ? b.zoom : 1f;
            if (b != null) follow.ZoomSharpness = b.zoomSharpness;
        }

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
                foreach (var id in Campaign.Surgery.Apply(build, Sim, campaign))
                    Debug.LogWarning($"The save has a graft this version doesn't know: {id}. It's kept in the save but not fitted.");
                ApplyWings();
                gun.ApplyMutations(Mutations, settled: true);
            }
            finally { Quiet = false; }
        }

        public int FxColor(Color color) => fxRenderer.ColorIndex(color);

        readonly List<Transform> mineVisuals = new();
        float mendFxIn;

        // The body graft: dodge mines on the ground and a flash when a hit is braced.
        void UpdateBody()
        {
            var body = Sim.Body;
            if (body == null) return;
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
                Fx.Spawn(player.transform.position + Vector3.up * 0.1f, 1.4f, 0.4f, 0.5f, body.FxColor(BodyTrait.Mend, fxRenderer.ColorIndex), 0.1f);
                mendFxIn = 0.6f;
            }
            var minesGraft = body.Graft(BodyTrait.DodgeMine);
            for (int i = 0; i < Mathf.Max(body.Mines.Count, mineVisuals.Count); i++)
            {
                if (i >= mineVisuals.Count)
                    mineVisuals.Add(materials.Primitive(PrimitiveType.Sphere, minesGraft.graftColor, transform, "Dodge Mine", keepCollider: false).transform);
                bool show = i < body.Mines.Count;
                if (mineVisuals[i].gameObject.activeSelf != show) mineVisuals[i].gameObject.SetActive(show);
                if (!show) continue;
                var mine = body.Mines[i];
                bool armed = mine.age >= minesGraft.mineArmTime;
                mineVisuals[i].position = mine.at + Vector3.up * 0.15f;
                mineVisuals[i].localScale = Vector3.one * (armed ? 0.4f + 0.06f * Mathf.Sin(Time.time * 14f) : 0.25f);
            }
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
                bool show = s.Shield > 0f && !Sim.Health.IsDead;
                if (shieldBubble.gameObject.activeSelf != show) shieldBubble.gameObject.SetActive(show);
                if (show)
                {
                    float size = config.snailShell.bubbleSize * (0.85f + 0.15f * s.Shield01) * (1f + 0.08f * s.Flash01);
                    shieldBubble.position = player.transform.position + Vector3.up * (config.player.capsuleHeight * 0.5f);
                    shieldBubble.localScale = Vector3.one * size;
                    var c = config.snailShell.shieldColor;
                    c.a = Mathf.Lerp(c.a * (0.5f + 0.5f * s.Shield01), Mathf.Min(1f, c.a * 3f), s.Flash01);
                    shieldMaterial.SetColor("_BaseColor", c);
                }
                if (s.BrokeThisTick)
                {
                    Vector3 mid = player.transform.position + Vector3.up * (config.player.capsuleHeight * 0.5f);
                    Fx.Spawn(mid, config.snailShell.bubbleSize, config.snailShell.bubbleSize * 1.6f, 0.3f, shieldColor);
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

        void OnEnemyKilled(int family, Vector3 at, bool byPlayer)
        {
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
            slowMoLeft -= Time.unscaledDeltaTime;
            float total = Mathf.Max(1e-3f, feel.unlockSlowMoSeconds);
            Time.timeScale = slowMoLeft <= 0f ? 1f : Mathf.Lerp(1f, feel.unlockSlowMo, Mathf.Clamp01(slowMoLeft / total * 2f));
        }

        void OnDestroy()
        {
            if (shieldMaterial != null) Destroy(shieldMaterial);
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
            var t = Sim.Territory;
            if (t == null) return -1;
            int best = -1; float bestSq = config.territory.elderBarRange * config.territory.elderBarRange;
            foreach (int id in t.ElderIds)
            {
                if (!Horde.IsElder(id) || !Horde.Awake[id]) continue;
                float sq = (Horde.Position[id] - player.transform.position).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = id; }
            }
            return best;
        }
        public float LastKillTime { get; private set; } = -100f;
        /// <summary>True when the player aims by hand (no autopilot, alive), so the crosshair is drawn.</summary>
        public bool ShowCrosshair => Armed && player.Autopilot == null && !Sim.Health.IsDead && !(Sim.Gun.AutoAim && Sim.Gun.AutoFire);
        float aimFaceLeft;
        readonly RaycastHit[] aimHits = new RaycastHit[16];

        // Over-the-shoulder aiming: a ray from the middle of the screen. The aim point is the first
        // enemy or piece of map it meets past the player, or the end of the gun's range.
        GunInput BuildGunInput()
        {
            var gi = GunInput.None;
            if (!Armed || !player.ControlEnabled || player.Autopilot != null || player.Input == null) return gi;
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            bool padTrigger = pad != null && pad.rightTrigger.isPressed;
            // A click that captures the mouse isn't a shot.
            gi.trigger = player.Input.FireHeld && (locked || padTrigger);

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
            int enemy = Horde.Raycast(ray.origin, ray.direction, start, dist, out float enemyDist);
            if (enemy >= 0) dist = enemyDist;
            gi.aimEnemy = enemy;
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
            TickGore(dt);
            boltRenderer?.Tick(dt);
        }

        void LateUpdate()
        {
            if (config == null) return;
            hordeRenderer.Render(Time.time);
            morselRenderer?.Render(Time.time);
            fxRenderer.Render();
            DrawGore();
            sporeRenderer.Render(Time.time);
            payloadRenderer.Render(Time.time, player.transform.position);
            boltRenderer?.Render();
            UpdateTongueVisual();
        }

        // Level 3 tongues beyond the gun's own: plain stretched cubes from the mouth to each tip.
        void DrawExtraTongues()
        {
            var t = Sim.Tongue;
            for (int i = 1; i < Mathf.Max(t.Count, extraTongues.Count + 1); i++)
            {
                if (i - 1 >= extraTongues.Count)
                    extraTongues.Add(materials.Primitive(PrimitiveType.Cube, config.tongue.tongueColor, transform, "Tongue" + i, keepCollider: false).transform);
                var cube = extraTongues[i - 1];
                bool show = i < t.Count && t.IsOutAt(i);
                if (cube.gameObject.activeSelf != show) cube.gameObject.SetActive(show);
                if (!show) continue;
                Vector3 from = gun.MuzzlePosition, d = t.TipAt(i) - from;
                float len = d.magnitude;
                if (len < 1e-3f) continue;
                float w = config.tongue.tongueWidth;
                cube.SetPositionAndRotation(from + d * 0.5f, Quaternion.LookRotation(d / len, Vector3.up));
                cube.localScale = new Vector3(w, w * 0.5f, len);
            }
        }

        void UpdateTongueVisual()
        {
            // A rigged gun model stretches its own tongue; the cube is the placeholder for the rest.
            bool show = Sim.Tongue.IsOut && !gun.HasTongueRig;
            if (tongueVisual.gameObject.activeSelf != show) tongueVisual.gameObject.SetActive(show);
            if (!show) { DrawExtraTongues(); return; }

            Vector3 from = gun.MuzzlePosition;
            Vector3 to = Sim.Tongue.Tip;
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 1e-3f) return;
            float w = config.tongue.tongueWidth;
            tongueVisual.SetPositionAndRotation(from + d * 0.5f, Quaternion.LookRotation(d / len, Vector3.up));
            tongueVisual.localScale = new Vector3(w, w * 0.5f, len);
            DrawExtraTongues();
        }
    }
}
