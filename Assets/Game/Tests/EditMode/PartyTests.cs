using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Roguelike.Campaign;
using Roguelike.Net;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The party games: their rules, how they're told to everybody else, and hurting other players.</summary>
    public class PartyTests
    {
        const float Step = 0.05f;
        GameConfig game;
        PartyConfig cfg;
        readonly List<PartyNews> news = new();
        readonly Dictionary<int, Vector3> at = new();

        [SetUp]
        public void SetUp()
        {
            game = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            cfg = game.party;
            news.Clear();
            at.Clear();
        }

        PartySim Make(PartyGame kind, int players = 3)
        {
            var sim = new PartySim(cfg, game.campaign, null, Vector3.zero, kind, 5) { Families = game.families };
            sim.Told += news.Add;
            for (int i = 0; i < players; i++) sim.Come(i);
            return sim;
        }

        void Run(PartySim sim, float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) sim.Tick(Step, slot => at.TryGetValue(slot, out var p) ? p : sim.Seat(slot)?.at);
        }

        PartySim Started(PartyGame kind, int players = 3)
        {
            var sim = Make(kind, players);
            sim.Begin();
            // As it comes: nothing different about it.
            if (sim.Phase == PartyPhase.Picking) { sim.Offered[0] = sim.Offered[1] = sim.Offered[2] = -1; sim.Begin(); }
            Run(sim, cfg.readySeconds + 0.1f);
            Assert.AreEqual(PartyPhase.Playing, sim.Phase);
            return sim;
        }

        static bool Heard(List<PartyNews> all, PartyWord word) => all.Exists(n => n.word == word);

        static PartySeat Seat(int slot, int wins = 0, float held = 0f, int kills = 0, int deaths = 0, int rips = 0, int fed = 0) =>
            new() { slot = slot, wins = wins, held = held, kills = kills, deaths = deaths, rips = rips, fed = fed };

        [Test]
        public void TheCrownIsForWhoeverIsAheadAndNobodyWhenItsLevel()
        {
            Assert.AreEqual(-1, PartyAwards.Champion(new[] { Seat(0), Seat(1) }));
            Assert.AreEqual(1, PartyAwards.Champion(new[] { Seat(0), Seat(1, 1), Seat(4) }));
            Assert.AreEqual(-1, PartyAwards.Champion(new[] { Seat(0, 2), Seat(1, 2), Seat(4, 1) }));
            Assert.AreEqual(4, PartyAwards.Champion(new[] { Seat(0, 2), Seat(1, 2), Seat(4, 3) }));
            Assert.AreEqual(-1, PartyAwards.Champion(new PartySeat[0]));
        }

        [Test]
        public void EverybodyIsCalledSomethingAndNobodyTheSame()
        {
            var party = UnityEditor.AssetDatabase.LoadAssetAtPath<PartyConfig>("Assets/Game/Data/Party.asset");
            Assert.GreaterOrEqual(party.otherwise.Count, 4, "Not enough to go round");
            Assert.IsTrue(party.crown.IsSet);
            foreach (PartyGame game in System.Enum.GetValues(typeof(PartyGame)))
            {
                var busy = new[] { Seat(0, 1, 75f, 3, 2, 1, 4), Seat(1, 0, 41f, 6, 1, 3, 20), Seat(2, 0, 9f, 0, 7, 0, 3), Seat(3, 0, 12f, 2, 4, 0, 15) };
                foreach (var seats in new[] { busy, new[] { Seat(0), Seat(1), Seat(2), Seat(3) }, new[] { Seat(2, 1, 80f) } })
                {
                    var titles = PartyAwards.Give(party.awards, party.otherwise, game, seats, 0);
                    Assert.AreEqual(seats.Length, titles.Length);
                    CollectionAssert.AllItemsAreNotNull(titles);
                    CollectionAssert.AllItemsAreUnique(titles, game.ToString());
                    // Everybody else's machine says the same.
                    CollectionAssert.AreEqual(titles, PartyAwards.Give(party.awards, party.otherwise, game, seats, 0));
                }
            }
            var grinder = PartyAwards.Give(party.awards, party.otherwise, PartyGame.OrganGrinder, new[] { Seat(0, 1), Seat(1, 0, 0f, 0, 5) }, 0);
            Assert.AreEqual("Organ donor", grinder[1]);
            // Nearly isn't for whoever did.
            var hot = PartyAwards.Give(party.awards, party.otherwise, PartyGame.HotPip, new[] { Seat(0, 1, 75f), Seat(1, 0, 50f) }, 0);
            Assert.AreNotEqual("Nearly had him", hot[0]);
            Assert.AreEqual("Nearly had him", hot[1]);
        }

        [Test]
        public void EverythingThePartyGamesNeedIsThere()
        {
            Assert.IsNotNull(cfg);
            foreach (PartyGame g in System.Enum.GetValues(typeof(PartyGame)))
            {
                var about = cfg.About(g);
                Assert.IsNotEmpty(about.title);
                Assert.IsNotEmpty(about.rules);
                Assert.IsNotNull(about.look);
            }
            Assert.IsNotNull(cfg.lastCamp.dawnLook);
            foreach (var c in cfg.cover) Assert.IsNotNull(c.prefab);
            foreach (var c in cfg.creatures) Assert.Contains(c.family, game.families);
            foreach (var g in cfg.perGun) Assert.IsNotNull(game.campaign.Pattern(g.pattern), g.pattern);
            foreach (var p in game.campaign.patterns) Assert.IsTrue(cfg.perGun.Exists(g => g.pattern == p.id), $"Nobody's said how much {p.id} hurts players");
        }

        // A match with this twist on.
        PartySim With(PartyGame kind, System.Predicate<PartyTwist> which, int players = 3)
        {
            int at = cfg.twists.FindIndex(which);
            Assert.GreaterOrEqual(at, 0);
            var sim = Make(kind, players);
            sim.Begin();
            sim.Offered[0] = sim.Offered[1] = sim.Offered[2] = at;
            sim.Begin();
            Run(sim, cfg.readySeconds + 0.1f);
            Assert.AreEqual((PartyPhase.Playing, at), (sim.Phase, sim.Twist));
            return sim;
        }

        [Test]
        public void ThereAreEnoughTwistsAndEachSaysWhatItIs()
        {
            Assert.AreEqual(cfg.twists.Count, cfg.twists.Select(t => t.title).Distinct().Count());
            foreach (var t in cfg.twists)
            {
                Assert.IsNotEmpty(t.title);
                Assert.IsNotEmpty(t.line, t.title);
                Assert.IsTrue(t.hotPip || t.organGrinder || t.lastCamp, t.title + " never comes up");
                foreach (var f in t.only) Assert.Contains(f, game.families, t.title);
            }
            foreach (PartyGame g in System.Enum.GetValues(typeof(PartyGame))) Assert.GreaterOrEqual(cfg.twists.Count(t => t.For(g, 99)), 7, g.ToString());
            Assert.AreEqual(3, cfg.prices.Count);
        }

        [Test]
        public void EverybodyVotesAndTheMostVotesWin()
        {
            var sim = Make(PartyGame.HotPip);
            sim.Begin();
            Assert.AreEqual(PartyPhase.Picking, sim.Phase);
            Assert.AreEqual(3, sim.Offered.Distinct().Count());
            foreach (int o in sim.Offered) if (o >= 0) Assert.IsTrue(cfg.twists[o].hotPip);
            int wanted = sim.Offered[1];
            sim.Vote(0, 0);
            sim.Vote(1, 1);
            sim.Vote(2, 1);
            Run(sim, 2f);   // nobody's left to wait for
            Assert.AreEqual((PartyPhase.Ready, wanted), (sim.Phase, sim.Twist));
            // It isn't offered again straight away.
            sim.Choose(PartyGame.HotPip);
            for (int i = 0; i < 4; i++) { sim.Begin(); CollectionAssert.DoesNotContain(sim.Offered, wanted); sim.Choose(PartyGame.HotPip); }
        }

        [Test]
        public void TheNextOneStartsByItselfUnlessTheHostsBusy()
        {
            var sim = Started(PartyGame.HotPip, 2);
            Run(sim, cfg.pipMatch + 0.5f);
            Assert.AreEqual(PartyPhase.Over, sim.Phase);
            sim.Waits = true;
            Run(sim, cfg.nextIn + 5f);
            Assert.AreEqual(PartyPhase.Over, sim.Phase);
            sim.Waits = false;
            Run(sim, cfg.nextIn + 1f);
            Assert.AreEqual(PartyPhase.Picking, sim.Phase);
        }

        [Test]
        public void PipCountsForMoreInHisWarmSpot()
        {
            var sim = Started(PartyGame.HotPip, 2);
            sim.Grab(0, sim.PipAt);
            for (int i = 0; i < 1000 && !sim.SpotLit; i++) Run(sim, Step * 0.5f);
            Assert.IsTrue(sim.SpotLit);
            Assert.Less(new Vector2(sim.SpotAt.x, sim.SpotAt.z).magnitude, cfg.radius);
            at[0] = sim.SpotAt + Vector3.right * (cfg.spotWide + 3f);
            Run(sim, 0.2f);
            float had = sim.Seat(0).held;
            Run(sim, 2f);
            Assert.AreEqual(2f, sim.Seat(0).held - had, 0.2f);
            at[0] = sim.SpotAt;
            Run(sim, 0.1f);
            had = sim.Seat(0).held;
            Run(sim, 2f);
            Assert.IsTrue(sim.InSpot);
            Assert.AreEqual(2f * cfg.spotTimes, sim.Seat(0).held - had, 0.4f);
            Vector3 was = sim.SpotAt;
            Run(sim, cfg.spotStays + cfg.spotGap + 1f);
            Assert.AreNotEqual(was, sim.SpotAt);
        }

        [Test]
        public void TwistsDoWhatTheySay()
        {
            var sim = With(PartyGame.HotPip, t => t.startGrown > 0);
            Assert.Greater(sim.PipBuild.fitted.Count, 1, "He's been eating already");
            Assert.AreNotEqual(cfg.holdToWin, sim.HoldToWin);

            sim = With(PartyGame.OrganGrinder, t => t.startParts > 0);
            foreach (var s in sim.Seats) Assert.AreEqual(sim.T.startParts, s.Parts);

            sim = With(PartyGame.OrganGrinder, t => t.swapEvery > 0f);
            for (int i = 0; i < 30; i++) sim.Fed(1 << 1, i % game.families.Count);
            var worn = sim.Seat(1).build;
            Assert.Greater(worn.fitted.Count, 0);
            Run(sim, sim.T.swapEvery + 1f);
            Assert.IsTrue(Heard(news, PartyWord.Swapped));
            Assert.AreSame(worn, sim.Seat(2).build, "It's the next one's now");

            sim = With(PartyGame.HotPip, t => t.closesTo > 0f);
            Assert.AreEqual(cfg.radius, sim.Edge, 0.01f);
            Run(sim, 20f + sim.T.closesIn + 1f);
            Assert.AreEqual(sim.T.closesTo, sim.Edge, 0.5f);

            sim = With(PartyGame.OrganGrinder, t => t.bounty);
            for (int i = 0; i < 40; i++) sim.Fed(1 << 1, i % game.families.Count);
            Assert.AreEqual(1, sim.Marked);
            sim.Fell(1, 0, Vector3.zero);
            Assert.AreEqual(2, sim.Seat(0).Parts, "Worth two");
        }

        [Test]
        public void HelpingToKillTheMonsterPays()
        {
            var sim = Started(PartyGame.OrganGrinder, 4);
            for (int i = 0; i < 400 && sim.Seat(3).Parts < cfg.monsterParts; i++) sim.Fed(1 << 3, i % game.families.Count);
            Run(sim, 1f);
            sim.Hurting(1, 3);
            sim.Fell(3, 0, Vector3.zero);
            Assert.AreEqual((1, 1, 0), (sim.Seat(0).Parts, sim.Seat(1).Parts, sim.Seat(2).Parts));
            // And something big pays everybody who hurt it.
            sim.Big(1 << 2 | 1, 2);
            Assert.AreEqual((2, 2), (sim.Seat(0).Parts, sim.Seat(2).Parts));
        }

        [Test]
        public void ANightThatsHiddenFromPaysNothingAndComesBack()
        {
            var sim = Started(PartyGame.LastCamp, 2);
            sim.Dawn(12);
            Assert.AreEqual(12, sim.Carried);
            Assert.IsFalse(sim.Seat(0).dealt);
            Assert.Less(sim.Left, cfg.restSeconds);
            Run(sim, cfg.badRest + 0.2f);
            Assert.AreEqual((PartyPhase.Playing, 2), (sim.Phase, sim.Night));
        }

        [Test]
        public void ABuildCanBeBuiltAndABargainCosts()
        {
            var sim = Started(PartyGame.LastCamp, 2);
            sim.Dawn();
            sim.Choose(0, 0);
            sim.Choose(1, 2);
            int price = sim.Seat(1).cards[2].price;
            Assert.That(price, Is.InRange(1, cfg.prices.Count));
            Assert.IsTrue(Heard(news, PartyWord.Prize));
            Run(sim, 3f);
            Assert.AreEqual(2, sim.Night);
            Assert.AreEqual((price == 1, price == 2, price == 3), (sim.MoreTonight > 1f, sim.Seat(1).half, sim.NoFire));
            Assert.GreaterOrEqual(sim.Twist, 0, "Every night but the first is something");
            sim.Dawn();
            // The first card's always more of something they've got.
            Assert.AreEqual(2, sim.Seat(0).cards[0].rank);
            Assert.AreEqual(sim.Seat(0).build.fitted[0].graftId, game.campaign.grafts[sim.Seat(0).cards[0].which].id);
        }

        [Test]
        public void ABossNightEndsWhenTheBossDoes()
        {
            var sim = Started(PartyGame.LastCamp, 1);
            Assert.IsFalse(sim.BossOn(cfg.bossEvery - 1));
            Assert.IsTrue(sim.ToadOn(cfg.bossEvery));
            Assert.IsTrue(sim.BossOn(cfg.bossEvery * 2) && !sim.ToadOn(cfg.bossEvery * 2), "They take turns");
            for (int night = 1; night < cfg.bossEvery; night++) { sim.Dawn(); Run(sim, cfg.restSeconds + 0.1f); }
            Assert.AreEqual((cfg.bossEvery, -1), (sim.Night, sim.Twist));
            var horde = Horde();
            horde.Territory = game.territory;
            var herd = new PartyHerd(cfg, horde, sim, game.families, Vector3.zero) { Boss = true };
            var near = new List<Vector3> { Vector3.zero };
            for (float t = 0f; t < 200f; t += Step) herd.Tick(Step, near);
            Assert.AreEqual(PartyPhase.Playing, sim.Phase, "It doesn't get bored");
            herd.Boss = false;
            herd.Tick(Step, near);
            Assert.AreEqual((PartyPhase.Rest, 0), (sim.Phase, herd.About));
            foreach (var c in sim.Seat(0).cards) Assert.AreEqual(0, c.price, "Nothing costs anything after that");
        }

        [Test]
        public void SomethingKickedIntoSomebodyHurtsThem()
        {
            var horde = Horde();
            int id = horde.Spawn(0, new Vector3(0f, 0f, 1f));
            horde.SpawnRival(2, 0, new Vector3(0f, 0f, 9f), cfg.bodyRadius);
            var crashes = new List<int>();
            horde.Crashed += (where, wide, hurts, by) => crashes.Add(by);
            horde.Attacker = 1;
            horde.Throw(id, Vector3.forward * cfg.bootWay.x + Vector3.up * cfg.bootWay.y, cfg.bootHurts, 3f, cfg.bootGravity);
            horde.Attacker = 0;
            var me = new PlayerTarget { radius = 0.4f, height = 1.8f, position = Vector3.back * 40f };
            for (int i = 0; i < 100; i++) horde.Tick(0.02f, me);
            CollectionAssert.Contains(crashes, 1);
            Assert.IsTrue(horde.RivalHits.ContainsKey((1, 2)));
        }

        [Test]
        public void SomethingKickedAtThePlayerHereLandsOnThem()
        {
            // By somebody else, by them, and with them out of it.
            foreach (var (by, there, landed) in new[] { (1, true, true), (0, true, false), (1, false, false) })
            {
                var horde = Horde();
                horde.InTheWay = there;
                int id = horde.Spawn(0, new Vector3(0f, 0f, 1f));
                Vector3 at = Vector3.positiveInfinity;
                horde.Crashed += (where, wide, hurts, who) => at = where;
                horde.Attacker = by;
                horde.Throw(id, Vector3.forward * cfg.bootWay.x + Vector3.up * cfg.bootWay.y, cfg.bootHurts, 3f, cfg.bootGravity);
                horde.Attacker = 0;
                // Halfway along, well before it would come down.
                var me = new PlayerTarget { radius = 0.4f, height = 1.8f, position = Vector3.forward * 5f };
                for (int i = 0; i < 100; i++) horde.Tick(0.02f, me);
                Assert.AreEqual(landed, Mathf.Abs(at.z - 5f) < 1.6f, $"thrown by {by}, there {there}, landed at {at}");
            }
        }

        [Test]
        public void TheWallsStartAgainEachNight()
        {
            var sim = Started(PartyGame.LastCamp, 2);
            Run(sim, 30f);
            Assert.Greater(sim.Gone, 29f);
            sim.Dawn();
            Run(sim, cfg.restSeconds + 0.5f);
            Assert.AreEqual((PartyPhase.Playing, 2), (sim.Phase, sim.Night));
            Assert.Less(sim.Gone, 1f);
        }

        [Test]
        public void ANightNobodyWasPaidForStillHasItsRest()
        {
            var sim = Started(PartyGame.LastCamp, 2);
            sim.Dawn(12);
            Run(sim, cfg.badRest - 0.5f);
            Assert.AreEqual(PartyPhase.Rest, sim.Phase, "Nobody was dealt anything, which isn't the same as everybody having chosen");
        }

        [Test]
        public void NobodysGivenABargainTheyDidntAskFor()
        {
            for (int go = 0; go < 12; go++)
            {
                var sim = Started(PartyGame.LastCamp, 4);
                for (int n = 0; n <= go % 3; n++)
                {
                    sim.Dawn();
                    Run(sim, cfg.restSeconds + 0.5f);
                    foreach (var s in sim.Seats) Assert.IsFalse(s.half, "Half their health, for nothing they did");
                    Assert.IsFalse(sim.NoFire);
                }
            }
        }

        [Test]
        public void HoldingPipLongEnoughWins()
        {
            var sim = Started(PartyGame.HotPip);
            Assert.IsFalse(sim.Grab(1, sim.PipAt + Vector3.right * 40f), "Not from over there");
            Assert.IsTrue(sim.Grab(1, sim.PipAt));
            Assert.IsFalse(sim.Armed(1), "He isn't in the gun yet");
            Run(sim, cfg.jamSeconds + 0.1f);
            Assert.IsTrue(sim.Armed(1));
            Assert.IsFalse(sim.Armed(0));
            Run(sim, 10f);
            Assert.AreEqual(10f, sim.Seat(1).held, 0.5f);
            Run(sim, cfg.holdToWin);   // it'd cost them, but that's between them and their health
            Assert.AreEqual(PartyPhase.Over, sim.Phase);
            Assert.AreEqual(1, sim.Winner);
            Assert.AreEqual(1, sim.Seat(1).wins);
        }

        [Test]
        public void PipBurnsWhoeverHangsOnToHimAndWontGoStraightBack()
        {
            var sim = Started(PartyGame.HotPip);
            sim.Grab(0, sim.PipAt);
            Run(sim, cfg.jamSeconds + cfg.pipHotAfter * 0.9f);
            Assert.AreEqual(0f, sim.Burns);
            Run(sim, cfg.pipHotAfter * 0.2f);
            Assert.IsTrue(Heard(news, PartyWord.Hot));
            float burns = sim.Burns, cost = 0f, lasted = 0f;
            Assert.Greater(burns, 0f);
            while (cost < 100f && lasted < 60f) { Run(sim, Step * 0.5f); cost += sim.Burns * Step; lasted += Step; }
            Assert.That(lasted, Is.InRange(3f, 12f), "Long enough to be greedy, and no longer");
            sim.Drop(1);
            Assert.AreEqual(0, sim.Holder, "He isn't theirs to throw");
            sim.Drop(0);
            Assert.AreEqual(-1, sim.Holder);
            Run(sim, cfg.tossSafe + 0.1f);
            Assert.IsFalse(sim.Grab(0, sim.PipAt));
            Assert.IsTrue(sim.Grab(2, sim.PipAt));
            Assert.Less(sim.Heat, 1f);
        }

        [Test]
        public void KillingTheHolderSetsPipLooseWithEverythingHesGrown()
        {
            var sim = Started(PartyGame.HotPip);
            sim.Grab(0, sim.PipAt);
            Run(sim, cfg.jamSeconds + 0.1f);
            bool turned = false;
            for (int i = 0; i < 30; i++) { sim.Fed(1 << 0, 0); turned |= sim.PipBuild.pattern != ""; }
            int grown = sim.PipBuild.fitted.Count;
            Assert.Greater(grown, 0);
            Assert.IsTrue(turned, "He should have been another gun by now");
            foreach (var f in sim.PipBuild.fitted) Assert.IsNotNull(game.campaign.Graft(f.graftId).mutation, "Only Pip's own parts");
            sim.Fell(0, 2, new Vector3(3f, 0f, 4f));
            Assert.AreEqual(-1, sim.Holder);
            Assert.AreEqual(1, sim.Seat(2).kills);
            Assert.IsFalse(sim.Grab(2, sim.PipAt), "He's still in the air");
            Run(sim, cfg.tossSafe + 0.1f);
            Assert.IsTrue(sim.Grab(2, sim.PipAt));
            Assert.AreEqual(grown, sim.PipBuild.fitted.Count);
            Run(sim, cfg.pipBack);
            Assert.IsTrue(sim.Seat(0).alive);
        }

        [Test]
        public void PipKeepsAwayFromPeopleAndInsideTheArena()
        {
            var sim = Started(PartyGame.HotPip, 2);
            float nearest = 100f;
            for (int i = 0; i < 1200; i++)
            {
                // Somebody walks at him the whole time, a little slower than he hops.
                Vector3 me = at.TryGetValue(0, out var p) ? p : new Vector3(8f, 0f, 0f), to = sim.PipAt - me;
                to.y = 0f;
                at[0] = me + Vector3.ClampMagnitude(to, 3f * Step);
                at[1] = new Vector3(0f, 0f, 200f);
                Run(sim, Step * 0.5f);
                Assert.Less(new Vector2(sim.PipAt.x, sim.PipAt.z).magnitude, cfg.radius);
                nearest = Mathf.Min(nearest, to.magnitude);
            }
            Assert.Less(nearest, cfg.grabReach, "He has to be catchable");
        }

        [Test]
        public void ARippedPartComesOffOneAndGoesOnTheOther()
        {
            var sim = Started(PartyGame.OrganGrinder);
            for (int i = 0; i < 40; i++) sim.Fed(1 << 1, i % game.families.Count);
            int had = sim.Seat(1).Parts;
            Assert.Greater(had, 2);
            Assert.IsFalse(sim.Rip(0, 1), "Not while they're standing");
            sim.Fell(1, 0, Vector3.zero);
            Assert.IsTrue(sim.Rip(0, 1));
            Assert.AreEqual(had - 1, sim.Seat(1).Parts);
            Assert.AreEqual(1, sim.Seat(0).Parts);
            Assert.IsFalse(sim.Rip(0, 1), "One at a time");
            Run(sim, cfg.ripSeconds);
            Assert.IsTrue(sim.Rip(0, 1));
        }

        [Test]
        public void ThereHasToBeSomethingWorthRipping()
        {
            var sim = Started(PartyGame.OrganGrinder, 2);
            string flank = "bomb_sacs", other = "razor_wings";
            Assert.AreEqual(game.campaign.Graft(flank).mount, game.campaign.Graft(other).mount);
            sim.Seat(0).build.Set(game.campaign.Graft(flank).mount, flank, 1);
            sim.Seat(1).build.Set(game.campaign.Graft(other).mount, other, 1);
            sim.Fell(1, 0, Vector3.zero);
            Assert.AreEqual(-1, sim.Fancy(sim.Seat(0), sim.Seat(1)));
            Assert.IsFalse(sim.Rip(0, 1));
            Assert.AreEqual(1, sim.Seat(1).Parts, "It isn't thrown away");
            sim.Seat(1).build.Set(game.campaign.Graft(other).mount, other, 2);
            Assert.IsTrue(sim.Rip(0, 1), "A better one is worth having");
            Assert.AreEqual(other, sim.Seat(0).build.fitted[0].graftId);
        }

        [Test]
        public void DeadLevelIsNobodysWin()
        {
            var sim = Started(PartyGame.HotPip, 2);
            Run(sim, cfg.pipMatch + 1f);
            Assert.AreEqual((PartyPhase.Over, -1), (sim.Phase, sim.Winner));
            sim = Started(PartyGame.OrganGrinder, 3);
            sim.Fell(0, -1, Vector3.zero);
            sim.Fell(1, 2, Vector3.zero);
            Run(sim, cfg.organMatch + 1f);
            Assert.AreEqual(2, sim.Winner, "They killed somebody, and nobody killed them");
        }

        [Test]
        public void ADeathThatsHeardOfLateDoesntCountAgainstTheNextLife()
        {
            var sim = Started(PartyGame.OrganGrinder, 2);
            int life = sim.Seat(1).life;
            sim.Fell(1, 0, Vector3.zero, life);
            Assert.IsFalse(sim.Seat(1).alive);
            Run(sim, cfg.organBack + 0.1f);
            sim.Fell(1, 0, Vector3.zero, life);
            Assert.IsTrue(sim.Seat(1).alive);

            // Just as the sun comes up.
            sim = Started(PartyGame.LastCamp, 2);
            sim.Dawn();
            sim.Fell(1, -1, Vector3.zero, sim.Seat(1).life);
            Assert.IsTrue(sim.Seat(1).alive);
        }

        [Test]
        public void WhatAFriendTurnsDoesntTurnOnThem()
        {
            var horde = Horde();
            int id = horde.Spawn(0, new Vector3(0f, 0f, 10f)), theirs = horde.SpawnRival(1, 0, new Vector3(0f, 0f, 11.5f), cfg.bodyRadius), other = horde.SpawnRival(2, 0, new Vector3(0f, 0f, 16f), cfg.bodyRadius);
            horde.Attacker = 1;
            horde.Charm(id, 6f, 5f, false);
            horde.Attacker = 0;
            var me = new PlayerTarget { radius = 0.4f, height = 1.8f, position = Vector3.back * 40f };
            for (int i = 0; i < 250; i++) horde.Tick(0.02f, me);
            Assert.IsTrue(horde.RivalHits.ContainsKey((1, 2)), "It goes for somebody else");
            Assert.IsTrue(horde.IsAlive(theirs) && horde.IsAlive(other));
        }

        [Test]
        public void AMonsterHasToLiveToWinAndPaysIfItDoesnt()
        {
            var sim = Started(PartyGame.OrganGrinder);
            for (int i = 0; i < 400 && sim.Seat(2).Parts < cfg.monsterParts; i++) sim.Fed(1 << 2, i % game.families.Count);
            Assert.AreEqual(cfg.monsterParts, sim.Seat(2).Parts);
            Run(sim, 1f);
            Assert.IsTrue(Heard(news, PartyWord.Monster));
            sim.Fell(2, 0, Vector3.zero);
            Assert.AreEqual(cfg.monsterParts - 1, sim.Seat(2).Parts);
            Assert.AreEqual(1, sim.Seat(0).Parts);
            Run(sim, cfg.organBack + cfg.monsterSeconds);
            Assert.AreEqual(PartyPhase.Playing, sim.Phase);
            for (int i = 0; i < 60 && sim.Seat(2).Parts < cfg.monsterParts; i++) sim.Fed(1 << 2, i % game.families.Count);
            Run(sim, cfg.monsterSeconds + 0.5f);
            Assert.AreEqual(PartyPhase.Over, sim.Phase);
            Assert.AreEqual(2, sim.Winner);
        }

        [Test]
        public void EachDawnThereAreThreeDifferentThingsToTake()
        {
            var sim = Started(PartyGame.LastCamp, 2);
            for (int night = 1; night <= 12; night++)
            {
                Assert.AreEqual(night, sim.Night);
                sim.Dawn();
                Assert.AreEqual(PartyPhase.Rest, sim.Phase);
                foreach (var s in sim.Seats)
                {
                    Assert.IsTrue(s.dealt);
                    Assert.AreEqual(3, s.cards.Select(c => (c.gun, c.which)).Distinct().Count(), $"Night {night}");
                    int was = s.worn;
                    sim.Choose(s.slot, night % 3);
                    Assert.Greater(s.worn, was);
                }
                Run(sim, 3f);   // everybody's chosen, so it doesn't wait
                Assert.AreEqual(PartyPhase.Playing, sim.Phase);
            }
            Assert.Greater(sim.Seat(0).Parts, 4);
        }

        [Test]
        public void TheCampIsOverWhenNobodysLeft()
        {
            var sim = Started(PartyGame.LastCamp, 2);
            sim.Dawn();
            Run(sim, cfg.restSeconds + 0.1f);
            Assert.AreEqual(2, sim.Night);
            sim.Fell(0, -1, Vector3.zero);
            Run(sim, 20f);
            Assert.IsFalse(sim.Seat(0).alive, "Not before dawn");
            Assert.AreEqual(PartyPhase.Playing, sim.Phase);
            sim.Fell(1, -1, Vector3.zero);
            Assert.AreEqual(PartyPhase.Over, sim.Phase);
            Assert.AreEqual(1, sim.Night, "The ones they lived through");
        }

        [Test]
        public void TheOthersSeeWhatTheHostSees()
        {
            foreach (PartyGame kind in System.Enum.GetValues(typeof(PartyGame)))
            {
                var host = Started(kind);
                host.Grab(1, host.PipAt);
                Run(host, 2f);
                for (int i = 0; i < 40; i++) host.Fed(1 << 1 | 1, i % game.families.Count);
                host.Dawn();
                host.Choose(2, 1);
                host.Fell(2, 1, Vector3.one);
                var p = new Packer();
                host.Write(p.Start(7));
                var guest = new PartySim(cfg, game.campaign, null, Vector3.zero, PartyGame.HotPip);
                var u = new Unpacker().Open(p.Message);
                u.Byte();
                guest.Read(u);
                Assert.AreEqual(0, u.Left);
                Assert.AreEqual((host.Game, host.Phase, host.Night, host.Holder), (guest.Game, guest.Phase, guest.Night, guest.Holder));
                Assert.IsTrue(host.PipBuild.SameAs(guest.PipBuild));
                Assert.AreEqual(host.Seats.Count, guest.Seats.Count);
                foreach (var s in host.Seats)
                {
                    var g = guest.Seat(s.slot);
                    Assert.AreEqual((s.alive, s.life, s.fed, s.kills, s.toward, s.chose, s.dealt), (g.alive, g.life, g.fed, g.kills, g.toward, g.chose, g.dealt));
                    Assert.IsTrue(s.build.SameAs(g.build));
                }
                Assert.Less(p.Message.Count, 900, "One message, not split up");

                // One that was overtaken on the way isn't gone back to.
                var late = p.Message.ToArray();
                host.Go(2);
                host.Write(p.Start(7));
                u.Open(p.Message).Byte();
                guest.Read(u);
                Assert.IsNull(guest.Seat(2));
                u.Open(new System.ArraySegment<byte>(late)).Byte();
                guest.Read(u);
                Assert.IsNull(guest.Seat(2));
            }
        }

        HordeSim Horde() => new(game.horde, game.families, 100f, 3) { Threat = game.campaign.threat };

        [Test]
        public void GunsAndPoisonHurtOtherPlayersWithoutKillingWhatStandsForThem()
        {
            var horde = Horde();
            int id = horde.SpawnRival(2, 0, new Vector3(0f, 0f, 6f), cfg.bodyRadius);
            Assert.AreEqual(cfg.bodyRadius, horde.Radius(id), 0.001f);
            var bullets = new BulletSim(32, 100f);
            bullets.Fire(new Vector3(0f, 0.8f, 0f), Vector3.forward * 40f, 25f, 0.1f, 2f);
            var me = new PlayerTarget { radius = 0.4f, height = 1.8f };
            for (int i = 0; i < 20; i++) { horde.Tick(0.02f, me); bullets.Tick(0.02f, horde); }
            Assert.AreEqual(25f, horde.RivalHits[(0, 2)], 0.01f);
            horde.Poison(id, 10f, 2f);
            for (int i = 0; i < 50; i++) horde.Tick(0.02f, me);
            Assert.Greater(horde.RivalHits[(0, 2)], 30f);
            Assert.IsTrue(horde.IsAlive(id));
            horde.RivalHits.Clear();
            horde.Damage(id, 40f, byPlayer: false);
            Assert.IsEmpty(horde.RivalHits, "Creatures hurt people on their own machines");
            horde.DropRival(id);
            Assert.IsFalse(horde.IsAlive(id));
        }

        [Test]
        public void AGuestCanHurtTheHostAndAHostKnowsWhoseBlastItWas()
        {
            var guest = Horde();
            guest.MySlot = 3;
            int host = guest.SpawnRival(0, 0, Vector3.forward * 3f, cfg.bodyRadius);
            guest.Damage(host, 10f, byPlayer: true);
            Assert.AreEqual(10f, guest.RivalHits[(3, 0)]);

            var hosts = Horde();
            int one = hosts.SpawnRival(1, 0, Vector3.forward * 3f, cfg.bodyRadius), two = hosts.SpawnRival(2, 0, Vector3.forward * 3f, cfg.bodyRadius);
            hosts.Tick(0.02f, new PlayerTarget { radius = 0.4f, height = 1.8f, position = Vector3.back * 30f });
            hosts.Attacker = 1;
            hosts.Blast(Vector3.forward * 3f, 4f, 12f, null);
            hosts.Attacker = 0;
            Assert.IsFalse(hosts.RivalHits.ContainsKey((1, 1)), "Nobody blows themselves up");
            Assert.AreEqual(12f, hosts.RivalHits[(1, 2)], 0.01f);
            Assert.IsTrue(hosts.IsAlive(one) && hosts.IsAlive(two));
        }

        [Test]
        public void BeingShotCountsWithTheBitesAndDodgingItWorks()
        {
            var run = new RunSim(game, null, 4, null, territories: false) { Waves = false };
            run.UseCampaignRules(false, game.campaign.threat);
            float whole = run.Health.Current;
            run.Strike(Vector3.forward * 5f, 20f);
            run.Tick(0.02f, Vector3.zero, Vector3.up, null, null);
            Assert.AreEqual(whole - 20f, run.Health.Current, 0.01f);
            run.PlayerEvading = () => true;
            run.Strike(Vector3.forward * 5f, 20f);
            run.Tick(0.02f, Vector3.zero, Vector3.up, null, null);
            Assert.AreEqual(whole - 20f, run.Health.Current, 0.01f);
        }

        [Test]
        public void ANightsWorthOfCreaturesComesAndThenItsDawn()
        {
            var sim = Started(PartyGame.LastCamp, 1);
            var horde = Horde();
            horde.Territory = game.territory;
            var herd = new PartyHerd(cfg, horde, sim, game.families, Vector3.zero);
            var near = new List<Vector3> { Vector3.zero };
            int killed = 0;
            for (float t = 0f; t < cfg.nightArrives + 20f && sim.Phase == PartyPhase.Playing; t += Step)
            {
                herd.Tick(Step, near);
                for (int k = horde.Count - 1; k >= 0; k--) { horde.Kill(horde.Live[k], true); killed++; }
            }
            Assert.AreEqual(PartyPhase.Rest, sim.Phase);
            Assert.AreEqual(Mathf.RoundToInt(cfg.firstNight), killed);

            // Left alone, the night still ends.
            Run(sim, cfg.restSeconds + 0.1f);
            for (float t = 0f; t < cfg.nightArrives + cfg.nightLasts + 30f && sim.Phase == PartyPhase.Playing; t += Step) herd.Tick(Step, near);
            Assert.AreEqual(PartyPhase.Rest, sim.Phase);
            Assert.AreEqual(0, herd.About);
        }

        [Test]
        public void EveryThirdNightSomethingBigComes()
        {
            var sim = Started(PartyGame.LastCamp, 1);
            var horde = Horde();
            horde.Territory = game.territory;
            var herd = new PartyHerd(cfg, horde, sim, game.families, Vector3.zero);
            for (int night = 1; night < cfg.bigEvery; night++) { sim.Dawn(); Run(sim, cfg.restSeconds + 0.1f); }
            Assert.AreEqual(cfg.bigEvery, sim.Night);
            bool big = false;
            for (float t = 0f; t < 20f; t += Step)
            {
                herd.Tick(Step, new List<Vector3> { Vector3.zero });
                for (int k = 0; k < horde.Count; k++) big |= horde.Elder[horde.Live[k]] >= 0;
            }
            Assert.IsTrue(big);
        }

        [Test]
        public void AFriendAndARobotCanBothGetIn()
        {
            var coop = ScriptableObject.CreateInstance<CoopConfig>();
            var net = MemoryLink.Host(0.05f);
            var mixed = new MixedLink(net, MemoryLink.Host(0.02f));
            PlayerLook Look(string name) => new() { name = name, hero = "scavenger", opening = OpeningStep.Start };
            var host = new CoopSession(mixed, coop, Look("Host"), "1") { Greeting = () => new Welcome { world = new WorldRecord { worldId = "party" }, party = PartyGame.OrganGrinder } };
            var friend = new CoopSession(net.Guest(), coop, Look("Friend"), "1");
            var robot = new CoopSession(mixed.Robot(), coop, Look("Robot"), "1");
            PartyGame? told = null;
            friend.Welcomed += w => told = w.party;
            double now = 100.0;
            for (int i = 0; i < 60; i++)
            {
                now += 1.0 / 60.0;
                host.Tick(now); friend.Tick(now); robot.Tick(now);
            }
            Assert.IsTrue(friend.In && robot.In);
            Assert.AreEqual(PartyGame.OrganGrinder, told);
            Assert.AreEqual(2, host.Others.Count);
            Assert.AreEqual(2, friend.Others.Count);
            Assert.AreEqual("Robot", friend.Others.First(o => o.Slot == robot.Me).Look.name);

            // What one asks for gets to the host, and only as them.
            PartyTalk.Want got = default;
            int from = -1;
            host.HerdHeard += (p, word, u) => { if (word == HerdWord.PartyWants) (from, got) = (p.Slot, PartyTalk.ReadWant(u)); };
            PartyTalk.Write(robot.Word(HerdWord.PartyWants), new PartyTalk.Want { what = PartyWant.Hit, whom = 0, damage = 12.5f, v = new Vector3(1f, 2f, 3f) });
            robot.Post(robot.Player(0), sure: true);
            for (int i = 0; i < 12; i++) { now += 1.0 / 60.0; robot.Tick(now); host.Tick(now); }
            Assert.AreEqual(robot.Me, from);
            Assert.AreEqual((PartyWant.Hit, 0, 12.5f, new Vector3(1f, 2f, 3f)), (got.what, got.whom, got.damage, got.v));
            robot.Dispose();
            for (int i = 0; i < 30; i++) { now += 1.0 / 60.0; host.Tick(now); friend.Tick(now); }
            Assert.AreEqual(1, host.Others.Count);
            host.Dispose(); friend.Dispose();
            Object.DestroyImmediate(coop);
        }
    }
}
