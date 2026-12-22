using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Level 2 and 3 mutation behaviours, and the horde states they use (stun, ally, thrown, attack wind-up).</summary>
    public class MutationLevelTests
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

        EnemyFamilyConfig Family(float health = 10f, float speed = 0f)
        {
            var f = Make<EnemyFamilyConfig>();
            f.displayName = "Test";
            f.radius = 0.5f;
            f.maxHealth = health;
            f.damageTakenMultiplier = 1f;
            f.movement = EnemyMovement.Walk;
            f.moveSpeed = speed;
            f.hopDuration = 0.1f;
            return f;
        }

        HordeSim Horde(params EnemyFamilyConfig[] families)
        {
            var h = Make<HordeConfig>();
            h.capacity = 64;
            h.gridCellSize = 2f;
            h.separationSpacing = 1f;
            h.separationStrength = 0f;
            var horde = new HordeSim(h, new List<EnemyFamilyConfig>(families), 50f);
            horde.Tick(0f, Player(new Vector3(40, 0, 40)));   // builds the grid
            return horde;
        }

        static PlayerTarget Player(Vector3 at) => new() { position = at, radius = 0.4f, height = 1.8f };

        static float[] L(float l1, float l2, float l3) => new[] { l1, l2, l3 };

        // ---------- horde states ----------

        [Test]
        public void Stunned_EnemyStandsStillAndCannotBite()
        {
            var fam = Family(speed: 5f);
            fam.contactDamage = 10f;
            fam.contactCooldown = 1f;
            var horde = Horde(fam);
            int id = horde.Spawn(0, new Vector3(1f, 0, 0));
            horde.Stun(id, 1f);
            Vector3 before = horde.Position[id];

            float dealt = 0f;
            for (int i = 0; i < 20; i++) dealt += horde.Tick(0.04f, Player(Vector3.zero));
            Assert.AreEqual(0f, dealt, "No bites while stunned.");
            Assert.AreEqual(before.x, horde.Position[id].x, 1e-4f, "Frozen in place.");

            for (int i = 0; i < 20; i++) horde.Tick(0.04f, Player(new Vector3(-10, 0, 0)));
            Assert.Less(horde.Position[id].x, before.x, "Moves again once the stun wears off.");
        }

        [Test]
        public void AttackWindup_BiteLandsOnlyAfterTheWindup()
        {
            var fam = Family();
            fam.contactDamage = 10f;
            fam.contactCooldown = 1f;
            fam.attackWindup = 0.3f;
            var horde = Horde(fam);
            horde.Spawn(0, new Vector3(0.85f, 0, 0));
            var player = Player(Vector3.zero);

            Assert.AreEqual(0f, horde.Tick(0.1f, player), "Wind-up starts, no damage yet.");
            Assert.AreEqual(0f, horde.Tick(0.1f, player));
            float dealt = 0f;
            for (int i = 0; i < 3; i++) dealt += horde.Tick(0.1f, player);
            Assert.AreEqual(10f, dealt, 1e-4f, "The bite lands once.");
        }

        [Test]
        public void AttackWindup_DodgedByGettingClear()
        {
            var fam = Family();
            fam.contactDamage = 10f;
            fam.contactCooldown = 1f;
            fam.attackWindup = 0.3f;
            var horde = Horde(fam);
            horde.Spawn(0, new Vector3(0.85f, 0, 0));

            horde.Tick(0.1f, Player(Vector3.zero));
            float dealt = 0f;
            for (int i = 0; i < 5; i++) dealt += horde.Tick(0.1f, Player(new Vector3(-6f, 0, 0)));
            Assert.AreEqual(0f, dealt, "The player stepped out of the lunge.");
        }

        [Test]
        public void Charmed_EnemyBitesHostileOnesAndBurstsAtTheEnd()
        {
            var fam = Family(health: 100f, speed: 3f);
            var horde = Horde(fam);
            int ally = horde.Spawn(0, new Vector3(5, 0, 0));
            int foe = horde.Spawn(0, new Vector3(6.2f, 0, 0));
            horde.Charm(ally, 2f, 30f, burstAtEnd: true);
            Assert.IsFalse(horde.Hostile(ally));
            Assert.AreEqual(-1, horde.FindNearest(new Vector3(5, 0, 0), 0.5f), "Allies aren't targets.");

            var player = Player(Vector3.zero);
            for (int i = 0; i < 50; i++) horde.Tick(0.05f, player);
            Assert.Less(horde.Health[foe], 100f, "The ally bit the hostile one.");
            Assert.IsFalse(horde.IsAlive(ally), "It bursts when the charm ends.");
        }

        [Test]
        public void Thrown_EnemyCrashesIntoOthers()
        {
            var fam = Family(health: 100f);
            var horde = Horde(fam);
            int thrown = horde.Spawn(0, new Vector3(0, 0, 0));
            int target = horde.Spawn(0, new Vector3(5, 0, 0));
            horde.Throw(thrown, new Vector3(10f, 2f, 0f), 40f, 1.5f, 10f);
            Assert.IsTrue(horde.Flying[thrown]);

            var player = Player(new Vector3(-20, 0, 0));
            for (int i = 0; i < 40 && horde.Flying[thrown]; i++) horde.Tick(0.02f, player);
            for (int i = 0; i < 2; i++) horde.Tick(0.02f, player);
            Assert.IsFalse(horde.Flying[thrown]);
            Assert.Less(horde.Health[target], 100f, "The crash hurt the one it hit.");
            Assert.Less(horde.Health[thrown], 100f, "And itself.");
        }

        // ---------- shock ----------

        ShockTentacleMutationConfig Shock()
        {
            var c = Make<ShockTentacleMutationConfig>();
            c.interval = L(1, 1, 1);
            c.range = L(10, 10, 10);
            c.damage = L(1, 1, 1);
            c.chains = L(2, 2, 2);
            c.chainRange = 5f;
            c.stunDuration = L(0, 1, 1);
            c.stormInterval = L(0, 0, 2);
            c.stormBolts = L(0, 0, 3);
            c.stormDamage = L(0, 0, 1);
            c.stormRadius = 12f;
            return c;
        }

        [Test]
        public void Shock_Level2StunsTheChain()
        {
            var horde = Horde(Family(health: 100f));
            int a = horde.Spawn(0, new Vector3(2, 0, 0));
            var shock = new ShockTentacleSim(Shock(), horde);
            shock.Tick(0.01f, 1, Vector3.up, Vector3.zero);
            Assert.AreEqual(0f, horde.StunLeft[a], "Level 1 doesn't stun.");
            shock = new ShockTentacleSim(Shock(), horde);
            shock.Tick(0.01f, 2, Vector3.up, Vector3.zero);
            Assert.Greater(horde.StunLeft[a], 0f);
        }

        [Test]
        public void Shock_Level3StormStrikesSeveralEnemies()
        {
            var horde = Horde(Family(health: 100f));
            for (int i = 0; i < 6; i++) horde.Spawn(0, new Vector3(8 + i * 0.1f, 0, i * 1.5f - 4f));
            horde.Tick(0f, Player(new Vector3(40, 0, 40)));
            var shock = new ShockTentacleSim(Shock(), horde);
            shock.Tick(0.01f, 2, Vector3.up, Vector3.zero);
            Assert.AreEqual(0, shock.StormStrikes.Count, "No storms at level 2.");
            shock.Tick(0.01f, 3, Vector3.up, Vector3.zero);
            Assert.AreEqual(3, shock.StormStrikes.Count);
        }

        // ---------- bomb sacs ----------

        BombSacsMutationConfig Bombs()
        {
            var c = Make<BombSacsMutationConfig>();
            c.radius = L(1, 1, 1);
            c.damage = L(5, 5, 5);
            c.bomblets = L(0, 3, 3);
            c.bombletDamage = L(0, 5, 5);
            c.bombletRadius = 1f;
            c.bombletSpread = 2f;
            c.bombletDelay = 0.1f;
            c.bombletJitter = 0f;
            c.chainRadius = L(0, 0, 3);
            c.chainDamage = L(0, 0, 50);
            c.chainDelay = 0.05f;
            return c;
        }

        [Test]
        public void Bombs_Level2ScattersBomblets()
        {
            var horde = Horde(Family(health: 100f));
            var bombs = new BombSacsSim(Bombs(), horde);
            int blasts = 0;
            horde.Exploded += (_, _) => blasts++;
            bombs.OnHit(Vector3.zero, 1);
            Assert.AreEqual(0, bombs.PendingCount);
            bombs.OnHit(Vector3.zero, 2);
            Assert.AreEqual(3, bombs.PendingCount);
            bombs.Tick(0.2f, 2);
            Assert.AreEqual(0, bombs.PendingCount);
            Assert.AreEqual(2 + 3, blasts, "Two hits, then three bomblets popped.");
        }

        [Test]
        public void Bombs_Level3KillsExplodeInTurn()
        {
            var horde = Horde(Family(health: 4f));
            horde.Spawn(0, new Vector3(0.5f, 0, 0));
            int bystander = horde.Spawn(0, new Vector3(2.5f, 0, 0));
            horde.Tick(0f, Player(new Vector3(40, 0, 40)));
            var bombs = new BombSacsSim(Bombs(), horde);
            bombs.OnHit(Vector3.zero, 3);
            Assert.IsTrue(horde.IsAlive(bystander), "Out of the first blast.");
            bombs.Tick(0.1f, 3);
            Assert.IsFalse(horde.IsAlive(bystander), "The first kill exploded and took it out.");
        }

        // ---------- tongue ----------

        [Test]
        public void Tongue_Level3HasThreeTonguesOnDifferentPrey()
        {
            var horde = Horde(Family());
            for (int i = 0; i < 4; i++) horde.Spawn(0, new Vector3(2 + i, 0, 0));
            horde.Tick(0f, Player(new Vector3(40, 0, 40)));
            var cfg = Make<TongueMutationConfig>();
            cfg.cooldown = L(1, 1, 0.01f);
            cfg.range = L(10, 10, 10);
            cfg.tongues = L(1, 1, 3);
            cfg.pullSpeed = 1f;
            cfg.eatDistance = 0.1f;
            var tongue = new TongueSim(cfg, horde);
            var player = Player(Vector3.zero);
            for (int i = 0; i < 5; i++) tongue.Tick(0.02f, 3, Vector3.zero, Vector3.zero, null, player);

            Assert.AreEqual(3, tongue.Count);
            var caught = new HashSet<int>();
            for (int i = 0; i < 3; i++) if (tongue.GrabbedAt(i) >= 0) caught.Add(tongue.GrabbedAt(i));
            Assert.AreEqual(3, caught.Count, "Each tongue has its own prey.");
        }

        // ---------- puffer ----------

        PufferSpikesMutationConfig Puffer()
        {
            var c = Make<PufferSpikesMutationConfig>();
            c.spineCount = L(4, 4, 4);
            c.spineDamage = L(1, 1, 1);
            c.burstInterval = L(0, 2, 2);
            c.burstSpines = L(0, 8, 8);
            c.barrageRate = L(0, 0, 10);
            c.spineSpeed = 10f;
            c.spineLifetime = 1f;
            c.spineRadius = 0.1f;
            c.surroundCount = 3;
            c.surroundRadius = 3f;
            c.burstMinGap = 0.5f;
            return c;
        }

        [Test]
        public void Puffer_Level2FiresRingsFromThePlayer()
        {
            var horde = Horde(Family());
            var bullets = new BulletSim(256, 50f);
            var puffer = new PufferSpikesSim(Puffer(), horde, bullets);
            puffer.Tick(0.1f, 1, Player(Vector3.zero));
            Assert.AreEqual(0, bullets.Count, "Not at level 1.");
            puffer.Tick(0.1f, 2, Player(Vector3.zero));
            Assert.AreEqual(8, bullets.Count, "A full ring.");
            puffer.Tick(0.1f, 2, Player(Vector3.zero));
            Assert.AreEqual(8, bullets.Count, "Then it waits.");
        }

        [Test]
        public void Puffer_Level2FiresEarlyWhenSurrounded()
        {
            var horde = Horde(Family());
            var bullets = new BulletSim(256, 50f);
            var puffer = new PufferSpikesSim(Puffer(), horde, bullets);
            puffer.Tick(0.1f, 2, Player(Vector3.zero));   // first ring, timer reset
            for (int i = 0; i < 3; i++) horde.Spawn(0, new Vector3(Mathf.Cos(i * 2f) * 2f, 0, Mathf.Sin(i * 2f) * 2f));
            horde.Tick(0f, Player(new Vector3(40, 0, 40)));
            puffer.Tick(0.6f, 2, Player(Vector3.zero));
            Assert.AreEqual(16, bullets.Count, "Surrounded: a second ring long before the timer.");
        }

        [Test]
        public void Puffer_Level3BarrageKeepsSpraying()
        {
            var horde = Horde(Family());
            var bullets = new BulletSim(256, 50f);
            var cfg = Puffer();
            cfg.burstInterval = L(0, 0, 0);
            var puffer = new PufferSpikesSim(cfg, horde, bullets);
            for (int i = 0; i < 10; i++) puffer.Tick(0.05f, 3, Player(Vector3.zero));
            Assert.AreEqual(10, bullets.Count, "10 shots a second for half a second, two spines each.");
        }

        // ---------- venom ----------

        VenomSacsMutationConfig Venom()
        {
            var c = Make<VenomSacsMutationConfig>();
            c.damagePerSecond = L(1, 1, 1);
            c.duration = L(5, 5, 5);
            c.puddleRadius = L(0, 2, 2);
            c.puddleDuration = L(0, 3, 3);
            c.spreadRadius = L(0, 0, 2);
            c.spreadInterval = 0.1f;
            c.spreadDurationShare = 1f;
            return c;
        }

        [Test]
        public void Venom_Level2PoisonedKillsLeavePuddles()
        {
            var horde = Horde(Family(health: 100f));
            int victim = horde.Spawn(0, new Vector3(3, 0, 0));
            int walker = horde.Spawn(0, new Vector3(3.8f, 0, 0));
            horde.Tick(0f, Player(new Vector3(40, 0, 40)));
            var venom = new VenomSacsSim(Venom(), horde);
            venom.Tick(0.01f, 2);
            venom.OnHit(victim, 2);
            horde.Kill(victim, byPlayer: true);
            Assert.AreEqual(1, venom.PuddleCount);
            venom.Tick(0.01f, 2);
            Assert.Greater(horde.PoisonLeft[walker], 0f, "Standing in the puddle poisons it.");
        }

        [Test]
        public void Venom_Level3PoisonSpreads()
        {
            var horde = Horde(Family(health: 100f));
            int sick = horde.Spawn(0, new Vector3(3, 0, 0));
            int next = horde.Spawn(0, new Vector3(4.2f, 0, 0));
            horde.Tick(0f, Player(new Vector3(40, 0, 40)));
            var venom = new VenomSacsSim(Venom(), horde);
            venom.OnHit(sick, 2);
            venom.Tick(0.2f, 2);
            Assert.AreEqual(0f, horde.PoisonLeft[next], "No spreading at level 2.");
            venom.Tick(0.2f, 3);
            Assert.Greater(horde.PoisonLeft[next], 0f);
        }

        // ---------- crab plates ----------

        CrabPlatesMutationConfig Crab()
        {
            var c = Make<CrabPlatesMutationConfig>();
            c.damageReduction = L(0, 0, 0);
            c.clawDamage = L(1, 1, 1);
            c.clawInterval = L(0.5f, 0.5f, 0.5f);
            c.clawReach = 1f;
            c.grabCount = L(0, 1, 1);
            c.squeezeDamage = L(0, 1, 1);
            c.throwDamage = L(0, 0, 30);
            c.holdTime = 0.5f;
            c.throwRange = 20f;
            c.throwSpeed = 12f;
            c.throwLift = 3f;
            c.throwGravity = 10f;
            c.throwRadius = 1.5f;
            return c;
        }

        [Test]
        public void Crab_Level2GrabsAndHolds()
        {
            var horde = Horde(Family(health: 100f));
            int id = horde.Spawn(0, new Vector3(1f, 0, 0));
            horde.Tick(0f, Player(new Vector3(40, 0, 40)));
            var cfg = Crab();
            cfg.clawInterval = L(5, 5, 5);   // one snap only, so it can't grab again straight away
            var crab = new CrabPlatesSim(cfg, horde);
            crab.Tick(0.01f, 1, Player(Vector3.zero));
            Assert.AreEqual(0, crab.HeldCount, "Level 1 only snaps.");
            crab = new CrabPlatesSim(cfg, horde);
            crab.Tick(0.01f, 2, Player(Vector3.zero));
            Assert.AreEqual(1, crab.HeldCount);
            Assert.IsTrue(horde.Grabbed[id]);
            for (int i = 0; i < 30; i++) crab.Tick(0.02f, 2, Player(Vector3.zero));
            Assert.IsFalse(horde.Grabbed[id], "Dropped after the hold.");
            Assert.IsFalse(horde.Flying[id], "Level 2 doesn't throw.");
        }

        [Test]
        public void Crab_Level3ThrowsTheHeldEnemy()
        {
            var horde = Horde(Family(health: 100f));
            int id = horde.Spawn(0, new Vector3(1f, 0, 0));
            horde.Spawn(0, new Vector3(-8f, 0, 0));
            horde.Tick(0f, Player(new Vector3(40, 0, 40)));
            var crab = new CrabPlatesSim(Crab(), horde);
            crab.Tick(0.01f, 3, Player(Vector3.zero));
            for (int i = 0; i < 30 && crab.ThrownThisTick.Count == 0; i++) crab.Tick(0.02f, 3, Player(Vector3.zero));
            Assert.IsTrue(horde.Flying[id], "Thrown.");
        }

        // ---------- spore cap ----------

        [Test]
        public void Spores_Level3TurnsCreaturesInClouds()
        {
            var horde = Horde(Family(health: 1000f));
            for (int i = 0; i < 5; i++) horde.Spawn(0, new Vector3(i * 0.3f, 0, 1f));
            horde.Tick(0f, Player(new Vector3(40, 0, 40)));
            var c = Make<SporeCapMutationConfig>();
            c.interval = L(1, 1, 1);
            c.radius = L(4, 4, 4);
            c.damagePerSecond = L(1, 1, 1);
            c.duration = L(10, 10, 10);
            c.charmChance = L(0, 0, 50);
            c.allyTime = 5f;
            var spores = new SporeCapSim(c, horde);
            spores.Tick(0.1f, 2, Vector3.zero);
            spores.Tick(0.1f, 2, Vector3.zero);
            int charmed = 0;
            foreach (int id in horde.Live) if (id < 5 && horde.CharmLeft[id] > 0f) charmed++;
            Assert.AreEqual(0, charmed, "Level 2 clouds don't turn anyone.");
            spores = new SporeCapSim(c, horde);
            spores.Tick(0.1f, 3, Vector3.zero);
            spores.Tick(0.1f, 3, Vector3.zero);
            Assert.Greater(spores.CharmedThisTick.Count + CountCharmed(horde), 0);
        }

        static int CountCharmed(HordeSim horde)
        {
            int n = 0;
            for (int k = 0; k < horde.Count; k++) if (horde.CharmLeft[horde.Live[k]] > 0f) n++;
            return n;
        }
    }
}
