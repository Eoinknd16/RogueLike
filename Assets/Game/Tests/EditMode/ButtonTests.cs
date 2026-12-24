using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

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
        }
    }
}
