using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The campaign before there's a gun: petting, and coming along behind.</summary>
    public class BeforeTests
    {
        const float Dt = 1f / 60f;
        GameConfig config;
        BeforeConfig cfg;

        [SetUp]
        public void SetUp()
        {
            config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            cfg = config.campaign.before;
        }

        static Vector3 Flat(Vector3 p) => new(p.x, 0f, p.z);

        [Test]
        public void ThereIsSomethingNiceToDoToEverything()
        {
            Assert.IsNotNull(cfg);
            var kinds = new HashSet<PetReaction>();
            foreach (var family in config.families)
            {
                var s = cfg.Find(family);
                Assert.IsNotNull(s, family.displayName);
                Assert.IsNotEmpty(s.verb, family.displayName);
                Assert.IsNotEmpty(s.note, family.displayName);
                Assert.IsFalse(s.sound.IsEmpty, family.displayName);
                Assert.IsTrue(kinds.Add(s.reaction), "Two of the same: " + s.reaction);
                Assert.IsNotNull(config.campaign.hunts.species.Find(h => h.species == family), "Not in the notebook: " + family.displayName);
            }
            Assert.IsTrue(cfg.heart.IsSet && cfg.flower.IsSet);
            Assert.Greater(cfg.toadletsAt.Count, 1);
            Assert.Greater(cfg.flowersAt.Count, 0);
        }

        [Test]
        public void EveryReactionStartsAndEndsAsItWas([Values] PetReaction kind)
        {
            var s = cfg.species.Find(x => x.reaction == kind);
            float seconds = s.seconds, most = 0f;
            var was = Petting.Pose(kind, 0f, 0f);
            Assert.AreEqual(default(PetPose), was);
            Assert.AreEqual(default(PetPose), Petting.Pose(kind, 1f, seconds));
            for (float t = 0f; t < seconds; t += Dt)
            {
                var p = Petting.Pose(kind, t / seconds, t);
                // Nothing jumps from one frame to the next. Shivers can, a little.
                Assert.Less(Mathf.Abs(p.lift - was.lift), 0.3f, $"lift at {t}");
                Assert.Less(Mathf.Abs(p.wide - was.wide), 0.12f, $"wide at {t}");
                Assert.Less(Mathf.Abs(p.tall - was.tall), 0.12f, $"tall at {t}");
                Assert.Less(Mathf.Abs(p.shut - was.shut), 0.3f, $"shut at {t}");
                foreach (float turned in new[] { Mathf.DeltaAngle(p.pitch, was.pitch), Mathf.DeltaAngle(p.twist, was.twist), Mathf.DeltaAngle(p.roll, was.roll) })
                    Assert.Less(Mathf.Abs(turned), 45f, $"turned at {t}");
                Assert.That(p.tall, Is.InRange(-0.6f, 0.8f));
                Assert.That(p.lift, Is.InRange(-0.3f, 2f));
                most = Mathf.Max(most, Mathf.Abs(p.lift) + Mathf.Abs(p.wide) + Mathf.Abs(p.tall) + p.shut + p.startle + p.windup + p.bite + Mathf.Abs(p.roll) / 45f);
                was = p;
            }
            Assert.Greater(most, 0.3f, "It didn't do anything");
        }

        [Test]
        public void ATrailRemembersWhereTheyWent()
        {
            var trail = new Trail(40f);
            for (int i = 0; i <= 200; i++) trail.Step(new Vector3(i * 0.1f, 0f, 0f));
            Assert.AreEqual(20f, trail.Length, 0.1f);
            Assert.AreEqual(12f, trail.At(12f).x, 0.05f);
            Assert.AreEqual(20f, trail.At(99f).x, 0.05f);
            Assert.AreEqual(7f, trail.Nearest(new Vector3(7f, 0f, 3f)), 0.3f);
            // Round a corner, and far enough to forget the start.
            for (int i = 1; i <= 800; i++) trail.Step(new Vector3(20f, 0f, i * 0.1f));
            Assert.AreEqual(100f, trail.Length, 0.5f);
            Assert.Greater(trail.Start, 20f);
            Assert.AreEqual(60f, trail.At(80f).z, 0.3f);
            // Through a door: it starts again there.
            Assert.IsTrue(trail.Step(new Vector3(500f, 0f, 500f)));
            Assert.AreEqual(500f, trail.At(trail.Length - 5f).x, 0.01f);
        }

        static IEnumerable<EnemyMovement> Ways() => new[] { EnemyMovement.Walk, EnemyMovement.Hop };

        [Test]
        public void TheyComeAlongInALine([ValueSource(nameof(Ways))] EnemyMovement way)
        {
            var gait = new Gait { hops = way == EnemyMovement.Hop, pace = cfg.pace, hop = cfg.hop, hopSeconds = 0.45f, hopHeight = 1f, hopRest = 0.3f };
            var trail = new Trail();
            Vector3 me = Vector3.zero;
            trail.Step(me);
            var all = new List<Tagalong>();
            for (int i = 0; i < 4; i++) all.Add(new Tagalong(new Vector3(3f - i, 0f, -4f - i), 0f));
            void Go(Vector3 velocity, float seconds)
            {
                for (float t = 0f; t < seconds; t += Dt)
                {
                    me += velocity * Dt;
                    trail.Step(me);
                    for (int i = 0; i < all.Count; i++)
                    {
                        Vector3 was = all[i].at;
                        all[i].Follow(trail, cfg.firstBehind + i * cfg.gap, gait, cfg.lostAt, Dt, Flat, me);
                        Assert.Less(Flat(all[i].at - was).magnitude, 15f * Dt + (gait.hops ? 0.1f : 0f), "It jumped");
                    }
                }
            }
            Go(new Vector3(9f, 0f, 0f), 8f);    // sprinting
            Go(new Vector3(0f, 0f, 6f), 6f);    // round a corner
            Go(Vector3.zero, 5f);
            for (int i = 0; i < all.Count; i++)
            {
                Assert.AreEqual(cfg.firstBehind + i * cfg.gap, (Flat(all[i].at) - me).magnitude, 1.1f, "Where number " + i + " stopped");
                // On the way they went, not across the corner.
                Assert.AreEqual(72f, all[i].at.x, 0.7f);
                // And looking at them.
                Assert.Less(Vector3.Angle(all[i].Facing, me - Flat(all[i].at)), 12f);
            }
        }

        [Test]
        public void WhoeverIsLeftBehindTurnsUpAgain()
        {
            var gait = new Gait { pace = cfg.pace, hop = cfg.hop, hopSeconds = 0.45f };
            var trail = new Trail();
            trail.Step(Vector3.zero);
            var one = new Tagalong(new Vector3(-3f, 0f, 0f), 0f);
            one.Follow(trail, 3f, gait, cfg.lostAt, Dt, Flat, Vector3.zero);
            var there = new Vector3(900f, 0f, 300f);
            Assert.IsTrue(trail.Step(there));
            // Not on top of them. Once they've gone a little way, behind them.
            for (float t = 0f; t < 1f; t += Dt) one.Follow(trail, 3f, gait, cfg.lostAt, Dt, Flat, there);
            Assert.Greater((one.at - there).magnitude, 1f);
            for (float t = 0f; t < 4f; t += Dt)
            {
                there += Vector3.right * (5f * Dt);
                trail.Step(there);
                one.Follow(trail, 3f, gait, cfg.lostAt, Dt, Flat, there);
            }
            Assert.That((one.at - there).magnitude, Is.InRange(1.5f, 6f));
        }

        [Test]
        public void SomebodyNewJoinsTheEndOfTheLineNotALoopFromBefore()
        {
            var gait = new Gait { pace = cfg.pace, hop = cfg.hop, hopSeconds = 0.45f };
            var trail = new Trail();
            // Round in a ring, past the creature, and back to it.
            var creature = new Vector3(10.6f, 0f, 0f);
            for (int i = 0; i <= 720; i++) trail.Step(new Vector3(Mathf.Cos(i * Mathf.Deg2Rad), 0f, Mathf.Sin(i * Mathf.Deg2Rad)) * (i < 360 ? 10.2f : 9f));
            Vector3 me = trail.At(trail.Length);
            var one = new Tagalong(creature, 0f);
            for (float t = 0f; t < 3f; t += Dt)
            {
                Vector3 was = one.at;
                one.Follow(trail, 3f, gait, cfg.lostAt, Dt, Flat, me);
                Assert.Less((one.at - was).magnitude, 0.3f, "It jumped");
                Assert.Less((one.at - me).magnitude, 7f, "It's gone off round the ring");
            }
        }

        [Test]
        public void EvenIfTheyveWalkedOnAlready()
        {
            // Past it, round a long loop, back beside it, and off again before it was finished with.
            var trail = new Trail();
            var way = new[] { new Vector3(0f, 0f, 0f), new Vector3(20f, 0f, 0f), new Vector3(20f, 0f, 12f), new Vector3(8f, 0f, 12f), new Vector3(8f, 0f, 3.4f), new Vector3(1f, 0f, 3.4f) };
            Vector3 me = way[0];
            for (int i = 1; i < way.Length; i++) for (; (way[i] - me).magnitude > 0.05f; me = Vector3.MoveTowards(me, way[i], 0.1f)) trail.Step(me);
            float whole = trail.Length;
            Assert.Greater(trail.Join(new Vector3(8f, 0f, 1.2f)), whole - 12f, "It joined the first time round");
        }

        [Test]
        public void BeingToldAboutSomethingIsntKillingIt()
        {
            string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "roguelike_before_" + Guid.NewGuid().ToString("N"));
            try
            {
                var session = Campaign.CampaignSession.LoadOrCreate(new Campaign.SaveStore(root), config.campaign);
                var run = new RunSim(config, territories: false) { Waves = false };
                session.Bind(run.Horde, run.Eating, config.families);
                session.Teach("frog", 10);
                Assert.IsFalse(session.HasKilled("frog"));
                int id = run.Horde.Spawn(config.families.FindIndex(f => f.speciesId == "frog"), new Vector3(5f, 0f, 0f));
                run.Horde.Damage(id, 1e5f, byPlayer: true);
                Assert.IsTrue(session.HasKilled("frog"));
                Assert.IsFalse(session.HasKilled("crab"));
            }
            finally { if (System.IO.Directory.Exists(root)) System.IO.Directory.Delete(root, true); }
        }

        [Test]
        public void TheyBackAwayLookingAtYou()
        {
            var gait = new Gait { pace = cfg.pace };
            var one = new Tagalong(new Vector3(1f, 0f, 1f), 0f);
            for (float t = 0f; t < 6f; t += Dt) one.BackAway(Vector3.zero, 1.9f, 4.5f, gait, Dt, null, Flat);
            Assert.AreEqual(4.5f, one.at.magnitude, 0.1f);
            Assert.Less(Vector3.Angle(one.Facing, -one.at), 3f);
        }

        [Test]
        public void ACreatureCanBeBefriendedAndLetGo()
        {
            var run = new RunSim(config, territories: false) { Waves = false };
            var horde = run.Horde;
            horde.Peaceful = true;
            int frog = config.families.FindIndex(f => f.speciesId == "frog");
            int id = horde.SpawnResident(frog, new Vector3(5f, 0f, 0f), new Vector3(5f, 0f, 0f), 3f);
            Assert.IsTrue(horde.Befriend(id));
            Assert.IsFalse(horde.Befriend(id), "It's somebody's already");
            horde.Lead(id, new Vector3(8f, 0f, 2f), Vector3.back);
            for (int i = 0; i < 60; i++) run.Tick(Dt, Vector3.zero, Vector3.up, null);
            Assert.AreEqual(8f, horde.Position[id].x, 0.01f, "It wandered off");
            horde.SetFree(id);
            for (int i = 0; i < 60; i++) run.Tick(Dt, Vector3.zero, Vector3.up, null);
            Assert.IsFalse(horde.Awake[id], "It minded");
            // Hunting somebody already: too late to be friends.
            horde.Peaceful = false;
            horde.WakeUp(id);
            Assert.IsFalse(horde.Befriend(id));
            // And when there's a gun, it knows.
            int other = horde.SpawnResident(frog, new Vector3(-6f, 0f, 0f), new Vector3(-6f, 0f, 0f), 3f);
            Assert.IsTrue(horde.Befriend(other));
            horde.LetGo(other);
            Assert.IsTrue(horde.Awake[other] && !horde.Led[other]);
        }
    }
}
