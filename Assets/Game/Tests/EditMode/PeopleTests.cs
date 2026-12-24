using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The people in the Basin: that there's always something to say, and that somebody can be got down.</summary>
    public class PeopleTests
    {
        const float Dt = 1f / 60f;
        GameConfig config;
        PeopleConfig cfg;

        [SetUp]
        public void SetUp()
        {
            config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            cfg = config.campaign.people;
        }

        [Test]
        public void EverybodyIsSomebodyAndSaysThingsOnce()
        {
            Assert.IsNotNull(cfg);
            Assert.AreEqual(cfg.people.Count, cfg.people.Select(p => p.id).Distinct().Count());
            foreach (var p in cfg.people)
            {
                Assert.IsNotEmpty(p.displayName, p.id);
                Assert.IsTrue(config.campaign.heroes.Exists(h => h.id == p.hero), p.id + " has no body");
                Assert.AreEqual(p.lines.Count, p.lines.Select(l => l.id).Distinct().Count(), p.id + " has two lines with one ID");
                foreach (var l in p.lines)
                {
                    Assert.IsNotEmpty(l.id, p.id);
                    Assert.IsNotEmpty(l.text, p.id + "/" + l.id);
                    if (l.gift is PersonGift.FirstParts or PersonGift.Research) Assert.IsTrue(config.families.Contains(l.giftSpecies), p.id + "/" + l.id);
                    if (l.gift == PersonGift.Keepsake) Assert.IsNotNull(config.campaign.levels.Keepsake(l.giftKeepsake), p.id + "/" + l.id);
                    if (l.gift != PersonGift.None) Assert.IsFalse(l.chatter, "A gift every time: " + p.id + "/" + l.id);
                }
                // Whatever's happened, they aren't struck dumb.
                Assert.IsTrue(p.lines.Exists(l => l.chatter && l.when is SaidWhen.Always or SaidWhen.Rescued && l.chatter), p.id + " runs out of things to say");
                if (string.IsNullOrEmpty(p.stuckOn)) continue;
                Assert.IsTrue(config.campaign.roads.sights.Exists(s => s.id == p.stuckOn && s.kind == RoadKind.Rescue), p.id + " is stuck on nothing");
                Assert.IsTrue(p.lines.Exists(l => l.chatter && l.when == SaidWhen.Stuck), p.id + " doesn't call out");
            }
            Assert.IsNotNull(cfg.Find(cfg.turnSaidBy));
            Assert.Greater(cfg.fires.Count, 0);
        }

        [Test]
        public void ThePaintIsForMaterialsTheyHave()
        {
            foreach (var p in cfg.people)
            {
                var has = config.campaign.Hero(p.hero).model.prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).ToHashSet();
                foreach (var paint in p.paint) Assert.IsTrue(has.Contains(paint.material), $"{p.id} has no {paint.material}");
            }
        }

        RescueRoad Make(RunSim run)
        {
            var road = (RescueRoad)RoadSim.Make(config.campaign.roads, new RoadDef { id = "picker", kind = RoadKind.Rescue }, run.Horde, null, config.families, done: false);
            run.Roads.Add(road);
            return road;
        }

        RunSim Run()
        {
            var run = new RunSim(config, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            run.Shots = new HostileShots(run.Horde);
            return run;
        }

        static void Step(RunSim run, Vector3 at, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) { run.Health.Heal(500f); run.Tick(Dt, at, at + Vector3.up, null); }
        }

        [Test]
        public void TheyGoRoundUntilSomebodyComesAndThenTheyComeForThem()
        {
            var c = config.campaign.roads;
            var run = Run();
            var road = Make(run);
            int noticed = 0;
            road.Noticed += () => noticed++;
            var far = new Vector3(0f, 0f, c.rescueRing + c.rescueNotices + 6f);
            Step(run, far, 3f);
            Assert.AreEqual(c.rescueCount, run.Horde.Count);
            Assert.AreEqual(0, noticed);
            foreach (var one in road.Round)
            {
                Assert.IsTrue(one.circling);
                Assert.AreEqual(c.rescueRing, new Vector2(run.Horde.Position[one.id].x, run.Horde.Position[one.id].z).magnitude, 0.05f);
            }
            Step(run, new Vector3(0f, 0f, c.rescueRing + c.rescueNotices - 2f), 0.5f);
            Assert.AreEqual(1, noticed);
            Assert.IsFalse(road.Round.Exists(o => o.circling));
            Assert.IsFalse(road.Done);
            foreach (var one in road.Round) if (run.Horde.IsAlive(one.id)) run.Horde.Damage(one.id, 1e5f, byPlayer: true);
            Step(run, far, 0.1f);
            Assert.IsTrue(road.Done);
        }

        [Test]
        public void ShootingOneFromFarOffBringsTheRest()
        {
            var c = config.campaign.roads;
            var run = Run();
            var road = Make(run);
            var far = new Vector3(0f, 0f, c.rescueRing + c.rescueNotices + 6f);
            Step(run, far, 0.5f);
            run.Horde.Damage(road.Round[0].id, 1f, byPlayer: true);
            Step(run, far, 0.2f);
            Assert.IsFalse(road.Round.Exists(o => o.circling));
            // Gone for long enough, they're back at it, all of them.
            Step(run, new Vector3(200f, 0f, 200f), c.resetSeconds + 1f);
            Step(run, far, 0.2f);
            Assert.AreEqual(c.rescueCount, road.Round.Count(o => o.circling));
        }

        [Test]
        public void NobodyMindsSomebodyWithNoGun()
        {
            var run = Run();
            run.Horde.Peaceful = true;
            var road = Make(run);
            Step(run, new Vector3(0f, 0f, config.campaign.roads.rescueRing + 1.5f), 4f);
            Assert.AreEqual(config.campaign.roads.rescueCount, road.Round.Count(o => o.circling));
            Assert.IsFalse(road.Done);
        }

        [Test]
        public void AFireSkipsToTheHourAndNoFurther()
        {
            var record = new SkyRecord();
            var sky = new SkyClock(config.campaign.sky, record, 3);
            (record.hour, record.day) = (23f, 4);
            sky.Till(7f);
            Assert.AreEqual(7f, sky.Hour, 0.001f);
            Assert.AreEqual(5, sky.Day);
            sky.Till(21f);
            Assert.AreEqual(21f, sky.Hour, 0.001f);
            Assert.AreEqual(5, sky.Day);
        }

        [Test]
        public void SoftSolesAreQuiet()
        {
            var line = cfg.people.SelectMany(p => p.lines).First(l => l.gift == PersonGift.Keepsake);
            var c = new CharacterRecord();
            Assert.AreEqual(0f, CharacterStats.Of(c, config.campaign.levels).quiet);
            c.unlocks.Add(CampaignSession.KeepsakeKey(line.giftKeepsake));
            Assert.Greater(CharacterStats.Of(c, config.campaign.levels).quiet, 0.05f);
        }
    }
}
