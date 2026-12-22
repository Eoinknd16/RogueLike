using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The Mantis Carbine: bursts of three, and letting go on the third.</summary>
    public class MantisCarbineTests
    {
        const float Dt = 0.01f;
        readonly List<Object> created = new();
        BurstConfig burst;
        GunConfig cfg;
        BulletSim bullets;
        GunSim gun;
        HordeSim horde;
        readonly List<float> shotAt = new();
        int clean;
        float now;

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
            horde = new HordeSim(h, new List<EnemyFamilyConfig> { family }, 100f, 1);
            burst = Make<BurstConfig>();
            cfg = Make<GunConfig>();
            cfg.burst = burst;
            cfg.fireInterval = 0.01f; cfg.bulletSpeed = 60f; cfg.bulletDamage = 5f; cfg.bulletRadius = 0.1f; cfg.bulletLifetime = 0.5f; cfg.range = 28f;
            bullets = new BulletSim(128, 100f);
            gun = new GunSim(cfg, horde, bullets);
            shotAt.Clear();
            clean = 0; now = 0f;
            gun.Fired += () => shotAt.Add(now);
            gun.Burst.Released += () => clean++;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        void Tick(bool held, float dt = Dt)
        {
            now += dt;
            gun.Tick(dt, true, Vector3.zero, Vector3.up, new GunInput { trigger = held, aimPoint = new Vector3(0f, 1f, 20f), aimEnemy = -1 });
        }

        void Run(bool held, float seconds) { for (float t = 0f; t < seconds - 1e-4f; t += Dt) Tick(held); }

        // Holds until this many shots have left.
        void HoldUntil(int shots) { for (int i = 0; i < 1000 && shotAt.Count < shots; i++) Tick(true); }

        [Test]
        public void HoldingFiresThreesWithALongGapBetween()
        {
            HoldUntil(6);
            Assert.AreEqual(burst.roundGap, shotAt[1] - shotAt[0], 0.011f);
            Assert.AreEqual(burst.roundGap, shotAt[2] - shotAt[1], 0.011f);
            Assert.AreEqual(burst.recovery, shotAt[3] - shotAt[2], 0.011f);
            Assert.AreEqual(0, clean);
        }

        [Test]
        public void LettingGoOnTheThirdRoundShortensTheRecovery()
        {
            HoldUntil(3);
            Run(true, 0.05f);
            Assert.IsTrue(gun.Burst.InTime);
            Tick(false);
            Assert.AreEqual(1, clean);
            Assert.IsTrue(gun.Burst.Clean);
            float third = shotAt[2];
            Run(false, 0.05f);
            HoldUntil(4);
            Assert.AreEqual(burst.cleanRecovery, shotAt[3] - third, 0.07f);
            Assert.Less(shotAt[3] - third, burst.recovery * 0.6f);
        }

        [Test]
        public void JustBeforeTheThirdCountsToo()
        {
            HoldUntil(2);
            Run(true, burst.roundGap - 0.03f);
            Run(false, 0.1f);
            Assert.AreEqual(3, shotAt.Count, "The burst still finishes.");
            Assert.AreEqual(1, clean);
        }

        [Test]
        public void TooEarlyOrTooLateDoesntCount()
        {
            Tick(true);
            Run(false, 1f);
            Assert.AreEqual(3, shotAt.Count, "A tap is a whole burst.");
            Assert.AreEqual(0, clean);
            HoldUntil(6);
            Run(true, burst.cleanAfter + 0.03f);
            Tick(false);
            Assert.AreEqual(0, clean);
            float sixth = shotAt[5];
            Tick(true);   // pulled again too soon: waits out the whole recovery
            HoldUntil(7);
            Assert.AreEqual(burst.recovery, shotAt[6] - sixth, 0.011f);
        }

        [Test]
        public void ATapWhileItRecoversFiresOnceItCan()
        {
            HoldUntil(3);
            Run(true, 0.3f);
            Tick(false); Tick(true); Tick(false);
            Run(false, 1f);
            Assert.AreEqual(6, shotAt.Count);
            Assert.AreEqual(burst.recovery, shotAt[3] - shotAt[2], 0.011f);
        }

        [Test]
        public void TheOddsAreWorthLearning()
        {
            // The same five seconds, held down and then with every burst let go in time.
            Run(true, 5f);
            int lazy = shotAt.Count;
            Run(false, 1f);
            shotAt.Clear();
            for (float until = now + 5f; now < until;)
            {
                int from = shotAt.Count;
                HoldUntil(from + 3);
                Run(true, 0.08f);
                Run(false, 0.1f);
            }
            Assert.Greater(shotAt.Count, lazy * 1.5f);
        }

        [Test]
        public void PausingStopsABurst()
        {
            Tick(true); Tick(true);
            Tick(false, dt: 0f);
            int shots = shotAt.Count;
            Run(false, 1f);
            Assert.AreEqual(shots, shotAt.Count);
        }

        [Test]
        public void AGunThatFiresItselfDoesItInBurstsToo()
        {
            horde.Spawn(0, new Vector3(0f, 0f, 10f));
            horde.Tick(0f, new PlayerTarget { position = new Vector3(0f, 0f, -90f), height = 1.8f, radius = 0.4f });
            gun.AutoAim = gun.AutoFire = true;
            Run(false, 1f);
            Assert.That(shotAt.Count, Is.InRange(5, 7));
        }
    }
}
