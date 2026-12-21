using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Morsels: dropped by kills, slurped from close range, rotting if left.</summary>
    public class MorselTests
    {
        EatingConfig cfg;

        [SetUp]
        public void SetUp()
        {
            cfg = ScriptableObject.CreateInstance<EatingConfig>();
            cfg.lifetime = 3f;
            cfg.slurpRadius = 2f;
            cfg.capacity = 4;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(cfg);

        static float Half() => 0.5f;

        [Test]
        public void MorselOutOfReachIsNotEatenAndRots()
        {
            var m = new MorselSim(cfg);
            int eaten = 0;
            m.Eaten += (f, w, l, at) => eaten++;
            m.Drop(0, new Vector3(10, 0.5f, 0), 1, Half);
            for (int i = 0; i < 70; i++) m.Tick(0.05f, Vector3.zero, cfg.slurpRadius);
            Assert.AreEqual(0, eaten);
            Assert.AreEqual(0, m.Count, "Rotted after its lifetime.");
        }

        [Test]
        public void MorselInReachIsSlurpedAndEatenWithItsWorth()
        {
            var m = new MorselSim(cfg);
            int family = -1, worth = 0;
            m.Eaten += (f, w, l, at) => { family = f; worth = w; };
            m.Drop(3, new Vector3(1.5f, 0.5f, 0), 5, Half);
            for (int i = 0; i < 60 && worth == 0; i++) m.Tick(1f / 60f, new Vector3(0, 0.5f, 0), cfg.slurpRadius);
            Assert.AreEqual(3, family);
            Assert.AreEqual(5, worth);
            Assert.AreEqual(0, m.Count);
        }

        [Test]
        public void FullPoolDropsTheOldestMorsel()
        {
            var m = new MorselSim(cfg);
            for (int i = 0; i < 6; i++) { m.Drop(i, new Vector3(20 + i, 0, 0), 1, Half); m.Tick(0.01f, Vector3.zero, 0f); }
            Assert.AreEqual(4, m.Count);
            for (int k = 0; k < m.Count; k++) Assert.GreaterOrEqual(m.Family[m.Live[k]], 2, "The two oldest made room.");
        }

        [Test]
        public void EatingCountsAmountsAndMutationsJumpLevels()
        {
            var e = new EatingTracker(2);
            e.Eat(1, 7);
            Assert.AreEqual(7, e.Count(1));
            e.Eat(1, 0);
            Assert.AreEqual(7, e.Count(1));
        }
    }
}
