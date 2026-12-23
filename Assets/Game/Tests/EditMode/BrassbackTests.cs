using System.IO;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The Brassback's fight without graphics: where he's hard, where he's soft, and what he pays.</summary>
    public class BrassbackTests
    {
        const float Dt = 1f / 60f;
        RunSim run;
        BrassbackSim boss;
        BrassbackConfig cfg;

        [SetUp]
        public void SetUp()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            cfg = config.campaign.brassback;
            run = new RunSim(config, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            run.Shots = new HostileShots(run.Horde);
            boss = new BrassbackSim(cfg, run.Horde, run.Shots, config.families.IndexOf(cfg.family), Vector3.zero);
            run.Brassback = boss;
        }

        int Body() { for (int k = 0; k < run.Horde.Count; k++) if (run.Horde.Driven[run.Horde.Live[k]]) return run.Horde.Live[k]; return -1; }

        bool Until(BrassMove move, System.Func<Vector3> at, float most = 60f)
        {
            for (float t = 0f; t < most; t += Dt)
            {
                if (boss.Move == move) return true;
                run.Health.Heal(200f);
                run.Tick(Dt, at(), at() + Vector3.up, null);
            }
            return false;
        }

        float Hit(Vector3 from)
        {
            run.Tick(Dt, from, from, null);
            float before = run.Horde.Health[Body()];
            run.Horde.Damage(Body(), 10f, byPlayer: true);
            return (before - run.Horde.Health[Body()]) / 10f;
        }

        [Test]
        public void TheTubTurnsShotsAndHisClawsCoverHisFace()
        {
            Assert.IsTrue(Until(BrassMove.Sidling, () => new Vector3(0f, 0f, 10f)));
            Assert.AreEqual(cfg.guarded, Hit(boss.Position + boss.Facing * 8f), 0.01f);
            Assert.AreEqual(cfg.tub, Hit(boss.Position - boss.Facing * 8f), 0.01f);
            Assert.IsTrue(Until(BrassMove.Stuck, () => new Vector3(0f, 0f, 6f)));
            Assert.AreEqual(cfg.face, Hit(boss.Position + boss.Facing * 6f), 0.01f);
        }

        [Test]
        public void ChargingIntoSomethingPutsHimOnHisBack()
        {
            Assert.IsTrue(Until(BrassMove.Charging, () => new Vector3(0f, 0f, 12f)));
            Assert.IsTrue(Until(BrassMove.Flipped, () => new Vector3(0f, 0f, 12f), 5f));
            Assert.IsTrue(boss.Open);
            Assert.AreEqual(cfg.belly, Hit(boss.Position - boss.Facing * 8f), 0.01f);
        }

        [Test]
        public void SteppingOutOfTheWayOfAChargeIsEnough()
        {
            var at = new Vector3(0f, 0f, 12f);
            Assert.IsTrue(Until(BrassMove.Pawing, () => at));
            while (boss.Move == BrassMove.Pawing && boss.T < cfg.chargeFollows + 0.05f) run.Tick(Dt, at, at, null);
            at += Vector3.Cross(Vector3.up, boss.ChargeWay) * (cfg.chargeWidth * 0.5f + 1.2f);
            float health = run.Health.Current;
            while (boss.Move is BrassMove.Pawing or BrassMove.Charging) run.Tick(Dt, at, at, null);
            Assert.AreEqual(health, run.Health.Current, 0.01f);
        }

        [Test]
        public void HalfDeadTheTubCracksAndHeSpinsUntilHesDizzy()
        {
            Assert.IsTrue(Until(BrassMove.Sidling, () => new Vector3(0f, 0f, 10f)));
            int cracks = 0;
            boss.TubCracked += () => cracks++;
            run.Horde.Health[Body()] = cfg.health * 0.45f;
            Assert.IsTrue(Until(BrassMove.Spinning, () => new Vector3(0f, 0f, 10f)));
            Assert.AreEqual(1, cracks);
            Assert.IsTrue(Until(BrassMove.Dizzy, () => new Vector3(0f, 0f, 10f), 8f));
            Assert.IsTrue(boss.Open);
        }

        [Test]
        public void HeDiesOnce()
        {
            int died = 0;
            boss.Died += () => died++;
            Assert.IsTrue(Until(BrassMove.Sidling, () => new Vector3(0f, 0f, 10f)));
            run.Horde.Damage(Body(), 1e7f, byPlayer: true);
            for (int i = 0; i < 60; i++) run.Tick(Dt, Vector3.forward * 10f, Vector3.up, null);
            Assert.AreEqual(1, died);
        }

        [Test]
        public void BeatingHimUnlocksTheFrameForGood()
        {
            string root = Path.Combine(Path.GetTempPath(), "roguelike_hunt_tests_" + System.Guid.NewGuid().ToString("N"));
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignConfig>("Assets/Game/Data/Campaign.asset");
            try
            {
                var store = new SaveStore(root);
                var s = CampaignSession.LoadOrCreate(store, campaign);
                var frame = campaign.Frame(cfg.frame);
                Assert.IsNotNull(frame);
                Assert.IsFalse(Surgery.FrameOwned(s.Character, frame));
                s.FinishHunt(cfg.id, cfg.displayName, "crab", cfg.research, cfg.xp, cfg.frame, cfg.keepsake);
                int xp = s.Character.xp;
                Assert.GreaterOrEqual(xp, cfg.xp);
                s.FinishHunt(cfg.id, cfg.displayName, "crab", cfg.research, cfg.xp, cfg.frame, cfg.keepsake);
                Assert.AreEqual(xp, s.Character.xp);
                var back = CampaignSession.LoadOrCreate(store, campaign);
                Assert.IsTrue(back.HuntDone(cfg.id));
                Assert.IsTrue(Surgery.FrameOwned(back.Character, frame));
                Assert.IsTrue(back.HasKeepsake(cfg.keepsake));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
