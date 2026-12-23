using NUnit.Framework;
using Roguelike.Net;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Going down with friends about: who can get you up, how long they have, and what happens if they don't.</summary>
    public class DownTests
    {
        const float Dt = 1f / 60f;
        CoopConfig cfg;
        PlayerHealth health;
        DownSim down;
        bool friends;
        int died, up;

        [SetUp]
        public void SetUp()
        {
            cfg = ScriptableObject.CreateInstance<CoopConfig>();
            health = new PlayerHealth();
            health.Init(100f);
            down = new DownSim(cfg, health);
            (friends, died, up) = (true, 0, 0);
            health.Spared = () => friends;
            health.Died += () => died++;
            health.GotUp += () => up++;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(cfg);

        void Run(float seconds, int helpers = 0, bool givingUp = false)
        {
            for (float t = 0f; t < seconds; t += Dt) down.Tick(Dt, helpers, friends, givingUp);
        }

        [Test]
        public void AloneYouJustDie()
        {
            friends = false;
            health.TakeDamage(500f);
            Assert.AreEqual(1, died);
            Assert.IsFalse(health.Down);
        }

        [Test]
        public void WithFriendsYouGoDownInstead()
        {
            health.TakeDamage(500f);
            Assert.AreEqual(0, died);
            Assert.IsTrue(health.Down);
            Assert.IsTrue(health.IsDead, "Nothing should go on hitting them");
            health.TakeDamage(500f);
            Assert.AreEqual(0, died, "They can't be killed twice");
            Run(cfg.downSeconds * 0.5f);
            Assert.IsTrue(health.Down);
            Run(cfg.downSeconds * 0.6f);
            Assert.AreEqual(1, died);
            Assert.IsFalse(health.Down);
        }

        [Test]
        public void AFriendGetsYouUp()
        {
            health.TakeDamage(500f);
            Run(5f);
            Run(cfg.helpSeconds + 0.1f, helpers: 1);
            Assert.AreEqual(1, up);
            Assert.AreEqual(0, died);
            Assert.AreEqual(100f * cfg.helpedHealth, health.Current, 0.1f);
            Assert.Greater(down.Safe, 0f);
            Run(cfg.helpedSafe + 0.1f);
            Assert.AreEqual(0f, down.Safe);
        }

        [Test]
        public void NobodyBleedsOutInSomebodysArms()
        {
            health.TakeDamage(500f);
            Run(cfg.downSeconds - 0.5f);
            Run(cfg.helpSeconds + 0.1f, helpers: 1);
            Assert.AreEqual(1, up);
        }

        [Test]
        public void TwoAreQuickerThanOne()
        {
            health.TakeDamage(500f);
            Run(cfg.helpSeconds * 0.7f + 0.1f, helpers: 2);
            Assert.AreEqual(1, up);
        }

        [Test]
        public void AgainStraightAwayThereIsLessTime()
        {
            health.TakeDamage(500f);
            Run(0.1f);
            float first = down.Left;
            Run(cfg.helpSeconds + 0.1f, helpers: 1);
            Run(3f);
            health.TakeDamage(500f);
            Run(0.1f);
            Assert.AreEqual(first - cfg.downShorter, down.Left, 0.1f);
            Run(cfg.helpSeconds + 0.1f, helpers: 1);
            Run(cfg.downForgets + 1f);
            health.TakeDamage(500f);
            Run(0.1f);
            Assert.AreEqual(first, down.Left, 0.1f, "It's been a while since the last");
        }

        [Test]
        public void WhenTheLastOneFallsItsOver()
        {
            health.TakeDamage(500f);
            Run(2f);
            friends = false;
            Run(0.1f);
            Assert.AreEqual(1, died);
        }

        [Test]
        public void YouCanSayNeverMind()
        {
            health.TakeDamage(500f);
            Run(cfg.giveUpSeconds * 0.5f, givingUp: true);
            Run(0.1f);
            Assert.AreEqual(0f, down.Giving, "Let go of it and it's forgotten");
            Run(cfg.giveUpSeconds + 0.1f, givingUp: true);
            Assert.AreEqual(1, died);
        }

        [Test]
        public void EverybodyIsToldWhichItIs()
        {
            var was = new Roguelike.Net.Pose { time = 5.0, health = 0.5f, charge = 0.25f, flags = PoseFlags.Dead | PoseFlags.Down | PoseFlags.Drinking };
            var p = new Packer().Start(1);
            was.Write(p);
            var u = new Unpacker().Open(p.Message);
            u.Byte();
            var now = Roguelike.Net.Pose.Read(u);
            Assert.IsTrue(now.Is(PoseFlags.Down));
            Assert.IsTrue(now.Is(PoseFlags.Dead));
            Assert.IsFalse(now.Is(PoseFlags.Helping));
            Assert.AreEqual(0.25f, now.charge, 0.01f);
            Assert.AreEqual(0, u.Left);
        }
    }
}
