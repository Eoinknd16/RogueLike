using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Pip's flesh: the tongue has weight and comes to rest, and parts only move when the gun does.</summary>
    public class PipBodyTests
    {
        const float Dt = 1f / 60f;
        PipBodyConfig cfg;
        GameObject gun;

        [SetUp]
        public void SetUp()
        {
            cfg = ScriptableObject.CreateInstance<PipBodyConfig>();
            cfg.gagEvery = new Vector2(1000f, 1000f);   // no fooling about
            gun = new GameObject("Gun");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(gun);
            Object.DestroyImmediate(cfg);
        }

        static Vector3 Tip(LivingTongue tongue, GameObject gun)
        {
            var verts = gun.GetComponentInChildren<MeshFilter>().sharedMesh.vertices;
            return verts[^1];   // the last point is the tip
        }

        void Run(LivingTongue tongue, float seconds, System.Func<float, Vector3> way)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                Vector3 to = way(t);
                tongue.Tick(Vector3.zero, to, Vector3.up, to * 0.2f + Vector3.down * 0.03f, cfg.tongueLength, 1f, null, 0f, Dt);
            }
        }

        [Test]
        public void TongueHangsAndComesToRest()
        {
            var tongue = new LivingTongue(cfg, gun.transform, null);
            Run(tongue, 4f, _ => Vector3.forward);
            Vector3 last = Tip(tongue, gun);
            Assert.Less(last.y, -0.15f, "It should hang over the lip.");
            float moved = 0f;
            for (int i = 0; i < 60; i++)
            {
                Run(tongue, Dt * 0.5f, _ => Vector3.forward);
                Vector3 now = Tip(tongue, gun);
                moved += Vector3.Distance(now, last);
                last = now;
            }
            Assert.Less(moved, 0.05f, "It has no business moving when the gun is still.");
        }

        [Test]
        public void TongueTrailsBehindASpin()
        {
            var tongue = new LivingTongue(cfg, gun.transform, null);
            Run(tongue, 3f, _ => Vector3.forward);
            // A quarter turn to the right in a fifth of a second.
            Run(tongue, 0.2f, t => Quaternion.Euler(0f, 450f * t, 0f) * Vector3.forward);
            Vector3 tip = Tip(tongue, gun);
            Assert.Greater(Vector3.Angle(new Vector3(tip.x, 0f, tip.z), Vector3.right), 20f, "The tip should still be on its way round.");
        }

        [Test]
        public void PartsKeepStillAtASteadySpeedAndSwingWhenItStops()
        {
            var jiggle = new Jiggle();
            float steady = 0f, stopped = 0f;
            Vector3 at = Vector3.zero;
            for (int i = 0; i < 180; i++)
            {
                at += Vector3.forward * (6f * Dt);
                float swing = Quaternion.Angle(Quaternion.identity, jiggle.Swing(at, Vector3.down, 1f, 1f, cfg, Dt));
                if (i > 120) steady = Mathf.Max(steady, swing);
            }
            for (int i = 0; i < 30; i++) stopped = Mathf.Max(stopped, Quaternion.Angle(Quaternion.identity, jiggle.Swing(at, Vector3.down, 1f, 1f, cfg, Dt)));
            Assert.Less(steady, 3f);
            Assert.Greater(stopped, 12f);
            Assert.AreEqual(Quaternion.identity, new Jiggle().Swing(at, Vector3.down, 0f, 1f, cfg, Dt), "Bolted on means bolted on.");
        }
    }
}
