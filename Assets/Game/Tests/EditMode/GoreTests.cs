using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Blood: it lands, it stains, it goes away, and it never outgrows its limits.</summary>
    public class GoreTests
    {
        GoreConfig cfg;

        [SetUp]
        public void SetUp()
        {
            cfg = ScriptableObject.CreateInstance<GoreConfig>();
            cfg.stainChance = 1f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(cfg);

        static bool Flat(Vector3 at, out Vector3 point, out Vector3 normal)
        {
            point = new Vector3(at.x, 0f, at.z);
            normal = Vector3.up;
            return true;
        }

        static int Stains(GoreSim g)
        {
            int n = 0;
            foreach (var s in g.Stains) if (s.live) n++;
            return n;
        }

        [Test]
        public void DropsLandAndStainThenTheStainsGo()
        {
            var g = new GoreSim(cfg, Flat);
            g.Spray(Vector3.up, Vector3.up, 20, 3f, 0.5f);
            Assert.AreEqual(20, g.DropCount);
            for (int i = 0; i < 200; i++) g.Tick(0.02f);
            Assert.AreEqual(0, g.DropCount);
            Assert.AreEqual(20, Stains(g));
            foreach (var s in g.Stains) if (s.live) Assert.AreEqual(0f, s.at.y, 0.05f, "On the ground.");
            for (int i = 0; i < 60; i++) g.Tick(1f);
            Assert.AreEqual(0, Stains(g));
        }

        [Test]
        public void StainsNeverHangOverAnEdge()
        {
            // A bench a metre across: nothing may reach past half a metre from its middle.
            var g = new GoreSim(cfg, Flat) { StainRoom = at => 0.5f - Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)) };
            g.AddStain(Vector3.zero, Vector3.up, 3f);
            g.AddStain(new Vector3(0.4f, 0f, 0f), Vector3.up, 1f);
            g.AddStain(new Vector3(0.7f, 0f, 0f), Vector3.up, 1f);
            Assert.AreEqual(2, Stains(g), "None at all past the edge.");
            foreach (var s in g.Stains) if (s.live) Assert.LessOrEqual(Mathf.Abs(s.at.x) + s.width * 0.5f, 0.5001f);
        }

        [Test]
        public void ABloodbathStaysWithinItsLimits()
        {
            cfg.maxDrops = 100; cfg.maxStains = 30; cfg.maxChunks = 10;
            var g = new GoreSim(cfg, Flat);
            for (int i = 0; i < 50; i++) { g.Burst(Vector3.up, 3f, 60, 8, 6f, 1.5f); g.Tick(0.02f); }
            Assert.LessOrEqual(g.DropCount, 100);
            for (int i = 0; i < 200; i++) g.Tick(0.02f);
            Assert.AreEqual(30, Stains(g));
            foreach (var c in g.Chunks) if (c.live) Assert.GreaterOrEqual(c.at.y, 0f, "Nothing falls through the floor.");
        }
    }
}
