using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The five later families (burrow, ambush, dive) and their mutations (shell, wings, thorns, jaws, plates).</summary>
    public class NewFamilyTests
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
            horde.Tick(0f, Player(new Vector3(40, 0, 40)));
            return horde;
        }

        static PlayerTarget Player(Vector3 at) => new() { position = at, radius = 0.4f, height = 1.8f };
        static float[] L(float a, float b, float c) => new[] { a, b, c };

        // ---------- families ----------

        [Test]
        public void Sandworm_TunnelsWhenFarAndSurfacesClose()
        {
            var fam = Family(speed: 4f);
            fam.burrows = true; fam.surfaceRange = 3f; fam.burrowTime = 0.2f; fam.burrowSpeedMultiplier = 1f;
            var horde = Horde(fam);
            int id = horde.Spawn(0, new Vector3(15, 0, 0));
            Assert.IsFalse(horde.Hostile(id), "Starts underground.");
            Assert.AreEqual(-1, horde.FindNearest(new Vector3(15, 0, 0), 1f), "Can't be shot while burrowed.");

            for (int i = 0; i < 200 && horde.Position[id].x > 1.5f; i++) horde.Tick(0.02f, Player(Vector3.zero));
            for (int i = 0; i < 20; i++) horde.Tick(0.02f, Player(Vector3.zero));
            Assert.IsTrue(horde.Hostile(id), "Surfaces near the player.");
        }

        [Test]
        public void StoneMimic_WaitsStillUntilThePlayerComesClose()
        {
            var fam = Family(speed: 4f);
            fam.ambushRange = 5f;
            var horde = Horde(fam);
            int id = horde.Spawn(0, new Vector3(10, 0, 0));
            int woke = 0;
            horde.Woke += _ => woke++;
            for (int i = 0; i < 30; i++) horde.Tick(0.05f, Player(Vector3.zero));
            Assert.AreEqual(10f, horde.Position[id].x, 1e-3f, "Sits like a rock.");

            for (int i = 0; i < 30; i++) horde.Tick(0.05f, Player(new Vector3(6, 0, 0)));
            Assert.Greater(woke, 0, "Wakes up.");
            Assert.Less(horde.Position[id].x, 9.5f, "Then chases.");
        }

        [Test]
        public void StoneMimic_WakesWhenShot()
        {
            var fam = Family(health: 50f, speed: 4f);
            fam.ambushRange = 5f;
            var horde = Horde(fam);
            int id = horde.Spawn(0, new Vector3(20, 0, 0));
            horde.Damage(id, 1f, byPlayer: true);
            for (int i = 0; i < 20; i++) horde.Tick(0.05f, Player(Vector3.zero));
            Assert.Less(horde.Position[id].x, 19.5f);
        }

        [Test]
        public void Razorbird_DivesWhileCharging()
        {
            var fam = Family(speed: 3f);
            fam.movement = EnemyMovement.Float; fam.floatHeight = 3f;
            fam.chargeRange = 8f; fam.chargeSpeedMultiplier = 1.5f; fam.diveHeight = 0.3f; fam.diveSpeed = 10f;
            var horde = Horde(fam);
            int far = horde.Spawn(0, new Vector3(30, 0, 0));
            int near = horde.Spawn(0, new Vector3(-6, 0, 0));
            for (int i = 0; i < 20; i++) horde.Tick(0.03f, Player(Vector3.zero));
            Assert.Greater(horde.Position[far].y, 2f, "Cruises high.");
            Assert.Less(horde.Position[near].y, 1.5f, "Swoops down to bite.");
        }

        // ---------- player hits and knockback ----------

        [Test]
        public void Bites_AreRecordedAsPlayerHits()
        {
            var fam = Family();
            fam.contactDamage = 7f; fam.contactCooldown = 1f;
            var horde = Horde(fam);
            int id = horde.Spawn(0, new Vector3(0.85f, 0, 0));
            horde.Tick(0.05f, Player(Vector3.zero));
            Assert.AreEqual(1, horde.PlayerHits.Count);
            Assert.AreEqual(id, horde.PlayerHits[0].id);
            Assert.AreEqual(7f, horde.PlayerHits[0].damage, 1e-4f);
        }

        // ---------- snail shell ----------

        [Test]
        public void Shell_SoaksHitsThenRecharges()
        {
            var cfg = Make<SnailShellMutationConfig>();
            cfg.shield = L(20, 30, 40); cfg.rechargeDelay = L(1, 1, 1); cfg.rechargeRate = L(10, 10, 10); cfg.reflectDamage = L(0, 0, 0);
            var shell = new SnailShellSim(cfg, Horde(Family()));
            shell.Tick(0f, 1);
            Assert.AreEqual(20f, shell.Shield, 1e-4f);

            float through = shell.Absorb(new List<PlayerHit> { new() { id = -1, damage = 15f }, new() { id = -1, damage = 15f } }, Vector3.zero, 1);
            Assert.AreEqual(10f, through, 1e-4f);
            Assert.IsTrue(shell.BrokeThisTick);

            shell.Tick(0.5f, 1);
            Assert.AreEqual(0f, shell.Shield, 1e-4f, "Waits for the delay.");
            shell.Tick(0.6f, 1);
            shell.Tick(1f, 1);
            Assert.Greater(shell.Shield, 5f, "Then refills.");
        }

        [Test]
        public void Shell_Level3_ThrowsBitesBack()
        {
            var cfg = Make<SnailShellMutationConfig>();
            cfg.shield = L(20, 30, 40); cfg.rechargeDelay = L(1, 1, 1); cfg.rechargeRate = L(10, 10, 10); cfg.reflectDamage = L(0, 0, 5);
            cfg.reflectPush = 9f; cfg.reflectLift = 4f; cfg.reflectGravity = 25f;
            var horde = Horde(Family(health: 100f));
            int id = horde.Spawn(0, new Vector3(1, 0, 0));
            var shell = new SnailShellSim(cfg, horde);
            shell.Tick(0f, 3);
            shell.Absorb(new List<PlayerHit> { new() { id = id, damage = 5f } }, Vector3.zero, 3);
            Assert.AreEqual(95f, horde.Health[id], 1e-3f);
            Assert.Contains(id, shell.ReflectedThisTick);
            Assert.IsFalse(horde.Hostile(id), "Thrown through the air.");
        }

        // ---------- razor wings ----------

        [Test]
        public void Wings_GiveAJumpInMidAir()
        {
            var p = Make<PlayerConfig>();
            p.moveSpeed = 7f; p.acceleration = 60f; p.deceleration = 45f; p.turnSpeed = 900f;
            p.dashSpeed = 24f; p.dashDuration = 0.16f; p.dashCooldown = 1.2f;
            p.jumpHeight = 1.4f; p.gravity = 32f; p.groundStickVelocity = 2f; p.coyoteTime = 0.1f; p.jumpBufferTime = 0.12f;
            const float dt = 1f / 60f;

            var m = new PlayerMotor(p) { AirJumps = 1, AirJumpHeight = 1.5f };
            int airJumps = 0;
            m.AirJumped += () => airJumps++;
            m.Tick(dt, new MotorInput(), true, Vector3.forward);
            m.Tick(dt, new MotorInput { jumpPressed = true }, true, Vector3.forward);
            for (int i = 0; i < 20; i++) m.Tick(dt, new MotorInput(), false, Vector3.forward);
            float before = m.Vertical;
            m.Tick(dt, new MotorInput { jumpPressed = true }, false, Vector3.forward);
            Assert.AreEqual(1, airJumps);
            Assert.Greater(m.Vertical, before + 1f);

            for (int i = 0; i < 5; i++) m.Tick(dt, new MotorInput(), false, Vector3.forward);
            m.Tick(dt, new MotorInput { jumpPressed = true }, false, Vector3.forward);
            Assert.AreEqual(1, airJumps, "Only one per trip.");
        }

        [Test]
        public void Motor_LandingReportsFallSpeed()
        {
            var p = Make<PlayerConfig>();
            p.moveSpeed = 7f; p.acceleration = 60f; p.deceleration = 45f; p.gravity = 32f; p.groundStickVelocity = 2f; p.coyoteTime = 0.1f;
            const float dt = 1f / 60f;
            var m = new PlayerMotor(p);
            float landed = -1f;
            m.Landed += s => landed = s;
            m.Tick(dt, new MotorInput(), true, Vector3.forward);
            for (int i = 0; i < 30; i++) m.Tick(dt, new MotorInput(), false, Vector3.forward);
            m.Tick(dt, new MotorInput(), true, Vector3.forward);
            Assert.Greater(landed, 10f);
        }

        // ---------- cactus thorns ----------

        CactusThornsMutationConfig Thorns()
        {
            var cfg = Make<CactusThornsMutationConfig>();
            cfg.needles = L(3, 4, 5); cfg.needleDamage = L(4, 5, 6); cfg.ricochets = L(0, 1, 2);
            cfg.volleyEvery = L(0, 0, 3); cfg.volleyNeedles = L(0, 0, 7);
            cfg.splitSpread = 35f; cfg.volleySpread = 18f; cfg.needleSpeed = 30f; cfg.needleRadius = 0.12f; cfg.needleLifetime = 0.5f; cfg.ricochetRange = 7f;
            return cfg;
        }

        [Test]
        public void Thorns_HitsSplitIntoNeedles()
        {
            var horde = Horde(Family());
            int id = horde.Spawn(0, new Vector3(5, 0, 0));
            var bullets = new BulletSim(64, 50f);
            var thorns = new CactusThornsSim(Thorns(), horde, bullets);
            thorns.OnHit(new Vector3(5, 0.5f, 0), Vector3.right, id, 1);
            Assert.AreEqual(3, bullets.Count);
            Assert.AreEqual(1, thorns.SplitsThisTick);
        }

        [Test]
        public void Thorns_Level3_VolleyEveryFewShots()
        {
            var bullets = new BulletSim(64, 50f);
            var thorns = new CactusThornsSim(Thorns(), Horde(Family()), bullets);
            for (int i = 0; i < 2; i++) thorns.OnFired(Vector3.up, Vector3.forward, 3);
            Assert.AreEqual(0, bullets.Count);
            thorns.OnFired(Vector3.up, Vector3.forward, 3);
            Assert.AreEqual(7, bullets.Count);
        }

        [Test]
        public void Bullets_RicochetToTheNextCreature()
        {
            var horde = Horde(Family(health: 100f));
            int a = horde.Spawn(0, new Vector3(3, 0, 0));
            int b = horde.Spawn(0, new Vector3(3, 0, 4));
            horde.Tick(0f, Player(new Vector3(-40, 0, -40)));
            var bullets = new BulletSim(16, 50f);
            var hits = new List<int>();
            bullets.Hit += (_, id, _) => hits.Add(id);
            bullets.Fire(new Vector3(0, 0.5f, 0), new Vector3(20, 0, 0), 5f, 0.15f, 2f, isSecondary: true, bounces: 1, bounceSearch: 7f);
            for (int i = 0; i < 60; i++) bullets.Tick(0.01f, horde);
            CollectionAssert.AreEqual(new[] { a, b }, hits);
        }

        // ---------- sandworm jaws ----------

        [Test]
        public void Jaws_SwallowOnlyWeakenedCreaturesNearTheMouth()
        {
            var cfg = Make<SandwormJawsMutationConfig>();
            cfg.biteRange = L(2, 2, 2); cfg.biteHealthShare = L(0.3f, 0.3f, 0.3f); cfg.biteCount = L(1, 2, 2);
            cfg.slurpBonus = L(1, 1, 1); cfg.vacuumRadius = L(0, 0, 0); cfg.vacuumSpeed = L(0, 0, 0); cfg.biteInterval = 0.5f;
            var horde = Horde(Family(health: 100f));
            int healthy = horde.Spawn(0, new Vector3(1, 0, 0));
            int weak = horde.Spawn(0, new Vector3(-1, 0, 0));
            int farWeak = horde.Spawn(0, new Vector3(9, 0, 0));
            horde.Damage(weak, 80f, byPlayer: true);
            horde.Damage(farWeak, 80f, byPlayer: true);
            horde.Tick(0f, Player(new Vector3(-40, 0, -40)));
            var jaws = new SandwormJawsSim(cfg, horde);
            jaws.Tick(0.1f, 1, new Vector3(0, 1, 0));
            Assert.AreEqual(1, jaws.SwallowedThisTick.Count);
            Assert.IsFalse(horde.IsAlive(weak));
            Assert.IsTrue(horde.IsAlive(healthy));
            Assert.IsTrue(horde.IsAlive(farWeak));
        }

        [Test]
        public void Jaws_Level3_VacuumPullsCreaturesIn()
        {
            var cfg = Make<SandwormJawsMutationConfig>();
            cfg.biteRange = L(1, 1, 1); cfg.biteHealthShare = L(0, 0, 0); cfg.biteCount = L(1, 1, 1);
            cfg.slurpBonus = L(1, 1, 1); cfg.vacuumRadius = L(0, 0, 8); cfg.vacuumSpeed = L(0, 0, 4); cfg.biteInterval = 0.5f;
            var horde = Horde(Family(health: 100f));
            int id = horde.Spawn(0, new Vector3(6, 0, 0));
            horde.Tick(0f, Player(new Vector3(-40, 0, -40)));
            var jaws = new SandwormJawsSim(cfg, horde);
            for (int i = 0; i < 10; i++) jaws.Tick(0.05f, 3, new Vector3(0, 1, 0));
            Assert.IsTrue(jaws.Vacuuming);
            Assert.Less(horde.Position[id].x, 5.2f);
        }

        // ---------- stone plates ----------

        StonePlatesMutationConfig Plates()
        {
            var cfg = Make<StonePlatesMutationConfig>();
            cfg.damageMultiplier = L(0.8f, 0.8f, 0.8f); cfg.knockbackImmune = L(0, 1, 1);
            cfg.slamDamage = L(0, 0, 30); cfg.slamRadius = L(0, 0, 4);
            cfg.slamMinFallSpeed = 5f; cfg.slamCooldown = 0.8f; cfg.slamPush = 7f; cfg.slamLift = 5f; cfg.slamGravity = 25f;
            return cfg;
        }

        [Test]
        public void Plates_ResistDamageAndKnockbackFromLevel2()
        {
            var plates = new StonePlatesSim(Plates(), Horde(Family()));
            Assert.AreEqual(1f, plates.DamageMultiplier(0));
            Assert.AreEqual(0.8f, plates.DamageMultiplier(1), 1e-4f);
            Assert.IsFalse(plates.KnockbackImmune(1));
            Assert.IsTrue(plates.KnockbackImmune(2));
        }

        [Test]
        public void Plates_Level3_HardLandingSlams()
        {
            var horde = Horde(Family(health: 100f));
            int near = horde.Spawn(0, new Vector3(2, 0, 0));
            int far = horde.Spawn(0, new Vector3(10, 0, 0));
            horde.Tick(0f, Player(new Vector3(-40, 0, -40)));
            var plates = new StonePlatesSim(Plates(), horde);

            Assert.IsFalse(plates.Land(Vector3.zero, 3f, 3), "A soft landing does nothing.");
            Assert.IsFalse(plates.Land(Vector3.zero, 12f, 2), "Needs level 3.");
            Assert.IsTrue(plates.Land(Vector3.zero, 12f, 3));
            Assert.Less(horde.Health[near], 100f);
            Assert.AreEqual(100f, horde.Health[far], 1e-4f);
            Assert.IsFalse(plates.Land(Vector3.zero, 12f, 3), "Cooldown.");
        }
    }
}
