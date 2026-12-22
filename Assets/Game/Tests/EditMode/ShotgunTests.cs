using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The shotgun: its cone, squeezing it, and finding and keeping guns.</summary>
    public class ShotgunTests
    {
        readonly List<Object> created = new();
        GunConfig cfg;
        BulletSim bullets;
        GunSim gun;
        int shots;

        T Make<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            created.Add(so);
            return so;
        }

        [SetUp]
        public void SetUp()
        {
            var family = Make<EnemyFamilyConfig>();
            family.radius = 0.5f; family.maxHealth = 100f; family.damageTakenMultiplier = 1f;
            var h = Make<HordeConfig>();
            h.capacity = 8; h.gridCellSize = 2f; h.separationSpacing = 1f;
            var horde = new HordeSim(h, new List<EnemyFamilyConfig> { family }, 100f, 1);
            cfg = Make<GunConfig>();
            cfg.fireInterval = 0.8f; cfg.bulletSpeed = 40f; cfg.bulletDamage = 5f; cfg.bulletRadius = 0.1f; cfg.bulletLifetime = 0.25f; cfg.range = 20f;
            cfg.pellets = 9; cfg.spread = 12f; cfg.tightSpread = 3f; cfg.squeezeSeconds = 0.5f; cfg.squeezedReach = 2f;
            bullets = new BulletSim(64, 100f);
            gun = new GunSim(cfg, horde, bullets);
            shots = 0;
            gun.Fired += () => shots++;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        void Tick(bool held, float dt = 0.05f) =>
            gun.Tick(dt, true, Vector3.zero, Vector3.up, new GunInput { trigger = held, aimPoint = new Vector3(0f, 1f, 20f), aimEnemy = -1 });

        float Widest()
        {
            float widest = 0f;
            for (int k = 0; k < bullets.Count; k++) widest = Mathf.Max(widest, Vector3.Angle(Vector3.forward, bullets.Velocity[bullets.Live[k]]));
            return widest;
        }

        [Test]
        public void ATapFiresAWideConeOnLettingGo()
        {
            Tick(true);
            Assert.AreEqual(0, shots, "Not while it's held.");
            Tick(false);
            Assert.AreEqual(1, shots, "One shot, however many pellets.");
            Assert.AreEqual(9, bullets.Count);
            Assert.That(Widest(), Is.InRange(6f, 12.01f));
            for (int i = 0; i < 30; i++) Tick(false);
            Assert.AreEqual(1, shots);
        }

        [Test]
        public void HoldingSqueezesItTight()
        {
            for (int i = 0; i < 12; i++) Tick(true);
            Assert.AreEqual(1f, gun.Squeeze01);
            Assert.AreEqual(3f, gun.Spread, 1e-3f);
            Assert.AreEqual(0, shots);
            Tick(false);
            Assert.AreEqual(1, shots);
            Assert.LessOrEqual(Widest(), 3.01f);
            Assert.AreEqual(0f, gun.Squeeze01, "Loose again for the next one.");
        }

        [Test]
        public void ATapWhileItRecoversFiresOnceItCan()
        {
            Tick(true); Tick(false);
            Tick(true); Tick(false);
            Assert.AreEqual(1, shots);
            for (int i = 0; i < 20; i++) Tick(false);
            Assert.AreEqual(2, shots);
        }

        [Test]
        public void PausingWhileSqueezingDoesntFire()
        {
            Tick(true); Tick(true);
            Tick(false, dt: 0f);
            for (int i = 0; i < 20; i++) Tick(false);
            Assert.AreEqual(0, shots);
        }

        [Test]
        public void AnOrdinaryGunStillFiresWhileHeld()
        {
            var plain = Make<GunConfig>();
            plain.fireInterval = 0.25f; plain.bulletSpeed = 40f; plain.bulletLifetime = 5f; plain.range = 20f;
            gun.Use(plain);
            for (int i = 0; i < 21; i++) Tick(true);
            Assert.That(shots, Is.InRange(4, 5));
            Assert.AreEqual(shots, bullets.Count);
            Assert.AreEqual(0f, Widest(), 1e-3f);
        }

        [Test]
        public void AGunMustBeFoundAndStaysFound()
        {
            var campaign = Make<CampaignConfig>();
            campaign.frames.Add(new GunFrame { id = "scrap", biomass = 30 });
            campaign.patterns.Add(new GunPattern { id = "living_gun" });
            campaign.patterns.Add(new GunPattern { id = "crab_shotgun" });
            string root = Path.Combine(Path.GetTempPath(), "roguelike_gun_tests_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var s = CampaignSession.LoadOrCreate(new SaveStore(root), campaign);
                var draft = new BuildRecord { pattern = "crab_shotgun" };
                Assert.AreEqual(SurgeryResult.PatternLocked, s.CommitBuild(draft, 0));
                Assert.IsTrue(s.UnlockPattern("crab_shotgun"));
                Assert.IsFalse(s.UnlockPattern("crab_shotgun"), "Only once.");
                Assert.AreEqual(SurgeryResult.Ok, s.CommitBuild(draft, 0));
                var again = CampaignSession.LoadOrCreate(new SaveStore(root), campaign);
                Assert.AreEqual("crab_shotgun", again.Character.build.pattern);
                Assert.IsFalse(again.Character.build.SameAs(new BuildRecord()));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Test]
        public void ARoomCutOffFromTheMapIsWalkableWhenItHasItsOwnStart()
        {
            // Two strips with a gap between them.
            var walkable = new bool[30];
            for (int i = 0; i < 30; i++) walkable[i] = i % 10 != 5;
            var start = new Vector3(1.5f, 0f, 1.5f);
            Assert.IsFalse(new GroundMap(0f, 0f, 1f, 10, 3, new float[30], walkable, 1f, start).Walkable(new Vector3(8.5f, 0f, 1.5f)));
            Assert.IsTrue(new GroundMap(0f, 0f, 1f, 10, 3, new float[30], walkable, 1f, start, new[] { new Vector3(8.5f, 0f, 1.5f) }).Walkable(new Vector3(8.5f, 0f, 1.5f)));
        }
    }
}
