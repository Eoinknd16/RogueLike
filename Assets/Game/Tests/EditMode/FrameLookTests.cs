using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>A frame's paint and pieces go on every gun, and come off again.</summary>
    public class FrameLookTests
    {
        static CampaignConfig Campaign => AssetDatabase.LoadAssetAtPath<CampaignConfig>("Assets/Game/Data/Campaign.asset");

        [Test]
        public void EveryFrameButTheFirstLooksDifferent()
        {
            var cfg = Campaign;
            Assert.IsEmpty(cfg.frames[0].paint, "The first is how the guns were made");
            foreach (var f in cfg.frames.Skip(1))
            {
                Assert.IsNotEmpty(f.paint, f.id);
                Assert.IsNotEmpty(f.pieces, f.id);
                foreach (var p in f.pieces) Assert.IsTrue(p.model.IsSet, f.id);
            }
        }

        [Test]
        public void PaintGoesOnTheMetalOfEveryGunAndComesOffAgain()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            var cfg = Campaign;
            var mats = new MaterialFactory(0.2f, config.visual);
            var frame = cfg.frames[^1];
            foreach (var pattern in cfg.patterns)
            {
                var root = new GameObject("Gun");
                try
                {
                    var model = GunController.SpawnParts(pattern.gun, root.transform, mats, _ => true);
                    var before = model.GetComponentsInChildren<Renderer>(true).ToDictionary(r => r, r => r.sharedMaterials);
                    var bare = new Dictionary<Renderer, Material[]>();
                    GunController.Paint(model, pattern.gun, frame, mats, bare);
                    Assert.IsNotEmpty(bare, pattern.id);
                    int changed = 0;
                    foreach (var (r, was) in before)
                    {
                        bool metal = bare.ContainsKey(r);
                        for (int i = 0; i < was.Length; i++)
                        {
                            if (r.sharedMaterials[i] == was[i]) continue;
                            changed++;
                            Assert.IsTrue(metal, $"{pattern.id}: {r.name} is part of Pip, not the gun");
                        }
                    }
                    Assert.GreaterOrEqual(changed, 4, pattern.id);
                    GunController.Paint(model, pattern.gun, null, mats, bare);
                    foreach (var (r, was) in before) CollectionAssert.AreEqual(was, r.sharedMaterials, $"{pattern.id}: {r.name}");
                }
                finally { Object.DestroyImmediate(root); }
            }
        }
    }
}
