using System.IO;
using System.Linq;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>How strong a campaign character gets, and what it takes: after the first playtest, when it took ten minutes.</summary>
    public class PowerTests
    {
        const float Dt = 1f / 60f;
        GameConfig config;
        CampaignConfig cfg;
        string root;

        [SetUp]
        public void SetUp()
        {
            config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            cfg = config.campaign;
            root = Path.Combine(Path.GetTempPath(), "roguelike_power_" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(root)) Directory.Delete(root, true); }

        RunSim Run(bool campaign, bool dens = false)
        {
            var run = new RunSim(config, territories: dens) { Waves = false };
            if (campaign) run.UseCampaignRules(false, cfg.threat);
            return run;
        }

        CampaignSession Open(System.Action<CharacterRecord> had = null)
        {
            var store = new SaveStore(root);
            if (had != null)
            {
                var c = new CharacterRecord { characterId = "me", opening = OpeningStep.Joined };
                had(c);
                store.Save(c);
            }
            return CampaignSession.LoadOrCreate(store, cfg);
        }

        int Family(string species) => config.families.FindIndex(f => f.speciesId == species);

        [Test]
        public void OrdinaryOnesStopTeachingAndTheRestTakesDoing()
        {
            var session = Open(_ => { });
            var run = Run(campaign: true);
            session.Bind(run.Horde, run.Eating, config.families);
            int frog = Family("frog");
            for (int i = 0; i < 200; i++)
            {
                run.Horde.Kill(run.Horde.Spawn(frog, new Vector3(5f, 0f, 5f)), byPlayer: true);
                run.Eating.Eat(frog);
            }
            Assert.AreEqual(cfg.researchOrdinaryUntil, session.Character.Research("frog"));
            Assert.IsTrue(session.KnowsOrdinary("frog"));

            // The trial's the second rank, and the elder's the third.
            Assert.IsTrue(session.PassTrial("frog", "Skeet"));
            Assert.AreEqual(2, Surgery.RankFor(session.Character.Research("frog"), cfg.researchForRank));
            run.Horde.Territory = config.territory;
            int elder = config.territory.elders.FindIndex(e => e.family == config.families[frog]);
            run.Horde.Kill(run.Horde.SpawnElder(elder, frog, new Vector3(9f, 0f, 9f)), byPlayer: true);
            Assert.AreEqual(3, Surgery.RankFor(session.Character.Research("frog"), cfg.researchForRank));
            int now = session.Character.Research("frog");
            run.Horde.Kill(run.Horde.SpawnElder(elder, frog, new Vector3(9f, 0f, 9f)), byPlayer: true);
            Assert.AreEqual(now, session.Character.Research("frog"), "Only the first elder teaches anything.");
        }

        [Test]
        public void AnOldSaveKeepsWhatItsWearingAndCanStillOperate()
        {
            var session = Open(c =>
            {
                c.AddResearch("frog", 278);
                c.AddResearch("crab", 32);
                c.build.frame = "scout";
                c.build.Set("mouth", "frog_tongue", 3);
                c.build.Set("skin", "crab_skin", 2);
            });
            Assert.IsTrue(Surgery.FrameOwned(session.Character, cfg.Frame("scout")), "The frame they're wearing's theirs.");
            var change = session.Character.build.Clone();
            change.Set("legs", "frog_tendons", 1);
            Assert.AreEqual(SurgeryResult.Ok, session.CommitBuild(change, session.Character.buildRevision));
            Assert.AreEqual(2, session.Character.build.Get("skin").rank);
        }

        [Test]
        public void SomebodyOverloadedCanTakeThingsOffOneAtATime()
        {
            var session = Open(c =>
            {
                foreach (var s in new[] { "crab", "jellyfish", "shock_jellyfish", "frog", "bomb", "cactus_hopper", "pufferbeast", "armoured_snail", "acid_beetle", "mushroom_crawler" }) c.AddResearch(s, 500);
                c.build.Set("skin", "crab_skin", 3);
                c.build.Set("legs", "bomb_legs", 3);
                c.build.Set("back", "snail_back", 3);
            });
            Assert.Greater(Surgery.Load(session.Character.build, cfg, body: true), Surgery.Room(session.Character, "", cfg, body: true));
            var more = session.Character.build.Clone();
            more.Set("organs", "beetle_stomach", 1);
            Assert.AreEqual(SurgeryResult.OverStability, session.CommitBuild(more, session.Character.buildRevision));
            var less = session.Character.build.Clone();
            less.Set("back", null, 0);
            Assert.AreEqual(SurgeryResult.Ok, session.CommitBuild(less, session.Character.buildRevision));
        }

        [Test]
        public void TheTongueOnlySwallowsWhatsSmallOrHurtEnough()
        {
            Assert.IsTrue(Tries(campaign: true, 3, cfgTongue.campaignSwallows[2]));
            Assert.IsFalse(Tries(campaign: true, 3, cfgTongue.campaignSwallows[2] + 1f));
            Assert.IsFalse(Tries(campaign: true, 1, cfgTongue.campaignSwallows[0] + 1f));
            Assert.IsTrue(Tries(campaign: false, 1, 5000f), "Survival's still eats anything.");
        }

        TongueMutationConfig cfgTongue => config.tongue;

        bool Tries(bool campaign, int level, float health)
        {
            var run = Run(campaign);
            run.Mutations.SetLevel(run.Mutations.IndexOf(config.tongue), level);
            int crab = run.Horde.Spawn(Family("crab"), new Vector3(0f, 0f, 6f));
            run.Horde.Health[crab] = run.Horde.SpawnHealth[crab] = health;
            for (float t = 0f; t < 6f; t += Dt)
            {
                run.Health.Heal(500f);
                run.Tick(Dt, Vector3.zero, Vector3.up, null);
                if (run.Horde.Count == 0) return true;
            }
            return false;
        }

        [Test]
        public void BombSacsDontGoOffAnyFasterForAFasterGun()
        {
            int Blasts(bool campaign)
            {
                var run = Run(campaign);
                int bangs = 0;
                run.Horde.Exploded += (at, radius) => bangs++;
                int level = 1;
                for (int i = 0; i < 600; i++) { run.Bombs.Tick(Dt, level); run.Bombs.OnHit(Vector3.zero, level); }
                return bangs;
            }
            Assert.LessOrEqual(Blasts(campaign: true), 10f / config.bombSacs.campaignGap + config.bombSacs.campaignSaves + 1f);
            Assert.GreaterOrEqual(Blasts(campaign: false), 600);
        }

        [Test]
        public void NothingCanBeHeldStunnedForGood()
        {
            var run = Run(campaign: true);
            int crab = run.Horde.Spawn(Family("crab"), new Vector3(0f, 0f, 9f));
            float stunned = 0f, all = 20f;
            for (float t = 0f; t < all; t += Dt)
            {
                run.Horde.Stun(crab, 1f);
                if (run.Horde.StunLeft[crab] > 0f) stunned += Dt;
                run.Health.Heal(500f);
                run.Tick(Dt, Vector3.zero, Vector3.up, null);
            }
            Assert.Less(stunned / all, 0.35f);
            Assert.Greater(stunned, 1f);
        }

        [Test]
        public void ADenStaysEmptyAWhileAndTheNewOnesAreNoTougher()
        {
            var run = Run(campaign: true, dens: true);
            var dens = run.Territory;
            dens.FixedDens.Add(new StarterDen { family = config.families[Family("crab")], position = new Vector3(30f, 0f, 30f), radius = 4f, residents = 5 });
            dens.Tick(Dt, Vector3.zero, 1f);
            var den = dens.Dens[0];
            int first = den.ids[0];
            float health = run.Horde.SpawnHealth[first];
            run.Horde.Kill(first, byPlayer: true);
            Vector3 near = den.center + Vector3.right * (cfg.threat.refillAway - 5f), far = den.center + Vector3.right * (cfg.threat.refillAway + 5f);
            for (float t = 0f; t < cfg.threat.refillSeconds + 60f; t += 1f) dens.Tick(1f, near, 1f);
            Assert.IsFalse(run.Horde.IsAlive(den.ids[0]) && run.Horde.Generation[den.ids[0]] == den.generations[0], "Not while somebody's about.");
            dens.Tick(1f, far, 1f);
            Assert.IsTrue(run.Horde.IsAlive(den.ids[0]));
            Assert.AreEqual(health, run.Horde.SpawnHealth[den.ids[0]], health * 0.15f);
        }

        [Test]
        public void FearGoesByWhatsWornAndFillsTheDens()
        {
            var b = new BuildRecord();
            Assert.AreEqual(0, Surgery.Worn(b, cfg));
            Assert.AreEqual(0, cfg.threat.FearOf(0));
            b.Set("mouth", "frog_tongue", 3);
            b.Set("flank", "bomb_sacs", 2);
            b.pattern = cfg.patterns[1].id;
            Assert.AreEqual(6, Surgery.Worn(b, cfg));
            Assert.Greater(cfg.threat.FearOf(6), 0);
            for (int i = 1; i < cfg.threat.fears.Count; i++)
            {
                Assert.Greater(cfg.threat.fears[i].ranks, cfg.threat.fears[i - 1].ranks);
                Assert.IsNotEmpty(cfg.threat.fears[i].title);
                Assert.IsNotEmpty(cfg.threat.fears[i].line);
            }

            var run = Run(campaign: true, dens: true);
            run.Territory.FixedDens.Add(new StarterDen { family = config.families[0], position = new Vector3(30f, 0f, 30f), radius = 4f, residents = 6 });
            run.Territory.Tick(Dt, Vector3.zero, 1f);
            var den = run.Territory.Dens[0];
            int Living() => Enumerable.Range(0, den.ids.Length).Count(i => den.ids[i] >= 0 && run.Horde.IsAlive(den.ids[i]) && run.Horde.Generation[den.ids[i]] == den.generations[i]);
            int calm = Living();
            run.Territory.Packs = cfg.threat.MostPacks;
            run.Territory.Tick(Dt, den.center + Vector3.right * 200f, 1f);
            Assert.GreaterOrEqual(Living(), den.ids.Length - 1);
            Assert.Greater(Living(), calm);
        }

        [Test]
        public void WhateversSentForThemComes()
        {
            // Stone mimics too, which would sooner sit there and be a rock.
            foreach (var species in config.families.Where(f => f.moveSpeed > 0f || f.ambushRange > 0f))
            {
                var run = Run(campaign: true, dens: false);
                run.Horde.Territory = config.territory;
                int id = run.Horde.SpawnResident(config.families.IndexOf(species), new Vector3(0f, 0f, 45f), new Vector3(0f, 0f, 45f), 8f);
                run.Horde.Rouse(id);
                var me = new PlayerTarget { radius = 0.4f, height = 1.8f };
                for (float t = 0f; t < 8f; t += Dt) run.Horde.Tick(Dt, me);
                Assert.Less(run.Horde.Position[id].magnitude, 38f, species.displayName);
            }
        }

        (HordeSim horde, int id) Elder(EnemyFamilyConfig species, ThreatConfig threat)
        {
            var horde = new HordeSim(config.horde, config.families, 300f, 3) { Territory = config.territory, Threat = threat };
            int id = horde.SpawnElder(config.territory.elders.FindIndex(e => e.family == species), config.families.IndexOf(species), Vector3.zero);
            horde.Rouse(id);
            return (horde, id);
        }

        [Test]
        public void NoElderCanBeShotFromOverThereForNothing()
        {
            foreach (var def in config.territory.elders)
            {
                Assert.IsTrue(cfg.threat.elderMoves.Exists(m => m.family == def.family), def.displayName + " has nothing to do about it");
                var (horde, id) = Elder(def.family, cfg.threat);
                int sent = 0;
                horde.Spat += s => { sent++; Assert.IsTrue(s.burst > 0f ? s.seconds > 0.3f : s.velocity.magnitude > 5f); };
                // Backing off all the while, as anybody would.
                var me = new PlayerTarget { radius = 0.4f, height = 1.8f, position = Vector3.back * 14f };
                for (float t = 0f; t < 20f; t += Dt)
                {
                    Vector3 off = me.position - horde.Position[id];
                    off.y = 0f;
                    if (off.magnitude < 12f && me.position.magnitude < 100f) me.position += off.normalized * (5f * Dt);
                    horde.Tick(Dt, me);
                }
                Assert.Greater(sent, 1, def.displayName);
                Assert.IsFalse(horde.ElderLeaping(id) && horde.Position[id].y < -0.1f);
            }
        }

        [Test]
        public void ElderCallsForHelpOnceAndOnlyInTheCampaign()
        {
            foreach (var threat in new[] { cfg.threat, null })
            {
                var (horde, id) = Elder(config.families[0], threat);
                int calls = 0, sent = 0;
                horde.ElderCalled += (who, came) => { calls++; Assert.AreEqual(cfg.threat.elderCalls, came); };
                horde.Spat += s => sent++;
                var me = new PlayerTarget { radius = 0.4f, height = 1.8f, position = Vector3.back * 14f };
                for (float t = 0f; t < 6f; t += Dt) horde.Tick(Dt, me);
                Assert.AreEqual((0, 1), (calls, horde.Count));
                horde.Health[id] = horde.SpawnHealth[id] * 0.4f;
                for (float t = 0f; t < 6f; t += Dt) horde.Tick(Dt, me);
                Assert.AreEqual(threat != null ? (1, 1 + threat.elderCalls) : (0, 1), (calls, horde.Count));
                if (threat == null) Assert.AreEqual(0, sent, "Survival's elders are as they were");
            }
        }

        [Test]
        public void ALeapComesDownWhereItSaidItWould()
        {
            var frog = cfg.threat.elderMoves.Find(m => m.act == ElderAct.Leaps).family;
            var (horde, id) = Elder(frog, cfg.threat);
            HordeSim.Spit? ring = null;
            Vector3 stood = default;
            var me = new PlayerTarget { radius = 0.4f, height = 1.8f, position = Vector3.back * 22f };
            horde.Spat += s => (ring, stood) = (s, me.position);
            bool up = false, down = false;
            for (float t = 0f; t < 12f && !down; t += Dt)
            {
                // Out of reach until it's had enough of that, then stood there.
                Vector3 far = me.position - horde.Position[id];
                far.y = 0f;
                if (ring == null && far.magnitude < 12f) me.position += far.normalized * (9f * Dt);
                horde.Tick(Dt, me);
                if (horde.ElderLeaping(id))
                {
                    up = true;
                    horde.Stun(id, 2f);
                    Assert.LessOrEqual(horde.StunLeft[id], 0f, "Not in mid-air");
                    me.position = ring.Value.at + Vector3.right;   // they've run back under it
                    Assert.Less(horde.SlamWindup[id], 0f, "One thing at a time");
                }
                down = up && !horde.ElderLeaping(id);
            }
            Assert.IsTrue(down);
            Vector3 off = horde.Position[id] - ring.Value.at;
            off.y = 0f;
            Assert.Less(off.magnitude, 0.5f);
            // Where they were going, or on top of them.
            Assert.Less((ring.Value.at - stood).magnitude, 9f * 1.2f);
        }

        // Until it's in the middle of a move, with somebody who won't let it get close.
        static void Provoke(HordeSim horde, int id, ref PlayerTarget me, System.Func<bool> until)
        {
            for (float t = 0f; t < 20f && !until(); t += Dt)
            {
                Vector3 off = me.position - horde.Position[id];
                off.y = 0f;
                if (off.magnitude < 13f) me.position += off.normalized * (9f * Dt);
                horde.Tick(Dt, me);
            }
            Assert.IsTrue(until());
        }

        [Test]
        public void ItsTheElderLandingThatHurtsAndADeadOneDoesnt()
        {
            var move = cfg.threat.elderMoves.Find(m => m.act == ElderAct.Leaps);
            foreach (bool shot in new[] { false, true })
            {
                var (horde, id) = Elder(move.family, cfg.threat);
                HordeSim.Spit ring = default;
                horde.Spat += s => ring = s;
                var me = new PlayerTarget { radius = 0.4f, height = 1.8f, position = Vector3.back * 16f };
                Provoke(horde, id, ref me, () => horde.ElderLeaping(id));
                Assert.AreEqual(0f, ring.damage, "The ring's only a warning");
                me.position = ring.at;
                float hurt = 0f;
                if (shot) horde.Kill(id, byPlayer: true);
                for (float t = 0f; t < move.seconds + 0.2f; t += Dt) hurt += horde.Tick(Dt, me);
                Assert.AreEqual(shot ? 0f : move.damage, hurt, 0.01f);
            }
        }

        [Test]
        public void AStunnedElderStartsAgain()
        {
            var move = cfg.threat.elderMoves.Find(m => m.act == ElderAct.Throws);
            var (horde, id) = Elder(move.family, cfg.threat);
            int sent = 0;
            horde.Spat += s => sent++;
            var me = new PlayerTarget { radius = 0.4f, height = 1.8f, position = Vector3.back * 16f };
            Provoke(horde, id, ref me, () => horde.AttackLeft[id] is >= 0f and < 0.1f);
            horde.Stun(id, 1f);
            for (float t = 0f; t < 1f + move.windup; t += Dt) horde.Tick(Dt, me);
            Assert.AreEqual(0, sent, "Not the moment it can move again");
        }

        [Test]
        public void WhatAFlyingElderFiresComesDownToThem()
        {
            foreach (var move in cfg.threat.elderMoves.Where(m => m.act == ElderAct.Fires))
            foreach (float far in new[] { 9f, 14f, 22f, 28f })
            {
                var (horde, id) = Elder(move.family, cfg.threat);
                if (far > move.between.y || far < move.between.x + horde.Radius(id) + 1f) continue;
                float nearest = float.MaxValue;
                var me = new PlayerTarget { radius = 0.4f, height = 1.8f };
                bool fired = false;
                horde.Spat += s =>
                {
                    if (s.burst > 0f) return;
                    fired = true;
                    for (float t = 0f; t < s.seconds; t += 0.01f) nearest = Mathf.Min(nearest, Vector3.Distance(s.from + s.velocity * t, me.position + Vector3.up * 0.9f));
                };
                for (float t = 0f; t < 25f && !fired; t += Dt)
                {
                    // Always just so far off.
                    Vector3 off = me.position - horde.Position[id];
                    off.y = 0f;
                    me.position = horde.Position[id] + (off.sqrMagnitude > 0.1f ? off.normalized : Vector3.back) * far;
                    me.position.y = 0f;
                    horde.Tick(Dt, me);
                }
                if (fired) Assert.Less(nearest, 1f, $"{move.family.displayName} from {far} m");
            }
        }

        [Test]
        public void EldersDontLeapThroughWalls()
        {
            // Ground 80 by 80, with a wall across the middle too high to see over.
            const int n = 80;
            var heights = new float[n * n];
            var walkable = new bool[n * n];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++) (heights[z * n + x], walkable[z * n + x]) = (z == 40 && x < 78 ? 12f : 0f, z != 40 || x >= 78);
            var move = cfg.threat.elderMoves.Find(m => m.act == ElderAct.Leaps);
            var horde = new HordeSim(config.horde, config.families, 300f, 3) { Territory = config.territory, Threat = cfg.threat, Ground = new GroundMap(-40f, -40f, 1f, n, n, heights, walkable, 1f, new Vector3(0f, 0f, 20f)) };
            int id = horde.SpawnElder(config.territory.elders.FindIndex(e => e.family == move.family), config.families.IndexOf(move.family), new Vector3(0f, 0f, 9f));
            horde.Rouse(id);
            var me = new PlayerTarget { radius = 0.4f, height = 1.8f, position = new Vector3(0f, 0f, -9f) };
            for (float t = 0f; t < 6f; t += Dt)
            {
                horde.Tick(Dt, me);
                Assert.Greater(horde.Position[id].z, 0.5f, "Its own side");
            }
        }

        [Test]
        public void EveryElderIsTheSameAmountOfWork()
        {
            var run = Run(campaign: true, dens: true);
            run.Territory.Tick(Dt, Vector3.zero, 1f);
            Assert.Greater(run.Territory.ElderIds.Length, 6);
            foreach (int id in run.Territory.ElderIds)
            {
                Assert.AreEqual(cfg.threat.elderTakes, run.Horde.Health[id] / run.Horde.FamilyConfig(run.Horde.Family[id]).damageTakenMultiplier, 1f);
                Assert.AreEqual(1f, run.Horde.Health[id] / run.Horde.MaxHealth(id), 1e-3f, "Its bar starts full.");
            }
        }

        [Test]
        public void TheBigOnesAreAllInTheWayAhead()
        {
            var ids = cfg.goals.bosses.ConvertAll(b => b.id);
            CollectionAssert.AreEquivalent(new[] { cfg.toad.id, cfg.brassback.id, cfg.thief.id }, ids);
            Assert.AreEqual(cfg.toad.id, ids[^1], "She ends the chapter.");
            foreach (var b in cfg.goals.bosses)
                foreach (var words in new[] { b.line, b.unmetTitle, b.unmetLine, b.metLine, b.deadLine }) Assert.IsNotEmpty(words, b.id);
            foreach (var f in cfg.frames.Where(f => f.unlockResearch < 0)) Assert.IsNotEmpty(f.wonFrom, f.id + ": how do they get it?");
        }
    }
}
