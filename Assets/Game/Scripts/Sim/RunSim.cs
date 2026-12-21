using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// One run's gameplay with no GameObjects or rendering: spawning, enemies, the gun, bullets,
    /// eating, mutations and their effects, and the player's health. RunController drives it in the
    /// live game and draws it; the pacing bot drives it headless to play whole runs in seconds.
    /// </summary>
    public sealed class RunSim
    {
        public GameConfig Config { get; }
        public HordeSim Horde { get; }
        public BulletSim Bullets { get; }
        public SpawnerSim Spawner { get; }
        /// <summary>Null when the config has no territories (everything hunts the player).</summary>
        public TerritorySim Territory { get; }
        public EatingTracker Eating { get; }
        /// <summary>Null when the config has no eating settings (every kill is eaten straight away).</summary>
        public MorselSim Morsels { get; }
        public MutationSystem Mutations { get; }
        public GunSim Gun { get; }
        public TongueSim Tongue { get; }
        public CrabPlatesSim CrabPlates { get; }
        /// <summary>Null when the config has no shock tentacle.</summary>
        public ShockTentacleSim Shock { get; }
        /// <summary>Null when the config has no spore cap.</summary>
        public SporeCapSim Spores { get; }
        public PlayerHealth Health { get; }
        /// <summary>Pip's hunger. Null when the config has no hunger settings.</summary>
        public HungerSim Hunger { get; }

        /// <summary>Seconds of run time simulated so far.</summary>
        public float Time { get; private set; }
        /// <summary>Creatures the player has killed this run, and how many of them were elders.</summary>
        public int Kills { get; private set; }
        public int EldersSlain { get; private set; }
        Vector3 lastFeet;

        /// <summary>A bullet hit an enemy here. For hit sparks.</summary>
        public event Action<Vector3> BulletHit;

        /// <summary>True while tongue and bomb sacs are both at least level 1.</summary>
        public bool TongueBombComboActive =>
            Config.tongueBombCombo != null && Mutations.Level(Config.tongue) > 0 && Mutations.Level(Config.bombSacs) > 0;

        /// <param name="health">The player's health. A new one is made when null.</param>
        /// <param name="seed">Overrides the horde's random seed, so runs can differ.</param>
        /// <param name="ground">The map's walkable ground. Null plays on the flat square arena.</param>
        /// <param name="territories">Use the config's territories (main mode). The headless pacing bot turns this off: it plays the flat arena.</param>
        public RunSim(GameConfig config, PlayerHealth health = null, int? seed = null, GroundMap ground = null, bool territories = true)
        {
            Config = config;
            float half = ground != null ? ground.MaxExtent : config.arena.size * 0.5f;

            Health = health ?? new PlayerHealth();
            if (health == null) Health.Init(config.player.maxHealth);

            Horde = new HordeSim(config.horde, config.families, half, seed);
            Horde.Ground = ground;
            Bullets = new BulletSim(config.gun.bulletCapacity, half);
            Bullets.Ground = ground;
            Spawner = new SpawnerSim(config.spawner, Horde, config.families);
            if (territories && config.territory != null)
            {
                Horde.Territory = config.territory;
                Territory = new TerritorySim(config.territory, Horde, config.families, half);
                Spawner.RateScale = config.territory.hunterRateScale;
            }
            Eating = new EatingTracker(config.families.Count);
            if (config.eating != null)
            {
                Morsels = new MorselSim(config.eating) { Ground = ground };
                Morsels.Eaten += (family, worth, levels, at) => Feed(family, worth, levels);
            }

            var mutationList = new List<MutationConfig> { config.tongue, config.bombSacs, config.crabPlates };
            // The newer mutations are optional, so a config without them still runs.
            foreach (MutationConfig m in new MutationConfig[] { config.pufferSpikes, config.shockTentacle, config.sporeCap, config.venomSacs })
                if (m != null) mutationList.Add(m);
            Mutations = new MutationSystem(mutationList, config.families, Eating);

            Gun = new GunSim(config.gun, Horde, Bullets);
            Tongue = new TongueSim(config.tongue, Horde);
            CrabPlates = new CrabPlatesSim(config.crabPlates, Horde);
            if (config.shockTentacle != null) Shock = new ShockTentacleSim(config.shockTentacle, Horde);
            if (config.sporeCap != null) Spores = new SporeCapSim(config.sporeCap, Horde);

            if (config.hunger != null && config.hunger.stages.Count > 0) Hunger = new HungerSim(config.hunger);

            Horde.Killed += OnEnemyKilled;
            // Every shot is loud: calm creatures nearby wake up.
            if (Territory != null) Gun.Fired += () => Horde.Noise(lastFeet, config.territory.shotNoiseRadius);
            Bullets.Hit += OnBulletHit;
            Mutations.LevelChanged += (m, level) =>
            {
                Health.DamageMultiplier = CrabPlates.DamageMultiplier(Mutations.Level(config.crabPlates));
                Hunger?.SetLevels(Mutations.TotalLevels);
            };
        }

        /// <summary>The player as the enemies see it, standing at <paramref name="feet"/>.</summary>
        public PlayerTarget PlayerAt(Vector3 feet) => new()
        {
            position = feet,
            radius = Config.player.capsuleRadius,
            height = Config.player.capsuleHeight,
        };

        /// <summary>Advances the run one step, in a fixed order.</summary>
        /// <param name="muzzle">Where the gun's mouth is. Bullets and the tongue start here.</param>
        /// <param name="isVisible">Returns true if a world point is on screen, so spawns avoid it. Null headless.</param>
        /// <param name="gunInput">Trigger and crosshair. Null: no trigger (headless runs use AutoAim and AutoFire).</param>
        public void Tick(float dt, Vector3 playerFeet, Vector3 muzzle, Func<Vector3, bool> isVisible, GunInput? gunInput = null)
        {
            Time += dt;
            bool alive = !Health.IsDead;
            var player = PlayerAt(playerFeet);

            Spawner.Enabled = alive;
            Spawner.Tick(dt, playerFeet, isVisible);
            lastFeet = playerFeet;
            Territory?.Tick(dt, playerFeet, Spawner.HealthMultiplier);

            float damage = Horde.Tick(dt, player);
            if (damage > 0f) Health.TakeDamage(damage);

            ApplyHunger();
            Gun.Tick(dt, alive, playerFeet, muzzle, gunInput ?? GunInput.None);
            Tongue.Tick(dt, alive ? Mutations.Level(Config.tongue) : 0, muzzle, playerFeet,
                TongueBombComboActive ? Config.tongueBombCombo : null, player);
            CrabPlates.Tick(dt, alive ? Mutations.Level(Config.crabPlates) : 0, player);
            Shock?.Tick(dt, alive ? Mutations.Level(Config.shockTentacle) : 0, muzzle, playerFeet);
            Spores?.Tick(dt, alive ? Mutations.Level(Config.sporeCap) : 0, playerFeet);

            Bullets.Tick(dt, Horde);
            if (Morsels != null)
            {
                int tongue = alive ? Mutations.Level(Config.tongue) : 0;
                float reach = alive ? Config.eating.slurpRadius + Config.eating.slurpRadiusPerTongueLevel * tongue + (Hunger != null ? Hunger.Stage.slurpBonus : 0f) : 0f;
                Morsels.Tick(dt, muzzle, reach);
            }
        }

        /// <summary>Debug: spawns enemies right away around the player.</summary>
        public void SpawnBurst(int count, Vector3 playerFeet, Func<Vector3, bool> isVisible) =>
            Spawner.SpawnBurst(count, playerFeet, isVisible);

        void OnEnemyKilled(int family, Vector3 at, bool byPlayer)
        {
            if (!byPlayer) return;
            Kills++;
            if (Horde.KillElder >= 0) EldersSlain++;
            // Swallowed whole by the tongue, or no morsels in this config: eaten now. Otherwise it
            // drops a morsel the gun has to go and slurp up.
            int levels = Horde.KillElder >= 0 && Territory != null ? Config.territory.elders[Horde.KillElder].levelsGranted : 0;
            if (Morsels == null || Horde.KillSwallowed) Feed(family, 1, levels);
            else Morsels.Drop(family, at + Vector3.up * Horde.KillRadius, 1, Horde.NextRandom, levels);
        }

        // Feeds the gun: worth counts towards the family's mutation, and each level granted (an elder)
        // tops the count up to the next level's threshold, so the mutation jumps a whole level.
        void Feed(int family, int worth, int levels)
        {
            int m = Mutations.MutationForFamily(family);
            if (levels > 0 && m >= 0)
            {
                int[] thresholds = Mutations.Config(m).thresholds;
                int target = Mathf.Min(thresholds.Length, Mutations.Level(m) + levels);
                if (target > 0) worth = Mathf.Max(worth, thresholds[target - 1] - Eating.Count(family));
            }
            Eating.Eat(family, worth);
            Hunger?.Eat(worth);
        }

        // The current hunger stage's bonuses and disobedience, handed to the gun and the tongue.
        void ApplyHunger()
        {
            if (Hunger == null) return;
            var s = Hunger.Stage;
            Gun.DamageMultiplier = s.damageMultiplier;
            Gun.FireRateMultiplier = s.fireRateMultiplier;
            Gun.AssistAngle = s.assistAngle;
            Gun.AutoFireRadius = s.autoFireRadius;
            Gun.AutoFireCalm = s.attacksCalm;
            Gun.HijackRadius = s.hijackRadius;
            Tongue.CooldownMultiplier = s.tongueCooldownMultiplier;
        }

        void OnBulletHit(Vector3 at, int enemy, bool secondary)
        {
            BulletHit?.Invoke(at);

            if (Config.venomSacs != null)
            {
                int venom = Mutations.Level(Config.venomSacs);
                if (venom > 0)
                    Horde.Poison(enemy, MutationConfig.PerLevel(Config.venomSacs.damagePerSecond, venom),
                        MutationConfig.PerLevel(Config.venomSacs.duration, venom));
            }

            // Spines are secondary, so they never burst into more spines or more blasts.
            if (secondary) return;
            if (Config.pufferSpikes != null)
            {
                int puffer = Mutations.Level(Config.pufferSpikes);
                if (puffer > 0) FireSpines(at, Horde.Radius(enemy), puffer);
            }

            int level = Mutations.Level(Config.bombSacs);
            if (level <= 0) return;
            Horde.Explode(at,
                MutationConfig.PerLevel(Config.bombSacs.radius, level),
                MutationConfig.PerLevel(Config.bombSacs.damage, level),
                0f, byPlayer: true, default);
        }

        void FireSpines(Vector3 at, float enemyRadius, int level)
        {
            var c = Config.pufferSpikes;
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
    }
}
