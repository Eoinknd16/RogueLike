using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The looks you flip through with F2: each has its own name, and none of them hides danger.</summary>
    public class LookStyleTests
    {
        static GameConfig Config => AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");

        [Test]
        public void EveryLookIsThereAndHasItsOwnName()
        {
            var names = new HashSet<string>();
            Assert.Greater(Config.looks.Count, 0);
            foreach (var look in Config.looks)
            {
                Assert.IsNotNull(look);
                Assert.IsFalse(string.IsNullOrWhiteSpace(look.displayName), look.name);
                Assert.IsFalse(string.IsNullOrWhiteSpace(look.summary), look.name);
                // The choice is saved by name.
                Assert.IsTrue(names.Add(look.displayName), $"Two looks are called {look.displayName}");
            }
        }

        [Test]
        public void ShotsWarningsAndBloodKeepTheirColourWhenALookDrainsTheRest()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Game/Shaders/Toon.shader");
            var made = MaterialFactory.Vital(new Material(shader));
            Assert.Greater(made.GetFloat("_Vital"), 0.25f);
            Object.DestroyImmediate(made);
        }
    }
}
