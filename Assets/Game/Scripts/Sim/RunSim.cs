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
        /// <summary>Survival waves. Off in the campaign, where creatures live in their territories.</summary>
        public bool Waves { get; set; } = true;
        /// <summary>True while the player can't be hit (the start of a campaign dodge).</summary>
        public System.Func<bool> PlayerEvading { get; set; }
        /// <summary>Null when the config has no territories (everything hunts the player).</summary>
        public TerritorySim Territory { get; }
        public EatingTracker Eating { get; }
        /// <summary>Null when the config has no eating settings (every kill is eaten straight away).</summary>
        public MorselSim Morsels { get; }
        public MutationSystem Mutations { get; }
        public GunSim Gun { get; }
        public TongueSim Tongue { get; }
        public CrabPlatesSim CrabPlates { get; }
        public BombSacsSim Bombs { get; }
        /// <summary>Null when the config has no puffer spikes.</summary>
        public PufferSpikesSim Puffer { get; }
        /// <summary>Null when the config has no venom sacs.</summary>
        public VenomSacsSim Venom { get; }
        /// <summary>Null when the config has no shock tentacle.</summary>
        public ShockTentacleSim Shock { get; }
        /// <summary>Null when the config has no spore cap.</summary>
        public SporeCapSim Spores { get; }
        /// <summary>The Puffer Launcher's fish.</summary>
        public PayloadSim Payloads { get; }
        /// <summary>The Squid Cannon's blasts.</summary>
        public JetSim Jet { get; }
        /// <summary>The Basin's warden, while she's alive on this map (campaign).</summary>
        public ToadSim Toad { get => toad; set => Share(1, toad = value); }
        ToadSim toad;
        /// <summary>The Basin's other boss, while he's alive on this map (campaign).</summary>
        public BrassbackSim Brassback { get => brassback; set => Share(2, brassback = value); }
        BrassbackSim brassback;
        /// <summary>The worm under the plaza, while he's alive on this map (campaign).</summary>
        public PackThiefSim Thief { get => thief; set => Share(3, thief = value); }
        PackThiefSim thief;

        /// <summary>The big ones outside the Basin (campaign).</summary>
        public readonly List<Fight> Bosses = new();

        /// <summary>One more of them, in place of any that had its number.</summary>
        public void AddBoss(int key, Fight boss)
        {
            foreach (var (had, sim) in Shared) if (had == key && sim is Fight old) Bosses.Remove(old);
            Bosses.Add(boss);
            Share(key, boss);
        }

        /// <summary>Whichever of them the player's in with. Null: none.</summary>
        public Fight BossFight { get { foreach (var b in Bosses) if (b.Joined) return b; return null; } }

        /// <summary>The gun's stood here by itself, shooting whatever it likes. Null: it's in their hands.</summary>
        public Vector3? GunStand { get; set; }

        /// <summary>What friends can be in together, and the number each goes by on every machine.</summary>
        public readonly List<(int key, IShared sim)> Shared = new();

        /// <summary>Shares something, or stops. Roads are from 16 and rooms from 64, in the order they're listed.</summary>
        public void Share(int key, IShared sim)
        {
            Shared.RemoveAll(s => s.key == key);
            if (sim != null) Shared.Add((key, sim));
        }
        /// <summary>Creatures that have learned something (campaign).</summary>
        public EliteSim Elites { get; set; }
        /// <summary>Things to meet on the roads (campaign).</summary>
        public readonly List<RoadSim> Roads = new();
        /// <summary>The player's own body, walking about with Pip on its neck (campaign).</summary>
        public HuskSim Husk { get => husk; set { husk = value; if (husk != null) HuskCame?.Invoke(husk); } }
        HuskSim husk;
        public event Action<HuskSim> HuskCame;
        /// <summary>Shots in the air that hurt the player. Null until something can fire them.</summary>
        public HostileShots Shots { get; set; }
        /// <summary>The puzzles in the rooms behind the doors (campaign).</summary>
        public List<VaultSim> Vaults { get; } = new();
        /// <summary>The ways of getting about outside the Basin (campaign). Null: there's nothing to it.</summary>
        public RegionSim Regions { get; set; }
        /// <summary>The rule of the frame Pip is in (campaign).</summary>
        public FrameSim Frame { get; }
        /// <summary>The player is sprinting. The live game sets it.</summary>
        public bool Sprinting { get; set; }
        /// <summary>Where the player's shots have been since the last step.</summary>
        public Strikes Strikes { get; } = new();
        Vector3 recoil;

        /// <summary>The kick of the player's own gun since this was last asked, for the view to apply.</summary>
        public Vector3 TakeRecoil()
        {
            var kick = GunStand == null ? recoil : Vector3.zero;
            recoil = Vector3.zero;
            return kick;
        }

        // Where a shot's heard from: wherever the gun is.
        Vector3 Bang => GunStand ?? lastFeet;

        /// <summary>The Spore Thrower's feed. Idle for every other gun.</summary>
        public SporeFeedSim SporeFeed { get; }
        /// <summary>Null when the config has no snail shell, cactus thorns, sandworm jaws or stone plates.</summary>
        public SnailShellSim Shell { get; }
        public CactusThornsSim Thorns { get; }
        public SandwormJawsSim Jaws { get; }
        public StonePlatesSim Plates { get; }
        /// <summary>The shove the player took this tick (bites and blasts), m/s. Zero with Stone Plates level 2.</summary>
        public Vector3 Knockback { get; private set; }
        public PlayerHealth Health { get; }
        /// <summary>Pip's hunger. Null when the config has no hunger settings.</summary>
        public HungerSim Hunger { get; private set; }
        /// <summary>The scavenger's own graft (campaign). Null in survival.</summary>
        public BodyGraftSim Body { get; private set; }

        /// <summary>Seconds of run time simulated so far.</summary>
        public float Time { get; private set; }
        /// <summary>Creatures the player has killed this run, and how many of them were elders.</summary>
        public int Kills { get; private set; }
        public int EldersSlain { get; private set; }
        Vector3 lastFeet, lastMuzzle;

        /// <summary>A bullet hit an enemy here. For hit sparks.</summary>
        public event Action<Vector3> BulletHit;

        /// <summary>True while tongue and bomb sacs are both at least level 1.</summary>
        public bool TongueBombComboActive =>
            Config.tongueBombCombo != null && Mutations.Level(Config.tongue) > 0 && Mutations.Level(Config.bombSacs) > 0;

        /// <param name="health">The player's health. A new one is made when null.</param>
        /// <param name="seed">Overrides the horde's random seed, so runs can differ.</param>
        /// <param name="ground">The map's walkable ground. Null plays on the flat square arena.</param>
        /// <param name="territories">Use the config's territories (main mode). The headless pacing bot turns this off: it plays the flat arena.</param>
        /// <param name="visiting">In a friend's world: the dens are theirs, and so is everything living in them.</param>
        public RunSim(GameConfig config, PlayerHealth health = null, int? seed = null, GroundMap ground = null, bool territories = true, bool visiting = false)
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
                Horde.Visiting = visiting;
                if (!visiting) Territory = new TerritorySim(config.territory, Horde, config.families, half);
                Spawner.RateScale = config.territory.hunterRateScale;
            }
            Eating = new EatingTracker(config.families.Count);
            if (config.eating != null)
            {
                Morsels = new MorselSim(config.eating) { Ground = ground };
                Morsels.Eaten += (family, worth, levels, at) => Feed(family, worth, levels);
            }

            Mutations = new MutationSystem(MutationsIn(config), config.families, Eating);

            Gun = new GunSim(config.gun, Horde, Bullets);
            SporeFeed = new SporeFeedSim(Horde, Bullets);
            Frame = new FrameSim(Horde);
            // A part in the gland changes what comes out of the feed: venom poisons it, spikes burst out of its
            // clouds. Bomb Sacs go off where a cloud opens, and a Spore Cap's spores can turn what's inside.
            SporeFeed.Touched += id => Venom?.OnHit(id, Mutations.Level(config.venomSacs));
            SporeFeed.Burst += (at, radius) =>
            {
                Puffer?.OnHit(at + Vector3.up * 0.6f, 0.3f, Mutations.Level(config.pufferSpikes));
                Bombs.OnHit(at, Mutations.Level(config.bombSacs));
            };
            SporeFeed.Turned += id => Horde.Charm(id, config.sporeCap.allyTime, config.sporeCap.allyBite, config.sporeCap.allyBursts);
            Payloads = new PayloadSim(Horde, Bullets);
            Jet = new JetSim(Horde);
            Gun.Fired += () =>
            {
                if (Gun.Config.payload != null) Payloads.Launch(Gun.Config.payload, lastMuzzle, Gun.AimPoint, Gun.DamageMultiplier);
                if (Gun.Config.jet != null) recoil += Jet.Blast(Gun.Config.jet, lastMuzzle, Gun.AimPoint, Gun.DamageMultiplier);
            };
            // Parts work with these the way they do with bullets, once for each creature or each burst.
            Gun.Fired += Frame.Fired;
            SporeFeed.Thrown += Frame.Fired;
            Gun.Fired += Perks.Fired;
            SporeFeed.Thrown += Perks.Fired;
            Horde.Killed += (family, at, byPlayer) => { if (byPlayer && Perks.Get(Perk.KillReady) != null) Gun.Ready(); };
            Payloads.Caught += id => Venom?.OnHit(id, Mutations.Level(config.venomSacs));
            Payloads.Burst += (at, radius) => PartsGoOff(at);
            // Bells, fans and the like don't care which gun it was.
            Bullets.HitWall += at => Strikes.At(at, 0.35f);
            Horde.Exploded += (at, radius) => { if (!Horde.BlastIsSlam) Strikes.At(at, radius); };
            Payloads.Burst += (at, radius) => Strikes.At(at, radius);
            SporeFeed.Burst += (at, radius) => Strikes.At(at + Vector3.up * 0.8f, radius);
            Jet.Blasted += (from, dir) => Strikes.Along(from, from + dir * (Gun.Config.jet != null ? Gun.Config.jet.range : 5f), 1.3f);
            Jet.Caught += id => Venom?.OnHit(id, Mutations.Level(config.venomSacs));
            Jet.Struck += PartsGoOff;
            Tongue = new TongueSim(config.tongue, Horde);
            CrabPlates = new CrabPlatesSim(config.crabPlates, Horde);
            Bombs = new BombSacsSim(config.bombSacs, Horde);
            if (config.pufferSpikes != null) Puffer = new PufferSpikesSim(config.pufferSpikes, Horde, Bullets);
            if (config.venomSacs != null) Venom = new VenomSacsSim(config.venomSacs, Horde);
            if (config.shockTentacle != null) Shock = new ShockTentacleSim(config.shockTentacle, Horde);
            if (config.sporeCap != null) Spores = new SporeCapSim(config.sporeCap, Horde);
            if (config.snailShell != null) Shell = new SnailShellSim(config.snailShell, Horde);
            if (config.cactusThorns != null) Thorns = new CactusThornsSim(config.cactusThorns, Horde, Bullets);
            if (config.sandwormJaws != null) Jaws = new SandwormJawsSim(config.sandwormJaws, Horde);
            if (config.stonePlates != null) Plates = new StonePlatesSim(config.stonePlates, Horde);

            if (config.hunger != null && config.hunger.stages.Count > 0) Hunger = new HungerSim(config.hunger);

            Horde.Killed += OnEnemyKilled;
            // Every shot is loud: calm creatures nearby wake up.
            if (Territory != null) Gun.Fired += () => Horde.ShotHeard(Bang, config.territory.shotNoiseRadius);
            Gun.Fired += () => Regions?.Heard(Bang);
            SporeFeed.Thrown += () => Regions?.Heard(Bang);
            Eating.Eaten += (family, total) => Regions?.Freshen(Regions.Config.mealFreshens);
            Bullets.HitWall += at => Regions?.Struck(at);
            // Spraying is quieter than shooting; a cloud isn't.
            if (Territory != null)
            {
                SporeFeed.Sprayed += () => Horde.ShotHeard(Bang, config.territory.shotNoiseRadius * 0.5f);
                SporeFeed.Thrown += () => Horde.ShotHeard(Bang, config.territory.shotNoiseRadius);
            }
            if (Thorns != null) Gun.Fired += () => Thorns.OnFired(lastMuzzle, Gun.AimPoint - lastMuzzle, Mutations.Level(config.cactusThorns));
            Bullets.Hit += OnBulletHit;
            Mutations.LevelChanged += (m, level) =>
            {
                Health.DamageMultiplier = CrabPlates.DamageMultiplier(Mutations.Level(config.crabPlates))
                    * (Plates != null ? Plates.DamageMultiplier(Mutations.Level(config.stonePlates)) : 1f);
                Hunger?.SetLevels(Mutations.TotalLevels);
            };
        }

        /// <summary>Everything Pip can grow, in the order the game knows them by.</summary>
        public static List<MutationConfig> MutationsIn(GameConfig config)
        {
            var list = new List<MutationConfig> { config.tongue, config.bombSacs, config.crabPlates };
            // The newer mutations are optional, so a config without them still runs.
            foreach (MutationConfig m in new MutationConfig[] { config.pufferSpikes, config.shockTentacle, config.sporeCap, config.venomSacs,
                         config.snailShell, config.razorWings, config.cactusThorns, config.sandwormJaws, config.stonePlates })
                if (m != null) list.Add(m);
            return list;
        }

        /// <summary>Campaign rules: the surgery table sets the build, so eating doesn't grow it, and the body can carry a graft.</summary>
        /// <param name="threat">How creatures attack. Null: as they do in Survival.</param>
        /// <param name="start">Where the campaign starts. They're tougher the further from it.</param>
        /// <param name="ownParts">Parts work the campaign's way too. Off for the party games, which keep Survival's.</param>
        public void UseCampaignRules(bool keepHunger, ThreatConfig threat = null, Vector3 start = default, bool ownParts = true)
        {
            (Horde.Threat, Horde.ThreatFrom) = (threat, start);
            bool held = threat != null && ownParts;
            Tongue.Campaign = Bombs.Campaign = held;
            if (Spores != null) Spores.Campaign = held;
            if (Shock != null) Shock.Campaign = held;
            if (Puffer != null) Puffer.Campaign = held;
            if (Thorns != null) Thorns.Campaign = held;
            if (Shell != null) Shell.Campaign = held;
            if (Venom != null) Venom.Campaign = held;
            CrabPlates.Campaign = held;
            Horde.StunAgain = held ? threat.stunAgain : 0f;
            if (threat != null)
            {
                Shots ??= new HostileShots(Horde);
                Horde.Spat += Take;
            }
            Mutations.GrowsFromEating = false;
            Body = new BodyGraftSim(Horde, Health);
            if (!keepHunger) Hunger = null;
        }

        /// <summary>Another player's hurt the one here (party games). It counts with this step's bites, so shells and dodges work on it.</summary>
        public void Strike(Vector3 from, float damage) => struck.Add((from, damage));
        readonly List<(Vector3 from, float damage)> struck = new();

        /// <summary>Something's been shot at somebody, here or on the host's machine. It hurts whoever's in its way on their own.</summary>
        public void Take(HordeSim.Spit s)
        {
            if (Shots == null) return;
            if (s.burst > 0f) Shots.Lob(s.from, s.at, s.seconds, s.damage, s.size, s.burst, s.colour);
            else Shots.Fire(s.from, s.velocity, s.damage, s.size, s.colour, 0f, s.seconds > 0f ? s.seconds : 2.2f);
        }

        /// <summary>What the campaign character's level and points add to fighting. All zero in survival.</summary>
        public Campaign.CharacterStats Stats
        {
            get => stats;
            set
            {
                stats = value;
                Gun.FireRateMultiplier = 1f + stats.fireRate;
                Tongue.CooldownMultiplier = 1f - Mathf.Clamp(stats.tongueSpeed, 0f, 0.9f);
                Perks.Use(stats.perks);
                Tongue.ReachMultiplier = 1f + Perks.Amount(Perk.LongTongue);
                Horde.StatusTime = 1f + Perks.Amount(Perk.LongStatus);
            }
        }
        Campaign.CharacterStats stats;
        /// <summary>The choices they've made at 20 points (campaign).</summary>
        public PerkSim Perks { get; } = new();
        /// <summary>The trial each species has for them (campaign). Null: none.</summary>
        public TrialSim Trials { get; set; }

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

            Venom?.BeginTick();
            Thorns?.BeginTick();
            Plates?.BeginTick();
            Body?.BeginTick();
            lastMuzzle = muzzle;
            Spawner.Enabled = alive && Waves;
            Spawner.Tick(dt, playerFeet, isVisible);
            lastFeet = playerFeet;
            // Survival's ramp is Survival's. In the campaign the ones that move in are as tough as the ones that lived there.
            Territory?.Tick(dt, playerFeet, Waves ? Spawner.HealthMultiplier : 1f);

            Trials?.Tick(dt, playerFeet);
            float damage = Horde.Tick(dt, player);
            foreach (var (from, hurt) in struck) if (alive) damage += Horde.ShootPlayer(from, hurt);
            struck.Clear();
            Strikes.Read(Bullets, dt);
            if (Toad != null) damage += Toad.Tick(dt, player, alive);
            if (Brassback != null) damage += Brassback.Tick(dt, player, alive);
            if (Thief != null) damage += Thief.Tick(dt, player, alive);
            foreach (var b in Bosses) damage += b.Tick(dt, player, alive);
            if (Elites != null) damage += Elites.Tick(dt, player, alive);
            if (Husk != null) damage += Husk.Tick(dt, player, alive);
            if (Shots != null) damage += Shots.Tick(dt, player, alive);
            if (Vaults.Count + Roads.Count > 0)
            {
                var step = new VaultStep { dt = dt, player = player, alive = alive, strikes = Strikes, horde = Horde };
                foreach (var v in Vaults) damage += v.Tick(step);
                foreach (var r in Roads) damage += r.Tick(step);
            }
            Strikes.Clear();
            // A dodge's opening: the hits miss entirely (no damage, no shield loss, no shove).
            if (PlayerEvading != null && PlayerEvading())
            {
                damage = 0f;
                Horde.PlayerHits.Clear();
            }
            if (Shell != null)
            {
                int shell = alive ? Mutations.Level(Config.snailShell) : 0;
                Shell.Tick(dt, shell);
                damage = Shell.Absorb(Horde.PlayerHits, playerFeet, shell);
            }
            if (Body != null && alive)
            {
                damage = Body.Defend(dt, damage, Horde.PlayerHits, playerFeet);
            }
            Perks.Tick(dt, playerFeet);
            damage = Perks.Defend(damage, Health);
            // Nothing keeps the sun off but shade.
            float parched = Regions != null ? Regions.Tick(dt, playerFeet, alive) : 0f;
            if (parched > 0f && !Health.IsDead) Health.TakeDamage(parched);
            if (damage > 0f)
            {
                if (alive) Body?.Hurt(Horde.PlayerHits, playerFeet);
                Trials?.Hurt();
                Health.TakeDamage(damage);
            }
            Body?.Settle(Horde.PlayerHits);
            Knockback = KnockbackFrom(Horde.PlayerHits, playerFeet);
            Plates?.Tick(dt);

            ApplyHunger();
            if (Body != null)
            {
                Gun.AssistAngle = Body.AimAssist;
                Frame.Tick(dt, alive, Sprinting, muzzle);
                Gun.DamageMultiplier = Body.ShotDamage * Frame.Damage * Perks.Damage;
                Gun.FireRateMultiplier = (1f + stats.fireRate) * Frame.FireRate;
            }
            Gun.Tick(dt, alive, GunStand ?? playerFeet, muzzle, gunInput ?? GunInput.None);
            SporeFeed.Tick(dt, Gun.Config.spores, alive && (GunStand != null ? Gun.Target >= 0 : (gunInput ?? GunInput.None).trigger), muzzle, Gun.AimPoint, Gun.DamageMultiplier,
                Config.sporeCap != null ? MutationConfig.PerLevel(Config.sporeCap.charmChance, Mutations.Level(Config.sporeCap)) : 0f);
            Payloads.Tick(dt);
            Tongue.Tick(dt, alive ? Mutations.Level(Config.tongue) : 0, muzzle, playerFeet,
                TongueBombComboActive ? Config.tongueBombCombo : null, player);
            CrabPlates.Tick(dt, alive ? Mutations.Level(Config.crabPlates) : 0, player);
            Shock?.Tick(dt, alive ? Mutations.Level(Config.shockTentacle) : 0, muzzle, playerFeet);
            Spores?.Tick(dt, alive ? Mutations.Level(Config.sporeCap) : 0, playerFeet);
            Puffer?.Tick(dt, alive ? Mutations.Level(Config.pufferSpikes) : 0, player);
            Bombs.Tick(dt, Mutations.Level(Config.bombSacs));
            if (alive) Body?.Tick(dt, player);
            Jaws?.Tick(dt, alive ? Mutations.Level(Config.sandwormJaws) : 0, muzzle);

            Bullets.Tick(dt, Horde);
            Venom?.Tick(dt, alive ? Mutations.Level(Config.venomSacs) : 0);
            if (Morsels != null)
            {
                int tongue = alive ? Mutations.Level(Config.tongue) : 0;
                float reach = alive ? Config.eating.slurpRadius + Config.eating.slurpRadiusPerTongueLevel * tongue + (Hunger != null ? Hunger.Stage.slurpBonus : 0f)
                    + (Jaws != null ? Jaws.SlurpBonus(Mutations.Level(Config.sandwormJaws)) : 0f) : 0f;
                Morsels.Tick(dt, muzzle, alive ? reach + Perks.Amount(Perk.LongArms) : reach);
            }
        }

        /// <summary>The scavenger touched down (live game only). Stone Plates level 3 slams the ground.</summary>
        public bool PlayerLanded(Vector3 feet, float fallSpeed) =>
            Plates != null && !Health.IsDead && Plates.Land(feet, fallSpeed, Mutations.Level(Config.stonePlates));

        // Bites shove the player a little, blasts and slams a lot. Stone Plates level 2 stands firm.
        Vector3 KnockbackFrom(List<PlayerHit> hits, Vector3 feet)
        {
            if (hits.Count == 0 || Health.IsDead) return Vector3.zero;
            if (Plates != null && Plates.KnockbackImmune(Mutations.Level(Config.stonePlates))) return Vector3.zero;
            if (Perks.Steady) return Vector3.zero;
            Vector3 total = Vector3.zero;
            foreach (var hit in hits)
            {
                Vector3 away = feet - hit.from;
                away.y = 0f;
                away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.zero;
                total += hit.blast
                    ? away * Config.horde.blastKnockback + Vector3.up * Config.horde.blastKnockbackLift
                    : away * (Config.horde.biteKnockback * (hit.slight ? 0.3f : 1f));
            }
            return total * (1f - Mathf.Clamp01(stats.steadiness));
        }

        /// <summary>Debug: spawns enemies right away around the player.</summary>
        public void SpawnBurst(int count, Vector3 playerFeet, Func<Vector3, bool> isVisible) =>
            Spawner.SpawnBurst(count, playerFeet, isVisible);

        void OnEnemyKilled(int family, Vector3 at, bool byPlayer)
        {
            if (!byPlayer) return;
            Kills++;
            Body?.Killed(Horde.KillPoisoned);
            if (Horde.KillElder >= 0) EldersSlain++;
            if (Horde.KillDriven) return;   // nothing to eat, or too much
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
            if (levels > 0 && m >= 0 && Mutations.GrowsFromEating)
            {
                int[] thresholds = Mutations.Config(m).thresholds;
                int target = Mathf.Min(thresholds.Length, Mutations.Level(m) + levels);
                if (target > 0) worth = Mathf.Max(worth, thresholds[target - 1] - Eating.Count(family));
            }
            Eating.Eat(family, worth);
            Hunger?.Eat(worth);
            if (stats.mealHealing > 0f) Health.Heal(stats.mealHealing);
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

        void PartsGoOff(Vector3 at)
        {
            Puffer?.OnHit(at + Vector3.up * 0.6f, 0.3f, Mutations.Level(Config.pufferSpikes));
            Bombs.OnHit(at, Mutations.Level(Config.bombSacs));
        }

        void OnBulletHit(Vector3 at, int enemy, bool secondary)
        {
            BulletHit?.Invoke(at);
            Venom?.OnHit(enemy, Mutations.Level(Config.venomSacs));

            // Spines are secondary, so they never burst into more spines or more blasts.
            if (secondary) return;
            Puffer?.OnHit(at, Horde.Radius(enemy), Mutations.Level(Config.pufferSpikes));
            Thorns?.OnHit(at, at - lastMuzzle, enemy, Mutations.Level(Config.cactusThorns));
            Bombs.OnHit(at, Mutations.Level(Config.bombSacs));
        }
    }
}
