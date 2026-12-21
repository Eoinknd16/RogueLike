using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Pip's hunger: it rises with eating and mutation levels, passes through stages, and each stage changes the gun.</summary>
    public class HungerTests
    {
        HungerConfig cfg;

        [SetUp]
        public void SetUp()
        {
            cfg = ScriptableObject.CreateInstance<HungerConfig>();
            cfg.max = 100f;
            cfg.perEaten = 1f;
            cfg.perLevel = 10f;
            cfg.stages.Add(new HungerStage { name = "Docile", start = 0f });
            cfg.stages.Add(new HungerStage { name = "Hungry", start = 20f });
            cfg.stages.Add(new HungerStage { name = "Feral", start = 50f });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(cfg);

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
        public void EatingAndLevelsRaiseHungerThroughTheStages()
        {
            var h = new HungerSim(cfg);
            int changes = 0, last = -1;
            h.StageChanged += s => { changes++; last = s; };
            Assert.AreEqual(0, h.StageIndex);

            h.Eat(15);
            Assert.AreEqual(15f, h.Value, 1e-4f);
            Assert.AreEqual(0, h.StageIndex);

            h.SetLevels(1);   // 15 + 10
            Assert.AreEqual(1, h.StageIndex);
            Assert.AreEqual(1, last);

            h.SetLevels(4);   // 15 + 40
            Assert.AreEqual(2, h.StageIndex);
            Assert.AreEqual(2, changes);

            h.Eat(1000);
            Assert.AreEqual(100f, h.Value, 1e-4f, "Hunger tops out at max.");
        }

        [Test]
        public void ForceStageLandsInThatStage()
        {
            var h = new HungerSim(cfg);
            for (int s = 0; s < cfg.stages.Count; s++)
            {
                h.ForceStage(s);
                Assert.AreEqual(s, h.StageIndex);
            }
        }

        [Test]
        public void AggressivePipShootsAwakeThreatsWithoutTheTrigger()
        {
            var sim = NewRun();
            int shots = 0;
            sim.Gun.Fired += () => shots++;
            int near = sim.Horde.Spawn(0, new Vector3(0, 0, 5));
            sim.Gun.Tick(0.1f, true, Vector3.zero, Vector3.up, GunInput.None);
            Assert.AreEqual(0, shots, "A docile gun never fires on its own.");

            sim.Gun.AutoFireRadius = 10f;
            sim.Gun.Tick(0.1f, true, Vector3.zero, Vector3.up, GunInput.None);
            Assert.AreEqual(1, shots);
            Assert.AreEqual(near, sim.Gun.Target);
            Assert.IsTrue(sim.Gun.PipActing);
        }

        [Test]
        public void PipLeavesCalmCreaturesAloneUntilFeral()
        {
            var sim = NewRun();
            int calm = sim.Horde.Spawn(0, new Vector3(0, 0, 5));
            sim.Horde.Awake[calm] = false;
            sim.Gun.AutoFireRadius = 10f;
            sim.Gun.Tick(0.1f, true, Vector3.zero, Vector3.up, GunInput.None);
            Assert.AreEqual(-1, sim.Gun.Target);

            sim.Gun.AutoFireCalm = true;
            sim.Gun.Tick(0.1f, true, Vector3.zero, Vector3.up, GunInput.None);
            Assert.AreEqual(calm, sim.Gun.Target);
        }

        [Test]
        public void AssistBendsShotsToAnEnemyNearTheCrosshair()
        {
            var sim = NewRun();
            int e = sim.Horde.Spawn(0, new Vector3(1f, 0, 15));   // a few degrees right of straight ahead
            var input = new GunInput { trigger = true, aimPoint = new Vector3(0, 1, 30), aimEnemy = -1 };
            sim.Gun.Tick(0.1f, true, Vector3.zero, Vector3.up, input);
            Assert.AreEqual(-1, sim.Gun.Target, "No assist while docile.");

            sim.Gun.AssistAngle = 8f;
            sim.Gun.Tick(1f, true, Vector3.zero, Vector3.up, input);
            Assert.AreEqual(e, sim.Gun.Target);
            Assert.IsFalse(sim.Gun.PipActing, "Assist helps the player's own aim.");
        }

        [Test]
        public void HijackTurnsThePlayersShotToANearbyCreature()
        {
            var sim = NewRun();
            int behind = sim.Horde.Spawn(0, new Vector3(0, 0, -3));
            var input = new GunInput { trigger = true, aimPoint = new Vector3(0, 1, 30), aimEnemy = -1 };
            sim.Gun.HijackRadius = 5f;
            sim.Gun.Tick(0.1f, true, Vector3.zero, Vector3.up, input);
            Assert.AreEqual(behind, sim.Gun.Target);
            Assert.IsTrue(sim.Gun.PipActing);
        }

        [Test]
        public void StageMultipliesDamageAndFireRate()
        {
            var sim = NewRun();
            var input = new GunInput { trigger = true, aimPoint = new Vector3(0, 1, 30), aimEnemy = -1 };
            int shots = 0;
            sim.Gun.Fired += () => shots++;
            float interval = sim.Config.gun.fireInterval;
            for (float t = 0f; t < interval * 10f - 1e-4f; t += interval * 0.1f) sim.Gun.Tick(interval * 0.1f, true, Vector3.zero, Vector3.up, input);
            int baseShots = shots;

            sim.Bullets.Clear();
            shots = 0;
            sim.Gun.FireRateMultiplier = 2f;
            sim.Gun.DamageMultiplier = 1.5f;
            for (float t = 0f; t < interval * 10f - 1e-4f; t += interval * 0.1f) sim.Gun.Tick(interval * 0.1f, true, Vector3.zero, Vector3.up, input);
            Assert.GreaterOrEqual(shots, Mathf.FloorToInt(baseShots * 1.6f), "About twice the shots (ticks round each cooldown up).");
            Assert.AreEqual(sim.Config.gun.bulletDamage * 1.5f, sim.Bullets.DamageOf(sim.Bullets.Live[0]), 1e-4f);
        }
    }
}
