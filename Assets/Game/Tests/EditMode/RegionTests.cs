using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The land outside the Basin, without graphics: what it's like to cross, its stories, and the two who own it.</summary>
    public class RegionTests
    {
        const float Dt = 1f / 60f;
        GameConfig config;
        CampaignConfig campaign;
        RegionConfig regions;
        RoadConfig roads;
        RunSim run;

        [SetUp]
        public void SetUp()
        {
            config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            campaign = config.campaign;
            (regions, roads) = (campaign.regions, campaign.roads);
            run = new RunSim(config, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            run.Shots = new HostileShots(run.Horde);
        }

        void Step(Vector3 at, float seconds = Dt, bool heal = true)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                if (heal) run.Health.Heal(500f);
                run.Tick(Dt, at, at + Vector3.up, null);
            }
        }

        static Vector3 On(Vector2 p) => new(p.x, 0f, p.y);

        // ---------- where things are ----------

        [Test]
        public void EverythingInARegionIsInIt()
        {
            Assert.IsNull(regions.At(new Vector3(0f, 0f, 232f)), "The camp's in the Basin");
            Assert.IsNull(regions.At(Vector3.zero));
            Assert.AreEqual("salt", regions.At(new Vector3(-646f, 0f, 336f))?.id, "The Shade Exchange");
            Assert.AreEqual("hollowroot", regions.At(new Vector3(639f, 0f, 351f))?.id, "The Root Clinic");
            foreach (var r in regions.regions)
            {
                foreach (var d in r.dens) Assert.IsTrue(r.Holds(On(d.at)), $"{r.id} den at {d.at}");
                foreach (var h in r.helps) Assert.IsTrue(r.Holds(On(h.at)), $"{r.id} {h.id}");
                Assert.AreEqual(r.helps.Count, r.helps.Select(h => h.id).Distinct().Count());
                foreach (var s in r.story)
                {
                    var road = roads.sights.Find(x => x.id == s.id);
                    if (road != null) Assert.IsTrue(r.Holds(On(road.at)), s.id);
                    else Assert.That(s.id, Is.EqualTo(campaign.king.id).Or.EqualTo(campaign.shepherd.id));
                    Assert.IsNotEmpty(s.title);
                    Assert.IsNotEmpty(s.line);
                }
            }
        }

        [Test]
        public void ARegionIsWorthAFewLevels()
        {
            var l = campaign.levels;
            int xp = 1900;   // what the Basin comes to
            foreach (var r in regions.regions)
            {
                int pays = l.warden + r.helps.Count * (r.rule == TravelRule.Dry ? regions.sailXp : regions.flowerXp);
                foreach (var s in r.story) if (roads.sights.Find(x => x.id == s.id) is { } road) pays += road.xp > 0 ? road.xp : roads.xp;
                Assert.That(pays, Is.InRange(650, 1200), r.id);
                xp += pays;
                Assert.That(Levels.LevelFor(xp, l), Is.InRange(r.levels.x, r.levels.y), $"After {r.id}");
            }
        }

        [Test]
        public void EitherRegionCanBeDoneFirst()
        {
            // Nothing in one waits for anything in the other, or for the Basin.
            foreach (var r in regions.regions)
            {
                var own = roads.sights.Where(s => r.Holds(On(s.at))).ToList();
                foreach (var s in own) if (!string.IsNullOrEmpty(s.needs)) Assert.IsTrue(own.Exists(x => x.id == s.needs), $"{s.id} needs {s.needs}, which isn't in {r.id}");
            }
            // And whoever comes straight from the Basin is strong enough for either.
            int basin = Levels.LevelFor(1900, campaign.levels);
            foreach (var r in regions.regions) Assert.That(basin, Is.InRange(r.levels.x, r.levels.y), r.id);
        }

        // ---------- the salt ----------

        RegionSim Regions() => run.Regions = new RegionSim(regions, run.Horde);

        [Test]
        public void TheSaltDriesThemOutAndShadePutsItRight()
        {
            var sim = Regions();
            var at = new Vector3(-462f, 0f, 249f);
            Step(at, regions.driesByDay * 0.5f);
            Assert.AreEqual(0.5f, sim.Dry, 0.05f);
            Assert.AreEqual(1f, sim.Breath);
            Step(at, regions.driesByDay * 0.25f);
            Assert.AreEqual(regions.thirstyBreath, sim.Breath, "They're out of breath sooner");
            sim.Shade.Add((at, 5f));
            Step(at, regions.freshens);
            Assert.AreEqual(0f, sim.Dry, 0.01f);
            Assert.IsTrue(sim.Shaded);
        }

        [Test]
        public void ParchedItHurtsABitAtATimeAndAMealHelps()
        {
            var sim = Regions();
            var at = new Vector3(-462f, 0f, 249f);
            Step(at, regions.driesByDay + 0.1f);
            Assert.AreEqual(1f, sim.Dry, 0.001f);
            int hits = 0;
            run.Health.Damaged += _ => hits++;
            float had = run.Health.Current;
            Step(at, regions.parchedEvery * 4f, heal: false);
            Assert.That(hits, Is.InRange(3, 5));
            Assert.AreEqual(had - hits * regions.parchedHurts, run.Health.Current, 0.01f);
            run.Eating.Eat(0, 1);
            Assert.AreEqual(1f - regions.mealFreshens, sim.Dry, 0.02f);
        }

        [Test]
        public void NothingDriesOutInTheBasin()
        {
            var sim = Regions();
            Step(Vector3.zero, 60f);
            Assert.AreEqual(0f, sim.Dry);
        }

        // ---------- the Hollowroot ----------

        [Test]
        public void ThingsInTheHollowrootSeeLessAndHearMore()
        {
            var sim = Regions();
            var root = new Vector3(639f, 0f, 351f);
            Assert.AreEqual(regions.hushSight, sim.SightAt(root));
            Assert.AreEqual(regions.hushNoise, sim.NoiseAt(root));
            Assert.AreEqual(1f, sim.SightAt(Vector3.zero));
            Assert.AreEqual(1f, sim.NoiseAt(new Vector3(-646f, 0f, 336f)));
        }

        RegionSim.Ear Ear(RegionSim sim, Vector3 at)
        {
            var ear = new RegionSim.Ear { at = at, region = regions.Find("hollowroot"), place = new HelpPlace { id = "x" } };
            sim.Ears.Add(ear);
            return ear;
        }

        [Test]
        public void AFlowerScreamsAtALotOfShotsAndNotAtAFew()
        {
            var sim = Regions();
            var at = new Vector3(639f, 0f, 351f);
            var ear = Ear(sim, at + Vector3.forward * 10f);
            int screams = 0;
            sim.Screamed += _ => screams++;
            for (int i = 0; i < 20; i++) { sim.Heard(at); Step(at, regions.flowerForgets * 1.1f); }
            Assert.AreEqual(0, screams, "One at a time it forgets");
            for (int i = 0; i < regions.flowerMinds; i++) sim.Heard(at);
            Assert.AreEqual(1, screams);
            for (int i = 0; i < 30; i++) sim.Heard(at);
            Assert.AreEqual(1, screams, "It's got to get its breath back");
            ear.picked = true;
            Step(at, regions.flowerRests + 1f);
            for (int i = 0; i < 30; i++) sim.Heard(at);
            Assert.AreEqual(1, screams, "Picked, it's only a stump");
        }

        [Test]
        public void ShootingAFlowerSetsItOff()
        {
            var sim = Regions();
            var ear = Ear(sim, new Vector3(639f, 0f, 351f));
            bool screamed = false;
            sim.Screamed += _ => screamed = true;
            sim.Struck(ear.at + Vector3.up * regions.flowerHigh);
            Assert.IsTrue(screamed);
        }

        // ---------- the roads ----------

        T Road<T>(string id, out RoadDef def) where T : RoadSim
        {
            // Round the middle of the test arena.
            def = JsonUtility.FromJson<RoadDef>(JsonUtility.ToJson(roads.sights.First(s => s.id == id)));
            Vector2 by = def.at;
            def.at = Vector2.zero;
            foreach (var r in def.routes) for (int i = 0; i < r.points.Count; i++) r.points[i] = (r.points[i] - by) * 0.35f;
            foreach (var s in def.spots) s.at -= by;
            var road = (T)RoadSim.Make(roads, def, run.Horde, run.Shots, config.families, done: false);
            run.Roads.Add(road);
            return road;
        }

        [Test]
        public void OnlyOneCaravansThere()
        {
            var road = Road<CaravanRoad>("salt_caravan", out var def);
            Vector3 at = On(def.at);
            Step(at, 3f);
            Assert.AreEqual(3, road.Caravans.Count);
            int wrong = (road.Real + 1) % 3;
            Vector3 was = road.Caravans[wrong].at;
            Step(at, 2f);
            Assert.Greater((road.Caravans[wrong].at - was).magnitude, 1f, "They're on the move");
            road.Hail(road.Caravans[wrong]);
            Assert.IsTrue(road.Caravans[wrong].popped);
            Assert.IsFalse(road.Done);
            Assert.AreEqual(roads.caravanAmbushers, run.Horde.Count);
            road.Hail(road.Caravans[road.Real]);
            Assert.IsTrue(road.Done);
        }

        [Test]
        public void TheLightGetsThereOneWayRoundTheMirrorsAndNotToBeginWith()
        {
            var road = Road<BeamRoad>("salt_mirrors", out var def);
            foreach (var s in def.spots) foreach (int l in s.links) Assert.That(l, Is.InRange(0, def.spots.Count - 1));
            Vector3 at = On(def.at) + Vector3.forward * 30f;
            Step(at);
            Assert.IsFalse(road.Lit);
            // Every way they could be turned: at least one's right, and it isn't most of them.
            int right = 0, all = 0;
            var turns = road.Mirrors.Select(m => def.spots[m.spot].links.Count).ToArray();
            for (int a = 0; a < turns[0]; a++)
                for (int b = 0; b < turns[1]; b++)
                    for (int c = 0; c < turns[2]; c++)
                    {
                        (road.Mirrors[0].aim, road.Mirrors[1].aim, road.Mirrors[2].aim) = (a, b, (c + turns[2] - 1) % turns[2]);
                        road.Turn(road.Mirrors[2]);
                        all++;
                        if (road.Lit) right++;
                    }
            Assert.That(right, Is.InRange(1, all / 4));
        }

        [Test]
        public void HoldingTheLightOnTheLampStopsItMovingForGood()
        {
            var road = Road<BeamRoad>("salt_mirrors", out var def);
            Vector3 at = On(def.at) + Vector3.forward * 30f;
            Step(at);
            for (int i = 0; i < 60 && !road.Lit; i++)
            {
                // Anybody would: turn each till it points at the next.
                foreach (var m in road.Mirrors) if (def.spots[def.spots[m.spot].links[m.aim]].kind is 0 or 3 || def.spots[m.spot].links[m.aim] < m.spot) { road.Turn(m); break; }
            }
            Assert.IsTrue(road.Lit);
            Assert.IsFalse(road.Done);
            Step(at, roads.beamHolds + 0.1f);
            Assert.IsTrue(road.Done);
            Assert.IsNull(road.Near(road.Spot(road.Mirrors[0].spot)), "Nothing left to turn");
        }

        [Test]
        public void TheLightCooksWhateverStandsInIt()
        {
            var road = Road<BeamRoad>("salt_mirrors", out var def);
            Vector3 a = road.Spot(0), b = road.Spot(1), mid = (a + b) * 0.5f;
            int id = run.Horde.Spawn(0, mid);
            float had = run.Health.Current;
            for (float t = 0f; t < 1f; t += Dt) run.Tick(Dt, mid + Vector3.right * 0.1f, mid + Vector3.up, null);
            Assert.Less(run.Health.Current, had);
            Assert.IsFalse(run.Horde.IsAlive(id) && run.Horde.Health[id] >= run.Horde.SpawnHealth[id], "And so's the frog");
        }

        [Test]
        public void EveryFlowerCopiesTheBirdButOne()
        {
            var road = Road<SongRoad>("root_song", out var def);
            Vector3 at = On(def.at);
            var heard = new Dictionary<int, List<int>>();
            road.Sang += (who, note) => { if (!heard.TryGetValue(who, out var l)) heard[who] = l = new List<int>(); l.Add(note); };
            for (float t = 0f; t < 40f && !(heard.Count == road.Singers.Count + 1 && road.Turn >= road.Singers.Count); t += Dt) Step(at);
            var bird = heard[-1];
            Assert.AreEqual(SongRoad.Notes, bird.Count);
            for (int i = 0; i < road.Singers.Count; i++)
                Assert.AreEqual(i != road.Real, heard[i].SequenceEqual(bird), $"Singer {i}, and it's {road.Real} that isn't a flower");
        }

        [Test]
        public void TheWrongFlowerBitesAndTheRightOneHasNellInIt()
        {
            var road = Road<SongRoad>("root_song", out _);
            var wrong = road.Singers[(road.Real + 1) % road.Singers.Count];
            Step(wrong.at, 0.2f);
            wrong = road.Singers[(road.Real + 1) % road.Singers.Count];
            Step(wrong.at, 0.1f);
            float had = run.Health.Current;
            road.Pick(wrong);
            run.Tick(Dt, wrong.at, wrong.at + Vector3.up, null);
            Assert.AreEqual(had - roads.songBites, run.Health.Current, 0.5f);
            Assert.AreEqual(roads.songAmbushers, run.Horde.Count);
            Assert.IsNull(road.Near(wrong.at), "It won't do it twice");
            road.Pick(road.Singers[road.Real]);
            Assert.IsTrue(road.Done);
        }

        [Test]
        public void TheBeetleWalksWithThemAndStopsWhenItsFrightened()
        {
            var road = Road<EscortRoad>("root_beetle", out _);
            Step(road.Beetle + Vector3.right * 3f, 0.5f);
            Assert.AreEqual(EscortRoad.Mood.Walking, road.Now);
            Step(road.Beetle + Vector3.right * 40f, 1f);
            Assert.AreEqual(EscortRoad.Mood.Alone, road.Now);
            int waves = 0;
            for (float t = 0f; t < 240f && !road.Done; t += Dt)
            {
                Step(road.Beetle + Vector3.right * 3f);
                if (road.Now != EscortRoad.Mood.Scared) continue;
                float gone = road.Gone;
                waves++;
                Step(road.Beetle + Vector3.right * 3f, 1f);
                Assert.AreEqual(gone, road.Gone, 0.01f, "Not a step");
                for (int k = run.Horde.Count - 1; k >= 0; k--) run.Horde.Kill(run.Horde.Live[k], byPlayer: true);
            }
            Assert.IsTrue(road.Done);
            Assert.AreEqual(roads.escortWaves.Count, waves);
        }

        [Test]
        public void TwoHornsShutAndNeverThree()
        {
            var road = Road<HornsRoad>("root_horns", out var def);
            Step(On(def.at));
            road.Turn(road.Horns[0]);
            Assert.IsFalse(road.Done);
            road.Turn(road.Horns[2]);
            Assert.IsTrue(road.Done);
            Assert.IsFalse(road.Can(road.Horns[1]));
            road.Turn(road.Horns[1]);
            Assert.IsTrue(road.Open(1));
            road.Turn(road.Horns[0]);
            road.Turn(road.Horns[1]);
            Assert.AreEqual(0b110, road.Mask, "Changed their mind");
            road.Locked = true;
            road.Turn(road.Horns[1]);
            Assert.AreEqual(0b110, road.Mask);
        }

        [Test]
        public void WhatNeedsSomethingElseFirstSaysWhichAndItsThere()
        {
            foreach (var s in roads.sights) if (!string.IsNullOrEmpty(s.needs)) Assert.IsTrue(roads.sights.Exists(x => x.id == s.needs), s.id);
            foreach (var p in campaign.people.people)
            {
                if (!string.IsNullOrEmpty(p.after)) Assert.IsTrue(Known(p.after), p.id);
                foreach (var l in p.lines) Assert.IsTrue((string.IsNullOrEmpty(l.after) || Known(l.after)) && (string.IsNullOrEmpty(l.until) || Known(l.until)), $"{p.id} {l.id}");
            }
        }

        bool Known(string id) => roads.sights.Exists(x => x.id == id) || id == campaign.king.id || id == campaign.shepherd.id || id == campaign.toad.id || id == campaign.brassback.id || id == campaign.thief.id;

        // ---------- the King ----------

        KingSim King(bool called = true, bool tame = false)
        {
            var k = new KingSim(campaign.king, run.Horde, run.Shots, config.families.IndexOf(campaign.king.family), called, tame);
            run.AddBoss(4, k);
            return k;
        }

        bool Until(KingSim k, KingMove move, System.Func<Vector3> at, float most = 90f)
        {
            for (float t = 0f; t < most; t += Dt)
            {
                if (k.Move == move) return true;
                Step(at());
            }
            return false;
        }

        [Test]
        public void HeWalksHisRoundsAndMindsNobody()
        {
            var k = King(called: false);
            Vector3 was = k.Position;
            Step(k.Position + Vector3.right * 30f, 5f);
            Assert.AreEqual(KingMove.Walking, k.Move);
            Assert.That((k.Position - was).magnitude, Is.InRange(8f, 5f * campaign.king.pace + 1f));
            for (int i = 1; i < k.Segments.Count; i++) Assert.That((k.Segments[i].at - k.Segments[i - 1].at).magnitude, Is.InRange(campaign.king.gap * 0.8f, campaign.king.gap * 1.05f));
            Assert.IsTrue(k.Shades(k.Brake));
            Assert.IsFalse(k.Shades(k.Brake + Vector3.up * 0f + new Vector3(40f, 0f, 40f)));
        }

        [Test]
        public void HeAlwaysCarriesTheBrakeWhereTheyCanGetAtIt()
        {
            var k = King();
            Assert.AreEqual(KingMove.Waiting, k.Move);
            Assert.Less((k.Brake - k.Court).magnitude, campaign.king.roam, "He stops with it in his court");
            Assert.IsTrue(k.CanPull(k.Brake + Vector3.right));
            Assert.IsFalse(k.CanPull(k.Brake + Vector3.right * 9f));
        }

        [Test]
        public void PullingTheBrakeSomewhereElseSendsHimToHisCourt()
        {
            var k = King(called: false);
            Assert.Greater((k.Brake - k.Court).magnitude, campaign.king.roam);
            k.Pull();
            Assert.AreEqual(KingMove.Coming, k.Move);
            Assert.IsTrue(Until(k, KingMove.Waiting, () => k.Court));
            Assert.Less((k.Brake - k.Court).magnitude, campaign.king.roam);
            k.Pull();
            Assert.AreEqual(KingMove.Waking, k.Move);
        }

        [Test]
        public void OnlyHisJointsAreWorthShooting()
        {
            var k = King();
            Vector3 at = k.Court;
            Step(at);
            k.Pull();
            Assert.IsTrue(Until(k, KingMove.Winded, () => at));
            var open = k.Segments.Find(s => s.open);
            var shut = k.Segments.Find(s => !s.open);
            Assert.AreEqual(campaign.king.joints, k.Segments.Count(s => s.open));
            float Hit(int id)
            {
                float had = k.Health01;
                run.Horde.Damage(id, 100f, byPlayer: true);
                run.Health.Heal(500f);
                run.Tick(Dt, at, at + Vector3.up, null);
                return (had - k.Health01) * campaign.king.health / 100f;
            }
            Assert.AreEqual(campaign.king.joint, Hit(open.id), 0.02f);
            Assert.AreEqual(campaign.king.hide, Hit(shut.id), 0.02f);
        }

        [Test]
        public void ShootingTheMiddleOfAGlowingJointHitsIt()
        {
            var k = King();
            Step(k.Court);
            k.Pull();
            Assert.IsTrue(Until(k, KingMove.Winded, () => k.Court));
            Step(k.Court, 1.5f);   // he's sunk as far as he goes
            foreach (var s in k.Segments)
            {
                if (!s.open) continue;
                Vector3 glow = s.at + s.facing * KingSim.JointAhead + Vector3.up * (k.High + KingSim.JointAbove), side = Vector3.Cross(Vector3.up, s.facing);
                foreach (float way in new[] { -1f, 1f }) Assert.AreEqual(s.id, run.Horde.Raycast(glow + side * (way * 12f), -side * way, 0f, 24f, out _), "From the side");
            }
        }

        [Test]
        public void NothingHurtsHimUntilHesStopped()
        {
            var k = King(called: false);
            Step(k.Court);
            int head = -1;
            for (int i = 0; i < run.Horde.Count; i++) if (Mathf.Abs(run.Horde.SpawnHealth[run.Horde.Live[i]] - campaign.king.health) < 1f) head = run.Horde.Live[i];
            run.Horde.Poison(head, 50f, 5f);
            for (int i = 0; i < 300; i++) { run.Horde.Damage(head, 60f, byPlayer: true); Step(k.Court); }
            Assert.AreEqual(KingMove.Walking, k.Move);
            Assert.AreEqual(1f, k.Health01, 0.001f);
        }

        [Test]
        public void PoisonDoesntGetInThroughThePlanks()
        {
            var k = King();
            Step(k.Court);
            k.Pull();
            Assert.IsTrue(Until(k, KingMove.Circling, () => k.Court));
            float had = k.Health01;
            foreach (var s in k.Segments) run.Horde.Poison(s.id, 7f, 3f);
            Step(k.Court, 2f);
            Assert.AreEqual(had, k.Health01, 0.0005f);
        }

        [Test]
        public void StandingWellBackIsntSafeEither()
        {
            var k = King();
            Vector3 back = k.Court + Vector3.right * 34f;
            Step(k.Court);
            k.Pull();
            float near = float.MaxValue;
            for (float t = 0f; t < 25f; t += Dt) { Step(back); if (k.Move == KingMove.Marching) near = Mathf.Min(near, new Vector2(k.Position.x - back.x, k.Position.z - back.z).magnitude); }
            Assert.Less(near, 4f, "He comes all the way");
        }

        [Test]
        public void WhereHesLyingInAFriendsWorldTheMillsOnItsKneesInThisOne()
        {
            // The host saw him fall, and somebody's joined since: here he's only ever been the mill.
            var theirs = King();
            Step(theirs.Court);
            theirs.Pull();
            Assert.IsTrue(Until(theirs, KingMove.Winded, () => theirs.Court));
            run.Horde.Damage(theirs.Segments.Find(s => s.open).id, 1e5f, byPlayer: true);
            Assert.IsTrue(Until(theirs, KingMove.Dead, () => theirs.Court, 40f));
            var here = new RunSim(config, territories: false) { Waves = false };
            here.UseCampaignRules(false);
            here.Horde.Visiting = true;
            var mill = new KingSim(campaign.king, here.Horde, new HostileShots(here.Horde), config.families.IndexOf(campaign.king.family), called: true, tame: true);
            here.AddBoss(4, mill);
            int died = 0;
            mill.Died += () => died++;
            var said = new Roguelike.Net.Packer();
            Roguelike.Net.SimState.Write(said, theirs);
            var head = theirs.Headline;
            mill.Lay(head, new float[0], fresh => Roguelike.Net.SimState.Read(new Roguelike.Net.Unpacker().Open(said.Message), mill, fresh));
            for (int i = 0; i < 180; i++) here.Tick(Dt, mill.Court, mill.Court + Vector3.up, null);
            Assert.AreEqual(0, died);
            Assert.IsTrue(mill.Fallen);
            Assert.AreEqual(KingMove.Waiting, mill.Move);
            Assert.AreEqual(1f, mill.Sunk);
            Assert.IsTrue(mill.Shades(mill.Brake));
        }

        [Test]
        public void StandingInTheGapIsSafeAndStandingInTheWallIsnt()
        {
            var k = King();
            Vector3 at = k.Court;
            Step(at);
            k.Pull();
            Assert.IsTrue(Until(k, KingMove.Circling, () => at));
            for (int i = 0; i < run.Horde.Count; i++) if (Mathf.Abs(run.Horde.SpawnHealth[run.Horde.Live[i]] - campaign.king.health) < 1f) run.Horde.Health[run.Horde.Live[i]] = campaign.king.health * 0.4f;
            Assert.IsTrue(Until(k, KingMove.Spinning, () => at + Vector3.right * 30f));
            Assert.IsTrue(k.Changed);
            Vector3 Along(float r) => k.Court + Quaternion.Euler(0f, k.WallAngle, 0f) * Vector3.forward * r;
            float gap = campaign.king.gap * (k.GapAfter + 1.5f);
            float had = run.Health.Current;
            for (int i = 0; i < 90; i++) { run.Tick(Dt, Along(gap), Vector3.up, null); }
            Assert.AreEqual(had, run.Health.Current, 0.01f, "In the gap");
            for (int i = 0; i < 30; i++) run.Tick(Dt, Along(gap + campaign.king.gapHalf + 2f), Vector3.up, null);
            Assert.AreEqual(had - campaign.king.wallDamage, run.Health.Current, 0.5f, "Not in it");
        }

        [Test]
        public void SomebodysDrivingAndTheyRunForIt()
        {
            var k = King();
            Vector3 at = k.Court;
            int died = 0, toppled = 0;
            k.Died += () => died++;
            k.Toppled += () => toppled++;
            Step(at);
            k.Pull();
            Assert.IsTrue(Until(k, KingMove.Winded, () => at));
            run.Horde.Damage(k.Segments.Find(s => s.open).id, 1e5f, byPlayer: true);
            Step(at, 0.1f);
            Assert.AreEqual(KingMove.Toppling, k.Move);
            Assert.AreEqual(1, toppled);
            Assert.AreEqual(0, died);
            Assert.IsTrue(Until(k, KingMove.Fleeing, () => at, 6f));
            Assert.AreEqual(1f, k.Health01, 0.01f);
            Assert.AreEqual(1, Enumerable.Range(0, run.Horde.Count).Count(i => run.Horde.Driven[run.Horde.Live[i]]), "There's only him left");
            Vector3 was = k.Position;
            Step(was + Vector3.right * 2f, 1f);
            Assert.Greater((k.Position - was).magnitude, 2f);
            run.Horde.Damage(run.Horde.Live[0], campaign.king.driverHealth * 2f, byPlayer: true);
            Step(at, 0.1f);
            Assert.AreEqual(KingMove.Dead, k.Move);
            Assert.AreEqual(1, died);
            Assert.IsFalse(k.Escaped);
        }

        [Test]
        public void LeftLongEnoughHeGetsAwayAndItStillCounts()
        {
            var k = King();
            Vector3 at = k.Court;
            Step(at);
            k.Pull();
            Assert.IsTrue(Until(k, KingMove.Winded, () => at));
            run.Horde.Damage(k.Segments.Find(s => s.open).id, 1e5f, byPlayer: true);
            Assert.IsTrue(Until(k, KingMove.Dead, () => at, campaign.king.driverSeconds + campaign.king.topples + 3f));
            Assert.IsTrue(k.Escaped);
        }

        [Test]
        public void TheMillDoesAsItsToldAndHurtsNobodyWhoPutsUpWithIt()
        {
            var k = King(called: true, tame: true);
            Step(k.Brake, 3f);
            Assert.AreEqual(KingMove.Waiting, k.Move);
            Assert.AreEqual(0, run.Horde.Count, "There's nothing in it to shoot");
            k.Send(true);
            float had = run.Health.Current;
            for (int i = 0; i < 600; i++) run.Tick(Dt, k.Segments[2].at + Vector3.right * campaign.king.legOut, Vector3.up, null);
            Assert.AreEqual(had, run.Health.Current);
            Assert.AreEqual(KingMove.Walking, k.Move);
            k.Send(false);
            Assert.IsTrue(Until(k, KingMove.Waiting, () => k.Court, k.Lap / campaign.king.pace + 10f));
        }

        // ---------- the Shepherd ----------

        ShepherdSim Shepherd(int gifts = 0)
        {
            var s = new ShepherdSim(campaign.shepherd, run.Horde, run.Shots, run.Strikes, config.families.IndexOf(campaign.shepherd.family));
            run.AddBoss(5, s);
            s.Lend(gifts);
            return s;
        }

        bool Until(ShepherdSim s, ShepherdMove move, System.Func<Vector3> at, float most = 60f)
        {
            for (float t = 0f; t < most; t += Dt)
            {
                if (s.Move == move) return true;
                Step(at());
            }
            return false;
        }

        Vector3 Glade => On(campaign.shepherd.glade);
        int Herself(ShepherdSim s) { for (int k = 0; k < run.Horde.Count; k++) { int id = run.Horde.Live[k]; if (run.Horde.Driven[id] && !s.Puppets.Exists(p => p.id == id)) return id; } return -1; }

        [Test]
        public void HittingTheRightMoundPullsHerOutAndTheScarecrowsDrop()
        {
            var s = Shepherd();
            Assert.IsTrue(Until(s, ShepherdMove.Herding, () => Glade));
            Assert.AreEqual(s.Mounds[s.Where], s.Position);
            Assert.GreaterOrEqual(Enumerable.Range(0, 120).Count(_ => { Step(Glade); return s.Beat >= 0f; }), 30, "There's a beat to follow");
            int was = s.Where;
            run.Horde.Damage(Herself(s), campaign.shepherd.tether / campaign.shepherd.hidden + 5f, byPlayer: true);
            Step(Glade, 0.1f);
            Assert.AreEqual(ShepherdMove.Found, s.Move);
            Assert.IsTrue(s.Open);
            foreach (var p in s.Puppets) Assert.AreEqual(ShepherdSim.Mood.Limp, p.mood);
            float had = s.Health01;
            run.Horde.Damage(Herself(s), 100f, byPlayer: true);
            Step(Glade);
            Assert.AreEqual(campaign.shepherd.found, (had - s.Health01) * campaign.shepherd.health / 100f, 0.02f);
            Assert.IsTrue(Until(s, ShepherdMove.Herding, () => Glade, 12f));
            Assert.AreNotEqual(was, s.Where, "She doesn't go back to the same one");
        }

        [Test]
        public void TheyThrowBackAsMuchAsTheyHear()
        {
            int Seeds(int shotsASecond)
            {
                SetUp();
                var s = Shepherd();
                Vector3 far = Glade + Vector3.right * 14f;
                Until(s, ShepherdMove.Herding, () => far);
                int most = 0;
                s.Threw += p => most = Mathf.Max(most, p.seeds);
                for (int i = 0; i < 60 * 14; i++)
                {
                    if (shotsASecond > 0 && i % (60 / shotsASecond) == 0) s.Hear(far);
                    Step(far);
                }
                return most;
            }
            Assert.LessOrEqual(Seeds(0), 1, "Quiet, they come over and hit them instead");
            Assert.AreEqual(campaign.shepherd.mostSeeds, Seeds(10), "Loud, a faceful");
        }

        [Test]
        public void TheHornsLendHerWhatTheyLend()
        {
            var s = Shepherd();
            Until(s, ShepherdMove.Herding, () => Glade);
            Step(Glade, 14f);
            Assert.AreEqual(0, s.Thornbushes.Count + s.Pools.Count);
            Assert.AreEqual(-1, s.Decoy);
            SetUp();
            s = Shepherd(ShepherdSim.Thorns | ShepherdSim.Poison | ShepherdSim.Decoys);
            Until(s, ShepherdMove.Herding, () => Glade);
            Assert.That(s.Decoy, Is.Not.EqualTo(-1).And.Not.EqualTo(s.Where));
            int thorns = 0, pools = 0;
            for (int i = 0; i < 60 * 12; i++) { Step(Glade); thorns = Mathf.Max(thorns, s.Thornbushes.Count); pools = Mathf.Max(pools, s.Pools.Count); }
            Assert.Greater(thorns, 0);
            Assert.Greater(pools, 0);
        }

        [Test]
        public void HalfDeadSheTakesToTheTreesAndFallsOut()
        {
            var s = Shepherd();
            bool wild = false;
            s.Wilded += () => wild = true;
            Until(s, ShepherdMove.Herding, () => Glade);
            run.Horde.Health[Herself(s)] = campaign.shepherd.health * 0.45f;
            Step(Glade, 0.1f);
            Assert.IsTrue(Until(s, ShepherdMove.Swaying, () => Glade, 20f));
            Assert.IsTrue(wild);
            Assert.AreEqual(campaign.shepherd.vineHigh, s.Up, 0.01f);
            run.Horde.Damage(Herself(s), campaign.shepherd.health * (campaign.shepherd.fallsFor + 0.02f) / campaign.shepherd.swaying, byPlayer: true);
            Step(Glade, 0.1f);
            Assert.AreEqual(ShepherdMove.Fallen, s.Move);
            Assert.IsTrue(s.Open);
        }

        [Test]
        public void CutDownAScarecrowAndItsGoneForABit()
        {
            var s = Shepherd();
            Until(s, ShepherdMove.Herding, () => Glade);
            var p = s.Puppets[0];
            run.Horde.Damage(p.id, campaign.shepherd.puppetHealth / campaign.shepherd.puppetSoft + 5f, byPlayer: true);
            Step(Glade, 0.1f);
            Assert.AreEqual(ShepherdSim.Mood.Down, p.mood);
            Step(Glade, campaign.shepherd.puppetBack - 1f);
            Assert.AreEqual(ShepherdSim.Mood.Down, p.mood);
            Step(Glade, 2f);
            Assert.AreNotEqual(ShepherdSim.Mood.Down, p.mood);
        }

        [Test]
        public void CutDownWhileItsHangingLimpItStaysDownToo()
        {
            var s = Shepherd();
            Until(s, ShepherdMove.Herding, () => Glade);
            run.Horde.Damage(Herself(s), campaign.shepherd.tether / campaign.shepherd.hidden + 5f, byPlayer: true);
            Step(Glade, 0.1f);
            Assert.AreEqual(ShepherdMove.Found, s.Move);
            var p = s.Puppets[1];
            int fell = 0;
            s.Fell += _ => fell++;
            run.Horde.Damage(p.id, campaign.shepherd.puppetHealth / campaign.shepherd.puppetSoft + 5f, byPlayer: true);
            Step(Glade, 0.5f);
            Assert.AreEqual(ShepherdSim.Mood.Down, p.mood);
            Assert.AreEqual(1, fell);
            Assert.AreEqual(3, run.Horde.Count, "Her, and the two that are left");
        }

        [Test]
        public void HittingAScarecrowWakesHerAndLeavingPutsThemRight()
        {
            var s = Shepherd();
            Vector3 off = Glade + Vector3.right * 30f;
            Step(off, 1f);
            Assert.AreEqual(ShepherdMove.Asleep, s.Move);
            run.Horde.Damage(s.Puppets[0].id, 40f, byPlayer: true);
            Step(off);
            Assert.AreEqual(ShepherdMove.Waking, s.Move);
            Step(Glade + Vector3.right * 200f, campaign.shepherd.forgetSeconds + 1f);
            Assert.AreEqual(ShepherdMove.Asleep, s.Move);
            Step(off, 1f);
            Assert.AreEqual(ShepherdMove.Asleep, s.Move, "And she isn't woken again by the same hit");
        }

        [Test]
        public void SheDiesOnceAndTakesThemWithHer()
        {
            var s = Shepherd(7);
            int died = 0;
            s.Died += () => died++;
            Until(s, ShepherdMove.Herding, () => Glade);
            run.Horde.Damage(Herself(s), 1e6f, byPlayer: true);
            Step(Glade, 2f);
            Assert.AreEqual(1, died);
            Assert.AreEqual(0, run.Horde.Count);
        }

        [Test]
        public void WalkingOffLongEnoughPutsThemBothBackToSleep()
        {
            var s = Shepherd();
            var k = King();
            Until(s, ShepherdMove.Herding, () => Glade);
            Step(Glade + Vector3.right * 200f, campaign.shepherd.forgetSeconds + 1f);
            Assert.AreEqual(ShepherdMove.Asleep, s.Move);
            k.Pull();
            Until(k, KingMove.Circling, () => k.Court);
            Step(k.Court + Vector3.right * 200f, campaign.king.forgetSeconds + 1f);
            Assert.AreEqual(KingMove.Waiting, k.Move);
            Assert.AreEqual(1f, k.Health01);
        }

        // ---------- the prizes ----------

        [Test]
        public void StoodUpPipShootsWhatsAwakeAndNothingElse()
        {
            var at = Vector3.zero;
            int calm = run.Horde.Spawn(0, new Vector3(0f, 0f, 6f));
            run.Horde.Awake[calm] = false;
            run.GunStand = at;
            (run.Gun.AutoAim, run.Gun.AutoFire, run.Gun.AutoLeavesCalm) = (true, true, true);
            run.Tick(Dt, at + Vector3.back * 20f, at + Vector3.up, null);
            Assert.AreEqual(-1, run.Gun.Target);
            int cross = run.Horde.Spawn(0, new Vector3(0f, 0f, 9f));
            run.Horde.Awake[cross] = true;
            run.Tick(Dt, at + Vector3.back * 20f, at + Vector3.up, null);
            Assert.AreEqual(cross, run.Gun.Target, "From where he is, not from where they are");
        }

        [Test]
        public void HisShotsAreHeardWhereHeIsAndDontKickThem()
        {
            Regions();
            var ear = new RegionSim.Ear { region = regions.regions[1], at = new Vector3(0f, 0f, 3f) };
            var theirs = new RegionSim.Ear { region = regions.regions[1], at = new Vector3(40f, 0f, 0f) };
            run.Regions.Ears.AddRange(new[] { ear, theirs });
            run.GunStand = Vector3.zero;
            (run.Gun.AutoAim, run.Gun.AutoFire, run.Gun.AutoLeavesCalm) = (true, true, true);
            int cross = run.Horde.Spawn(0, new Vector3(0f, 0f, 9f));
            run.Horde.Awake[cross] = true;
            for (int i = 0; i < 40; i++) { run.Horde.Health[cross] = 500f; run.Tick(Dt, new Vector3(40f, 0f, 1f), Vector3.up, null); }
            Assert.Greater(ear.heard + (ear.screamed < 100f ? 1f : 0f), 0f);
            Assert.AreEqual(0f, theirs.heard);
            Assert.AreEqual(Vector3.zero, run.TakeRecoil());
        }

        [Test]
        public void AFlaskIsWorthDrinkingWhenTheyreOnlyDry()
        {
            bool dry = false;
            var flask = new FlaskSim(run.Health, 2, 0.4f, 1f) { Thirsty = () => dry };
            Assert.IsFalse(flask.Drink(), "Whole, and not thirsty");
            dry = true;
            Assert.IsTrue(flask.Drink());
            Assert.AreEqual(1, flask.Left);
        }

        [Test]
        public void EveryPrizeIsAKeepsakeAndSomebodyHasIt()
        {
            foreach (var t in campaign.tools.tools)
            {
                Assert.IsNotNull(campaign.levels.Keepsake(t.keepsake), t.keepsake);
                Assert.IsTrue(t.keepsake == campaign.king.keepsake || t.keepsake == campaign.shepherd.keepsake);
            }
        }
    }
}
