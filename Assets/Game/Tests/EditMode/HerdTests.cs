using System;
using System.Collections.Generic;
using NUnit.Framework;
using Roguelike.Campaign;
using Roguelike.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Pose = Roguelike.Net.Pose;

namespace Roguelike.Tests
{
    /// <summary>One herd, two machines: the host's creatures and a guest's copies of them, over a connection that isn't good.</summary>
    public class HerdTests
    {
        const float Step = 1f / 60f;

        /// <summary>One player's machine.</summary>
        sealed class Machine
        {
            public CoopSession session;
            public HordeSim horde;
            public HerdHost host;
            public HerdGuest guest;
            public Vector3 feet;
            public float hurt;
            public PoseFlags flags;
            public readonly List<(int family, bool mine)> kills = new();
        }

        readonly List<UnityEngine.Object> created = new();
        CoopConfig cfg;
        HordeConfig hordeCfg;
        TerritoryConfig territory;
        List<EnemyFamilyConfig> families;
        EnemyFamilyConfig walker, bomb;
        MemoryLink link;
        Machine host, guest;
        double now;
        int worlds;

        T Make<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            created.Add(so);
            return so;
        }

        [SetUp]
        public void SetUp()
        {
            now = 100.0;
            cfg = Make<CoopConfig>();
            walker = Make<EnemyFamilyConfig>();
            walker.radius = 0.5f; walker.maxHealth = 100f; walker.damageTakenMultiplier = 1f; walker.moveSpeed = 4f;
            walker.contactDamage = 7f; walker.contactCooldown = 0.5f; walker.attackWindup = 0.3f;
            bomb = Make<EnemyFamilyConfig>();
            bomb.radius = 0.5f; bomb.maxHealth = 100f; bomb.damageTakenMultiplier = 1f; bomb.moveSpeed = 0f; bomb.contactDamage = 0f;
            bomb.explodes = true; bomb.fuseRange = 2f; bomb.fuseTime = 0.5f; bomb.explosionRadius = 3f; bomb.explosionPlayerDamage = 25f;
            families = new List<EnemyFamilyConfig> { walker, bomb };
            hordeCfg = Make<HordeConfig>();
            hordeCfg.capacity = 256; hordeCfg.gridCellSize = 2f; hordeCfg.separationSpacing = 1f; hordeCfg.contactReach = 0.2f; hordeCfg.attackLunge = 0.4f;
            territory = Make<TerritoryConfig>();
            territory.sightRange = 200f; territory.alertRadius = 0f; territory.loseRange = 500f; territory.loseSeconds = 100f;
        }

        [TearDown]
        public void TearDown()
        {
            host?.session.Dispose();
            guest?.session.Dispose();
            (host, guest) = (null, null);
            foreach (var o in created) UnityEngine.Object.DestroyImmediate(o);
            created.Clear();
        }

        static PlayerTarget Body(Vector3 at) => new() { position = at, radius = 0.4f, height = 1.8f };

        HordeSim Horde(Machine m, bool visiting)
        {
            var h = new HordeSim(hordeCfg, families, 300f, 1) { Territory = territory, Visiting = visiting };
            h.Killed += (family, at, mine) => m.kills.Add((family, mine));
            return h;
        }

        /// <param name="lag">Seconds each way.</param>
        void Join(float lag = 0.05f, float loss = 0.05f)
        {
            link = MemoryLink.Host(lag, lag * 0.4f, loss);
            host = new Machine { session = new CoopSession(link, cfg, new PlayerLook { name = "Host" }, "1") { Greeting = () => new Welcome { world = new WorldRecord { worldId = "w" } } } };
            guest = new Machine { session = new CoopSession(link.Guest(), cfg, new PlayerLook { name = "Guest" }, "1") };
            host.horde = Horde(host, false);
            guest.horde = Horde(guest, true);
            host.host = new HerdHost(host.session, host.horde, cfg, Body, ++worlds);
            guest.guest = new HerdGuest(guest.session, guest.horde, cfg);
            // Out of the way until a test puts them somewhere.
            host.feet = new Vector3(-60f, 0f, 0f);
            guest.feet = new Vector3(60f, 0f, 0f);
            Run(0.6f);
        }

