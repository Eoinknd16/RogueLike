using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>What buttons are called on screen.</summary>
    public class ButtonTests
    {
        [Test]
        public void EveryButtonHasAShortNameOnEverything()
        {
            foreach (Act act in Enum.GetValues(typeof(Act)))
                foreach (var (pad, sony) in new[] { (false, false), (true, false), (true, true) })
                {
                    string name = Buttons.Name(act, pad, sony);
                    Assert.IsNotEmpty(name, act.ToString());
                    Assert.LessOrEqual(name.Length, 11, act.ToString());
                }
            // Three to choose from are three different ones.
            foreach (bool pad in new[] { false, true })
                Assert.AreEqual(3, new HashSet<string> { Buttons.Name(Act.First, pad, false), Buttons.Name(Act.Second, pad, false), Buttons.Name(Act.Third, pad, false) }.Count);
            Assert.AreEqual("E", Buttons.Name(Act.Interact, false, false));
            Assert.AreEqual("Y", Buttons.Name(Act.Interact, true, false));
            Assert.AreEqual("Triangle", Buttons.Name(Act.Interact, true, true));
        }

        [Test]
        public void TheRulesDontNameKeysThemselves()
        {
            var party = AssetDatabase.LoadAssetAtPath<PartyConfig>("Assets/Game/Data/Party.asset");
            foreach (PartyGame game in Enum.GetValues(typeof(PartyGame)))
            {
                string rules = party.About(game).rules, said = Buttons.Fill(rules);
                Assert.IsFalse(said.Contains("{") || said.Contains("}"), said);
                foreach (string key in new[] { "old E ", "ress E ", "Click " }) Assert.IsFalse(rules.Contains(key), $"{game} says {key}");
            }
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignConfig>("Assets/Game/Data/Campaign.asset");
            foreach (string line in new[] { campaign.grapple.line, campaign.levels.Keepsake(campaign.grapple.keepsake).line })
            {
                Assert.IsTrue(line.Contains("{grapple}"), line);
                Assert.IsFalse(Buttons.Fill(line).Contains("{"), line);
            }
        }

        [Test]
        public void AStickIsGentleInTheMiddleAndAllThereAtTheEdge()
        {
            Assert.AreEqual(Vector2.zero, ThirdPersonCamera.Bend(Vector2.zero, 1.7f));
            Assert.AreEqual(1f, ThirdPersonCamera.Bend(Vector2.right, 1.7f).x, 1e-4f);
            Assert.AreEqual(1f, ThirdPersonCamera.Bend(new Vector2(1f, 1f), 1.7f).magnitude, 1e-4f, "The corners aren't faster");
            Assert.Less(ThirdPersonCamera.Bend(new Vector2(0.5f, 0f), 1.7f).x, 0.35f);
            var way = ThirdPersonCamera.Bend(new Vector2(0.3f, 0.6f), 1.7f);
            Assert.AreEqual(2f, way.y / way.x, 1e-3f, "It went off another way");
        }

        [Test]
        public void TheCrosshairKnowsWhenItsNearlyOnSomething()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            var run = new RunSim(config, territories: false) { Waves = false };
            int id = run.Horde.Spawn(0, new Vector3(0f, 0f, 20f));
            Vector3 eye = run.Horde.Center(id) + Vector3.back * 20f;
            float At(float degrees) => run.Horde.NearLine(eye, Quaternion.Euler(0f, degrees, 0f) * Vector3.forward, 1f, 60f, 5f);
            Assert.AreEqual(1f, At(0f), 1e-3f);
            Assert.That(At(4f), Is.InRange(0.2f, 0.8f));
            Assert.AreEqual(0f, At(12f), 1e-3f);
            Assert.AreEqual(0f, At(180f), 1e-3f, "Behind them");
            // Something in between.
            Assert.AreEqual(0f, run.Horde.NearLine(eye, Vector3.forward, 1f, 10f, 5f), 1e-3f);
        }

        [Test]
        public void TheControlsPageNeverShowsAnXboxButtonOnAPlayStationPad()
        {
            var xbox = new[] { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "View", "Menu", "Start", "Left trigger", "Right trigger" };
            foreach (string page in new[] { "Controls", "CampaignControls", "PartyControls" })
            {
                var rows = ((string what, string keys, string pad)[])typeof(GameMenu).GetField(page, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
                foreach (var row in rows) CollectionAssert.DoesNotContain(xbox, Buttons.ForSony(row.pad), $"{page}: {row.what}");
            }
        }
    }
}
