using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The choice each attribute offers at 20 points.</summary>
    public class PerkTests
    {
        const float Dt = 1f / 60f;
        string root;
        GameConfig config;
        CampaignSession session;

        LevelConfig Cfg => config.campaign.levels;

        [SetUp]
        public void SetUp()
        {
            config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            root = Path.Combine(Path.GetTempPath(), "roguelike_perk_tests_" + System.Guid.NewGuid().ToString("N"));
            session = CampaignSession.LoadOrCreate(new SaveStore(root), config.campaign);
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(root)) Directory.Delete(root, true); }

        AttributeChoice Of(Perk perk) => Cfg.attributes.SelectMany(a => a.choices).First(c => c.perk == perk);

        RunSim Run(params Perk[] perks)
        {
            var run = new RunSim(config, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            run.Stats = new CharacterStats { perks = perks.Select(Of).ToList() };
            return run;
        }

        [Test]
        public void EveryAttributeOffersTwoAndEachIsItsOwn()
        {
            foreach (var a in Cfg.attributes)
            {
                Assert.AreEqual(2, a.choices.Count, a.id);
                foreach (var c in a.choices) { Assert.IsNotEmpty(c.id); Assert.IsNotEmpty(c.line, c.id); Assert.AreNotEqual(Perk.None, c.perk, c.id); }
            }
            var all = Cfg.attributes.SelectMany(a => a.choices).ToList();
            Assert.AreEqual(all.Count, all.Select(c => c.perk).Distinct().Count());
            Assert.AreEqual(all.Count, all.Select(c => c.id).Distinct().Count());
        }

        [Test]
        public void AChoiceNeedsThePointsAndCanBeChanged()
        {
            var a = Cfg.attributes[0];
            Assert.IsFalse(session.Choose(a.id, a.choices[0].id), "No points in it");
            session.Character.xp = Levels.XpAt(12, Cfg);
            session.Character.level = 12;
            for (int i = 0; i < Cfg.choiceAt; i++) Assert.IsTrue(session.SpendPoint(a.id));
            Assert.IsNull(Levels.Choice(session.Character, a, Cfg));
            Assert.IsTrue(session.Choose(a.id, a.choices[0].id));
            Assert.AreSame(a.choices[0], Levels.Choice(session.Character, a, Cfg));
            Assert.IsTrue(session.Choose(a.id, a.choices[1].id));
            Assert.AreSame(a.choices[1], Levels.Choice(session.Character, a, Cfg));
            Assert.AreEqual(1, CharacterStats.Of(session.Character, Cfg).perks.Count, "One of them, not both");
            Assert.AreEqual(SurgeryResult.Ok, session.Respec());
            Assert.IsEmpty(CharacterStats.Of(session.Character, Cfg).perks, "Gone with the points");
        }

        [Test]
        public void StubbornSoftensHitsNearDeathAndThenHasToWait()
        {
            var s = Of(Perk.Stubborn);
            var health = new PlayerHealth();
            health.Init(100f);
            health.TakeDamage(70f);
            var perks = new PerkSim();
            perks.Use(new List<AttributeChoice> { s });
            Assert.AreEqual(2f, perks.Defend(2f, health), 1e-4f, "Not that close yet");
            Assert.AreEqual(10f * (1f - s.amount), perks.Defend(10f, health), 1e-3f);
            for (float t = 0f; t < s.seconds + 0.1f; t += Dt) perks.Tick(Dt, Vector3.zero);
            Assert.AreEqual(10f, perks.Defend(10f, health), 1e-3f, "Once in a while, not always");
            for (float t = 0f; t < s.every; t += Dt) perks.Tick(Dt, Vector3.zero);
            Assert.Less(perks.Defend(10f, health), 5f);
        }

        [Test]
        public void WaitingDoublesTheNextShotOnly()
        {
            var perks = new PerkSim();
            var f = Of(Perk.FirstShot);
            perks.Use(new List<AttributeChoice> { f });
            perks.Fired();
            Assert.AreEqual(1f, perks.Damage);
            for (float t = 0f; t < f.seconds + 0.05f; t += Dt) perks.Tick(Dt, Vector3.zero);
            Assert.AreEqual(f.amount, perks.Damage);
            perks.Fired();
            Assert.AreEqual(1f, perks.Damage);
        }

        [Test]
        public void LingeringMakesStunsLast()
        {
            var plain = Run();
            var lingering = Run(Perk.LongStatus);
            float Stunned(RunSim run)
            {
                int id = run.Horde.Spawn(0, Vector3.forward * 10f);
                run.Horde.Stun(id, 1f);
                return run.Horde.StunLeft[id];
            }
            Assert.AreEqual(Stunned(plain) * (1f + Of(Perk.LongStatus).amount), Stunned(lingering), 1e-3f);
        }

        [Test]
        public void AnotherJumpInMidAir()
        {
            var player = AssetDatabase.LoadAssetAtPath<PlayerConfig>("Assets/Game/Data/CampaignPlayer.asset");
            float Highest(int steps)
            {
                var motor = new PlayerMotor(player) { AirSteps = steps };
                float y = 0f, top = 0f;
                bool grounded = true;
                for (int i = 0; i < 120; i++)
                {
                    motor.Tick(Dt, new MotorInput { jumpPressed = i == 1 || i == 18 }, grounded, Vector3.forward);
                    y = Mathf.Max(0f, y + motor.Velocity.y * Dt);
                    grounded = y <= 0f && motor.Velocity.y <= 0f;
                    top = Mathf.Max(top, y);
                }
                return top;
            }
            Assert.Greater(Highest(1), Highest(0) + 0.8f);
        }
    }
}
