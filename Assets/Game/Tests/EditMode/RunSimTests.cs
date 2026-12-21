using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The headless run, the pacing bot, the spawner's health ramp and player health.</summary>
    public class RunSimTests
    {
        readonly List<Object> created = new();

        T Make<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            created.Add(so);
            return so;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        static GameConfig RealConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            if (config == null) Assert.Ignore("Needs Assets/Game/Data/GameConfig.asset.");
            return config;
        }

        BotConfig ShortBot(float seconds)
        {
            var bot = Make<BotConfig>();
            bot.runSeconds = seconds;
            bot.step = 1f / 30f;
            return bot;
        }

        [Test]
        public void HeadlessRun_SameSeed_PlaysTheSameRun()
        {
            var config = RealConfig();
            var bot = ShortBot(90f);
            var a = PacingRun.Play(config, bot, BotStyle.Kite, 7);
            var b = PacingRun.Play(config, bot, BotStyle.Kite, 7);

            Assert.Greater(a.kills, 0, "the gun should kill something in 90 seconds");
            Assert.AreEqual(a.kills, b.kills);
            Assert.AreEqual(a.peakAlive, b.peakAlive);
            Assert.AreEqual(a.survived, b.survived, 1e-4f);
            CollectionAssert.AreEqual(a.eaten, b.eaten);
        }

        [Test]
        public void HeadlessRun_DifferentSeeds_PlayDifferentRuns()
        {
            var config = RealConfig();
            var bot = ShortBot(90f);
            var a = PacingRun.Play(config, bot, BotStyle.Kite, 1);
            var b = PacingRun.Play(config, bot, BotStyle.Kite, 2);
            Assert.IsFalse(a.kills == b.kills && a.damageTaken == b.damageTaken && a.peakAlive == b.peakAlive);
        }

        [Test]
        public void HeadlessRun_IdleBotDies_KiteBotOutlastsIt()
        {
            var config = RealConfig();
            var bot = ShortBot(180f);
            var idle = PacingRun.Play(config, bot, BotStyle.Idle, 3);
            var kite = PacingRun.Play(config, bot, BotStyle.Kite, 3);
            Assert.IsTrue(idle.died);
            Assert.Greater(kite.survived, idle.survived);
        }

        [Test]
        public void Spawner_HealthRampFollowsItsCurve()
        {
            var fam = Make<EnemyFamilyConfig>();
            fam.radius = 0.5f;
            fam.maxHealth = 10f;
            fam.damageTakenMultiplier = 1f;
            fam.hopDuration = 0.1f;
            var horde = Make<HordeConfig>();
            horde.capacity = 8;
            horde.gridCellSize = 2f;
            var families = new List<EnemyFamilyConfig> { fam };
            var hordeSim = new HordeSim(horde, families, 50f);

            var spawner = Make<SpawnerConfig>();
            spawner.rampSeconds = 10f;
            spawner.healthMultiplierEnd = 3f;
            spawner.healthRampPower = 2f;
            spawner.spawnDistanceMax = 1f;
            spawner.outOfViewAttempts = 1;
            spawner.entries.Add(new SpawnEntry { family = fam, weightStart = 1f, weightEnd = 1f });
            var sim = new SpawnerSim(spawner, hordeSim, families);
            sim.Enabled = false;

            Assert.AreEqual(1f, sim.HealthMultiplier, 1e-5f);
            sim.Tick(5f, Vector3.zero, null);
            Assert.AreEqual(1.5f, sim.HealthMultiplier, 1e-4f, "halfway up a squared ramp is a quarter of the rise");
            sim.Tick(5f, Vector3.zero, null);
            Assert.AreEqual(3f, sim.HealthMultiplier, 1e-4f);

            sim.SpawnBurst(1, Vector3.zero, null);
            Assert.AreEqual(30f, hordeSim.Health[hordeSim.Live[0]], 1e-4f);
        }

        [Test]
        public void PlayerHealth_ReportsDamageActuallyTaken()
        {
            var health = new PlayerHealth();
            health.Init(10f);
            health.DamageMultiplier = 0.5f;
            var taken = new List<float>();
            health.Damaged += t => taken.Add(t);
            bool died = false;
            health.Died += () => died = true;

            health.TakeDamage(4f);
            health.TakeDamage(100f);

            CollectionAssert.AreEqual(new[] { 2f, 8f }, taken);
            Assert.IsTrue(died);
            Assert.AreEqual(0f, health.Current, 1e-5f);
        }
    }
}
