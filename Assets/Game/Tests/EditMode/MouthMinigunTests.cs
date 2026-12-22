using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The Mouth Minigun: spinning up, and heat that stays.</summary>
    public class MouthMinigunTests
    {
        const float Dt = 0.02f;
        readonly List<Object> created = new();
        SpinConfig spin;
        GunConfig cfg;
        BulletSim bullets;
        GunSim gun;
        int shots, locks, readies;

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
            spin = Make<SpinConfig>();
            cfg = Make<GunConfig>();
            cfg.spin = spin;
            cfg.fireInterval = 0.01f; cfg.bulletSpeed = 50f; cfg.bulletDamage = 3f; cfg.bulletRadius = 0.1f; cfg.bulletLifetime = 0.5f; cfg.range = 26f;
            bullets = new BulletSim(1024, 100f);
            gun = new GunSim(cfg, horde, bullets);
            shots = locks = readies = 0;
            gun.Spin.Overheat += () => locks++;
            gun.Spin.Ready += () => readies++;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        void Tick(bool held, float dt = Dt)
        {
            int before = bullets.Count;
            gun.Tick(dt, true, Vector3.zero, Vector3.up, new GunInput { trigger = held, aimPoint = new Vector3(0f, 1f, 20f), aimEnemy = -1 });
            shots += bullets.Count - before;
        }

        void Run(bool held, float seconds) { for (float t = 0f; t < seconds - 1e-4f; t += Dt) Tick(held); }

        [Test]
        public void ItSpinsUpBeforeItFires()
        {
            Run(true, spin.spinUp * spin.firesFrom - 0.05f);
            Assert.AreEqual(0, shots);
            Run(true, 0.12f);
            Assert.Greater(shots, 0);
        }

        [Test]
        public void ItGetsFasterAndLettingGoKeepsSomeSpin()
        {
            Run(true, spin.spinUp * spin.firesFrom + 0.3f);
            int early = shots;
            Run(true, 1f);
            shots = 0;
            Run(true, 1f);
            Assert.That(shots, Is.InRange(spin.rounds.y - 1.5f, spin.rounds.y + 1.5f));
            Assert.Less(early / 0.3f, spin.rounds.y);
            Run(false, 0.2f);
            shots = 0;
            Run(true, 0.1f);
            Assert.Greater(shots, 0, "Still turning, so it fires at once.");
        }

        [Test]
        public void HeatStaysBetweenBurstsAndGoesSlowly()
        {
            Run(true, 3f);
            float hot = gun.Spin.Heat;
            Assert.Greater(hot, 0.2f);
            Run(false, spin.coolsAfter);
            Assert.AreEqual(hot, gun.Spin.Heat, 0.02f, "Not at once.");
            Run(false, 1f);
            Assert.AreEqual(hot - spin.cooling, gun.Spin.Heat, 0.02f);
        }

        [Test]
        public void TooHotLocksItUntilItHasCooled()
        {
            for (int i = 0; i < 2000 && locks == 0; i++) Tick(true);
            Assert.AreEqual(1, locks);
            Assert.IsTrue(gun.Spin.Overheated);
            int at = shots;
            Run(true, 1f);
            Assert.AreEqual(at, shots, "However hard it's squeezed.");
            for (int i = 0; i < 1000 && readies == 0; i++) Tick(false);
            Assert.AreEqual(spin.readyAt, gun.Spin.Heat, 0.02f);
            Run(true, spin.spinUp + 0.2f);
            Assert.Greater(shots, at);
        }

        [Test]
        public void RoundsScatterMoreWhenItsHot()
        {
            float Worst(float seconds)
            {
                bullets.Clear();
                Run(true, seconds);
                float worst = 0f;
                for (int k = 0; k < bullets.Count; k++) worst = Mathf.Max(worst, Vector3.Angle(Vector3.forward, bullets.Velocity[bullets.Live[k]]));
                return worst;
            }
            float cold = Worst(1.2f);
            Run(true, 3f);
            float hot = Worst(0.6f);
            Assert.LessOrEqual(cold, Mathf.Lerp(spin.spread.x, spin.spread.y, 0.2f));
            Assert.Greater(hot, cold);
        }

        [Test]
        public void ASlowFrameFiresWhatItShouldHave()
        {
            Run(true, spin.spinUp + 0.1f);
            shots = 0;
            for (int i = 0; i < 10; i++) Tick(true, 0.1f);
            Assert.That(shots, Is.InRange(spin.rounds.y - 2f, spin.rounds.y + 1f));
        }

        [Test]
        public void AnotherGunStartsCold()
        {
            Run(true, 3f);
            var plain = Make<GunConfig>();
            gun.Use(plain);
            gun.Use(cfg);
            Assert.AreEqual(0f, gun.Spin.Heat);
            Assert.AreEqual(0f, gun.Spin.Speed);
        }
    }
}
