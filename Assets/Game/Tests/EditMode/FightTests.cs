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

        // ---------- on the roads ----------

        /// <summary>The same thing on a road, on both machines. Finishing it's passed on, the way the game does.</summary>
        (T host, T guest) Road<T>(RoadKind kind) where T : RoadSim
        {
            var cfg_ = config.campaign.roads;
            var real = cfg_.sights.First(s => s.kind == kind);
            var here = new RoadDef { id = real.id, kind = kind, yaw = real.yaw, path = real.path.Select(p => p - real.at).ToList() };
            var made = new List<T>();
            foreach (var m in new[] { host, guest })
            {
                var road = (T)RoadSim.Make(cfg_, here, m.Horde, m.run.Shots, config.families, done: false);
                m.run.Roads.Add(road);
                if (road.Together) m.run.Share(16, road);
                road.WasDone += () => { m.died++; m.session.Say("road/x", road.Otherwise ? 2 : 1); };
                m.session.FlagHeard += (key, state) => road.DoneElsewhere(state == 2);
                made.Add(road);
            }
            return (made[0], made[1]);
        }

        void SamePhases<T>(Func<T, object> phase, T a, T b, float seconds, int least, int slack, Action each = null)
        {
            var (x, y) = (new List<string>(), new List<string>());
            Run(seconds, () =>
            {
                each?.Invoke();
                foreach (var (road, list) in new[] { (a, x), (b, y) }) { string now = phase(road).ToString(); if (list.Count == 0 || list[^1] != now) list.Add(now); }
            });
            Assert.GreaterOrEqual(x.Count, least, "It hardly did anything: " + string.Join(" ", x));
            Assert.LessOrEqual(Apart(x, y), slack, $"Host:  {string.Join(" ", x)}\nGuest: {string.Join(" ", y)}");
        }

        [Test]
        public void ThePuffersTheSameOneAndTheGuestCanFinishIt()
        {
            Join();
            var (a, b) = Road<PufferRoad>(RoadKind.Puffer);
            (host.goes, guest.goes) = (Circling(9f), Circling(9f, 180f, -5f));
            int popped = 0;
            b.Popped += () => popped++;
            SamePhases(r => r.Now, a, b, 25f, 5, 2);
            Assert.AreEqual(1, Bodies(guest));
            Until(() => host.died > 0, 40f, () => guest.Horde.Damage(Body(guest), 40f, byPlayer: true));
            Run(1f);
            Assert.AreEqual(1, host.died);
            Assert.AreEqual(1, guest.died);
            Assert.AreEqual(0, Bodies(guest));
            Assert.AreEqual(PufferRoad.Phase.Gone, b.Now);
            Assert.AreEqual(1, popped);
        }

        // ---------- outside the Basin ----------

        [Test]
        public void TheGuestStopsTheKingAndFightsTheSameOneAndKillsHim()
        {
            Join();
            var kings = new List<KingSim>();
            foreach (var m in new[] { host, guest })
            {
                var c = config.campaign.king;
                var k = new KingSim(c, m.Horde, m.run.Shots, Family(c.family), called: true);
                m.run.AddBoss(4, k);
                k.Began += x => m.moves.Add((now, x.ToString()));
                k.Woke += () => m.woke++;
                k.Died += () => m.died++;
                kings.Add(k);
            }
            var (a, b) = (kings[0], kings[1]);
            Vector3 court = a.Court;
            (host.goes, guest.goes) = (() => court + Circling(8f)(), () => court + Circling(11f, 150f, -5f)());
            Run(1f);
            b.Pull();
            Run(1f);
            Assert.AreEqual(KingMove.Waking, a.Move, "The host heard");
            Assert.AreEqual((1, 1), (host.woke, guest.woke));
            Run(45f);
            Assert.Greater(host.moves.Count, 9);
            Assert.LessOrEqual(Apart(host.Names.ToList(), guest.Names.ToList()), 3, $"Host:  {string.Join(" ", host.Names)}\nGuest: {string.Join(" ", guest.Names)}");
            // The rest of him goes wherever his head's been.
            for (int i = 0; i < a.Segments.Count; i++) Assert.Less((a.Segments[i].at - b.Segments[i].at).magnitude, 5f, $"Cart {i}");
            Assert.IsTrue(Until(() => a.Move == KingMove.Toppling, 90f, () => { foreach (var s in b.Segments) if (s.open && s.id >= 0) guest.Horde.Damage(s.id, 40f, byPlayer: true); }), "Shooting his joints on the guest's machine tells");
            Assert.IsTrue(Until(() => b.Move == KingMove.Fleeing, 10f));
            Assert.AreEqual(1, Bodies(guest), "Only whoever was driving");
            Assert.IsTrue(Until(() => host.died > 0, 20f, () => guest.Horde.Damage(Body(guest), 6f, byPlayer: true)));
            Run(1f);
            Assert.AreEqual((1, 1), (host.died, guest.died));
            Assert.AreEqual(KingMove.Dead, b.Move);
            Assert.AreEqual(0, Bodies(guest));
        }

        [Test]
        public void TheShepherdsInTheSameMoundForBothOfThem()
        {
            Join();
            var hers = new List<ShepherdSim>();
            foreach (var m in new[] { host, guest })
            {
                var c = config.campaign.shepherd;
                var s = new ShepherdSim(c, m.Horde, m.run.Shots, m.run.Strikes, Family(c.family));
                s.Lend(ShepherdSim.Thorns | ShepherdSim.Decoys);
                m.run.AddBoss(5, s);
                s.Began += x => m.moves.Add((now, x.ToString()));
                s.Died += () => m.died++;
                hers.Add(s);
            }
            var (a, b) = (hers[0], hers[1]);
            Vector3 glade = new(config.campaign.shepherd.glade.x, 0f, config.campaign.shepherd.glade.y);
            (host.goes, guest.goes) = (() => glade + Circling(6f)(), () => glade + Circling(8f, 150f, -5f)());
            int Herself() { for (int k = 0; k < guest.Horde.Count; k++) { int id = guest.Horde.Live[k]; if (guest.Horde.Driven[id] && !b.Puppets.Exists(p => p.id == id)) return id; } return -1; }
            Assert.IsTrue(Until(() => b.Move == ShepherdMove.Herding));
            Run(3f);
            Assert.AreEqual(a.Where, b.Where);
            Assert.AreEqual(a.Decoy, b.Decoy);
            Assert.AreEqual(a.Gifts, b.Gifts);
            for (int i = 0; i < a.Puppets.Count; i++) Assert.Less((a.Puppets[i].at - b.Puppets[i].at).magnitude, 3f, $"Scarecrow {i}");
            // The guest finds her, and cuts a scarecrow down.
            Assert.IsTrue(Until(() => b.Move == ShepherdMove.Found, 20f, () => guest.Horde.Damage(Herself(), 6f, byPlayer: true)));
            Assert.AreEqual(ShepherdMove.Found, a.Move);
            Assert.IsTrue(Until(() => b.Move is ShepherdMove.Herding, 20f));
            Assert.IsTrue(Until(() => b.Puppets.Exists(p => p.mood == ShepherdSim.Mood.Down), 20f, () => { if (b.Puppets[0].id >= 0) guest.Horde.Damage(b.Puppets[0].id, 30f, byPlayer: true); }));
            Assert.IsTrue(a.Puppets.Exists(p => p.mood == ShepherdSim.Mood.Down));
            Assert.IsTrue(Until(() => host.died > 0, 120f, () => { if (Herself() is >= 0 and var id) guest.Horde.Damage(id, 30f, byPlayer: true); }));
            Run(1f);
            Assert.AreEqual((1, 1), (host.died, guest.died));
            Assert.AreEqual(0, Bodies(guest));
        }

        [Test]
        public void AGuestSeesWhatTheShepherdThrowsAndWhatFalls()
        {
            Join();
            var hers = new List<ShepherdSim>();
            var c = config.campaign.shepherd;
            ShepherdSim Make(Machine m)
            {
                var s = new ShepherdSim(c, m.Horde, m.run.Shots, m.run.Strikes, Family(c.family));
                s.Lend(ShepherdSim.Poison | ShepherdSim.Decoys);
                m.run.AddBoss(5, s);
                hers.Add(s);
                return s;
            }
            // The host's world's been going a while before the guest's there to see it.
            var a = Make(host);
            Vector3 glade = new(c.glade.x, 0f, c.glade.y);
            host.goes = () => glade + Circling(6f)();
            Run(9f);
            var b = Make(guest);
            guest.goes = () => glade + Circling(8f, 150f, -5f)();
            Assert.IsTrue(Until(() => b.Move == ShepherdMove.Herding, 20f));
            int lobbed = 0, landed = 0, fell = 0, burst = 0;
            float astray = 0f;
            b.Fell += _ => fell++;
            b.DecoyBurst += _ => burst++;
            bool had = false;
            Run(16f, () =>
            {
                bool now_ = guest.run.Shots.Live.Any(s => s.burst > 0f);
                if (now_ && !had) lobbed++;
                had = now_;
                landed = Mathf.Max(landed, b.Pools.Count);
                if (b.Move == ShepherdMove.Herding && a.Move == ShepherdMove.Herding)
                    for (int i = 0; i < a.Puppets.Count; i++) if (a.Puppets[i].mood == b.Puppets[i].mood) astray = Mathf.Max(astray, (a.Puppets[i].at - b.Puppets[i].at).magnitude);
            });
            Assert.GreaterOrEqual(lobbed, 2, "It's seen coming");
            Assert.LessOrEqual(lobbed, 3, "And once each");
            Assert.Greater(landed, 0);
            Assert.Less(astray, 1.2f, "They walk the same way");
            // The guest hits the mound that isn't her.
            Assert.IsTrue(Until(() => b.Decoy >= 0 && b.Move == ShepherdMove.Herding, 20f));
            guest.run.Strikes.Along(b.Mounds[b.Decoy] + Vector3.up * 0.7f + Vector3.right * 3f, b.Mounds[b.Decoy] + Vector3.up * 0.7f, 0.3f);
            Run(1f);
            Assert.AreEqual(-1, a.Decoy);
            Assert.AreEqual(1, burst, "It goes off in the guest's face too");
            Assert.IsTrue(Until(() => b.Puppets.Exists(p => p.mood == ShepherdSim.Mood.Down), 20f, () => { if (b.Puppets[0].id >= 0) guest.Horde.Damage(b.Puppets[0].id, 30f, byPlayer: true); }));
            Run(0.5f);
            Assert.AreEqual(1, fell);
        }

        [Test]
        public void AMirageOnlyPopsOnce()
        {
            Join();
            var (a, b) = Story<CaravanRoad>("salt_caravan");
            Run(2f);
            int popped = 0;
            b.Popped += _ => popped++;
            b.Hail(b.Caravans[(b.Real + 1) % 3]);
            Run(105f);
            Assert.AreEqual(1, popped);
        }

        // Both bosses, where they really are. Each says once when it's beaten, the way the game does.
        void BothBosses(Machine m)
        {
            var c = config.campaign;
            var k = new KingSim(c.king, m.Horde, m.run.Shots, Family(c.king.family), called: true);
            m.run.AddBoss(4, k);
            k.Died += () => m.moves.Add((now, "king"));
            var s = new ShepherdSim(c.shepherd, m.Horde, m.run.Shots, m.run.Strikes, Family(c.shepherd.family));
            m.run.AddBoss(5, s);
            s.Died += () => m.moves.Add((now, "shepherd"));
        }

        static T Boss<T>(Machine m) where T : Fight => m.run.Bosses.OfType<T>().Single();

        /// <summary>The plan's test of the outer regions: guests can separate, trade places, reconnect and finish without resetting the host.</summary>
        [Test]
        public void TheySplitUpTradePlacesDropOutAndFinishAndTheHostNeverStartsAgain()
        {
            Join();
            foreach (var m in new[] { host, guest }) BothBosses(m);
            Vector3 court = Boss<KingSim>(host).Court, glade = new(config.campaign.shepherd.glade.x, 0f, config.campaign.shepherd.glade.y);
            Func<Vector3> AtCourt(float from) => () => court + Circling(9f, from)();
            Func<Vector3> AtGlade(float from) => () => glade + Circling(7f, from)();
            void ShootKing(Machine m, float hard = 1f) { foreach (var part in Boss<KingSim>(m).Segments) if (part.open && part.id >= 0) m.Horde.Damage(part.id, hard, byPlayer: true); }
            void ShootHer(Machine m, float hard = 0.5f)
            {
                var she = Boss<ShepherdSim>(m);
                for (int k = 0; k < m.Horde.Count; k++) if (m.Horde.Live[k] is var id && m.Horde.Driven[id] && (m.Horde.Position[id] - glade).magnitude < 60f && !she.Puppets.Exists(p => p.id == id)) { m.Horde.Damage(id, hard, byPlayer: true); return; }
            }
            var (world, his, hers) = (host.run, Boss<KingSim>(host), Boss<ShepherdSim>(host));

            // The host's at one end of the map, and the guest starts the King alone at the other.
            (host.goes, guest.goes) = (AtGlade(0f), AtCourt(0f));
            Run(1f);
            Boss<KingSim>(guest).Pull();
            Assert.IsTrue(Until(() => his.Fighting && hers.Fighting, 20f), "Two fights at once, a long way apart");
            Run(20f, () => { ShootKing(guest); ShootHer(host); });
            Assert.IsTrue(his.Fighting && hers.Fighting, $"{his.Move} {his.Health01} and {hers.Move} {hers.Health01}");
            Assert.AreEqual(his.Health01, Boss<KingSim>(guest).Health01, 0.05f, "The host has it as the guest left it, from the other end of the map");
            Assert.Less(his.Health01, 0.99f);
            Assert.Less(hers.Health01, 0.99f);

            // They swap. Neither fight starts again.
            (float k, float s) had = (his.Health01, hers.Health01);
            (host.goes, guest.goes) = (AtCourt(0f), AtGlade(0f));
            Run(12f, () => { ShootKing(host); ShootHer(guest); });
            Assert.LessOrEqual(his.Health01, had.k + 0.001f);
            Assert.LessOrEqual(hers.Health01, had.s + 0.001f);
            Assert.IsTrue(his.Fighting && hers.Fighting, $"{his.Move} {his.Health01} and {hers.Move} {hers.Health01}");
            Assert.AreEqual(hers.Health01, Boss<ShepherdSim>(guest).Health01, 0.05f);

            // The guest's connection goes. The host carries on, and the Shepherd gives up on nobody at all.
            guest.session.Dispose();
            guest = new Machine { goes = null, feet = glade };
            Run(6f, () => ShootKing(host));
            Assert.AreEqual(0, host.session.Others.Count, "They've gone");
            Assert.IsTrue(his.Fighting);
            float left = his.Health01;
            Assert.Less(left, 1f);

            // Back again, into the same fight.
            guest.session = new CoopSession(link.Guest(), cfg, Look("Guest"), "1");
            for (int i = 0; i < 120 && !guest.session.In; i++) { now += Dt; Frame(host); guest.session.Tick(now); }
            Assert.IsTrue(guest.session.In, "Let back in");
            World(guest);
            BothBosses(guest);
            guest.goes = AtCourt(140f);
            Run(1.5f);
            Assert.IsTrue(Boss<KingSim>(guest).Fighting, "It's as it was");
            Assert.AreEqual(his.Health01, Boss<KingSim>(guest).Health01, 0.05f);
            Assert.LessOrEqual(his.Health01, left + 0.001f);

            // And they finish the lot.
            Assert.IsTrue(Until(() => his.Move == KingMove.Dead, 240f, () =>
            {
                ShootKing(guest, 20f);
                if (his.Move == KingMove.Fleeing && Boss<KingSim>(guest).Move == KingMove.Fleeing) for (int k = 0; k < guest.Horde.Count; k++) if (guest.Horde.Live[k] is var id && guest.Horde.Driven[id] && (guest.Horde.Position[id] - court).magnitude < 90f && !Boss<ShepherdSim>(guest).Puppets.Exists(p => p.id == id)) { guest.Horde.Damage(id, 6f, byPlayer: true); break; }
            }), "The King");
            (host.goes, guest.goes) = (AtGlade(0f), AtGlade(120f));
            Assert.IsTrue(Until(() => hers.Move == ShepherdMove.Dead, 240f, () => { ShootHer(guest, 10f); ShootHer(host, 10f); }), "The Shepherd");
            Run(1f);
            CollectionAssert.AreEqual(new[] { "king", "shepherd" }, host.Names.ToArray(), "Once each");
            CollectionAssert.AreEqual(new[] { "king", "shepherd" }, guest.Names.ToArray());
            Assert.AreSame(world, host.run, "All in the world the host started with");
        }

        (T host, T guest) Story<T>(string id) where T : RoadSim
        {
            var here = JsonUtility.FromJson<RoadDef>(JsonUtility.ToJson(config.campaign.roads.sights.First(s => s.id == id)));
            Vector2 by = here.at;
            here.at = Vector2.zero;
            foreach (var r in here.routes) for (int i = 0; i < r.points.Count; i++) r.points[i] -= by;
            foreach (var s in here.spots) s.at -= by;
            var made = new List<T>();
            foreach (var m in new[] { host, guest })
            {
                var road = (T)RoadSim.Make(config.campaign.roads, here, m.Horde, m.run.Shots, config.families, done: false);
                m.run.Roads.Add(road);
                Assert.IsTrue(road.Together);
                m.run.Share(16, road);
                road.WasDone += () => { m.died++; m.session.Say("road/x", 1); };
                m.session.FlagHeard += (key, state) => road.DoneElsewhere(state == 2);
                made.Add(road);
            }
            (host.goes, guest.goes) = (Circling(4f), Circling(5f, 90f));
            return (made[0], made[1]);
        }

        [Test]
        public void AGuestCanDoTheStoriesToo()
        {
            Join();
            var (a, b) = Story<CaravanRoad>("salt_caravan");
            Run(2f);
            Assert.AreEqual(a.Real, b.Real);
            var wrong = b.Caravans[(b.Real + 1) % 3];
            b.Hail(wrong);
            Run(1f);
            Assert.IsTrue(wrong.popped && a.Caravans[(a.Real + 1) % 3].popped, "Gone, for both of them");
            b.Hail(b.Caravans[b.Real]);
            Run(1f);
            Assert.AreEqual((1, 1), (host.died, guest.died));
        }

        [Test]
        public void AGuestCanTurnTheMirrorsAndTheHorns()
        {
            Join();
            var (a, b) = Story<BeamRoad>("salt_mirrors");
            Run(1f);
            for (int i = 0; i < 12 && !b.Lit; i++)
            {
                foreach (var m in b.Mirrors) if (b.Sight.spots[m.spot].links[m.aim] is var to && (b.Sight.spots[to].kind is 0 or 3)) { b.Turn(m); break; }
                Run(0.6f);
                for (int k = 0; k < a.Mirrors.Count; k++) Assert.AreEqual(a.Mirrors[k].aim, b.Mirrors[k].aim, "The same way round");
            }
            Run(config.campaign.roads.beamHolds + 1f);
            Assert.AreEqual((1, 1), (host.died, guest.died));
            Join();
            var (c, d) = Story<HornsRoad>("root_horns");
            Run(1f);
            d.Turn(d.Horns[0]);
            Run(1f);
            c.Turn(c.Horns[1]);
            Run(1f);
            Assert.AreEqual(0b011, c.Mask);
            Assert.AreEqual(0b011, d.Mask);
        }

        [Test]
        public void TheyHearTheSameSongAndTheBeetlesInTheSamePlace()
        {
            Join();
            var (a, b) = Story<SongRoad>("root_song");
            Run(12f);
            Assert.AreEqual(a.Real, b.Real);
            CollectionAssert.AreEqual(a.Call, b.Call);
            b.Pick(b.Singers[b.Real]);
            Run(1f);
            Assert.AreEqual((1, 1), (host.died, guest.died));
            Join();
            var (c, d) = Story<EscortRoad>("root_beetle");
            host.goes = () => c.Beetle + Vector3.right * 3f;
            guest.goes = () => d.Beetle + Vector3.left * 3f;
            Run(8f);
            Assert.AreEqual(EscortRoad.Mood.Walking, c.Now);
            Assert.AreEqual(EscortRoad.Mood.Walking, d.Now);
            Assert.Greater(c.Gone, 10f);
            Assert.Less((c.Beetle - d.Beetle).magnitude, 1.5f);
        }

        static int Bodies(Machine m)
        {
            int n = 0;
            for (int k = 0; k < m.Horde.Count; k++) if (m.Horde.Driven[m.Horde.Live[k]]) n++;
            return n;
        }

        [Test]
        public void TheWormsTheSameWorm()
        {
            Join();
            var (a, b) = Road<WormRoad>(RoadKind.Worm);
            // Somebody walking about on the sand for him to feel.
            guest.goes = () => b.At + b.Forward * (6f + 5f * Mathf.Sin((float)now * 0.7f)) + b.Side * (3f * Mathf.Cos((float)now * 0.9f));
            float apart = 0f;
            SamePhases(r => r.Now, a, b, 45f, 6, 4, () => apart = Mathf.Max(apart, a.Buried && b.Buried ? (a.Position - b.Position).magnitude : 0f));
            Assert.Less(apart, 8f);
            Assert.Greater(guest.hurt, 0f, "He came up under them");
            Assert.AreEqual(0f, host.hurt);
        }

        [Test]
        public void AGuestBreaksAMirrorForEverybody()
        {
            Join();
            var (a, b) = Road<MirrorRoad>(RoadKind.Mirrors);
            (host.goes, guest.goes) = (Circling(6f), Circling(6f, 180f, -5f));
            Run(2f);
            int all = a.Birds.Count;
            Assert.AreEqual(all, b.Birds.Count);
            for (int i = 0; i < config.campaign.roads.mirrorHits; i++) { guest.run.Strikes.At(b.Mirrors[1].middle, 0.3f); Run(0.4f); }
            Assert.IsTrue(a.Mirrors[1].broken);
            Assert.IsTrue(b.Mirrors[1].broken);
            Assert.AreEqual(all - 1, a.Birds.Count);
            Assert.AreEqual(all - 1, b.Birds.Count);
            SamePhases(r => r.Now, a, b, 20f, 5, 2);
            Vector3 there = a.Birds.Find(x => x.Real).at, here = b.Birds.Find(x => x.Real).at;
            Assert.Less((there - here).magnitude, 4f, "The real one isn't the same one");
            guest.Horde.Damage(Real(b, guest), 1e4f, byPlayer: true, pastArmour: true);
            Run(1f);
            Assert.AreEqual(1, host.died);
            Assert.AreEqual(1, guest.died);
            Assert.AreEqual(0, Bodies(guest));
        }

        static int Real(MirrorRoad road, Machine m) => road.Birds.Find(b => b.Real).id;

        [Test]
        public void AGuestSetsTheTwinsOnEachOther()
        {
            Join();
            var (a, b) = Road<TwinsRoad>(RoadKind.Twins);
            guest.feet = b.At + b.Forward * 9f;
            host.feet = a.At - a.Forward * 9f;
            Run(1f);
            int spat = 0, spatHere = 0, splashed = 0;
            a.Spat += _ => spat++;
            b.Spat += _ => spatHere++;
            b.Splashed += _ => splashed++;
            guest.Horde.Damage(b.Pair[0].id, 5f, byPlayer: true, pastArmour: true);
            Until(() => host.died > 0, 60f);
            Run(1f);
            Assert.AreEqual(1, host.died);
            Assert.AreEqual(1, guest.died);
            Assert.Greater(spat, 3);
            Assert.AreEqual(spat, spatHere, 1);
            Assert.AreEqual(spat, splashed, 1);
            Assert.AreEqual(1, Bodies(guest));
            Assert.AreEqual(1, Bodies(host));
        }

        [Test]
        public void AGuestCrossesTheChoirForBoth()
        {
            Join();
            var (a, b) = Road<ChoirRoad>(RoadKind.Choir);
            float along = -14f;
            // Straight through, over the top of whatever they're singing.
            guest.goes = () => b.At + b.Forward * along + Vector3.up * 3f;
            Run(1f);
            Assert.AreEqual(b.Singers.Count, Bodies(guest));
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(a.Beat01 * 360f, b.Beat01 * 360f)), 90f, "They're singing different tunes");
            Until(() => along > 14f, 12f, () => along += 5f * Dt);
            Run(1f);
            Assert.IsTrue(a.Done);
            Assert.IsTrue(b.Done);
            Assert.AreEqual(1, guest.died);
        }

        [Test]
        public void AGuestHasTheCoverOffHim()
        {
            Join();
            var (a, b) = Road<PumpRoad>(RoadKind.Pump);
            guest.goes = () => b.Position + b.Facing * 4f;
            int lost = 0;
            b.Disarmed += (_, _) => lost++;
            Assert.IsTrue(Until(() => b.CanPull(guest.feet), 10f));
            b.Pull(guest.feet);
            Run(0.4f);
            Assert.IsFalse(a.Shielded);
            Assert.IsFalse(b.Shielded);
            Assert.AreEqual(1, lost);
            guest.goes = Circling(8f);
            float apart = 0f;
            SamePhases(r => r.Now, a, b, 20f, 4, 4, () => apart = Mathf.Max(apart, (a.Position - b.Position).magnitude));
            Assert.Less(apart, 5f);
            Until(() => host.died > 0, 40f, () => { if (Body(guest) >= 0) guest.Horde.Damage(Body(guest), 60f, byPlayer: true); });
            Run(1f);
            Assert.AreEqual(1, guest.died);
            Assert.IsTrue(b.Running);
        }

        [Test]
        public void AGuestShootsTheLatch()
        {
            Join();
            var (a, b) = Road<BeltRoad>(RoadKind.Belt);
            guest.feet = b.At + b.Forward * 9f;
            Run(1f);
            int broke = 0;
            b.Broke += () => broke++;
            Assert.IsTrue(Until(() => b.Up, 10f));
            guest.run.Strikes.At(b.Latch, 0.2f);
            Run(1f);
            Assert.IsTrue(a.Done);
            Assert.IsTrue(b.Done);
            Assert.AreEqual(1, broke);
        }

        [Test]
        public void TheBombsOnParadeAreTheHosts()
        {
            Join();
            var (a, b) = Road<ConvoyRoad>(RoadKind.Convoy);
            guest.feet = b.At + Vector3.Cross(Vector3.up, b.Forward) * 22f;
            Run(2f);
            int seen = 0;
            for (int k = 0; k < guest.Horde.Count; k++) if (guest.Horde.IsEcho(guest.Horde.Live[k])) seen++;
            Assert.AreEqual(config.campaign.roads.marcherCount, a.Marching);
            Assert.AreEqual(guest.Horde.Count, seen, "The guest's made some of its own");
            Assert.GreaterOrEqual(seen, a.Marching - 2);
            Assert.AreEqual(a.Marching, b.Marching);
            // As one goes under it.
            Assert.IsTrue(Until(() => Under(a.Pods[1].ground), 60f));
            guest.run.Strikes.At(b.Pods[1].at, 0.3f);
            Run(4f);
            Assert.Less(a.Marching, config.campaign.roads.marcherCount, "The guest's pod came down for nobody");
        }

        bool Under(Vector3 at)
        {
            for (int k = 0; k < host.Horde.Count; k++) if ((host.Horde.Position[host.Horde.Live[k]] - at).magnitude < 1.5f) return true;
            return false;
        }

        // ---------- in the rooms ----------

        static VaultConfig Rooms => AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset").campaign.vaults;

        (T host, T guest) Room<T>(VaultKind kind) where T : VaultSim
        {
            var made = new List<T>();
            foreach (var m in new[] { host, guest })
            {
                var room = (T)VaultSim.Make(Rooms, Rooms.rooms.Find(r => r.kind == kind), Vector3.zero, config.families);
                m.run.Vaults.Add(room);
                m.run.Share(64, room);
                room.WasSolved += () => { m.died++; m.session.Say("vault/x", 1); };
                m.session.FlagHeard += (_, _) => room.SolvedElsewhere();
                made.Add(room);
            }
            (host.feet, guest.feet) = (new Vector3(0f, 0f, 12f), new Vector3(0f, 0f, 2f));
            Run(0.5f);
            return (made[0], made[1]);
        }

        void SolvedForBoth(VaultSim a, VaultSim b)
        {
            Run(0.6f);
            Assert.IsTrue(a.Solved, "Not for the host");
            Assert.IsTrue(b.Solved, "Not for the guest");
            Assert.AreEqual(1, host.died);
            Assert.AreEqual(1, guest.died);
        }

        void Shoot(VaultSim room, int which, float wait = 0.25f)
        {
            guest.run.Strikes.At(room.Targets[which].at, 0.2f);
            Run(wait);
        }

        [Test]
        public void AGuestBreaksTheLungsFans()
        {
            Join();
            var (a, b) = Room<LungVault>(VaultKind.Lung);
            Assert.IsTrue(Until(() => a.Inward && b.Inward, 20f));
            Assert.AreEqual(a.Breath, b.Breath, 0.12f);
            Assert.IsTrue(Until(() => !a.Inward && !b.Inward, 20f));
            for (int i = 0; i < b.Targets.Count; i++) for (int k = 0; k < Rooms.fanHits; k++)
            {
                Until(() => !a.Inward && !b.Inward && b.Breath < 0.8f, 20f);
                Shoot(b, i);
            }
            SolvedForBoth(a, b);
        }

        [Test]
        public void AGuestLinesUpTheRings()
        {
            Join();
            var (a, b) = Room<RingsVault>(VaultKind.Rings);
            Assert.AreEqual(a.Wanted, b.Wanted);
            Assert.AreEqual(a.Turned, b.Turned);
            foreach (int i in new[] { 0, 2, 1 })
                for (int n = 0; n < 4 && !b.Right(i); n++) { b.Interact(b.Stands[i]); Run(0.3f); }
            SolvedForBoth(a, b);
        }

        [Test]
        public void AGuestSingsItBack()
        {
            Join();
            var (a, b) = Room<ChoirVault>(VaultKind.Choir);
            for (int r = 0; r < Rooms.tune.Length; r++)
            {
                Assert.IsTrue(Until(() => !a.Singing && !b.Singing && a.Round == r && b.Round == r, 30f), "Round " + r);
                Assert.AreEqual(a.Tune, b.Tune);
                foreach (int n in b.Tune.ToList()) Shoot(b, n, 0.55f);
            }
            SolvedForBoth(a, b);
        }

        [Test]
        public void AGuestCarriesTheCanister()
        {
            Join();
            var (a, b) = Room<MailVault>(VaultKind.Mail);
            int burst = 0;
            b.Burst += _ => burst++;
            guest.feet = b.Start;
            Run(0.3f);
            b.Interact(guest.feet);
            Run(0.4f);
            Assert.IsTrue(b.Mine);
            Assert.IsTrue(a.Carried);
            Assert.IsFalse(a.Mine, "It's the guest who has it");
            Assert.AreEqual(1f, a.Burden, "Only whoever's carrying it is slowed down");
            Assert.Less(b.Burden, 1f);
            var way = new List<Vector3>(b.Pools) { new(0f, 0f, -10f) };
            float pace = config.campaign.player.moveSpeed * Rooms.carryPace;
            foreach (var goal in way)
            {
                Until(() => (goal - guest.feet).magnitude < 0.2f, 30f, () => guest.feet = Vector3.MoveTowards(guest.feet, goal, pace * Dt));
                Assert.Less((a.Canister - b.Canister).magnitude, 1.5f);
                if (goal != way[^1]) Run(Rooms.coolSeconds);
            }
            Assert.AreEqual(0, burst);
            SolvedForBoth(a, b);
        }

        [Test]
        public void TheBroodIsTheHosts()
        {
            Join();
            var (a, b) = Room<NurseryVault>(VaultKind.Nursery);
            for (int w = 0; w < Rooms.broodWaves.Length; w++)
            {
                Assert.IsTrue(Until(() => a.Wave == w && b.Wave == w, 20f), "Wave " + w);
                Run(0.5f);
                Assert.AreEqual(Rooms.broodWaves[w], host.Horde.Count);
                Assert.AreEqual(Rooms.broodWaves[w], guest.Horde.Count);
                for (int k = guest.Horde.Count - 1; k >= 0; k--) guest.Horde.Damage(guest.Horde.Live[k], 1e4f, byPlayer: true, pastArmour: true);
                Run(0.5f);
                Assert.AreEqual(0, host.Horde.Count);
            }
            Run(Rooms.waveRest + 0.5f);
            SolvedForBoth(a, b);
        }

        [Test]
        public void AGuestGetsThroughTheShadeAndBringsDownTheSpill()
        {
            Join();
            var (a, b) = Room<ShadeVault>(VaultKind.Shade);
            Run(6f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(a.Angle, b.Angle)), 12f);
            guest.feet = new Vector3(0f, 0f, -10.5f);
            SolvedForBoth(a, b);

            TearDown();
            SetUp();
            Join();
            var (c, d) = Room<SpillVault>(VaultKind.Spill);
            guest.feet = new Vector3(4f, 0f, 0f);
            Run(5f);
            Assert.Greater(guest.hurt, 0f, "The floor's live");
            Assert.AreEqual(0f, host.hurt, "The host's by the door");
            for (int i = 0; i < d.Targets.Count; i++) for (int k = 0; k < Rooms.chainHits; k++) Shoot(d, i);
            SolvedForBoth(c, d);
        }

        [Test]
        public void EverythingInAFightCanBeSent()
        {
            var kinds = typeof(IShared).Assembly.GetTypes().Where(t => typeof(IShared).IsAssignableFrom(t) && !t.IsAbstract && !t.IsDefined(typeof(OwnAttribute), false)).ToList();
            Assert.GreaterOrEqual(kinds.Count, 18);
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
