using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Manual aim and fire, the auto-aim/auto-fire upgrades, and the crosshair ray test.</summary>
    public class GunAimTests
    {
        static RunSim NewRun()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            if (config == null) Assert.Ignore("Needs Assets/Game/Data/GameConfig.asset.");
            var sim = new RunSim(config, seed: 1);
            sim.Spawner.Enabled = false;
            sim.Gun.AutoAim = sim.Gun.AutoFire = false;
            return sim;
        }

        [Test]
        public void NoTriggerMeansNoShots()
        {
            var sim = NewRun();
            sim.Horde.Spawn(0, new Vector3(0, 0, 5));
            int shots = 0;
            sim.Gun.Fired += () => shots++;
            for (int i = 0; i < 30; i++) sim.Gun.Tick(0.1f, true, Vector3.zero, Vector3.up, GunInput.None);
            Assert.AreEqual(0, shots);
        }

        [Test]
        public void TriggerFiresTowardTheAimPoint()
        {
            var sim = NewRun();
            var input = new GunInput { trigger = true, aimPoint = new Vector3(10, 1, 0), aimEnemy = -1 };
            sim.Gun.Tick(0.1f, true, Vector3.zero, Vector3.up, input);
            Assert.AreEqual(1, sim.Bullets.Count);
            Vector3 v = sim.Bullets.Velocity[sim.Bullets.Live[0]];
            Assert.Greater(v.normalized.x, 0.99f, "The shot should head along +X to the aim point.");
        }

        [Test]
        public void AutoAimAndFireShootTheNearestEnemyWithoutTheTrigger()
        {
            var sim = NewRun();
            sim.Gun.AutoAim = sim.Gun.AutoFire = true;
            int near = sim.Horde.Spawn(0, new Vector3(0, 0, -4));
            sim.Horde.Spawn(0, new Vector3(0, 0, 12));
            sim.Gun.Tick(0.1f, true, Vector3.zero, Vector3.up, GunInput.None);
            Assert.AreEqual(near, sim.Gun.Target);
            Assert.AreEqual(1, sim.Bullets.Count);
        }

        [Test]
        public void BulletsStopAtRock()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            if (config == null) Assert.Ignore("Needs Assets/Game/Data/GameConfig.asset.");
            // A 40 x 5 strip of open ground with a 6 m rock wall across it at x = 20.
            int w = 40, d = 5;
            var heights = new float[w * d];
            var walkable = new bool[w * d];
            for (int z = 0; z < d; z++)
            for (int x = 0; x < w; x++)
            {
                bool rock = x == 20;
                walkable[z * w + x] = !rock;
                heights[z * w + x] = rock ? 6f : 0f;
            }
            var ground = new GroundMap(0f, 0f, 1f, w, d, heights, walkable, 1f, new Vector3(5, 0, 2.5f));
            Assert.IsTrue(ground.Solid(new Vector3(20.5f, 3f, 2.5f)), "Inside the rock.");
            Assert.IsFalse(ground.Solid(new Vector3(20.5f, 7f, 2.5f)), "Above the rock.");
            Assert.IsFalse(ground.Solid(new Vector3(10f, 1f, 2.5f)), "Over open ground.");

            var sim = new RunSim(config, seed: 1, ground: ground, territories: false);
            sim.Spawner.Enabled = false;
            int walls = 0;
            sim.Bullets.HitWall += _ => walls++;
            sim.Bullets.Fire(new Vector3(10, 1.5f, 2.5f), Vector3.right * 30f, 1f, 0.1f, 5f);
            for (int i = 0; i < 60; i++) sim.Bullets.Tick(1f / 60f, sim.Horde);
            Assert.AreEqual(0, sim.Bullets.Count, "The bullet should die in the rock.");
            Assert.AreEqual(1, walls);
        }

        [Test]
        public void HordeRaycastFindsTheFirstBodyAlongTheRay()
        {
            var sim = NewRun();
            int far = sim.Horde.Spawn(0, new Vector3(0, 0, 10));
            int near = sim.Horde.Spawn(0, new Vector3(0, 0, 5));
            Vector3 origin = sim.Horde.Center(near) - Vector3.forward * 5f;
            int hit = sim.Horde.Raycast(origin, Vector3.forward, 0f, 50f, out float d);
            Assert.AreEqual(near, hit);
            Assert.Less(d, 5f);
            // Starting past the near one only finds the far one.
            Assert.AreEqual(far, sim.Horde.Raycast(origin, Vector3.forward, 6f, 50f, out _));
            // A ray off to the side misses both.
            Assert.AreEqual(-1, sim.Horde.Raycast(origin + Vector3.right * 5f, Vector3.forward, 0f, 50f, out _));
        }
    }
}