        void Frame(Machine m)
        {
            m.hurt += m.horde.Tick(Step, Body(m.feet));
            m.session.Tick(now);
            if (m.session.PoseDue) m.session.Say(new Pose { time = now, at = m.feet, health = 1f, flags = m.flags });
            m.host?.Tick(now);
            m.guest?.Tick(now);
        }

        void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Step)
            {
                now += Step;
                Frame(host);
                Frame(guest);
            }
        }

        // The guest's copy of one of the host's, or -1.
        int Copy(int id)
        {
            for (int k = 0; k < guest.horde.Count; k++) if (guest.horde.EchoOf[guest.horde.Live[k]] == id) return guest.horde.Live[k];
            return -1;
        }

        // One that stands still, whoever's about.
        int Dummy(Vector3 at, int family = 0)
        {
            int id = host.horde.Spawn(family, at);
            host.horde.Stun(id, 1000f);
            return id;
        }

        [Test]
        public void AGuestSeesTheHostsCreaturesWhereTheyAre()
        {
            Join();
            var ids = new List<int>();
            for (int i = 0; i < 30; i++) ids.Add(host.horde.Spawn(0, new Vector3(40f + i % 6 * 3f, 0f, -20f + i * 1.3f)));
            Run(2f);
            Assert.AreEqual(30, guest.horde.Count);
            foreach (int id in ids)
            {
                int copy = Copy(id);
                Assert.GreaterOrEqual(copy, 0);
                // At four metres a second, over a tenth of a second or two.
                Assert.Less(Vector3.Distance(host.horde.Position[id], guest.horde.Position[copy]), 1.4f);
                Assert.AreEqual(host.horde.Awake[id], guest.horde.Awake[copy]);
            }
        }

        [Test]
        public void AGuestKnowsHowToughEachOneIs()
        {
            Join();
            int plain = Dummy(new Vector3(50f, 0f, 0f)), tough = Dummy(new Vector3(50f, 0f, 6f));
            host.horde.Health[tough] = host.horde.SpawnHealth[tough] = 900f;
            host.horde.Damage(tough, 300f, byPlayer: true);
            Run(0.8f);
            Assert.AreEqual(100f, guest.horde.MaxHealth(Copy(plain)), 0.5f);
            Assert.AreEqual(900f, guest.horde.MaxHealth(Copy(tough)), 0.5f);
            Assert.AreEqual(600f, guest.horde.Health[Copy(tough)], 10f);
        }

        [Test]
        public void AGuestHearsAnEldersCallAndFeelsItLand()
        {
            var threat = Make<ThreatConfig>();
            (threat.elderCallsAt, threat.elderCalls) = (0.5f, 2);
            threat.elderMoves.Add(new ThreatConfig.ElderMove { family = walker, act = ElderAct.Leaps, between = new Vector2(3f, 40f), damage = 21f, wide = 4f, rests = 60f });
            territory.elders.Add(new ElderDef { family = walker, scale = 3f, healthMultiplier = 5f, damageMultiplier = 0f, speedMultiplier = 0f, slamDamage = 0f, guardRadius = 5f });
            Join();
            host.horde.Threat = threat;
            var calls = new List<(int family, int came)>();
            guest.horde.ElderCalled += (id, came) => calls.Add((guest.horde.Family[id], came));
            int elder = host.horde.SpawnElder(0, 0, new Vector3(48f, 0f, 0f));
            host.horde.Rouse(elder);
            Run(0.5f);
            float before = guest.hurt;
            Run(5f);
            Assert.AreEqual(21f, guest.hurt - before, 0.1f, "It came down on them, once");
            Assert.AreEqual(0f, host.hurt, "and not on somebody a hundred metres off");
            host.horde.Health[elder] = host.horde.SpawnHealth[elder] * 0.4f;
            Run(0.5f);
            CollectionAssert.AreEqual(new[] { (0, 2) }, calls);
        }

        [Test]
        public void EchoesMoveSmoothly()
        {
            Join(0.06f, 0.1f);
            guest.feet = new Vector3(100f, 0f, 0f);
            int id = host.horde.Spawn(0, new Vector3(40f, 0f, 0f));   // a straight run at the guest
            Run(1.5f);
            int copy = Copy(id);
            float worst = 0f, last = guest.horde.Position[copy].x;
            for (int i = 0; i < 300; i++)
            {
                Run(Step);
                float x = guest.horde.Position[copy].x;
                worst = Mathf.Max(worst, Mathf.Abs(x - last));
                Assert.GreaterOrEqual(x, last - 0.02f, "it never slides back");
                last = x;
            }
            Assert.Less(worst, 4f * Step * 3.5f, "metres in one frame");
        }

        [Test]
        public void WhatAGuestKillsIsTheirs()
        {
            Join();
            int id = Dummy(new Vector3(55f, 0f, 0f));
            Run(0.5f);
            int copy = Copy(id);
            for (int i = 0; i < 4; i++) { guest.horde.Damage(copy, 30f, byPlayer: true); Run(0.1f); }
            Run(0.5f);
            Assert.IsFalse(host.horde.IsAlive(id));
            Assert.AreEqual(-1, Copy(id));
            CollectionAssert.AreEqual(new[] { (0, false) }, host.kills, "nobody on the host's machine had a hand in it");
            CollectionAssert.AreEqual(new[] { (0, true) }, guest.kills);
        }

        [Test]
        public void ItTeachesEverybodyWhoHelped()
        {
            Join();
            int id = Dummy(new Vector3(55f, 0f, 0f));
            Run(0.5f);
            guest.horde.Damage(Copy(id), 30f, byPlayer: true);
            Run(0.4f);
            host.horde.Damage(id, 90f, byPlayer: true);
            Run(0.4f);
            CollectionAssert.AreEqual(new[] { (0, true) }, host.kills);
            CollectionAssert.AreEqual(new[] { (0, true) }, guest.kills);
        }

        [Test]
        public void WhatTheHostDoesAloneIsTheirsAlone()
        {
            Join();
            int id = Dummy(new Vector3(55f, 0f, 0f));
            Run(0.5f);
            host.horde.Damage(id, 200f, byPlayer: true);
            Run(0.4f);
            CollectionAssert.AreEqual(new[] { (0, false) }, guest.kills);
            Assert.AreEqual(0, guest.horde.Count);
        }

        [Test]
        public void AGuestsPoisonWorksAndCounts()
        {
            Join();
            int id = Dummy(new Vector3(55f, 0f, 0f));
            Run(0.5f);
            guest.horde.Poison(Copy(id), 80f, 3f);
            Run(0.5f);
            Assert.Greater(host.horde.PoisonLeft[id], 0f);
            Assert.Greater(guest.horde.PoisonLeft[Copy(id)], 0f, "and it shows");
            Run(2f);
            CollectionAssert.AreEqual(new[] { (0, true) }, guest.kills);
            CollectionAssert.AreEqual(new[] { (0, false) }, host.kills);
        }

        [Test]
        public void SwallowingOneIsAtOnceAndOnlyOnce()
        {
            Join();
            int id = Dummy(new Vector3(55f, 0f, 0f));
            Run(0.5f);
            int copy = Copy(id);
            // On the tongue, pulled in, and down.
            guest.horde.Grabbed[copy] = true;
            for (int i = 0; i < 20; i++) { guest.horde.Position[copy] = Vector3.MoveTowards(guest.horde.Position[copy], guest.feet, 0.2f); Run(Step); }
            Run(0.15f);
            Assert.IsTrue(host.horde.Grabbed[id], "the host's holds still for it");
            Assert.Less(Vector3.Distance(host.horde.Position[id], guest.horde.Position[copy]), 0.3f);
            guest.horde.Kill(copy, byPlayer: true, swallowed: true);
            CollectionAssert.AreEqual(new[] { (0, true) }, guest.kills);
            Assert.AreEqual(-1, Copy(id));
            Run(1.5f);
            Assert.IsFalse(host.horde.IsAlive(id));
            Assert.AreEqual(1, guest.kills.Count, "it isn't eaten twice");
            Assert.AreEqual(0, guest.horde.Count, "and it doesn't come back");
        }

        [Test]
        public void SomethingHeldIsLetGoWhenTheyStopHolding()
        {
            Join();
            int id = Dummy(new Vector3(55f, 0f, 0f));
            Run(0.5f);
            int copy = Copy(id);
            guest.horde.Grabbed[copy] = true;
            Run(0.3f);
            Assert.IsTrue(host.horde.Grabbed[id]);
            guest.horde.Grabbed[copy] = false;
            Run(cfg.heldSeconds + 0.4f);
            Assert.IsFalse(host.horde.Grabbed[id]);
        }

        [Test]
        public void ThingsAGuestThrowsLandOnTheHost()
        {
            Join();
            int thrown = Dummy(new Vector3(55f, 0f, 0f)), near = Dummy(new Vector3(50f, 0f, 0f));
            Run(0.5f);
            guest.horde.Throw(Copy(thrown), new Vector3(-10f, 3f, 0f), 60f, 3f, 20f);
            Run(1.5f);
            Assert.Less(host.horde.Health[near], 100f);
            host.horde.Damage(near, 500f, byPlayer: true);
            Run(0.4f);
            Assert.Contains((0, true), guest.kills, "it was their throw that hurt it");
        }

        [Test]
        public void ItGoesForWhoeversNearest()
        {
            Join();
            int a = host.horde.Spawn(0, new Vector3(-50f, 0f, 0f)), b = host.horde.Spawn(0, new Vector3(50f, 0f, 0f));
            Run(1f);
            Assert.Less(host.horde.Position[a].x, -52f);
            Assert.Greater(host.horde.Position[b].x, 52f);
        }

        [Test]
        public void ItBitesTheGuestAndNotTheHost()
        {
            Join();
            host.horde.Spawn(0, guest.feet + new Vector3(2f, 0f, 0f));
            Run(2.5f);
            Assert.AreEqual(0f, host.hurt);
            Assert.GreaterOrEqual(guest.hurt, walker.contactDamage);
        }

        [Test]
        public void AGuestWhoGotOutOfTheWayDid()
        {
            Join(0.1f, 0f);
            int id = host.horde.Spawn(0, guest.feet + new Vector3(2f, 0f, 0f));
            for (int i = 0; i < 600 && host.horde.AttackLeft[id] < 0f; i++) Run(Step);
            Assert.GreaterOrEqual(host.horde.AttackLeft[id], 0f, "it's about to bite");
            guest.hurt = 0f;
            // The host won't hear of this for a tenth of a second, and the bite's already on its way by then.
            for (int i = 0; i < 20; i++) { guest.feet += new Vector3(-0.35f, 0f, 0f); Run(Step); }
            Run(0.2f);
            Assert.AreEqual(0f, guest.hurt);
        }

        [Test]
        public void ABombHurtsWhoeversByIt()
        {
            Join();
            int id = host.horde.Spawn(1, guest.feet + new Vector3(1.5f, 0f, 0f));
            int seen = 0;
            guest.horde.Exploded += (at, radius) => seen++;
            Run(1.5f);
            Assert.IsFalse(host.horde.IsAlive(id));
            Assert.AreEqual(1, seen);
            Assert.AreEqual(25f, guest.hurt, 0.01f);
            Assert.AreEqual(0f, host.hurt);
        }

        [Test]
        public void NothingGoesForTheDead()
        {
            Join();
            guest.flags = PoseFlags.Dead;
            Run(0.3f);
            int id = host.horde.Spawn(0, new Vector3(40f, 0f, 0f));
            Run(1f);
            Assert.Less(host.horde.Position[id].x, 38f, "off after the host instead");
        }

        [Test]
        public void ANewWorldHasNoneOfTheOldOnesCreatures()
        {
            Join();
            for (int i = 0; i < 12; i++) Dummy(new Vector3(50f, 0f, i * 2f));
            Run(0.5f);
            Assert.AreEqual(12, guest.horde.Count);
            // The host died and woke up.
            host.host.Dispose();
            host.horde = Horde(host, false);
            host.host = new HerdHost(host.session, host.horde, cfg, Body, ++worlds);
            int id = Dummy(new Vector3(52f, 0f, 4f));
            Run(0.5f);
            Assert.AreEqual(1, guest.horde.Count);
            Assert.GreaterOrEqual(Copy(id), 0);
            Assert.AreEqual(0, guest.kills.Count, "gone, not killed");
        }

        [Test]
        public void WhatsLeftBehindIsForgotten()
        {
            Join();
            for (int i = 0; i < 8; i++) Dummy(new Vector3(50f, 0f, i * 2f));
            Run(0.5f);
            Assert.AreEqual(8, guest.horde.Count);
            guest.feet = new Vector3(60f, 0f, -250f);
            Run(3f);
            Assert.AreEqual(0, guest.horde.Count);
            Assert.AreEqual(8, host.horde.Count);
            Assert.AreEqual(0, guest.kills.Count);
        }

        // Fighting over a really bad connection: nothing that's dead is left standing about on the guest's machine.
        [Test]
        public void NoGhosts()
        {
            Join(0.12f, 0.25f);
            var rng = new System.Random(5);
            for (int i = 0; i < 60; i++) host.horde.Spawn(i % 5 == 0 ? 1 : 0, new Vector3(30f + rng.Next(50), 0f, rng.Next(-30, 30)));
            for (int f = 0; f < 900; f++)
            {
                if (guest.horde.Count > 0 && f % 6 == 0) guest.horde.Damage(guest.horde.Live[rng.Next(guest.horde.Count)], 45f, byPlayer: true);
                if (host.horde.Count > 0 && f % 9 == 0) host.horde.Damage(host.horde.Live[rng.Next(host.horde.Count)], 45f, byPlayer: true);
                Run(Step);
            }
            Run(2.5f);
            Assert.AreEqual(host.horde.Count, guest.horde.Count);
            for (int k = 0; k < guest.horde.Count; k++) Assert.IsTrue(host.horde.IsAlive(guest.horde.EchoOf[guest.horde.Live[k]]));
            Assert.LessOrEqual(guest.kills.Count, 60, "each at most once");
        }

        [Test]
        public void AGuestsOwnCreaturesAreTheirOwn()
        {
            Join();
            int mine = guest.horde.Spawn(0, guest.feet + new Vector3(3f, 0f, 0f));
            Run(1.5f);
            Assert.IsFalse(guest.horde.IsEcho(mine));
            Assert.Greater(guest.hurt, 0f, "it's as real as any");
            guest.horde.Damage(mine, 500f, byPlayer: true);
            Assert.IsFalse(guest.horde.IsAlive(mine));
            Assert.AreEqual(0, host.horde.Count);
        }

        [Test]
        public void RubbishAboutCreaturesGetsTheSameAnswer()
        {
            LogAssert.ignoreFailingMessages = true;
            Join(0f, 0f);
            for (int i = 0; i < 10; i++) Dummy(new Vector3(50f, 0f, i * 2f));
            Run(0.3f);
            var rng = new System.Random(9);
            for (int n = 0; n < 300; n++)
            {
                var p = guest.session.Word((HerdWord)rng.Next(32, 40)).Byte(rng.Next(3) == 0 ? rng.Next(256) : worlds);
                for (int i = rng.Next(40); i > 0; i--) p.Byte(rng.Next(256));
                guest.session.Post(guest.session.Player(0), true);
                Run(Step);
                if (guest.session.In) continue;
                guest.session.Dispose();
                guest.session = new CoopSession(link.Guest(), cfg, new PlayerLook { name = "Again" }, "1");
                guest.guest = new HerdGuest(guest.session, guest.horde, cfg);
                Run(0.1f);
            }
            for (int k = 0; k < host.horde.Count; k++)
            {
                Vector3 at = host.horde.Position[host.horde.Live[k]];
                Assert.IsFalse(float.IsNaN(at.x + at.y + at.z));
            }
            LogAssert.ignoreFailingMessages = false;
        }

        [Test]
        public void ManyCreaturesFitInAModestConnection()
        {
            Join(0.03f, 0f);
            for (int i = 0; i < 120; i++) Dummy(new Vector3(30f + i % 12 * 5f, 0f, -25f + i / 12 * 5f));
            Run(1f);
            long before = link.Sent;
            Run(5f);
            float perSecond = (link.Sent - before) / 5f / 1024f;
            Assert.Less(perSecond, 30f, "kilobytes a second to one guest, with 120 creatures round them");
            Assert.LessOrEqual(link.Largest, 1200, "nothing that isn't sure to arrive may need splitting up");
        }
    }
}
