using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The Puffer Launcher's bouncing fish and the Squid Cannon's ink.</summary>
    public class LauncherAndSquidTests
    {
        const float Dt = 0.02f;
        readonly List<Object> created = new();
        PayloadConfig fish;
        JetConfig ink;
        HordeSim horde;
        BulletSim bullets;
        PayloadSim payloads;
        JetSim jet;
        readonly List<(Vector3 at, float radius)> bursts = new();
        static PlayerTarget Far => new() { position = new Vector3(0f, 0f, -90f), height = 1.8f, radius = 0.4f };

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
            family.radius = 0.5f; family.maxHealth = 1000f; family.damageTakenMultiplier = 1f;
            var h = Make<HordeConfig>();
            h.capacity = 32; h.gridCellSize = 2f; h.separationSpacing = 1f;
            horde = new HordeSim(h, new List<EnemyFamilyConfig> { family }, 100f, 1);
            bullets = new BulletSim(256, 100f);
            fish = Make<PayloadConfig>();
            ink = Make<JetConfig>();
            payloads = new PayloadSim(horde, bullets);
            jet = new JetSim(horde);
            bursts.Clear();
            payloads.Burst += (at, r) => bursts.Add((at, r));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        int Creature(Vector3 at)
        {
            int id = horde.Spawn(0, at);
            horde.Tick(0f, Far);   // builds the grid
            return id;
        }

        float Hurt(int id) => 1000f - horde.Health[id];
        void Fly(float seconds) { for (float t = 0f; t < seconds; t += Dt) payloads.Tick(Dt); }

        // ---------- the launcher ----------

        [Test]
        public void ALobLandsWhereItsAimed()
        {
            foreach (var to in new[] { new Vector3(0f, 0.2f, 12f), new Vector3(8f, 3f, 5f), new Vector3(-10f, 0.2f, 3f) })
            {
                Vector3 from = Vector3.up * 1.4f, v = PayloadSim.Lob(fish, from, to), at = from;
                float closest = float.PositiveInfinity;
                for (int i = 0; i < 2000; i++)
                {
                    v += Vector3.down * (fish.gravity * 0.001f);
                    at += v * 0.001f;
                    closest = Mathf.Min(closest, Vector3.Distance(at, to));
                }
                Assert.Less(closest, 0.15f, $"Aimed at {to}.");
            }
        }

        [Test]
        public void HittingACreatureSetsItOffAtOnceAndHurtsItMore()
        {
            int hit = Creature(new Vector3(0f, 0f, 9f)), beside = Creature(new Vector3(1.4f, 0f, 9f));
            payloads.Launch(fish, Vector3.up * 1.2f, horde.Center(hit), 1f);
            Fly(0.9f);
            Assert.AreEqual(1, bursts.Count);
            Assert.AreEqual(0, payloads.Live.Count);
            Assert.AreEqual(fish.damage * (1f + fish.directBonus), Hurt(hit), 0.1f);
            Assert.AreEqual(fish.damage, Hurt(beside), 0.1f);
        }

        [Test]
        public void MissingItBouncesAndBurstsWiderInItsOwnTime()
        {
            int bounces = 0;
            payloads.Bounced += (at, speed) => bounces++;
            payloads.Launch(fish, Vector3.up * 1.2f, new Vector3(0f, 0f, 8f), 1f);
            Fly(fish.fuse - 0.1f);
            Assert.Greater(bounces, 0);
            Assert.AreEqual(0, bursts.Count);
            Assert.Greater(payloads.Live[0].at.z, 8f, "It carried on.");
            Assert.GreaterOrEqual(payloads.Live[0].at.y, fish.radius - 0.05f, "On the ground, not in it.");
            Fly(0.2f);
            Assert.AreEqual(fish.blastRadius.y, bursts[0].radius, 0.01f);
        }

        [Test]
        public void OnceItHasBouncedItRollsPastCreatures()
        {
            int id = Creature(new Vector3(0f, 0f, 9f));
            payloads.Launch(fish, Vector3.up * 1.2f, new Vector3(0f, 0f, 5f), 1f);
            for (int i = 0; i < 200 && payloads.Live.Count > 0 && payloads.Live[0].bounces == 0; i++) payloads.Tick(Dt);
            Fly(0.4f);
            Assert.AreEqual(0, bursts.Count);
            Assert.AreEqual(0f, Hurt(id));
        }

        [Test]
        public void ItBouncesBackOffAWall()
        {
            // Open ground with a cliff across it from z = 10.
            const int n = 30;
            var heights = new float[n * n];
            var walkable = new bool[n * n];
            for (int i = 0; i < heights.Length; i++) { bool cliff = i / n >= 20; heights[i] = cliff ? 8f : 0f; walkable[i] = !cliff; }
            horde.Ground = new GroundMap(-15f, -10f, 1f, n, n, heights, walkable, 1f, new Vector3(0f, 0f, 0f));
            payloads.Launch(fish, new Vector3(0f, 1.4f, 2f), new Vector3(0f, 2f, 12f), 1f);
            Fly(0.2f);
            Assert.Greater(payloads.Live[0].velocity.z, 0f);
            for (int i = 0; i < 100 && payloads.Live.Count > 0 && payloads.Live[0].velocity.z > 0f; i++) payloads.Tick(Dt);
            Assert.Less(payloads.Live[0].velocity.z, 0f, "Back the way it came.");
            Assert.Less(payloads.Live[0].at.z, 10.3f);
        }

        [Test]
        public void ThereAreNeverMoreThanItsLimit()
        {
            for (int i = 0; i < 20; i++) payloads.Launch(fish, Vector3.up * 1.2f, new Vector3(i - 10f, 0f, 14f), 1f);
            Assert.AreEqual(fish.most, payloads.Live.Count);
            Assert.AreEqual(20 - fish.most, bursts.Count, "The oldest go off.");
        }

        [Test]
        public void FlyingBitsLandOnTheGroundWhereverThatIs()
        {
            // A lake bed 12 m below zero, where they used to jump up to zero.
            const int n = 20;
            var heights = new float[n * n];
            var walkable = new bool[n * n];
            for (int i = 0; i < heights.Length; i++) { heights[i] = -12f; walkable[i] = true; }
            var fx = new FxSim(8) { Ground = new GroundMap(-10f, -10f, 1f, n, n, heights, walkable, 1f, Vector3.zero) };
            fx.SpawnShard(new Vector3(0f, -11f, 0f), new Vector3(1f, 2f, 0f), 10f, 0.1f, 5f, 0);
            float highest = -100f;
            for (int i = 0; i < 100; i++) { fx.Tick(Dt); highest = Mathf.Max(highest, fx.Position[fx.Live[0]].y); }
            Assert.Less(highest, -10f);
            Assert.AreEqual(-12f, fx.Position[fx.Live[0]].y, 0.01f);
        }

        // ---------- the squid ----------

        [Test]
        public void InkThrowsBackWhatsInFrontAndNothingElse()
        {
            int front = Creature(new Vector3(0f, 0f, 4f)), behind = Creature(new Vector3(0f, 0f, -4f)), far = Creature(new Vector3(0f, 0f, ink.range + 4f)), wide = Creature(new Vector3(5f, 0f, 1f));
            jet.Blast(ink, Vector3.up * 0.8f, new Vector3(0f, 0.6f, 6f), 1f);
            Assert.Greater(Hurt(front), 0f);
            Assert.IsTrue(horde.Flying[front]);
            foreach (int id in new[] { behind, far, wide }) { Assert.AreEqual(0f, Hurt(id)); Assert.IsFalse(horde.Flying[id]); }
            float from = horde.Position[front].z;
            for (int i = 0; i < 60; i++) horde.Tick(Dt, Far);
            Assert.Greater(horde.Position[front].z, from + 3f);
            Assert.IsFalse(horde.Flying[front]);
        }

        [Test]
        public void CloserIsHarder()
        {
            int near = Creature(new Vector3(0f, 0f, 1.5f)), far = Creature(new Vector3(0f, 0f, 6.5f));
            jet.Blast(ink, Vector3.up * 0.5f, new Vector3(0f, 0.5f, 6f), 1f);
            Assert.Greater(Hurt(near), Hurt(far));
            Assert.Greater(Hurt(far), 0f);
        }

        [Test]
        public void LevelItPushesYouBackAndDownItLiftsYou()
        {
            Vector3 level = jet.Blast(ink, Vector3.up, new Vector3(0f, 1f, 8f), 1f);
            Assert.AreEqual(0f, level.y);
            Assert.AreEqual(-ink.kick, level.z, 0.01f);
            Vector3 down = jet.Blast(ink, Vector3.up, new Vector3(0f, -1f, 2f), 1f);
            Assert.Greater(down.y, ink.jump * 0.75f);
            Assert.Less(down.z, 0f, "And away from where it points.");
        }

        [Test]
        public void AJumpClearsMoreThanAnOrdinaryOne()
        {
            var p = Make<PlayerConfig>();
            p.jumpHeight = 1.4f; p.gravity = 32f; p.moveSpeed = 5f; p.acceleration = 60f; p.deceleration = 60f;
            var motor = new PlayerMotor(p);
            motor.Tick(Dt, new MotorInput(), true, Vector3.forward);
            motor.Push(jet.Blast(ink, Vector3.up, new Vector3(0f, -1f, 1f), 1f));
            float height = 0f, highest = 0f;
            for (int i = 0; i < 100; i++) { motor.Tick(Dt, new MotorInput(), false, Vector3.forward); height += motor.Velocity.y * Dt; highest = Mathf.Max(highest, height); }
            Assert.Greater(highest, 2.2f);
            Assert.Less(highest, 5f);
        }

        [Test]
        public void NeitherFiresOrdinaryBullets()
        {
            foreach (bool squid in new[] { false, true })
            {
                var cfg = Make<GunConfig>();
                cfg.fireInterval = 0.5f; cfg.bulletSpeed = 40f; cfg.bulletLifetime = 1f; cfg.range = 20f;
                if (squid) cfg.jet = ink; else cfg.payload = fish;
                var gun = new GunSim(cfg, horde, bullets);
                int shots = 0;
                gun.Fired += () => shots++;
                for (int i = 0; i < 52; i++) gun.Tick(Dt, true, Vector3.zero, Vector3.up, new GunInput { trigger = true, aimPoint = new Vector3(0f, 0f, 8f), aimEnemy = -1 });
                Assert.That(shots, Is.InRange(2, 3));
                Assert.AreEqual(0, bullets.Count);
                Assert.Less(gun.Ready01, 1f);
            }
        }
    }
}
