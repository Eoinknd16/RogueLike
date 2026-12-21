using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The live game's view of a run. All gameplay lives in <see cref="RunSim"/>; this ticks it with the
    /// real player and gun positions, then draws it: enemies, bullets, effects, the gun and its tongue,
    /// plus game feel (sparks, shards, shake, kicks).
    /// </summary>
    public class RunController : MonoBehaviour
    {
        // Effect slots are purely visual, so these are safe ceilings, not tuning values.
        const int FxCapacity = 1024;
        const int BoltCapacity = 128;

        GameConfig config;
        PlayerController player;
        Camera cam;
        GunController gun;

        HordeRenderer hordeRenderer;
        FxRenderer fxRenderer;
        BoltRenderer boltRenderer;
        Transform tongueVisual;
        int[] deathPopColor;
        int explosionColor, clawColor, sporeColor, sparkColor;
        FeelConfig feel;
        int crabIndex = -1, shockIndex = -1, sporeIndex = -1;
        float slowMoLeft;
        ThirdPersonCamera follow;
        // Visual-only randomness, kept apart from the sim's seeded RNG so effects never change a replay.
        readonly System.Random fxRng = new();
        System.Func<Vector3, bool> isVisible;

        public RunSim Sim { get; private set; }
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

        public void Init(GameConfig gameConfig, PlayerController playerController, PlayerHealth health, Camera camera, MaterialFactory mats, GroundMap ground = null)
        {
            config = gameConfig;
            player = playerController;
            cam = camera;
            isVisible = IsOnScreen;

            Sim = new RunSim(config, health, ground: ground);
            Fx = new FxSim(FxCapacity);

            // Visuals.
            hordeRenderer = new HordeRenderer(Horde, config.horde, mats, config.venomSacs);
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
            gun.Init(config.gun, Horde, Sim.Gun, player.transform, mats);
            Sim.Gun.Fired += gun.OnFired;
            gun.ApplyMutations(Mutations);  // Hides module meshes that aren't unlocked yet.

            tongueVisual = mats.Primitive(PrimitiveType.Cube, config.tongue.tongueColor, transform, "Tongue", keepCollider: false).transform;
            tongueVisual.gameObject.SetActive(false);

            Horde.Killed += OnEnemyKilled;
            Horde.Exploded += (at, radius) =>
                Fx.Spawn(at, radius * 0.5f, radius * 2f, config.horde.explosionFxDuration, explosionColor);
            Mutations.LevelChanged += OnMutationLevelChanged;
            crabIndex = config.crabPlates != null ? Mutations.IndexOf(config.crabPlates) : -1;
            shockIndex = config.shockTentacle != null ? Mutations.IndexOf(config.shockTentacle) : -1;
            sporeIndex = config.sporeCap != null ? Mutations.IndexOf(config.sporeCap) : -1;

            // Game feel.
            feel = config.feel;
            follow = cam.GetComponent<ThirdPersonCamera>();
            if (feel != null)
            {
                sparkColor = fxRenderer.ColorIndex(feel.hitSparkColor);
                Sim.BulletHit += at => Fx.Spawn(at, feel.hitSparkSize * 0.3f, feel.hitSparkSize, feel.hitSparkDuration, sparkColor);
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

        void OnEnemyKilled(int family, Vector3 at, bool byPlayer)
        {
            float r = config.families[family].radius;
            Fx.Spawn(at + Vector3.up * r, r, r * config.horde.deathPopScale, config.horde.deathPopDuration, deathPopColor[family]);
            if (feel == null) return;
            if (byPlayer) gun.Gulp(feel.gulpScale, feel.gulpDuration);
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
            if (!gun.ApplyMutations(Mutations) || feel == null) return;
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
            if (slowMoLeft <= 0f) return;
            slowMoLeft -= Time.unscaledDeltaTime;
            float total = Mathf.Max(1e-3f, feel.unlockSlowMoSeconds);
            Time.timeScale = slowMoLeft <= 0f ? 1f : Mathf.Lerp(1f, feel.unlockSlowMo, Mathf.Clamp01(slowMoLeft / total * 2f));
        }

        void OnDestroy()
        {
            if (slowMoLeft > 0f) Time.timeScale = 1f;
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
            float dt = Time.deltaTime;

            Sim.Tick(dt, player.transform.position, gun.MuzzlePosition, isVisible);

            gun.UpdateAim(dt);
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

            Fx.Tick(dt);
            boltRenderer?.Tick(dt);
        }

        void LateUpdate()
        {
            if (config == null) return;
            hordeRenderer.Render(Time.time);
            fxRenderer.Render();
            boltRenderer?.Render();
            UpdateTongueVisual();
        }

        void UpdateTongueVisual()
        {
            // A rigged gun model stretches its own tongue; the cube is the placeholder for the rest.
            bool show = Sim.Tongue.IsOut && !gun.HasTongueRig;
            if (tongueVisual.gameObject.activeSelf != show) tongueVisual.gameObject.SetActive(show);
            if (!show) return;

            Vector3 from = gun.MuzzlePosition;
            Vector3 to = Sim.Tongue.Tip;
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 1e-3f) return;
            float w = config.tongue.tongueWidth;
            tongueVisual.SetPositionAndRotation(from + d * 0.5f, Quaternion.LookRotation(d / len, Vector3.up));
            tongueVisual.localScale = new Vector3(w, w * 0.5f, len);
        }
    }
}
