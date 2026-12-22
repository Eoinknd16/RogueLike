using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Body grafts show on the hero: every one of them, on all six.</summary>
    public class WornPartsTests
    {
        static CampaignConfig Campaign()
        {
            var config = AssetDatabase.LoadAssetAtPath<CampaignConfig>("Assets/Game/Data/Campaign.asset");
            if (config == null) Assert.Ignore("Needs Assets/Game/Data/Campaign.asset.");
            return config;
        }

        [Test]
        public void EveryBodyGraftHasALookThatFitsEveryHero()
        {
            var campaign = Campaign();
            var body = campaign.grafts.Where(g => g != null && g.mutation == null).ToList();
            Assert.IsNotEmpty(body);
            foreach (var graft in body)
            {
                Assert.IsNotEmpty(graft.worn, $"{graft.displayName} shows nothing on the hero.");
                int wanted = graft.worn.Sum(w => w.both ? 2 : 1);
                foreach (var hero in campaign.heroes)
                {
                    var placed = HeroFit.Of(hero.model, graft);
                    string what = $"{graft.displayName} on the {hero.displayName}";
                    Assert.AreEqual(wanted, placed.Count, $"{what}: a piece has no model or no bone.");
                    Assert.IsTrue(placed.Any(p => p.main), what);
                    foreach (var p in placed)
                    {
                        Assert.Greater(p.restAt.y, 0f, $"{what}: under the ground.");
                        Assert.Less(p.restAt.y, 2.2f, $"{what}: over their head.");
                        Assert.Less(new Vector2(p.restAt.x, p.restAt.z).magnitude, 0.75f, $"{what}: off in the air.");
                    }
                }
            }
        }

        [Test]
        public void MirroredPiecesSitAcrossFromEachOther()
        {
            var campaign = Campaign();
            var graft = campaign.Graft("crab_skin");
            var placed = HeroFit.Of(campaign.heroes[0].model, graft).Where(p => p.piece == 0).ToList();
            Assert.AreEqual(2, placed.Count);
            Assert.AreEqual(placed[0].restAt.x, -placed[1].restAt.x, 0.06f);
            Assert.AreEqual(placed[0].restAt.y, placed[1].restAt.y, 0.06f);
        }
    }
}
