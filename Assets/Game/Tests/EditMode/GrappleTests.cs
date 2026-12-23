using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The Brood Reel: its rings, and being pulled about by it.</summary>
    public class GrappleTests
    {
        const float Dt = 1f / 60f;
        GameConfig config;

        [SetUp]
        public void SetUp() => config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");

        [Test]
        public void EveryLedgeHasItsOwnNameAndSomethingToSay()
        {
            var g = config.campaign.grapple;
            var ids = new HashSet<string>();
            foreach (var l in g.ledges)
            {
                Assert.IsTrue(!string.IsNullOrEmpty(l.id) && ids.Add(l.id), $"'{l.id}' twice, or nothing");
                Assert.IsNotEmpty(l.title, l.id);
                Assert.IsNotEmpty(l.line, l.id);
            }
            Assert.AreEqual(10, ids.Count);
            Assert.IsNotNull(config.campaign.levels.Keepsake(g.keepsake), "The reel's kept with the other prizes");
            Assert.IsTrue(g.post.IsSet && g.chest.IsSet && g.chestOpen.IsSet);
        }

        [Test]
        public void APullGoesExactlyWhereItsAimed()
        {
            var motor = new PlayerMotor(config.player);
            Vector3 way = new(3f, 20f, -4f), at = Vector3.zero;
            for (int i = 0; i < 30; i++)
            {
                motor.Pull(way);
                motor.Tick(Dt, default, false, Vector3.forward);
                at += motor.Velocity * Dt;
            }
            Assert.Less((at - way * 0.5f).magnitude, 0.01f, "No gravity, no steering");
        }

        [Test]
        public void LettingGoOverTheEdgeLandsOnTop()
        {
            var g = config.campaign.grapple;
            var motor = new PlayerMotor(config.player);
            motor.Pull(Vector3.up * g.speed);
            motor.Tick(Dt, default, false, Vector3.forward);
            motor.Fling(Vector3.forward * g.carry + Vector3.up * g.hop, 0.45f);
            // The worst of it: let go as far under the ring and as far out from the edge as it ever does.
            Vector3 at = Vector3.up * (g.ringAt.y - g.letGo - 1.2f);
            float edge = g.ringAt.z - g.postBack + g.letGo;
            for (float t = 0f; t < 3f && at.z < edge; t += Dt)
            {
                motor.Tick(Dt, default, false, Vector3.forward);
                at += motor.Velocity * Dt;
            }
            Assert.GreaterOrEqual(at.z, edge, "Past the edge");
            Assert.Greater(at.y, 0.5f, "And well above it");
        }
    }
}
