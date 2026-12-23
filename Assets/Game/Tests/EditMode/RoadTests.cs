using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>What's on the roads, without graphics.</summary>
    public class RoadTests
    {
        const float Dt = 1f / 60f;
        GameConfig config;
        RoadConfig cfg;
        RunSim run;

        [SetUp]
        public void SetUp()
        {
            config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            cfg = config.campaign.roads;
            run = new RunSim(config, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            run.Shots = new HostileShots(run.Horde);
        }

        T Make<T>() where T : RoadSim
        {
            var kind = typeof(T) == typeof(BellRoad) ? RoadKind.Bell : typeof(T) == typeof(ConvoyRoad) ? RoadKind.Convoy : typeof(T) == typeof(CapsRoad) ? RoadKind.Caps : typeof(T) == typeof(TwinsRoad) ? RoadKind.Twins : typeof(T) == typeof(PumpRoad) ? RoadKind.Pump : typeof(T) == typeof(ChoirRoad) ? RoadKind.Choir : typeof(T) == typeof(WormRoad) ? RoadKind.Worm : typeof(T) == typeof(BeltRoad) ? RoadKind.Belt : typeof(T) == typeof(MirrorRoad) ? RoadKind.Mirrors : typeof(T) == typeof(PlumeRoad) ? RoadKind.Plume : RoadKind.Puffer;
            // The same sight round the middle of the test arena.
            var real = cfg.sights.First(s => s.kind == kind);
            var here = new RoadDef { id = real.id, kind = kind, yaw = real.yaw, path = real.path.Select(p => p - real.at).ToList() };
            var road = (T)RoadSim.Make(cfg, here, run.Horde, run.Shots, config.families, done: false);
            run.Roads.Add(road);
            return road;
        }

        void Step(Vector3 at, float seconds = Dt)
        {
            for (float t = 0f; t < seconds; t += Dt) { run.Health.Heal(200f); run.Tick(Dt, at, at + Vector3.up, null); }
        }

        [Test]
        public void EverySightHasAnIdAndSomethingToSay()
        {
            Assert.AreEqual(cfg.sights.Count, cfg.sights.Select(s => s.id).Distinct().Count());
            foreach (var s in cfg.sights)
            {
                Assert.IsNotEmpty(s.id);
                Assert.IsNotEmpty(s.hint, s.id);
                Assert.IsNotEmpty(s.doneTitle, s.id);
            }
        }

        [Test]
        public void TheBellStunsWhateverHearsItAndNeedsAMomentAfter()
        {
            var bell = Make<BellRoad>();
            Vector3 at = bell.At + Vector3.forward * 12f;
            Step(at);
            Assert.AreEqual(cfg.bellGuardCount, run.Horde.Count);
            int rings = 0;
            bell.Rang += _ => rings++;
            run.Strikes.At(bell.Middle, 0.3f);
            Step(at);
            Assert.AreEqual(1, rings);
            Assert.IsTrue(bell.Done);
            for (int k = 0; k < run.Horde.Count; k++) Assert.Greater(run.Horde.StunLeft[run.Horde.Live[k]], 1f);
            run.Strikes.At(bell.Middle, 0.3f);
            Step(at);
            Assert.AreEqual(1, rings, "Still humming");
        }

        [Test]
        public void TheLatchOnlyGoesWhileTheStampsUp()
        {
            var belt = Make<BeltRoad>();
            Vector3 at = belt.At + belt.Forward * 10f;
            int clangs = 0;
            belt.Clanged += _ => clangs++;
            Step(at);
            while (belt.Up || belt.Beat > cfg.stampUp.x * 0.5f) Step(at);
            run.Strikes.At(belt.Latch, 0.3f);
            Step(at);
            Assert.AreEqual(1, clangs);
            Assert.IsFalse(belt.Done);
            while (!belt.Up) Step(at);
            // The usual way: a shot from the road.
            Vector3 from = at + Vector3.up * 1.5f, way = (belt.Latch - from).normalized;
            run.Bullets.Fire(from, way * 90f, 1f, 0.1f, 1f);
            Step(at, 0.3f);
            Assert.IsTrue(belt.Done);
            float gone = belt.Travelled;
            Step(at, 1f);
            Assert.AreEqual(gone, belt.Travelled, "It stops for good");
        }

        [Test]
        public void OnlyOneOfTheBirdsIsThere()
        {
            var road = Make<MirrorRoad>();
            Step(road.At);
            Assert.AreEqual(cfg.mirrors.Count + 1, road.Birds.Count);
            foreach (var b in road.Birds.FindAll(b => !b.Real)) run.Horde.Damage(b.id, 1e5f, byPlayer: true);
            Step(road.At, 0.1f);
            Assert.AreEqual(cfg.mirrors.Count + 1, road.Birds.Count, "There's nothing there to hurt");
            Assert.IsFalse(road.Done);
            run.Horde.Damage(road.Birds.Find(b => b.Real).id, 1e5f, byPlayer: true);
            Step(road.At, 0.1f);
            Assert.IsTrue(road.Done);
            Assert.AreEqual(0, run.Horde.Count);
        }

        [Test]
        public void ABrokenMirrorIsOneBirdLess()
        {
            var road = Make<MirrorRoad>();
            Step(road.At);
            for (int i = 0; i < cfg.mirrorHits; i++) { run.Strikes.At(road.Mirrors[1].middle, 0.2f); Step(road.At, 0.15f); }
            Assert.IsTrue(road.Mirrors[1].broken);
            Assert.AreEqual(cfg.mirrors.Count, road.Birds.Count);
            Assert.IsTrue(road.Birds.Exists(b => b.Real));
        }

        [Test]
        public void TheDiveHurtsOnceAndCanBeWalkedOutOf()
        {
            foreach (bool move in new[] { false, true })
            {
                SetUp();
                var road = Make<MirrorRoad>();
                Vector3 at = road.At;
                int hits = 0;
                while (road.Now != MirrorRoad.Phase.Rearing) Step(at);
                while (road.Now != MirrorRoad.Phase.Climbing)
                {
                    if (move && road.Now == MirrorRoad.Phase.Rearing && road.T > cfg.vainFollows) at += Vector3.right * (6f * Dt);
                    if (move && road.Now == MirrorRoad.Phase.Diving) at += Vector3.right * (6f * Dt);
                    Step(at);
                    hits += run.Horde.PlayerHits.Count;
                }
                Assert.AreEqual(move ? 0 : 1, hits);
            }
        }

        [Test]
        public void TheBirdsLetYouGo()
        {
            var road = Make<MirrorRoad>();
            Step(road.At);
            Vector3 far = road.At + Vector3.right * (cfg.vainMinds + 8f);
            while (road.Now != MirrorRoad.Phase.Circling) Step(far);
            for (float t = 0f; t < cfg.vainCircles.y + 2f; t += Dt)
            {
                Step(far);
                Assert.AreEqual(MirrorRoad.Phase.Circling, road.Now);
            }
        }

        [Test]
        public void AGrateThrowsYouOverTheSporesAndShutItDoesnt()
        {
            var road = Make<PlumeRoad>();
            Vector3 speed = Vector3.zero;
            float seconds = 0f;
            road.Flung += (v, t) => (speed, seconds) = (v, t);
            Step(road.Grate(0));
            Assert.Greater(seconds, 0.5f);
            Vector3 land = road.Grate(0) + speed * seconds + Vector3.down * (0.5f * road.Gravity * seconds * seconds);
            Assert.Less((land - (road.Grate(1) + road.Way * cfg.plumePast)).magnitude, 0.6f);
            Assert.IsFalse(road.Among(land), "Clear of the lot");
            Assert.IsTrue(road.Done && road.Otherwise);
            seconds = 0f;
            road.Pull();
            Step(road.Grate(1), 1.5f);
            Assert.AreEqual(0f, seconds, "Shut");
        }

        [Test]
        public void TheSporesHurtUntilTheGratesAreShut()
        {
            var road = Make<PlumeRoad>();
            Vector3 middle = (road.Grate(0) + road.Grate(1)) * 0.5f;
            int coughs = 0;
            for (float t = 0f; t < cfg.sporeEvery * 4.2f; t += Dt) { Step(middle); coughs += run.Horde.PlayerHits.Count; }
            Assert.AreEqual(4, coughs);
            Assert.IsFalse(road.Among(middle + Vector3.up * (cfg.sporeTall + 0.5f)), "They don't come up this high");
            road.Pull();
            Assert.IsTrue(road.Done && !road.Otherwise);
            coughs = 0;
            for (float t = 0f; t < 3f; t += Dt) { Step(middle); coughs += run.Horde.PlayerHits.Count; }
            Assert.AreEqual(0, coughs);
        }

        [Test]
        public void OnePodTakesTheWholeConvoy()
        {
            var convoy = Make<ConvoyRoad>();
            Vector3 at = convoy.At + Vector3.right * 20f;
            Step(at);
            Assert.AreEqual(cfg.marcherCount, convoy.Marching);
            // Until the middle of the line is under a pod.
            bool shot = false;
            for (float t = 0f; t < 60f && !shot; t += Dt)
            {
                Step(at);
                int under = 0;
                for (int k = 0; k < run.Horde.Count; k++) if ((run.Horde.Position[run.Horde.Live[k]] - convoy.Pods[1].ground).magnitude < 3f) under++;
                if (under < 2) continue;
                run.Strikes.At(convoy.Pods[1].at, 0.3f);
                shot = true;
            }
            Assert.IsTrue(shot);
            Step(at, 6f);
            Assert.AreEqual(0, convoy.Marching);
            Assert.IsTrue(convoy.Done);
        }

        [Test]
        public void TooCloseAndTheyBreakRanks()
        {
            var convoy = Make<ConvoyRoad>();
            Step(convoy.At + Vector3.right * 20f);
            bool broke = false;
            convoy.Broke += () => broke = true;
            Step(run.Horde.Position[run.Horde.Live[0]] + Vector3.right * 2f, 0.1f);
            Assert.IsTrue(broke);
            Assert.AreEqual(0, convoy.Marching);
            for (int k = 0; k < run.Horde.Count; k++) Assert.IsFalse(run.Horde.Led[run.Horde.Live[k]]);
            Assert.IsTrue(run.Horde.Awake[run.Horde.Live[0]]);
        }

        [Test]
        public void GoneLongEnoughTheyMarchAgain()
        {
            var convoy = Make<ConvoyRoad>();
            Vector3 near = convoy.At + Vector3.right * 20f, far = convoy.At + Vector3.right * 400f;
            Step(near);
            Step(far, cfg.resetSeconds + 1f);
            Assert.AreEqual(0, run.Horde.Count, "Nobody there to see them");
            Step(near);
            Assert.AreEqual(cfg.marcherCount, convoy.Marching);
        }

        [Test]
        public void ACapThrowsYouOntoTheNext()
        {
            var caps = Make<CapsRoad>();
            var player = AssetDatabase.LoadAssetAtPath<PlayerConfig>("Assets/Game/Data/CampaignPlayer.asset");
            caps.Gravity = player.gravity;
            var motor = new PlayerMotor(player);
            caps.Flung += (speed, seconds) => motor.Fling(speed, seconds);
            Vector3 way = (caps.Cap(1) - caps.Cap(0)).normalized, at = caps.Cap(0) - way * 4f;
            bool grounded = true;
            int landed = 0;
            for (float t = 0f; t < 20f && landed < caps.Count; t += Dt)
            {
                motor.Tick(Dt, new MotorInput { wishDir = grounded ? way : Vector3.zero }, grounded, way);
                at += motor.Velocity * Dt;
                grounded = at.y <= 0f;
                if (grounded) at.y = 0f;
                Step(at);
                for (int i = 0; i < caps.Count; i++) if (i == landed && caps.Sprung[i] < Dt * 0.5f) landed++;
            }
            Assert.AreEqual(caps.Count, landed, "Every cap in turn, without touching the ground");
            Assert.IsTrue(caps.Done);
        }

        [Test]
        public void HitOneCacheAndTheyFinishItThemselves()
        {
            var twins = Make<TwinsRoad>();
            Vector3 at = twins.At + twins.Forward * 14f;
            Step(at, 2f);
            Assert.IsFalse(twins.Angry, "They only look at each other");
            run.Horde.Damage(twins.Pair[0].id, 5f, byPlayer: true);
            Step(at, 30f);
            Assert.IsTrue(twins.Done);
            Assert.AreNotEqual(twins.Alive(0), twins.Alive(1), "One of them's left");
        }

        [Test]
        public void TheChoirCanBeCrossedInTheRests()
        {
            var choir = Make<ChoirRoad>();
            Assert.AreEqual(ChoirRoad.Lanes, cfg.parts.Count);
            foreach (var p in cfg.parts) { Assert.AreEqual(cfg.parts[0].Length, p.Length); StringAssert.Contains(".", p); }
            // Walks from one end to the other, stopping short of a lane that's about to be shaken.
            float z = cfg.laneGap + cfg.laneWide + 3f, end = -z;
            int hits = 0;
            run.Health.Damaged += _ => hits++;
            Vector3 At() => choir.At + choir.Forward * z;
            Step(At());
            for (float t = 0f; t < 60f && !choir.Done; t += Dt)
            {
                bool go = true;
                for (int i = 0; i < ChoirRoad.Lanes; i++)
                {
                    float gap = z - (i - 1) * cfg.laneGap - cfg.laneWide * 0.5f;
                    if (gap is < 0f or > 0.5f) continue;   // not standing at the edge of this one
                    // A rest now and for the next beat is long enough to run it.
                    go = Clear(i) && choir.Beat01 < 0.25f;
                }
                if (go) z = Mathf.MoveTowards(z, end, 9f * Dt);
                now += Dt;
                Step(At());
            }
            Assert.IsTrue(choir.Done);
            Assert.IsFalse(choir.Otherwise);
            Assert.AreEqual(0, hits, "In the rests, nothing touches you");

            bool Clear(int lane)
            {
                int beat = Mathf.FloorToInt(now / cfg.beatSeconds);
                string part = cfg.parts[lane];
                return part[(beat + 1) % part.Length] == '.';
            }
        }
        float now = Dt;

        [Test]
        public void TheWormFeelsFeetOnSandButNotOnTheSlabs()
        {
            var worm = Make<WormRoad>();
            Assert.GreaterOrEqual(worm.Slabs.Count, 4);
            Vector3 slab = worm.Slabs[2];
            Assert.IsFalse(worm.Feels(slab));
            Step(slab, 12f);
            Assert.AreEqual(WormRoad.Phase.Roaming, worm.Now, "Nobody there, as far as he knows");
            Vector3 sand = slab + worm.Side * 3.2f;
            Assert.IsTrue(worm.Feels(sand));
            bool up = false;
            worm.Erupted += _ => up = true;
            Step(sand, 12f);
            Assert.IsTrue(up);
        }

        [Test]
        public void TheWormCanBeBaitedThroughTheCart()
        {
            var worm = Make<WormRoad>();
            Assert.IsTrue(worm.Feels(worm.Cart), "It's in his sand");
            foreach (var s in worm.Slabs) Assert.Greater((s - worm.Cart).magnitude, 2f, "Not under a slab");
            Step(worm.Cart, 25f);
            Assert.IsTrue(worm.Done);
            Assert.IsFalse(worm.Otherwise);
            Assert.AreEqual(WormRoad.Phase.Gone, worm.Now, "Off with it on his head");
            Assert.AreEqual(0, run.Horde.Count);
        }

        [Test]
        public void ThereIsASlabWithinASprintOfTheNext()
        {
            var worm = Make<WormRoad>();
            for (int i = 1; i < worm.Slabs.Count; i++) Assert.Less((worm.Slabs[i] - worm.Slabs[i - 1]).magnitude, 14f);
        }

        [Test]
        public void OrTheChoirCanBeMadeToStop()
        {
            var choir = Make<ChoirRoad>();
            Vector3 at = choir.At + choir.Forward * 20f;
            Step(at);
            foreach (var s in choir.Singers) run.Horde.Damage(s.id, 1e5f, byPlayer: true);
            Step(at, 0.1f);
            Assert.IsTrue(choir.Done);
            Assert.IsTrue(choir.Otherwise);
        }

        // Fires a gun with these parts at the pump's crab, moving like this, and says how long he lasted.
        float Beat(PumpRoad pump, System.Func<float, Vector3> where, System.Action<Vector3> also = null, float most = 150f)
        {
            for (float t = 0f; t < most; t += Dt)
            {
                if (pump.Done) return t;
                Vector3 at = where(t);
                int id = -1;
                for (int k = 0; k < run.Horde.Count; k++) if (run.Horde.Driven[run.Horde.Live[k]]) id = run.Horde.Live[k];
                var gun = GunInput.None;
                if (id >= 0) (gun.trigger, gun.aimEnemy, gun.aimPoint) = (true, id, run.Horde.Center(id));
                also?.Invoke(at);
                run.Health.Heal(200f);
                run.Tick(Dt, at, at + Vector3.up * 1.2f, null, gun);
            }
            return -1f;
        }

        [Test]
        public void ThreeBuildsSolveThePump()
        {
            // The plan's own test. One: no parts at all, just running rings round him.
            var pump = Make<PumpRoad>();
            float angle = 0f;
            float circling = Beat(pump, t =>
            {
                angle += 9f / 7f * Dt;
                return pump.Position + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 7f;
            });
            Assert.Greater(circling, 0f, "A bare gun from behind");

            // Two: Bomb Sacs, from right in front of him.
            SetUp();
            run.Mutations.SetLevel(run.Mutations.IndexOf(config.bombSacs), 2);
            pump = Make<PumpRoad>();
            float bombs = Beat(pump, t => pump.Position + pump.Facing * 8f);
            Assert.Greater(bombs, 0f, "Blasts go round the shield");

            // Three: something to pull the shield off with, then anything.
            SetUp();
            pump = Make<PumpRoad>();
            bool pulled = false;
            float pulling = Beat(pump, t => pump.Position + pump.Facing * 8f, at => { if (pump.CanPull(at)) { pulled = true; pump.Pull(at); } });
            Assert.IsTrue(pulled);
            Assert.Greater(pulling, 0f, "Without the shield");
            Debug.Log($"The pump: circling {circling:F0} s, bombs {bombs:F0} s, pulling {pulling:F0} s");

            // And what doesn't: shooting at the shield.
            SetUp();
            pump = Make<PumpRoad>();
            Assert.Less(Beat(pump, t => pump.Position + pump.Facing * 8f, most: 40f), 0f, "He'd have to be dazed, and there's nothing here to run into");
        }

        [Test]
        public void TheKitTakesTheirBestSpeciesToTheSecondRankOnce()
        {
            string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "roguelike_kit_tests_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var s = Campaign.CampaignSession.LoadOrCreate(new Campaign.SaveStore(root), config.campaign);
                int need = config.campaign.researchForRank[1];
                s.Character.AddResearch("frog", need - 5);
                s.Character.AddResearch("crab", 3);
                s.Character.AddResearch("bomb", need + 4);
                Assert.AreEqual("frog", s.UseKit("pump"));
                Assert.AreEqual(need, s.Character.Research("frog"));
                Assert.AreEqual(need + 4, s.Character.Research("bomb"));
                Assert.IsNull(s.UseKit("pump"), "There was one kit");
                Assert.AreEqual(3, s.Character.Research("crab"));
            }
            finally { if (System.IO.Directory.Exists(root)) System.IO.Directory.Delete(root, true); }
        }

        [Test]
        public void ThePullersAreRealParts()
        {
            Assert.IsNotEmpty(cfg.plugPullers);
            foreach (var m in cfg.plugPullers) Assert.GreaterOrEqual(run.Mutations.IndexOf(m), 0);
        }

        [Test]
        public void ThePufferIsOnlySoftWhenItsEmpty()
        {
            var puffer = Make<PufferRoad>();
            Vector3 at = puffer.At + Vector3.forward * 15f;
            Step(at);
            Step(at);
            Assert.AreEqual(PufferRoad.Phase.Filling, puffer.Now);
            int id = run.Horde.Live[0];
            Assert.AreEqual(cfg.pufferRound, run.Horde.Softness[id] * cfg.puffer.damageTakenMultiplier, 0.01f);
            int volleys = 0;
            puffer.Volleyed += () => volleys++;
            for (float t = 0f; t < 6f && puffer.Now != PufferRoad.Phase.Flat; t += Dt) Step(at);
            Assert.AreEqual(cfg.pufferRings, volleys);
            Step(at);
            Assert.AreEqual(cfg.pufferSoft, run.Horde.Softness[id] * cfg.puffer.damageTakenMultiplier, 0.01f);
            run.Horde.Damage(id, 1e6f, byPlayer: true);
            Step(at);
            Assert.IsTrue(puffer.Done);
        }
    }
}
