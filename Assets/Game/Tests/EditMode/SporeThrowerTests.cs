using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The Spore Thrower: holding paints and fills the sac, a tap spends it, and the spores hurt and slow.</summary>
    public class SporeThrowerTests
    {
        readonly List<Object> created = new();
        SporeFeedConfig cfg;
        HordeSim horde;
        BulletSim bullets;
        SporeFeedSim feed;
        Vector3 aim;
        int thrown, empty;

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
            family.radius = 0.5f; family.maxHealth = 1000f; family.damageTakenMultiplier = 1f; family.moveSpeed = 4f;
            var h = Make<HordeConfig>();
            h.capacity = 32; h.gridCellSize = 2f; h.separationSpacing = 1f;
            horde = new HordeSim(h, new List<EnemyFamilyConfig> { family }, 100f, 1);
            cfg = Make<SporeFeedConfig>();
            bullets = new BulletSim(256, 100f);
            feed = new SporeFeedSim(horde, bullets);
            thrown = empty = 0;
            feed.Thrown += () => thrown++;
            feed.Empty += () => empty++;
            aim = new Vector3(0f, 0f, 6f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        void Tick(bool held, float dt = 0.05f, float turn = 0f) => feed.Tick(dt, cfg, held, Vector3.up, aim, 1f, turn);
        void Hold(float seconds) { for (float t = 0f; t < seconds; t += 0.05f) Tick(true); }
        void Wait(float seconds) { for (float t = 0f; t < seconds; t += 0.05f) Tick(false); }
        static PlayerTarget Far => new() { position = new Vector3(0f, 0f, 90f), height = 1.8f, radius = 0.4f };

        int Creature(Vector3 at)
        {
            int id = horde.Spawn(0, at);
            horde.Tick(0f, Far);   // builds the grid
            return id;
        }

        [Test]
        public void HoldingPaintsTheGroundAndFillsTheSac()
        {
            Hold(cfg.tapSeconds + cfg.fillSeconds + 0.3f);
            Assert.AreEqual(1f, feed.Pressure);
            Assert.Greater(feed.Patches.Count, 0);
            Assert.Greater(bullets.Count, 0);
            foreach (var p in feed.Patches) Assert.LessOrEqual(new Vector2(p.at.x, p.at.z).magnitude, cfg.sprayRange + 0.5f);
            Tick(false);
            Assert.AreEqual(0, thrown, "Letting go after a long spray isn't a tap.");
            Assert.AreEqual(1f, feed.Pressure, "And the sac stays full.");
        }

        [Test]
        public void ATapSpendsTheSacOnACloudAndAFullerSacMakesABiggerOne()
        {
            float Cloud(float spray)
            {
                Hold(cfg.tapSeconds + spray);
                Tick(false); Tick(true); Tick(false);
                Assert.AreEqual(0f, feed.Pressure);
                Wait(cfg.cloudFlight + 0.1f);
                Assert.AreEqual(1, feed.Clouds.Count);
                float radius = feed.Clouds[0].radius;
                Wait(cfg.cloudSeconds + 0.1f);
                Assert.AreEqual(0, feed.Clouds.Count);
                return radius;
            }
            float small = Cloud(cfg.fillSeconds * 0.5f), big = Cloud(cfg.fillSeconds + 0.2f);
            Assert.AreEqual(2, thrown);
            Assert.Greater(big, small);
            Assert.AreEqual(cfg.cloudRadius.y, big, 1e-3f);
        }

        [Test]
        public void ATapWithTooLittleInTheSacThrowsNothing()
        {
            Tick(true); Tick(false);
            Assert.AreEqual(1, empty);
            Hold(cfg.tapSeconds + 0.2f);
            float before = feed.Pressure;
            Tick(false); Tick(true); Tick(false);
            Assert.AreEqual(2, empty);
            Assert.AreEqual(0, thrown);
            Assert.AreEqual(before, feed.Pressure, "It isn't wasted.");
        }

        [Test]
        public void PausingIsntATap()
        {
            Hold(cfg.tapSeconds + cfg.fillSeconds);
            Tick(false); Tick(true);
            Tick(false, dt: 0f);
            Wait(0.5f);
            Assert.AreEqual(0, thrown);
        }

        [Test]
        public void PaintedGroundHurtsAndSlowsAndDoesntStack()
        {
            int id = Creature(aim);
            Hold(cfg.tapSeconds + 0.6f);
            bullets.Clear();
            Tick(false);
            Assert.IsTrue(horde.IsSlowed(id));
            float before = horde.Health[id];
            Wait(2f);
            Assert.AreEqual(cfg.patchDamage * 2f, before - horde.Health[id], cfg.patchDamage * 0.3f, "However many patches it stands in.");
        }

        [Test]
        public void SlowedCreaturesCoverLessGroundAndRecover()
        {
            float Walk(int id)
            {
                Vector3 from = horde.Position[id];
                for (int i = 0; i < 20; i++) horde.Tick(0.05f, Far);
                return Vector3.Distance(from, horde.Position[id]);
            }
            int one = Creature(Vector3.zero);
            horde.Slow(one, 0.5f, 1f);
            float slow = Walk(one), after = Walk(one);
            Assert.Greater(slow, 0f);
            Assert.AreEqual(after * 0.5f, slow, after * 0.15f);
            Assert.IsFalse(horde.IsSlowed(one));
        }

        [Test]
        public void TheGroundNeverHoldsMoreThanItsLimitAndWithers()
        {
            cfg.maxPatches = 6; cfg.sprayInterval = 0.05f; cfg.globSpread = 0f;
            for (int i = 0; i < 80; i++) { aim = Quaternion.Euler(0f, i * 25f, 0f) * new Vector3(0f, 0f, 8f); Tick(true); }
            Assert.AreEqual(6, feed.Patches.Count);
            Wait(cfg.patchSeconds + 0.2f);
            Assert.AreEqual(0, feed.Patches.Count);
        }

        [Test]
        public void ACloudCanTurnWhatsInItWithASporeCap()
        {
            int turned = -1;
            feed.Turned += id => turned = id;
            int inside = Creature(aim);
            Hold(cfg.tapSeconds + cfg.fillSeconds);
            Tick(false); Tick(true); Tick(false);
            for (int i = 0; i < 20; i++) Tick(false, turn: 100f);
            Assert.AreEqual(inside, turned);
        }

        [Test]
        public void SwappingGunsEmptiesTheSacButLeavesTheGround()
        {
            Hold(1f);
            int patches = feed.Patches.Count;
            feed.LetGo();
            Assert.AreEqual(0f, feed.Pressure);
            for (int i = 0; i < 5; i++) feed.Tick(0.05f, null, true, Vector3.up, aim, 1f, 0f);
            Assert.AreEqual(patches, feed.Patches.Count);
            Assert.AreEqual(0, thrown);
        }

        [Test]
        public void AGunWithAFeedFiresNoBulletsOfItsOwn()
        {
            var plain = Make<GunConfig>();
            plain.spores = cfg;
            var gun = new GunSim(plain, horde, bullets);
            for (int i = 0; i < 20; i++) gun.Tick(0.05f, true, Vector3.zero, Vector3.up, new GunInput { trigger = true, aimPoint = aim, aimEnemy = -1 });
            Assert.AreEqual(0, bullets.Count);
            Assert.AreEqual(aim, gun.AimPoint, "It still aims.");
        }
    }
}
