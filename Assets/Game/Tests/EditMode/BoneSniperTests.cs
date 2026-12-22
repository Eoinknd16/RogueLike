using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The Bone Sniper: timing a breath, and shots that go through things.</summary>
    public class BoneSniperTests
    {
        const float Dt = 0.02f;
        readonly List<Object> created = new();
        BreathConfig breath;
        GunConfig cfg;
        HordeSim horde;
        BulletSim bullets;
        GunSim gun;
        int shots, lost;

        T Make<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            created.Add(so);
            return so;
        }

        [SetUp]
        public void SetUp()
        {
            var soft = Make<EnemyFamilyConfig>();
            soft.radius = 0.5f; soft.maxHealth = 1000f; soft.damageTakenMultiplier = 1f;
            var shelled = Make<EnemyFamilyConfig>();
            shelled.radius = 0.5f; shelled.maxHealth = 1000f; shelled.damageTakenMultiplier = 0.5f;
            var h = Make<HordeConfig>();
            h.capacity = 32; h.gridCellSize = 2f; h.separationSpacing = 1f;
            horde = new HordeSim(h, new List<EnemyFamilyConfig> { soft, shelled }, 200f, 1);
            breath = Make<BreathConfig>();
            cfg = Make<GunConfig>();
            cfg.breath = breath;
            cfg.fireInterval = 0.5f; cfg.bulletSpeed = 160f; cfg.bulletDamage = 40f; cfg.bulletRadius = 0.1f; cfg.bulletLifetime = 0.6f; cfg.range = 90f;
            bullets = new BulletSim(16, 200f);
            gun = new GunSim(cfg, horde, bullets);
            shots = lost = 0;
            gun.Fired += () => shots++;
            gun.Breath.Lost += () => lost++;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        void Tick(bool held, float dt = Dt) =>
            gun.Tick(dt, true, Vector3.zero, Vector3.up * 0.5f, new GunInput { trigger = held, aimPoint = new Vector3(0f, 0.5f, 80f), aimEnemy = -1 });
        void Hold(float seconds) { for (float t = 0f; t < seconds; t += Dt) Tick(true); }
        void Fly() { for (int i = 0; i < 40; i++) bullets.Tick(Dt, horde); }
        float Timed => breath.drawSeconds + breath.heldSeconds * 0.5f;

        // Creatures in a line, this far apart.
        List<int> Line(int count, int family = 0, float gap = 3f, float from = 10f)
        {
            var ids = new List<int>();
            for (int i = 0; i < count; i++) ids.Add(horde.Spawn(family, new Vector3(0f, 0f, from + gap * i)));
            horde.Tick(0f, new PlayerTarget { position = new Vector3(0f, 0f, -90f), height = 1.8f, radius = 0.4f });   // builds the grid
            return ids;
        }

        float Hurt(int id) => 1000f - horde.Health[id];

        [Test]
        public void LettingGoWhileItsHeldGoesThroughALineOfCreatures()
        {
            var line = Line(5);
            Hold(Timed);
            Assert.IsTrue(gun.Breath.Held);
            Assert.AreEqual(0, shots, "Not until it's let go.");
            Tick(false);
            Assert.AreEqual(1, shots);
            Assert.IsTrue(gun.TimedShot);
            Fly();
            float expected = 40f * breath.timedDamage;
            foreach (int id in line)
            {
                Assert.AreEqual(expected, Hurt(id), 0.01f, "Once each, a little less every time.");
                expected *= breath.pierceKeeps;
            }
        }

        [Test]
        public void ItStopsInTheCreatureAfterItsLimit()
        {
            breath.timedPierce = 2;
            var line = Line(4);
            Hold(Timed);
            Tick(false);
            Fly();
            Assert.Greater(Hurt(line[2]), 0f);
            Assert.AreEqual(0f, Hurt(line[3]));
            Assert.AreEqual(0, bullets.Count);
        }

        [Test]
        public void TooEarlyIsWeakAndStopsInTheFirst()
        {
            breath.wobble = 0f;
            var line = Line(2);
            Hold(breath.drawSeconds * 0.5f);
            Tick(false);
            Assert.IsFalse(gun.TimedShot);
            Fly();
            Assert.That(Hurt(line[0]), Is.InRange(40f * breath.damage.x, 40f * 0.8f));
            Assert.AreEqual(0f, Hurt(line[1]));
        }

        [Test]
        public void ATapWobblesAndAFullBreathDoesnt()
        {
            float worst = 0f;
            for (int i = 0; i < 30; i++)
            {
                bullets.Clear();
                Tick(true); Tick(false);
                worst = Mathf.Max(worst, Vector3.Angle(Vector3.forward, bullets.Velocity[bullets.Live[0]]));
                for (int k = 0; k < 30; k++) Tick(false);
            }
            Assert.That(worst, Is.InRange(0.5f, breath.wobble + 0.01f));
            bullets.Clear();
            Hold(Timed); Tick(false);
            Assert.AreEqual(0f, Vector3.Angle(Vector3.forward, bullets.Velocity[bullets.Live[0]]), 0.05f);
        }

        [Test]
        public void HeldTooLongItRunsOutAndStartsAgain()
        {
            Hold(breath.drawSeconds + breath.heldSeconds + breath.slipSeconds * 0.5f);
            Assert.IsTrue(gun.Breath.Slipping);
            Assert.IsFalse(gun.Breath.Held);
            Hold(breath.slipSeconds * 0.6f);
            Assert.AreEqual(1, lost);
            Assert.AreEqual(0, shots, "It never fires by itself.");
            Hold(Timed);
            Assert.IsTrue(gun.Breath.Held, "The next breath can be timed too.");
        }

        [Test]
        public void PausingBreathesOutWithoutAShot()
        {
            Hold(Timed);
            Tick(false, dt: 0f);
            for (int i = 0; i < 30; i++) Tick(false);
            Assert.AreEqual(0, shots);
            Assert.IsFalse(gun.Breath.Drawing);
        }

        [Test]
        public void OnlyATimedShotIgnoresArmour()
        {
            int id = Line(1, family: 1)[0];
            Hold(Timed); Tick(false); Fly();
            Assert.AreEqual(40f * breath.timedDamage, Hurt(id), 0.01f);
            float before = Hurt(id);
            for (int i = 0; i < 30; i++) Tick(false);
            breath.heldSeconds = 0.02f;
            Hold(breath.drawSeconds + 0.1f); Tick(false); Fly();
            Assert.Less(Hurt(id) - before, 40f * 0.5f + 0.01f);
        }

        [Test]
        public void AFastBulletNeverJumpsOverACreature()
        {
            // One slow frame: the bullet covers 16 m at once.
            for (int i = 0; i < 10; i++)
            {
                horde.Clear();
                int id = Line(1, from: 6f + i * 0.35f)[0];
                bullets.Fire(Vector3.up * 0.5f, Vector3.forward * 160f, 10f, 0.05f, 1f);
                bullets.Tick(0.1f, horde);
                Assert.AreEqual(10f, Hurt(id), 0.01f, $"At {6f + i * 0.35f} m.");
            }
        }

        [Test]
        public void CreaturesStandingInsideEachOtherAreHitOnceEach()
        {
            var clump = Line(3, gap: 0.3f);
            Hold(Timed); Tick(false); Fly();
            float full = 40f * breath.timedDamage, total = 0f;
            foreach (int id in clump) { Assert.Greater(Hurt(id), 0f); Assert.LessOrEqual(Hurt(id), full + 0.01f); total += Hurt(id); }
            Assert.AreEqual(full * (1f + breath.pierceKeeps + breath.pierceKeeps * breath.pierceKeeps), total, 0.05f);
        }

        [Test]
        public void DrawingABreathSlowsTheWalk()
        {
            var p = Make<PlayerConfig>();
            p.moveSpeed = 5f; p.sprintSpeed = 9f; p.acceleration = 100f; p.deceleration = 100f; p.staminaMax = 100f;
            var motor = new PlayerMotor(p);
            float Walk(float pace)
            {
                motor.Pace = pace;
                for (int i = 0; i < 60; i++) motor.Tick(Dt, new MotorInput { wishDir = Vector3.forward, sprintHeld = true }, true, Vector3.forward);
                return motor.Speed;
            }
            Assert.AreEqual(9f, Walk(1f), 0.1f);
            Assert.AreEqual(2f, Walk(0.4f), 0.1f);
        }
    }
}
