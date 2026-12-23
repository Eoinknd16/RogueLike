using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Roguelike.Campaign;
using Roguelike.Net;
using UnityEditor;
using UnityEngine;
using Pose = Roguelike.Net.Pose;

namespace Roguelike.Tests
{
    /// <summary>One boss, two machines, over a connection that isn't good: the same fight on both, and fair on each.</summary>
    public class FightTests
    {
        const float Dt = 1f / 60f;

        /// <summary>One player's machine.</summary>
        sealed class Machine
        {
            public CoopSession session;
            public RunSim run;
            public HerdHost herdHost;
            public HerdGuest herdGuest;
            public FightHost fightHost;
            public FightGuest fightGuest;
            public ToadSim toad;
            public BrassbackSim crab;
            public PackThiefSim thief;
            public Vector3 feet;
            public Func<Vector3> goes;
            public PoseFlags flags;
            public float hurt;
            public bool dies;
            public readonly List<(double at, string what)> moves = new();
            public int woke, died, gaveUp, stole, coughed;

            public HordeSim Horde => run.Horde;
            public IEnumerable<string> Names => moves.Select(m => m.what);
        }

        GameConfig config;
        CoopConfig cfg;
        MemoryLink link;
        Machine host, guest;
        double now;
        int worlds;

        [SetUp]
        public void SetUp()
        {
            now = 100.0;
            config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            cfg = config.campaign.coop;
        }

        [TearDown]
        public void TearDown()
        {
            host?.session.Dispose();
            guest?.session.Dispose();
            (host, guest) = (null, null);
        }

        static PlayerLook Look(string name) => new() { name = name, opening = OpeningStep.Joined };

        void Join(float lag = 0.05f, float loss = 0.04f)
        {
            link = MemoryLink.Host(lag, lag * 0.4f, loss);
            host = new Machine { session = new CoopSession(link, cfg, Look("Host"), "1") { Greeting = () => new Welcome { world = new WorldRecord { worldId = "w" } } } };
            guest = new Machine { session = new CoopSession(link.Guest(), cfg, Look("Guest"), "1") };
            host.feet = new Vector3(-90f, 0f, 0f);
            guest.feet = new Vector3(90f, 0f, 0f);
            World(host);
            for (int i = 0; i < 60 && !guest.session.In; i++) { now += Dt; host.session.Tick(now); guest.session.Tick(now); }
            Assert.IsTrue(guest.session.In);
            World(guest);
        }

        // As the game does each time a world's built.
        void World(Machine m)
        {
            m.herdHost?.Dispose(); m.herdGuest?.Dispose(); m.fightHost?.Dispose(); m.fightGuest?.Dispose();
            bool mine = m.session.Hosting;
            m.run = new RunSim(config, territories: false) { Waves = false };
            m.run.UseCampaignRules(false);
            m.run.Horde.Visiting = !mine;
            m.run.Shots = new HostileShots(m.run.Horde);
            m.moves.Clear();
            if (mine)
            {
                m.herdHost = new HerdHost(m.session, m.Horde, cfg, m.run.PlayerAt, ++worlds);
                m.fightHost = new FightHost(m.session, m.Horde, cfg, m.run.Shared, worlds);
            }
            else
            {
                m.herdGuest = new HerdGuest(m.session, m.Horde, cfg);
                m.fightGuest = new FightGuest(m.session, m.Horde, cfg, m.run.PlayerAt, m.run.Shared);
            }
        }

        int Family(EnemyFamilyConfig f) => config.families.IndexOf(f);

        void Toad()
        {
            foreach (var m in new[] { host, guest })
            {
                var t = config.campaign.toad;
                m.toad = m.run.Toad = new ToadSim(t, m.Horde, m.run.Strikes, Family(t.family), Vector3.zero);
                m.toad.Began += x => m.moves.Add((now, x.ToString()));
                m.toad.Woke += () => m.woke++;
                m.toad.Died += () => m.died++;
                m.toad.GaveUp += () => m.gaveUp++;
            }
        }

        void Crab()
        {
            foreach (var m in new[] { host, guest })
            {
                var c = config.campaign.brassback;
                m.crab = m.run.Brassback = new BrassbackSim(c, m.Horde, m.run.Shots, Family(c.family), Vector3.zero);
                m.crab.Began += x => m.moves.Add((now, x.ToString()));
                m.crab.Died += () => m.died++;
            }
        }

