using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Owns one run's simulation and ticks it in a fixed order:
    /// spawner, horde, gun, tongue, claws, bullets, effects, then rendering in LateUpdate.
    /// </summary>
    public class RunController : MonoBehaviour
    {
        // Effect slots are purely visual, so this is a safe ceiling, not a tuning value.
        const int FxCapacity = 1024;
        const int BoltCapacity = 128;

        GameConfig config;
        PlayerHealth playerHealth;
        PlayerController player;
        Camera cam;
        GunController gun;

        HordeRenderer hordeRenderer;
        FxRenderer fxRenderer;
        int[] deathPopColor;
        int explosionColor;
        int clawColor;
        Transform tongueVisual;
        BoltRenderer boltRenderer;
        int sporeColor;
        FeelConfig feel;
        int sparkColor;
        ThirdPersonCamera follow;
        // Visual-only randomness, kept apart from the sim's seeded RNG so effects never change a replay.
        readonly System.Random fxRng = new();
        System.Func<Vector3, bool> isVisible;

        public HordeSim Horde { get; private set; }
        public BulletSim Bullets { get; private set; }
        public SpawnerSim Spawner { get; private set; }
        public EatingTracker Eating { get; private set; }
        public MutationSystem Mutations { get; private set; }
        public TongueSim Tongue { get; private set; }
        public CrabPlatesSim CrabPlates { get; private set; }
        public FxSim Fx { get; private set; }
        public ShockTentacleSim Shock { get; private set; }
        public SporeCapSim Spores { get; private set; }
        public GunController Gun => gun;
        public GameConfig Config => config;
        public PlayerHealth PlayerHealth => playerHealth;

        /// <summary>True while tongue and bomb sacs are both at least level 1.</summary>
        public bool TongueBombComboActive =>
            config.tongueBombCombo != null && Mutations.Level(config.tongue) > 0 && Mutations.Level(config.bombSacs) > 0;

        public void Init(GameConfig gameConfig, PlayerController playerController, PlayerHealth health, Camera camera, MaterialFactory mats)
        {
            config = gameConfig;
            player = playerController;
            playerHealth = health;
            cam = camera;
            float half = config.arena.size * 0.5f;

            Horde = new HordeSim(config.horde, config.families, half);
            Bullets = new BulletSim(config.gun.bulletCapacity, half);
            Spawner = new SpawnerSim(config.spawner, Horde, config.families);
            Eating = new EatingTracker(config.families.Count);
            var mutationList = new List<MutationConfig> { config.tongue, config.bombSacs, config.crabPlates };
            // The newer mutations are optional, so a config without them still runs.
            foreach (MutationConfig m in new MutationConfig[] { config.pufferSpikes, config.shockTentacle, config.sporeCap, config.venomSacs })
                if (m != null) mutationList.Add(m);
            Mutations = new MutationSystem(mutationList, config.families, Eating);
            Tongue = new TongueSim(config.tongue, Horde);
            CrabPlates = new CrabPlatesSim(config.crabPlates, Horde);
            if (config.shockTentacle != null) Shock = new ShockTentacleSim(config.shockTentacle, Horde);
            if (config.sporeCap != null) Spores = new SporeCapSim(config.sporeCap, Horde);
            Fx = new FxSim(FxCapacity);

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

            feel = config.feel;
            follow = cam.GetComponent<ThirdPersonCamera>();
            if (feel != null)
            {
                sparkColor = fxRenderer.ColorIndex(feel.hitSparkColor);
                if (follow != null)
                {
                    follow.SetFeel(feel);
                    player.Dashed += () => follow.KickFov(feel.dashFovKick);
                    playerHealth.Damaged += taken => follow.AddShake(taken * feel.shakePerDamage);
                    Horde.Exploded += ShakeForExplosion;
                }
            }

            Horde.Killed += OnEnemyKilled;
            Horde.Exploded += (at, radius) =>
                Fx.Spawn(at, radius * 0.5f, radius * 2f, config.horde.explosionFxDuration, explosionColor);
            Bullets.Hit += OnBulletHit;

            var gunGo = new GameObject("Gun");
            gunGo.transform.SetParent(transform, false);
            gun = gunGo.AddComponent<GunController>();
            gun.Init(config.gun, Horde, Bullets, player.transform, mats);
            gun.ApplyMutations(Mutations);  // Hides module meshes that aren't unlocked yet.

            tongueVisual = mats.Primitive(PrimitiveType.Cube, config.tongue.tongueColor, transform, "Tongue", keepCollider: false).transform;
            tongueVisual.gameObject.SetActive(false);

            Mutations.LevelChanged += OnMutationLevelChanged;

            isVisible = IsOnScreen;
        }

        void OnEnemyKilled(int family, Vector3 at, bool byPlayer)
        {
            if (byPlayer) Eating.Eat(family);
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

        void OnBulletHit(Vector3 at, int enemy, bool secondary)
        {
            if (feel != null) Fx.Spawn(at, feel.hitSparkSize * 0.3f, feel.hitSparkSize, feel.hitSparkDuration, sparkColor);

            if (config.venomSacs != null)
            {
                int venom = Mutations.Level(config.venomSacs);
                if (venom > 0)
                    Horde.Poison(enemy, MutationConfig.PerLevel(config.venomSacs.damagePerSecond, venom),
                        MutationConfig.PerLevel(config.venomSacs.duration, venom));
            }

            // Spines are secondary, so they never burst into more spines or more blasts.
            if (secondary) return;
            if (config.pufferSpikes != null)
            {
                int puffer = Mutations.Level(config.pufferSpikes);
                if (puffer > 0) FireSpines(at, Horde.FamilyConfig(Horde.Family[enemy]).radius, puffer);
            }

            int level = Mutations.Level(config.bombSacs);
            if (level <= 0) return;
            Horde.Explode(at,
                MutationConfig.PerLevel(config.bombSacs.radius, level),
                MutationConfig.PerLevel(config.bombSacs.damage, level),
                0f, byPlayer: true, PlayerTarget);
        }

        void ShakeForExplosion(Vector3 at, float radius)
        {
            float dist = Vector3.Distance(at, player.transform.position);
            follow.AddShake(feel.shakeExplosion * (1f - Mathf.Clamp01(dist / feel.shakeExplosionRange)));
        }

        void FireSpines(Vector3 at, float enemyRadius, int level)
        {
            var c = config.pufferSpikes;
            int count = Mathf.RoundToInt(MutationConfig.PerLevel(c.spineCount, level));
            float damage = MutationConfig.PerLevel(c.spineDamage, level);
            // Start just outside the enemy that was hit so the ring doesn't all land on it.
            float start = enemyRadius + c.spineRadius;
            float turn = Horde.NextRandom() * Mathf.PI * 2f;
            for (int i = 0; i < count; i++)
            {
                float a = turn + i * Mathf.PI * 2f / count;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Bullets.Fire(at + dir * start, dir * c.spineSpeed, damage, c.spineRadius, c.spineLifetime, isSecondary: true);
            }
        }

        void OnMutationLevelChanged(int mutation, int level)
        {
            gun.ApplyMutations(Mutations);
            playerHealth.DamageMultiplier = CrabPlates.DamageMultiplier(Mutations.Level(config.crabPlates));
        }

        bool IsOnScreen(Vector3 world)
        {
            Vector3 v = cam.WorldToViewportPoint(world);
            return v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
        }

        public PlayerTarget PlayerTarget => new()
        {
            position = player.transform.position,
            radius = config.player.capsuleRadius,
            height = config.player.capsuleHeight,
        };

        /// <summary>Debug: spawns enemies right away around the player.</summary>
        public void SpawnBurst(int count) => Spawner.SpawnBurst(count, player.transform.position, isVisible);

        void Update()
        {
            if (config == null) return;
            float dt = Time.deltaTime;
            bool alive = !playerHealth.IsDead;
            var target = PlayerTarget;

            Spawner.Enabled = alive;
            Spawner.Tick(dt, target.position, isVisible);

            float damage = Horde.Tick(dt, target);
            if (damage > 0f) playerHealth.TakeDamage(damage);

            gun.Tick(dt, alive);
            Tongue.Tick(dt, alive ? Mutations.Level(config.tongue) : 0, gun.MuzzlePosition, target.position,
                TongueBombComboActive ? config.tongueBombCombo : null, target);
            gun.SetTongue(Tongue.IsOut, Tongue.Tip);   // the gun's rig applies it in LateUpdate
            CrabPlates.Tick(dt, alive ? Mutations.Level(config.crabPlates) : 0, target);
            foreach (var at in CrabPlates.SnapsThisTick)
            {
                float reach = (config.player.capsuleRadius + config.crabPlates.clawReach) * 2f;
                Fx.Spawn(at + Vector3.up * 0.3f, reach * 0.6f, reach, config.crabPlates.clawFxDuration, clawColor);
            }

            if (Shock != null)
            {
                Shock.Tick(dt, alive ? Mutations.Level(config.shockTentacle) : 0, gun.MuzzlePosition, target.position);
                foreach (var (a, b) in Shock.BoltsThisTick) boltRenderer.Add(a, b);
            }
            if (Spores != null)
            {
                Spores.Tick(dt, alive ? Mutations.Level(config.sporeCap) : 0, target.position);
                foreach (var (at, radius, duration) in Spores.DroppedThisTick)
                    Fx.Spawn(at, radius, radius * 2f, duration, sporeColor, config.sporeCap.cloudHeight);
            }

            Bullets.Tick(dt, Horde);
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
            bool show = Tongue.IsOut && !gun.HasTongueRig;
            if (tongueVisual.gameObject.activeSelf != show) tongueVisual.gameObject.SetActive(show);
            if (!show) return;

            Vector3 from = gun.MuzzlePosition;
            Vector3 to = Tongue.Tip;
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 1e-3f) return;
            float w = config.tongue.tongueWidth;
            tongueVisual.SetPositionAndRotation(from + d * 0.5f, Quaternion.LookRotation(d / len, Vector3.up));
            tongueVisual.localScale = new Vector3(w, w * 0.5f, len);
        }
    }
}
