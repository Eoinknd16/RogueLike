using System;
using System.Collections.Generic;
using NUnit.Framework;
using Roguelike.Campaign;
using Roguelike.Net;
using UnityEngine;
using Pose = Roguelike.Net.Pose;
using UnityEngine.TestTools;

namespace Roguelike.Tests
{
    public class CoopTests
    {
        const float Step = 1f / 60f;
        CoopConfig cfg;
        double now;

        [SetUp]
        public void SetUp()
        {
            cfg = ScriptableObject.CreateInstance<CoopConfig>();
            now = 100.0;
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(cfg);

        static PlayerLook Look(string name)
        {
            var look = new PlayerLook { name = name, hero = "scavenger", level = 4 };
            look.build.pattern = "crab_shotgun";
            look.build.fitted.Add(new FittedGraft { mount = "mouth", graftId = "frog_tongue", rank = 2 });
            return look;
        }

        CoopSession Host(MemoryLink link, string version = "1")
        {
            var world = new WorldRecord { worldId = "w" };
            world.Set("vault/dry_lock", 1);
            return new CoopSession(link, cfg, Look("Host"), version) { Greeting = () => new Welcome { world = world, at = new Vector3(3f, 1f, -8f), yaw = 90f } };
        }

        CoopSession Guest(MemoryLink host, string name, string version = "1") => new(host.Guest(), cfg, Look(name), version);

        void Run(float seconds, params CoopSession[] all)
        {
            for (float t = 0f; t < seconds; t += Step)
            {
                now += Step;
                foreach (var s in all) s.Tick(now);
            }
        }

        static Pose At(double time, Vector3 at, Vector3 velocity = default) => new() { time = time, at = at, velocity = velocity, health = 1f };

        [Test]
        public void MessagesComeOutAsTheyWentIn()
        {
            var p = new Packer();
            p.Start(7).Bool(true).UShort(51234).Short(-1234f).Int(-70000).Float(3.25f).Vector(new Vector3(1f, -2f, 900.5f)).Angle(-90f).Share(0.5f).Text("Pip\u00e9");
            var u = new Unpacker().Open(p.Message);
            Assert.AreEqual(7, u.Byte());
            Assert.IsTrue(u.Bool());
            Assert.AreEqual(51234, u.UShort());
            Assert.AreEqual(-1234, u.Short());
            Assert.AreEqual(-70000, u.Int());
            Assert.AreEqual(3.25f, u.Float());
            Assert.AreEqual(new Vector3(1f, -2f, 900.5f), u.Vector());
            Assert.AreEqual(270f, u.Angle(), 0.01f);
            Assert.AreEqual(0.5f, u.Share(), 0.01f);
            Assert.AreEqual("Pip\u00e9", u.Text());
            Assert.AreEqual(0, u.Left);
            Assert.Throws<BadMessage>(() => u.Byte());
        }

        [Test]
        public void AGuestGetsInAndIsHandedTheHostsWorld()
        {
            var link = MemoryLink.Host(0.05f);
            using var host = Host(link);
            using var guest = Guest(link, "Bo");
            Welcome got = null;
            guest.Welcomed += w => got = w;
            Run(1f, host, guest);

            Assert.IsTrue(guest.In);
            Assert.AreEqual(1, guest.Me);
            Assert.AreEqual(1, got.world.Get("vault/dry_lock"));
            Assert.AreEqual(new Vector3(3f, 1f, -8f), got.at);
            Assert.AreEqual(90f, got.yaw, 0.01f);
            Assert.AreEqual("Bo", host.Player(1).Look.name);
            Assert.IsTrue(guest.Player(0).Look.SameAs(host.MyLook), "the host as the guest sees them");
        }

        [Test]
        public void EverybodySeesEverybody()
        {
            var link = MemoryLink.Host(0.03f, 0.02f, 0.1f);
            using var host = Host(link);
            using var a = Guest(link, "Ann");
            Run(0.5f, host, a);
            using var b = Guest(link, "Bo");
            Run(0.5f, host, a, b);
            Assert.AreEqual(2, host.Others.Count);
            Assert.AreEqual("Bo", a.Player(b.Me).Look.name);
            Assert.AreEqual("Ann", b.Player(a.Me).Look.name);

            // One runs about; the others see it, whoever they are.
            for (int i = 0; i < 60; i++)
            {
                if (a.PoseDue) a.Say(At(now, new Vector3(i * 0.1f, 0f, 5f), new Vector3(6f, 0f, 0f)));
                Run(Step, host, a, b);
            }
            Assert.IsTrue(host.Player(a.Me).Track.Any);
            Assert.AreEqual(5f, b.Player(a.Me).Track.Newest.at.z);
            Assert.Greater(b.Player(a.Me).Track.Newest.at.x, 4f);

            var changed = Look("Ann");
            changed.build.pattern = "bone_sniper";
            a.Wear(changed);
            a.Say(new Shot { time = now, at = Vector3.one, good = true });
            Run(0.3f, host, a, b);
            Assert.AreEqual("bone_sniper", b.Player(a.Me).Look.build.pattern);
            Assert.AreEqual(1, b.Player(a.Me).Shots.Count);
            Assert.AreEqual(1, host.Player(a.Me).Shots.Count);

            a.Dispose();
            Run(0.3f, host, b);
            Assert.AreEqual(1, host.Others.Count);
            Assert.IsNull(b.Player(1));
        }

        [Test]
        public void AChangeToTheWorldReachesEverybodyOnce()
        {
            var link = MemoryLink.Host(0.03f);
            using var host = Host(link);
            using var a = Guest(link, "Ann");
            using var b = Guest(link, "Bo");
            Run(0.5f, host, a, b);
            var heard = new List<string>();
            host.FlagHeard += (k, s) => heard.Add($"host {k}={s}");
            a.FlagHeard += (k, s) => heard.Add($"a {k}={s}");
            b.FlagHeard += (k, s) => heard.Add($"b {k}={s}");
            a.Say("road/bell", 2);
            Run(0.3f, host, a, b);
            CollectionAssert.AreEquivalent(new[] { "host road/bell=2", "b road/bell=2" }, heard);
        }

        [Test]
        public void TheHostKeepsTheTime()
        {
            var link = MemoryLink.Host(0.03f);
            using var host = Host(link);
            var sky = new SkyRecord { started = true, hour = 23.5f, day = 2, weather = "storm", weatherLeft = 40f };
            host.Sky = () => sky;
            using var guest = Guest(link, "Bo");
            SkyRecord heard = null;
            guest.SkyHeard += s => heard = s;
            Run(0.5f, host, guest);
            Assert.AreEqual(23.5f, heard.hour);
            Assert.AreEqual("storm", heard.weather);
            // A change of weather doesn't wait its turn.
            sky.weather = "clear";
            Run(0.1f, host, guest);
            Assert.AreEqual("clear", heard.weather);
        }

        [Test]
        public void SomeoneOnAnotherVersionIsToldWhy()
        {
            var link = MemoryLink.Host();
            using var host = Host(link, "2");
            using var guest = Guest(link, "Bo", "1");
            string why = null;
            guest.Ended += w => why = w;
            Run(0.5f, host, guest);
            StringAssert.Contains("version", why);
            Assert.AreEqual(0, host.Others.Count);
        }

        [Test]
        public void AFullGameStaysFull()
        {
            cfg.mostPlayers = 2;
            var link = MemoryLink.Host();
            using var host = Host(link);
            using var a = Guest(link, "Ann");
            Run(0.3f, host, a);
            using var b = Guest(link, "Bo");
            string why = null;
            b.Ended += w => why = w;
            Run(0.3f, host, a, b);
            StringAssert.Contains("full", why);
            Assert.AreEqual(1, host.Others.Count);
        }

        [Test]
        public void NobodyHomeGivesUp()
        {
            var link = MemoryLink.Host();
            using var guest = Guest(link, "Bo");
            string why = null;
            guest.Ended += w => why = w;
            Run(cfg.knockSeconds + 1f, guest);
            Assert.IsNotNull(why);
        }

        [Test]
        public void TheHostLeavingEndsIt()
        {
            var link = MemoryLink.Host();
            var host = Host(link);
            using var guest = Guest(link, "Bo");
            Run(0.3f, host, guest);
            string why = null;
            CoopPlayer left = null;
            guest.Ended += w => why = w;
            guest.Left += p => left = p;
            host.Dispose();
            Run(0.3f, guest);
            StringAssert.Contains("host", why);
            Assert.AreEqual(0, left.Slot);
            Assert.AreEqual(0, guest.Others.Count);
        }

        [Test]
        public void SomeoneWhoGoesQuietIsLetGo()
        {
            var link = MemoryLink.Host();
            using var host = Host(link);
            using var guest = Guest(link, "Bo");
            Run(0.3f, host, guest);
            guest.Say(At(now, Vector3.zero));
            Run(0.2f, host, guest);
            Run(cfg.silentSeconds + 1f, host);
            Assert.AreEqual(0, host.Others.Count);
        }

        // Rubbish from a guest gets that guest thrown out, and nobody else is any the worse.
        [Test]
        public void NonsenseIsShownTheDoor()
        {
            LogAssert.ignoreFailingMessages = true;
            var link = MemoryLink.Host();
            using var host = Host(link);
            using var good = Guest(link, "Ann");
            Run(0.3f, host, good);
            var rng = new System.Random(3);
            for (int n = 0; n < 200; n++)
            {
                var bad = link.Guest();
                var junk = new byte[rng.Next(0, 90)];
                rng.NextBytes(junk);
                if (junk.Length > 0 && n % 3 == 0) junk[0] = (byte)rng.Next(1, 12);
                bad.Send(0, new ArraySegment<byte>(junk), true);
                Run(Step * 2f, host, good);
                bad.Dispose();
            }
            Run(0.3f, host, good);
            Assert.AreEqual(1, host.Others.Count);
            Assert.AreEqual("Ann", host.Others[0].Look.name);
            Assert.IsTrue(good.In);
            LogAssert.ignoreFailingMessages = false;
        }

        [Test]
        public void NamesAreFitForTheScreen()
        {
            Assert.AreEqual("bBob/b", PlayerLook.Clean("<b>Bob\n</b>"));
            Assert.AreEqual("Scavenger", PlayerLook.Clean("  \t "));
            Assert.LessOrEqual(PlayerLook.Clean(new string('x', 400)).Length, 20);
        }

        // Somebody running in a straight line, heard through a bad connection, is seen running in a straight line.
        [Test]
        public void AFriendGlidesOverABadConnection()
        {
            var link = MemoryLink.Host(0.06f, 0.04f, 0.1f);
            using var host = Host(link);
            using var guest = Guest(link, "Bo");
            Run(0.5f, host, guest);
            const float speed = 7f;
            double from = now;
            float last = float.NaN, worst = 0f, back = 0f;
            for (int i = 0; i < 600; i++)
            {
                if (guest.PoseDue) guest.Say(At(now, new Vector3((float)(now - from) * speed, 0f, 0f), new Vector3(speed, 0f, 0f)));
                Run(Step, host, guest);
                var track = host.Player(1).Track;
                if (!track.Any || i < 60) continue;
                float x = track.At(now, cfg.lateBy, cfg.guessFor, cfg.jumpMetres).at.x;
                if (!float.IsNaN(last))
                {
                    worst = Mathf.Max(worst, Mathf.Abs(x - last - speed * Step));
                    back = Mathf.Min(back, x - last);
                }
                last = x;
            }
            Assert.Less(worst, 0.06f, "metres it's out by in one frame");
            Assert.GreaterOrEqual(back, 0f, "it never slides backwards");
            // And not far behind where they really are.
            Assert.Less((float)(now - from) * speed - last, speed * (0.06f + 0.04f + cfg.lateBy + 0.05f));
        }

        [Test]
        public void ADoorIsAJumpNotAVeryFastRun()
        {
            var track = new PoseTrack();
            track.Add(At(10.0, Vector3.zero), 50.0);
            track.Add(At(10.05, new Vector3(1500f, 0f, 0f)), 50.05);
            float x = track.At(50.02 + cfg.lateBy, cfg.lateBy, cfg.guessFor, cfg.jumpMetres).at.x;
            Assert.AreEqual(0f, x);
            x = track.At(50.045 + cfg.lateBy, cfg.lateBy, cfg.guessFor, cfg.jumpMetres).at.x;
            Assert.AreEqual(1500f, x);
        }

        [Test]
        public void SilenceStopsAFriendInsteadOfRunningThemOff()
        {
            var track = new PoseTrack();
            track.Add(At(10.0, Vector3.zero, new Vector3(10f, 0f, 0f)), 50.0);
            var p = track.At(55.0, cfg.lateBy, cfg.guessFor, cfg.jumpMetres);
            Assert.AreEqual(10f * cfg.guessFor, p.at.x, 0.001f);
            Assert.AreEqual(Vector3.zero, p.velocity);
        }

        // A pose is the only thing sent all the time, so it has to be small.
        [Test]
        public void APoseIsSmall()
        {
            var p = new Packer();
            At(1.0, Vector3.one).Write(p.Start(1).Byte(0));
            Assert.LessOrEqual(p.Message.Count, 40);
        }
    }
}
