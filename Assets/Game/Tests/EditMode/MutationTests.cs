using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Eating, thresholds, mutation levels, the tongue and the tongue + bomb sacs combo.</summary>
    public class MutationTests
    {
        readonly List<Object> created = new();

        T Make<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            created.Add(so);
            return so;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        // ---------- helpers ----------

        EnemyFamilyConfig Family(string name, float health = 10f)
        {
            var f = Make<EnemyFamilyConfig>();
            f.displayName = name;
            f.radius = 0.5f;
            f.maxHealth = health;
            f.damageTakenMultiplier = 1f;
            f.movement = EnemyMovement.Walk;
            f.moveSpeed = 0f;            // stationary, so tests control positions
            f.hopDuration = 0.1f;
            return f;
        }

        HordeSim Horde(List<EnemyFamilyConfig> families)
        {
            var h = Make<HordeConfig>();
            h.capacity = 64;
            h.gridCellSize = 2f;
            h.separationSpacing = 1f;
            h.separationStrength = 0f;
            return new HordeSim(h, families, 50f);
        }

        static PlayerTarget Player(Vector3 at) => new() { position = at, radius = 0.4f, height = 1.8f };

        TongueMutationConfig Tongue(EnemyFamilyConfig family)
        {
            var t = Make<TongueMutationConfig>();
            t.displayName = "Tongue";
            t.family = family;
            t.thresholds = new[] { 3, 6, 10 };
            t.cooldown = new[] { 1f, 1f, 1f };
            t.range = new[] { 10f, 10f, 10f };
            t.pullSpeed = 100f;
            t.eatDistance = 0.5f;
            return t;
        }

        // ---------- thresholds ----------

        [TestCase(0, 0)]
        [TestCase(2, 0)]
        [TestCase(3, 1)]
        [TestCase(5, 1)]
        [TestCase(6, 2)]
        [TestCase(10, 3)]
        [TestCase(999, 3)]
        public void LevelFor_CountsReachedThresholds(int eaten, int expected)
        {
            Assert.AreEqual(expected, MutationSystem.LevelFor(eaten, new[] { 3, 6, 10 }));
        }

        [Test]
        public void LevelFor_NoThresholds_IsZero()
        {
            Assert.AreEqual(0, MutationSystem.LevelFor(50, new int[0]));
            Assert.AreEqual(0, MutationSystem.LevelFor(50, null));
        }

        [Test]
        public void PerLevel_ClampsToArrayEnds()
        {
            var values = new[] { 1f, 2f, 3f };
            Assert.AreEqual(0f, MutationConfig.PerLevel(values, 0));
            Assert.AreEqual(1f, MutationConfig.PerLevel(values, 1));
            Assert.AreEqual(3f, MutationConfig.PerLevel(values, 3));
            Assert.AreEqual(3f, MutationConfig.PerLevel(values, 7));
        }

        // ---------- eating ----------

        [Test]
        public void Eating_CountsPerFamily()
        {
            var eating = new EatingTracker(3);
            eating.Eat(0);
            eating.Eat(0);
            eating.Eat(2);
            Assert.AreEqual(2, eating.Count(0));
            Assert.AreEqual(0, eating.Count(1));
            Assert.AreEqual(1, eating.Count(2));
        }

        [Test]
        public void Eating_IgnoresInvalidFamily()
        {
            var eating = new EatingTracker(2);
            Assert.DoesNotThrow(() => eating.Eat(-1));
            Assert.DoesNotThrow(() => eating.Eat(5));
        }

        [Test]
        public void PlayerKills_AreEaten_BlastKillsFromEnemyBombsAreNot()
        {
            var frog = Family("Frog");
            var families = new List<EnemyFamilyConfig> { frog };
            var horde = Horde(families);
            var eating = new EatingTracker(1);
            horde.Killed += (f, _, byPlayer) => { if (byPlayer) eating.Eat(f); };

            int a = horde.Spawn(0, Vector3.zero);
            int b = horde.Spawn(0, new Vector3(5, 0, 0));
            horde.Damage(a, 100f, byPlayer: true);
            horde.Damage(b, 100f, byPlayer: false);

            Assert.AreEqual(1, eating.Count(0));
        }

        // ---------- mutation levels ----------

        [Test]
        public void Mutation_LevelsUpOnlyFromItsOwnFamily()
        {
            var frog = Family("Frog");
            var crab = Family("Crab");
            var families = new List<EnemyFamilyConfig> { frog, crab };
            var eating = new EatingTracker(2);
            var tongue = Tongue(frog);
            var mutations = new MutationSystem(new List<MutationConfig> { tongue }, families, eating);

            for (int i = 0; i < 10; i++) eating.Eat(1);   // crabs don't feed the tongue
            Assert.AreEqual(0, mutations.Level(tongue));

            for (int i = 0; i < 3; i++) eating.Eat(0);
            Assert.AreEqual(1, mutations.Level(tongue));
            for (int i = 0; i < 3; i++) eating.Eat(0);
            Assert.AreEqual(2, mutations.Level(tongue));
            for (int i = 0; i < 100; i++) eating.Eat(0);
            Assert.AreEqual(3, mutations.Level(tongue), "Level caps at the number of thresholds.");
        }

        [Test]
        public void Mutation_RaisesLevelChangedOncePerLevel()
        {
            var frog = Family("Frog");
            var eating = new EatingTracker(1);
            var tongue = Tongue(frog);
            var mutations = new MutationSystem(new List<MutationConfig> { tongue }, new List<EnemyFamilyConfig> { frog }, eating);
            var seen = new List<int>();
            mutations.LevelChanged += (_, level) => seen.Add(level);

            for (int i = 0; i < 12; i++) eating.Eat(0);

            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, seen);
        }

        [Test]
        public void Mutation_DebugLevelIsNotLoweredByEating()
        {
            var frog = Family("Frog");
            var eating = new EatingTracker(1);
            var tongue = Tongue(frog);
            var mutations = new MutationSystem(new List<MutationConfig> { tongue }, new List<EnemyFamilyConfig> { frog }, eating);

            mutations.SetLevel(0, 2);
            for (int i = 0; i < 3; i++) eating.Eat(0);   // earns level 1, which is below 2

            Assert.AreEqual(2, mutations.Level(tongue));
        }

        [Test]
        public void Mutation_TotalLevelsSumsAllMutations()
        {
            var frog = Family("Frog");
            var bomb = Family("Bomb");
            var families = new List<EnemyFamilyConfig> { frog, bomb };
            var tongue = Tongue(frog);
            var sacs = Make<BombSacsMutationConfig>();
            sacs.family = bomb;
            sacs.thresholds = new[] { 1, 2, 3 };
            var mutations = new MutationSystem(new List<MutationConfig> { tongue, sacs }, families, null);

            mutations.SetLevel(0, 2);
            mutations.SetLevel(1, 3);
            Assert.AreEqual(5, mutations.TotalLevels);
        }

        // ---------- tongue and combo ----------

        [Test]
        public void Tongue_GrabsPullsAndEatsNearestEnemy()
        {
            var frog = Family("Frog");
            var families = new List<EnemyFamilyConfig> { frog };
            var horde = Horde(families);
            int killedByPlayer = 0;
            horde.Killed += (_, _, byPlayer) => { if (byPlayer) killedByPlayer++; };
            var tongue = new TongueSim(Tongue(frog), horde);

            int near = horde.Spawn(0, new Vector3(3, 0, 0));
            int far = horde.Spawn(0, new Vector3(8, 0, 0));
            Vector3 mouth = new Vector3(0, 1, 0);
            var player = Player(Vector3.zero);

            tongue.Tick(0.01f, 1, mouth, Vector3.zero, null, player);
            Assert.AreEqual(near, tongue.Grabbed);
            Assert.IsTrue(horde.Grabbed[near]);

            for (int i = 0; i < 20 && tongue.IsPulling; i++)
                tongue.Tick(0.02f, 1, mouth, Vector3.zero, null, player);

            Assert.IsFalse(horde.IsAlive(near), "The grabbed enemy is eaten.");
            Assert.IsTrue(horde.IsAlive(far), "Only one enemy per lash.");
            Assert.AreEqual(1, killedByPlayer, "Tongue kills count as eaten.");
        }

        [Test]
        public void Tongue_ReachesOutBeforeGrabbing()
        {
            var frog = Family("Frog");
            var horde = Horde(new List<EnemyFamilyConfig> { frog });
            var cfg = Tongue(frog);
            cfg.lashSpeed = 10f;
            var tongue = new TongueSim(cfg, horde);
            Vector3 mouth = Vector3.zero;
            var player = Player(Vector3.zero);
            int target = horde.Spawn(0, new Vector3(4, 0, 0));
            float distance = (horde.Center(target) - mouth).magnitude;   // about 4 m

            tongue.Tick(0.1f, 1, mouth, Vector3.zero, null, player);
            Assert.AreEqual(target, tongue.Reaching, "First the tongue shoots out.");
            Assert.AreEqual(-1, tongue.Grabbed);
            Assert.IsTrue(tongue.IsOut);
            Assert.IsFalse(horde.Grabbed[target], "The enemy is free until the tip reaches it.");
            Assert.AreEqual(1f, (tongue.Tip - mouth).magnitude, 1e-3f, "Tip moves at lash speed.");

            // 10 m/s over ~4 m: caught within half a second.
            for (int i = 0; i < 5 && tongue.Grabbed < 0; i++)
                tongue.Tick(0.1f, 1, mouth, Vector3.zero, null, player);
            Assert.Greater(distance, 3f);
            Assert.AreEqual(target, tongue.Grabbed);
            Assert.AreEqual(-1, tongue.Reaching);
            Assert.IsTrue(horde.Grabbed[target]);
        }

        [Test]
        public void Tongue_DoesNothingAtLevelZero()
        {
            var frog = Family("Frog");
            var horde = Horde(new List<EnemyFamilyConfig> { frog });
            var tongue = new TongueSim(Tongue(frog), horde);
            horde.Spawn(0, new Vector3(2, 0, 0));

            tongue.Tick(0.1f, 0, Vector3.up, Vector3.zero, null, Player(Vector3.zero));

            Assert.IsFalse(tongue.IsPulling);
        }

        [Test]
        public void Combo_YankedEnemyDetonatesAtTheMouth()
        {
            var frog = Family("Frog", health: 10f);
            var families = new List<EnemyFamilyConfig> { frog };
            var horde = Horde(families);
            var tongue = new TongueSim(Tongue(frog), horde);
            var combo = Make<TongueBombComboConfig>();
            combo.radius = 3f;
            combo.damage = 50f;

            Vector3 mouth = new Vector3(0, 1, 0);
            int yanked = horde.Spawn(0, new Vector3(6, 0, 0));
            // Out of the tongue's reach, but inside the blast radius around the mouth.
            int bystander = horde.Spawn(0, new Vector3(1.5f, 0, 0));
            int outside = horde.Spawn(0, new Vector3(-9, 0, 0));
            var player = Player(Vector3.zero);

            // Make the bystander and the far enemy untargetable so the tongue grabs `yanked`.
            horde.Grabbed[bystander] = true;
            horde.Grabbed[outside] = true;
            tongue.Tick(0.01f, 1, mouth, Vector3.zero, combo, player);
            Assert.AreEqual(yanked, tongue.Grabbed);
            horde.Grabbed[bystander] = false;
            horde.Grabbed[outside] = false;
            horde.Tick(0f, player);   // builds the spatial grid the blast query uses

            int exploded = 0;
            horde.Exploded += (_, _) => exploded++;
            for (int i = 0; i < 20 && tongue.IsPulling; i++)
                tongue.Tick(0.02f, 1, mouth, Vector3.zero, combo, player);

            Assert.AreEqual(1, exploded, "Exactly one detonation at the mouth.");
            Assert.IsFalse(horde.IsAlive(yanked));
            Assert.IsFalse(horde.IsAlive(bystander), "Enemies near the mouth die in the blast.");
            Assert.IsTrue(horde.IsAlive(outside), "Enemies outside the radius survive.");
        }

        [Test]
        public void WithoutCombo_YankedEnemyDoesNotExplode()
        {
            var frog = Family("Frog");
            var horde = Horde(new List<EnemyFamilyConfig> { frog });
            var tongue = new TongueSim(Tongue(frog), horde);
            horde.Spawn(0, new Vector3(4, 0, 0));
            int exploded = 0;
            horde.Exploded += (_, _) => exploded++;

            for (int i = 0; i < 30; i++)
                tongue.Tick(0.02f, 1, Vector3.up, Vector3.zero, null, Player(Vector3.zero));

            Assert.AreEqual(0, exploded);
        }

        // ---------- crab plates ----------

        [Test]
        public void CrabPlates_ReduceDamageByLevel()
        {
            var plates = Make<CrabPlatesMutationConfig>();
            plates.damageReduction = new[] { 0.2f, 0.35f, 0.5f };
            var sim = new CrabPlatesSim(plates, null);

            Assert.AreEqual(1f, sim.DamageMultiplier(0), 1e-5f);
            Assert.AreEqual(0.8f, sim.DamageMultiplier(1), 1e-5f);
            Assert.AreEqual(0.5f, sim.DamageMultiplier(3), 1e-5f);
        }

        [Test]
        public void CrabPlates_ClawsHitOnlyTouchingEnemies()
        {
            var crab = Family("Crab", health: 5f);
            var horde = Horde(new List<EnemyFamilyConfig> { crab });
            var plates = Make<CrabPlatesMutationConfig>();
            plates.clawDamage = new[] { 10f };
            plates.clawInterval = new[] { 1f };
            plates.clawReach = 1f;
            var sim = new CrabPlatesSim(plates, horde);

            int touching = horde.Spawn(0, new Vector3(1f, 0, 0));
            int away = horde.Spawn(0, new Vector3(6f, 0, 0));
            var player = Player(Vector3.zero);
            horde.Tick(0f, player);   // builds the spatial grid
            sim.Tick(0.01f, 1, player);

            Assert.IsFalse(horde.IsAlive(touching));
            Assert.IsTrue(horde.IsAlive(away));
        }

        // ---------- venom sacs (poison) ----------

        [Test]
        public void Poison_HurtsOverTime_AndItsKillIsEaten()
        {
            var beetle = Family("Beetle", health: 10f);
            var horde = Horde(new List<EnemyFamilyConfig> { beetle });
            bool? eaten = null;
            horde.Killed += (f, at, byPlayer) => eaten = byPlayer;
            int id = horde.Spawn(0, new Vector3(20f, 0, 0));
            horde.Poison(id, 5f, 10f);
            var player = Player(Vector3.zero);

            for (int i = 0; i < 10; i++) horde.Tick(0.1f, player);
            Assert.AreEqual(5f, horde.Health[id], 0.01f);
            Assert.AreEqual(0f, horde.HitFlash[id], 1e-5f, "poison shouldn't flash the enemy every tick");

            for (int i = 0; i < 12; i++) horde.Tick(0.1f, player);
            Assert.IsFalse(horde.IsAlive(id));
            Assert.AreEqual(true, eaten);
        }

        [Test]
        public void Poison_NewDoseRefreshes_DoesNotStack()
        {
            var horde = Horde(new List<EnemyFamilyConfig> { Family("Beetle") });
            int id = horde.Spawn(0, Vector3.zero);
            horde.Poison(id, 5f, 2f);
            horde.Poison(id, 3f, 4f);
            Assert.AreEqual(5f, horde.PoisonDps[id], 1e-5f);
            Assert.AreEqual(4f, horde.PoisonLeft[id], 1e-5f);
        }

        [Test]
        public void Poison_WearsOff()
        {
            var horde = Horde(new List<EnemyFamilyConfig> { Family("Beetle", health: 10f) });
            int id = horde.Spawn(0, new Vector3(20f, 0, 0));
            horde.Poison(id, 5f, 1f);
            for (int i = 0; i < 30; i++) horde.Tick(0.1f, Player(Vector3.zero));
            Assert.AreEqual(5f, horde.Health[id], 0.01f);
        }

        // ---------- movement ----------

        [Test]
        public void Float_HoversAtItsHeight()
        {
            var jelly = Family("Jelly");
            jelly.movement = EnemyMovement.Float;
            jelly.floatHeight = 2f;
            var horde = Horde(new List<EnemyFamilyConfig> { jelly });
            int id = horde.Spawn(0, new Vector3(10f, 0, 0));
            horde.Tick(0.1f, Player(Vector3.zero));
            Assert.AreEqual(2f, horde.Position[id].y, 1e-4f);
        }

        [Test]
        public void Charge_SpeedsUpOnlyInsideRange()
        {
            var beetle = Family("Beetle");
            beetle.moveSpeed = 1f;
            beetle.chargeRange = 5f;
            beetle.chargeSpeedMultiplier = 3f;
            var horde = Horde(new List<EnemyFamilyConfig> { beetle });
            int far = horde.Spawn(0, new Vector3(10f, 0, 0));
            int near = horde.Spawn(0, new Vector3(0, 0, 3f));
            horde.Tick(0.1f, Player(Vector3.zero));
            Assert.AreEqual(9.9f, horde.Position[far].x, 1e-3f);
            Assert.AreEqual(2.7f, horde.Position[near].z, 1e-3f);
        }

        // ---------- shock tentacle ----------

        ShockTentacleMutationConfig Shock(int chains)
        {
            var s = Make<ShockTentacleMutationConfig>();
            s.interval = new[] { 1f };
            s.range = new[] { 10f };
            s.damage = new[] { 100f };
            s.chains = new[] { (float)chains };
            s.chainRange = 3f;
            return s;
        }

        [Test]
        public void Shock_ChainsThroughNearbyEnemies_UpToItsCount()
        {
            var horde = Horde(new List<EnemyFamilyConfig> { Family("Jelly") });
            int a = horde.Spawn(0, new Vector3(2f, 0, 0));
            int b = horde.Spawn(0, new Vector3(4f, 0, 0));
            int c = horde.Spawn(0, new Vector3(6f, 0, 0));
            int d = horde.Spawn(0, new Vector3(8f, 0, 0));
            int far = horde.Spawn(0, new Vector3(-20f, 0, 0));
            var player = Player(Vector3.zero);
            horde.Tick(0f, player);   // builds the spatial grid

            var sim = new ShockTentacleSim(Shock(2), horde);
            sim.Tick(0.01f, 1, Vector3.up, player.position);

            Assert.AreEqual(3, sim.BoltsThisTick.Count);
            Assert.IsFalse(horde.IsAlive(a));
            Assert.IsFalse(horde.IsAlive(b));
            Assert.IsFalse(horde.IsAlive(c));
            Assert.IsTrue(horde.IsAlive(d), "only 2 chain jumps at this level");
            Assert.IsTrue(horde.IsAlive(far));
        }

        [Test]
        public void Shock_ChainStopsWhenNothingIsInJumpRange()
        {
            var horde = Horde(new List<EnemyFamilyConfig> { Family("Jelly") });
            int a = horde.Spawn(0, new Vector3(2f, 0, 0));
            int lonely = horde.Spawn(0, new Vector3(9f, 0, 0));
            var player = Player(Vector3.zero);
            horde.Tick(0f, player);

            var sim = new ShockTentacleSim(Shock(4), horde);
            sim.Tick(0.01f, 1, Vector3.up, player.position);

            Assert.AreEqual(1, sim.BoltsThisTick.Count);
            Assert.IsFalse(horde.IsAlive(a));
            Assert.IsTrue(horde.IsAlive(lonely));
        }

        [Test]
        public void Shock_WaitsPrimedUntilAnEnemyIsInRange()
        {
            var horde = Horde(new List<EnemyFamilyConfig> { Family("Jelly") });
            var player = Player(Vector3.zero);
            var sim = new ShockTentacleSim(Shock(0), horde);
            sim.Tick(0.5f, 1, Vector3.up, player.position);
            Assert.AreEqual(0, sim.BoltsThisTick.Count);

            int id = horde.Spawn(0, new Vector3(3f, 0, 0));
            horde.Tick(0f, player);
            sim.Tick(0.01f, 1, Vector3.up, player.position);
            Assert.IsFalse(horde.IsAlive(id), "should strike right away, not wait a full interval");
        }

        // ---------- spore cap ----------

        [Test]
        public void Spores_HurtOnlyEnemiesInsideTheCloud_ForItsDuration()
        {
            var horde = Horde(new List<EnemyFamilyConfig> { Family("Shroom", health: 100f) });
            int inside = horde.Spawn(0, new Vector3(1f, 0, 0));
            int outside = horde.Spawn(0, new Vector3(5f, 0, 0));
            var player = Player(Vector3.zero);
            horde.Tick(0f, player);

            var spores = Make<SporeCapMutationConfig>();
            spores.interval = new[] { 100f };
            spores.radius = new[] { 2f };
            spores.damagePerSecond = new[] { 10f };
            spores.duration = new[] { 1f };
            var sim = new SporeCapSim(spores, horde);

            sim.Tick(0.1f, 1, player.position);   // drops the cloud
            Assert.AreEqual(1, sim.DroppedThisTick.Count);
            for (int i = 0; i < 15; i++) sim.Tick(0.1f, 1, player.position);

            Assert.AreEqual(90f, horde.Health[inside], 0.05f);
            Assert.AreEqual(100f, horde.Health[outside], 1e-5f);
            Assert.AreEqual(0, sim.CloudCount);
            Assert.AreEqual(0f, horde.HitFlash[inside], 1e-5f);
        }

        // ---------- bullets (puffer spikes) ----------

        [Test]
        public void Bullets_ReportTheEnemyHit_AndWhetherTheyWereSecondary()
        {
            var horde = Horde(new List<EnemyFamilyConfig> { Family("Puffer", health: 100f) });
            int id = horde.Spawn(0, new Vector3(3f, 0, 0));
            horde.Tick(0f, Player(Vector3.zero));
            var bullets = new BulletSim(8, 50f);
            var hits = new List<(int enemy, bool secondary)>();
            bullets.Hit += (at, enemy, secondary) => hits.Add((enemy, secondary));

            bullets.Fire(new Vector3(0, 0.5f, 0), new Vector3(10f, 0, 0), 1f, 0.1f, 2f);
            bullets.Fire(new Vector3(0, 0.5f, 0.1f), new Vector3(10f, 0, 0), 1f, 0.1f, 2f, isSecondary: true);
            for (int i = 0; i < 40; i++) bullets.Tick(0.01f, horde);

            Assert.AreEqual(2, hits.Count);
            CollectionAssert.Contains(hits, (id, false));
            CollectionAssert.Contains(hits, (id, true));
        }

        [Test]
        public void EveryBuiltInPartAMutationNamesIsInTheGunModel()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            if (config == null) Assert.Ignore("Needs Assets/Game/Data/GameConfig.asset.");
            CheckParts(config.gun);
            if (config.campaign != null) foreach (var p in config.campaign.patterns) CheckParts(p.gun);
        }

        // A gun's own model, or the spare it borrows from, has to have every part.
        static void CheckParts(GunConfig gun)
        {
            var names = new System.Collections.Generic.HashSet<string>();
            foreach (var t in gun.model.prefab.GetComponentsInChildren<Transform>(true)) names.Add(t.name);
            if (gun.spareModel != null) foreach (var t in gun.spareModel.GetComponentsInChildren<Transform>(true)) names.Add(t.name);
            void Has(string part, string who) => Assert.IsTrue(names.Contains(gun.modulePrefix + part) || (gun.spareModel != null && names.Contains(gun.sparePrefix + part)) || names.Contains(part), $"{gun.name}, {who}: the gun model has no '{part}'.");

            foreach (var part in gun.baseModules) Has(part, "Base");
            foreach (var part in gun.growthModules) Has(part.module, "Growth");
            foreach (var guid in AssetDatabase.FindAssets("t:MutationConfig", new[] { "Assets/Game/Data" }))
            {
                var mutation = AssetDatabase.LoadAssetAtPath<MutationConfig>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var part in mutation.parts)
                {
                    if (string.IsNullOrEmpty(part.bodyModule)) continue;
                    Has(part.bodyModule, mutation.displayName);
                    foreach (var bone in part.bones) Has(bone, mutation.displayName);
                }
            }
        }
    }
}