        void Thief()
        {
            foreach (var m in new[] { host, guest })
            {
                var c = config.campaign.thief;
                m.thief = m.run.Thief = new PackThiefSim(c, m.Horde, m.run.Shots, m.run.Strikes, Family(c.family), Vector3.zero) { Take = () => { m.stole++; return "your Bomb Sacs"; } };
                m.thief.Began += x => m.moves.Add((now, x.ToString()));
                m.thief.Died += () => m.died++;
                m.thief.Coughed += _ => m.coughed++;
            }
        }

        void Frame(Machine m)
        {
            if (m.goes != null) m.feet = m.goes();
            float before = m.run.Health.Current;
            m.run.Tick(Dt, m.feet, m.feet + Vector3.up, null);
            m.hurt += Mathf.Max(0f, before - m.run.Health.Current);
            if (!m.dies) m.run.Health.Heal(1000f);
            m.session.Tick(now);
            if (m.session.PoseDue) m.session.Say(new Pose { time = now, at = m.feet, health = 1f, flags = m.flags });
            m.herdHost?.Tick(now); m.herdGuest?.Tick(now); m.fightHost?.Tick(now); m.fightGuest?.Tick(now);
        }

        void Run(float seconds, Action each = null)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                now += Dt;
                each?.Invoke();
                Frame(host);
                if (guest.run != null) Frame(guest);
            }
        }

        bool Until(Func<bool> what, float most = 60f, Action each = null)
        {
            for (float t = 0f; t < most && !what(); t += 0.05f) Run(0.05f, each);
            return what();
        }

        static int Body(Machine m)
        {
            for (int k = 0; k < m.Horde.Count; k++) if (m.Horde.Driven[m.Horde.Live[k]]) return m.Horde.Live[k];
            return -1;
        }

        // Round and round, near enough to be worth hitting.
        Func<Vector3> Circling(float far, float from = 0f, float speed = 5f) =>
            () => Quaternion.Euler(0f, from + (float)(now - 100.0) * speed / far * Mathf.Rad2Deg, 0f) * Vector3.forward * far;

        // How far one list is from the other: what would have to be put in or left out.
        static int Apart(List<string> a, List<string> b)
        {
            var d = new int[a.Count + 1, b.Count + 1];
            for (int i = 0; i <= a.Count; i++) for (int j = 0; j <= b.Count; j++)
                d[i, j] = i == 0 ? j : j == 0 ? i : Mathf.Min(Mathf.Min(d[i - 1, j], d[i, j - 1]) + 1, d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Count, b.Count];
        }

        void SameFight(int slack)
        {
            var a = host.Names.ToList();
            var b = guest.Names.ToList();
            Assert.Greater(a.Count, 20, "It hardly did anything");
            int apart = Apart(a, b);
            Assert.LessOrEqual(apart, slack, $"The two saw different fights.\nHost:  {string.Join(" ", a)}\nGuest: {string.Join(" ", b)}");
        }

        [Test]
        public void EverythingInAFightCanBeSent()
        {
            var kinds = typeof(IShared).Assembly.GetTypes().Where(t => typeof(IShared).IsAssignableFrom(t) && !t.IsAbstract).ToList();
            Assert.GreaterOrEqual(kinds.Count, 3);
            foreach (var k in kinds) Assert.DoesNotThrow(() => SimState.Check(k), k.Name);
        }

        [Test]
        public void BothSeeTheSameToad([Values(0.02f, 0.08f)] float lag)
        {
            Join(lag);
            Toad();
            Run(1f);
            Assert.AreEqual(ToadMove.Asleep, guest.toad.Move);
            (host.goes, guest.goes) = (Circling(9f), Circling(8f, 180f, -5f));
            Run(60f);
            Assert.AreEqual(1, host.woke);
            Assert.AreEqual(1, guest.woke);
            SameFight(6);
            Assert.Less((host.toad.Position - guest.toad.Position).magnitude, 6f);
        }

        [Test]
        public void BothSeeTheSameBrassback()
        {
            Join();
            Crab();
            (host.goes, guest.goes) = (Circling(9f), Circling(8f, 180f, -5f));
            Run(60f);
            SameFight(8);
            Assert.Less((host.crab.Position - guest.crab.Position).magnitude, 4f);
        }

        [Test]
        public void BothSeeTheSameThief()
        {
            Join();
            Thief();
            (host.goes, guest.goes) = (Circling(9f), Circling(8f, 180f, -5f));
            Run(1f);
            guest.thief.Reach();
            Run(60f);
            SameFight(8);
        }

        [Test]
        public void EachMachineSaysWhetherItsOwnPlayerWasHit()
        {
            Join();
            Toad();
            // One stands still for it, and the other's in the next field.
            guest.feet = new Vector3(0f, 0f, 7f);
            host.feet = new Vector3(0f, 0f, 70f);
            Run(25f);
            Assert.Greater(guest.hurt, 20f, "Standing still in front of her ought to hurt");
            Assert.AreEqual(0f, host.hurt, "The host was nowhere near");
        }

        [Test]
        public void ItsTheOneWhosThereItGoesFor()
        {
            Join();
            Crab();
            guest.goes = Circling(9f);
            host.feet = new Vector3(0f, 0f, 80f);
            float close = 100f;
            Run(20f, () => close = Mathf.Min(close, (guest.feet - host.crab.Position).magnitude));
            Assert.IsTrue(host.crab.Fighting);
            Assert.IsTrue(guest.crab.Joined, "The guest's in it");
            Assert.IsFalse(host.crab.Joined, "The host's across the map");
            Assert.Less(close, 6f, "He goes for whoever's there");
        }

        [Test]
        public void WhatAGuestDoesToItCountsAndItDiesForBoth()
        {
            Join();
            Toad();
            (host.goes, guest.goes) = (Circling(12f), Circling(12f, 180f));
            Assert.IsTrue(Until(() => guest.toad.Fighting && host.toad.Fighting, 5f));
            Run(0.5f);
            float whole = config.campaign.toad.health * (1f + cfg.bossPerFriend);
            Assert.AreEqual(whole, host.Horde.SpawnHealth[Body(host)], 1f, "There's more of her for two");
            Run(0.5f);
            guest.Horde.Damage(Body(guest), 400f, byPlayer: true, pastArmour: true);
            Run(1f);
            Assert.Less(host.toad.Health01, 0.999f);
            Assert.AreEqual(host.toad.Health01, guest.toad.Health01, 0.01f);
            Until(() => host.died > 0, 60f, () => { if (Body(guest) >= 0) guest.Horde.Damage(Body(guest), 60f, byPlayer: true); });
            Run(1f);
            Assert.AreEqual(1, host.died);
            Assert.AreEqual(1, guest.died);
            Assert.AreEqual(ToadMove.Dead, guest.toad.Move);
            Assert.AreEqual(-1, Body(guest));
            Assert.AreEqual(-1, Body(host));
        }

        [Test]
        public void AGuestCantKillItAlone()
        {
            Join();
            Toad();
            guest.goes = Circling(12f);
            Assert.IsTrue(Until(() => guest.toad.Fighting, 5f));
            link.Drop(0, "");   // nothing more gets through
            for (int i = 0; i < 200; i++) guest.Horde.Damage(Body(guest), 1000f, byPlayer: true);
            Frame(guest);
            Assert.IsTrue(guest.toad.Alive, "Only the host can say it's dead");
        }

        [Test]
        public void AGuestsBellStunsHer()
        {
            Join();
            Toad();
            (host.goes, guest.goes) = (Circling(10f), Circling(10f, 180f));
            Assert.IsTrue(Until(() => guest.toad.Move is ToadMove.LashWindup or ToadMove.Crouching && guest.toad.T < 0.2f));
            guest.toad.Ring(guest.toad.Bells[0], Vector3.right);
            Run(0.4f);
            Assert.AreEqual(ToadMove.Stunned, host.toad.Move);
            Assert.AreEqual(ToadMove.Stunned, guest.toad.Move);
        }

        [Test]
        public void HerFrogsAreTheHosts()
        {
            Join();
            Toad();
            (host.goes, guest.goes) = (Circling(11f), Circling(11f, 180f));
            Assert.IsTrue(Until(() => host.toad.Eggs.Exists(e => e.hatched), 80f));
            Run(0.6f);
            int theirs = 0;
            for (int k = 0; k < guest.Horde.Count; k++)
            {
                int id = guest.Horde.Live[k];
                if (guest.Horde.Driven[id]) continue;
                Assert.IsTrue(guest.Horde.IsEcho(id), "A guest's machine hatched one of its own");
                theirs++;
            }
            Assert.Greater(theirs, 0);
            Assert.AreEqual(host.toad.EggsLeft, guest.toad.EggsLeft);
        }

        [Test]
        public void SheGivesUpWhenEverybodysGone()
        {
            Join();
            Toad();
            guest.goes = Circling(9f);
            Assert.IsTrue(Until(() => guest.toad.Move == ToadMove.Watching, 10f));
            guest.goes = null;
            guest.feet = new Vector3(90f, 0f, 0f);
            Run(config.campaign.toad.forgetSeconds + 5f);
            Assert.AreEqual(ToadMove.Asleep, host.toad.Move);
            Assert.AreEqual(ToadMove.Asleep, guest.toad.Move);
            Assert.AreEqual(1, guest.gaveUp);
            Assert.AreEqual(1f, guest.toad.Health01, 0.001f);
        }

        [Test]
        public void TheThiefRobsAGuestAndGivesItBack()
        {
            Join();
            Thief();
            guest.goes = () => guest.thief.Position + guest.thief.Facing * 6f;   // right where he wants them
            Run(0.5f);
            guest.thief.Reach();
            Assert.IsTrue(Until(() => guest.stole > 0, 60f));
            Run(1.5f);
            Assert.IsTrue(guest.thief.LootIsMine);
            Assert.AreEqual("your Bomb Sacs", host.thief.Loot);
            Assert.IsFalse(host.thief.LootIsMine);
            Assert.AreEqual(0, guest.coughed);
            Assert.AreEqual(0, host.stole);
            Until(() => guest.coughed > 0, 40f, () => { if (host.thief.Move is ThiefMove.Up or ThiefMove.Throwing) host.Horde.Damage(Body(host), 25f, byPlayer: true); });
            Run(1f);
            Assert.AreEqual(1, guest.coughed);
            Assert.IsNull(host.thief.Loot);
            Assert.IsNull(guest.thief.Loot);
        }

        [Test]
        public void SomebodyWhoComesLateSeesItAsItIs()
        {
            Join();
            Toad();
            host.goes = Circling(9f);
            Run(20f);
            host.Horde.Damage(Body(host), 1500f, byPlayer: true, pastArmour: true);
            // Their world's built again, the way it is when they die.
            World(guest);
            var t = config.campaign.toad;
            guest.toad = guest.run.Toad = new ToadSim(t, guest.Horde, guest.run.Strikes, Family(t.family), Vector3.zero);
            guest.toad.Died += () => guest.died++;
            Run(1f);
            Assert.IsTrue(guest.toad.Fighting);
            Assert.AreEqual(host.toad.Health01, guest.toad.Health01, 0.02f);
            guest.died = 0;
            host.Horde.Kill(Body(host), byPlayer: true);
            Run(0.5f);
            Assert.AreEqual(1, guest.died, "Across the map, but it's still dead");
        }

        [Test]
        public void TheHostDyingStartsItAgainForEverybody()
        {
            Join();
            Toad();
            guest.goes = Circling(9f);
            Assert.IsTrue(Until(() => guest.toad.Move == ToadMove.Watching, 10f));
            guest.Horde.Damage(Body(guest), 800f, byPlayer: true, pastArmour: true);
            Run(0.5f);
            guest.goes = null;
            guest.feet = new Vector3(90f, 0f, 0f);
            Run(0.5f);
            World(host);
            var t = config.campaign.toad;
            host.toad = host.run.Toad = new ToadSim(t, host.Horde, host.run.Strikes, Family(t.family), Vector3.zero);
            Run(1f);
            Assert.AreEqual(ToadMove.Asleep, guest.toad.Move);
            Assert.AreEqual(1f, guest.toad.Health01, 0.001f);
        }
    }
}
