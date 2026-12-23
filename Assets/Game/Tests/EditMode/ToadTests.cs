using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The Mother Toad's fight, played without graphics on a flat floor.</summary>
    public class ToadTests
    {
        const float Dt = 1f / 60f;
        RunSim run;
        ToadSim toad;
        ToadConfig cfg;
        readonly List<ToadMove> moves = new();

        [SetUp]
        public void SetUp()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            cfg = config.campaign.toad;
            run = new RunSim(config, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            toad = new ToadSim(cfg, run.Horde, run.Strikes, config.families.IndexOf(cfg.family), Vector3.zero);
            run.Toad = toad;
            moves.Clear();
            toad.Began += m => moves.Add(m);
        }

        int Body() { for (int k = 0; k < run.Horde.Count; k++) if (run.Horde.Driven[run.Horde.Live[k]]) return run.Horde.Live[k]; return -1; }

        void Step(Vector3 at, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) run.Tick(Dt, at, at + Vector3.up, null);
        }

        bool Until(ToadMove move, Vector3 at, float most = 60f)
        {
            for (float t = 0f; t < most; t += Dt)
            {
                if (toad.Move == move) return true;
                run.Health.Heal(100f);
                run.Tick(Dt, at, at + Vector3.up, null);
            }
            return false;
        }

        [Test]
        public void SheSleepsUntilSomeoneComesNearOrHurtsHer()
        {
            Step(new Vector3(0f, 0f, cfg.wakeRange + 5f), 3f);
            Assert.AreEqual(ToadMove.Asleep, toad.Move);
            run.Horde.Damage(Body(), 5f, byPlayer: true);
            Step(new Vector3(0f, 0f, cfg.wakeRange + 5f), 0.1f);
            Assert.AreEqual(ToadMove.Waking, toad.Move);
        }

        [Test]
        public void SheLeavesAnUnarmedScavengerAlone()
        {
            run.Horde.Peaceful = true;
            Step(new Vector3(0f, 0f, 8f), 3f);
            Assert.AreEqual(ToadMove.Asleep, toad.Move);
        }

        [Test]
        public void HerThroatTakesMoreThanHerHide()
        {
            var at = new Vector3(0f, 0f, 14f);
            Assert.IsTrue(Until(ToadMove.Watching, at));
            float before = run.Horde.Health[Body()];
            run.Horde.Damage(Body(), 10f, byPlayer: true);
            float hide = before - run.Horde.Health[Body()];
            Assert.IsTrue(Until(ToadMove.LashStuck, at));
            run.Tick(Dt, at, at, null);
            before = run.Horde.Health[Body()];
            run.Horde.Damage(Body(), 10f, byPlayer: true);
            Assert.AreEqual(hide * cfg.open / cfg.hide, before - run.Horde.Health[Body()], 0.01f);
        }

        [Test]
        public void SteppingOffTheLineMissesAndStandingOnItDoesnt()
        {
            foreach (bool dodge in new[] { true, false })
            {
                SetUp();
                var at = new Vector3(0f, 0f, 14f);
                Assert.IsTrue(Until(ToadMove.LashWindup, at));
                while (toad.Move == ToadMove.LashWindup && toad.T < 0.7f) run.Tick(Dt, at, at, null);
                if (dodge) at += Vector3.right * 3f;
                float health = run.Health.Current;
                while (toad.Move == ToadMove.LashWindup) run.Tick(Dt, at, at, null);
                Assert.AreEqual(dodge ? 0f : cfg.lashDamage, health - run.Health.Current, 0.01f);
            }
        }

        [Test]
        public void ABellCatchesHerOnlyWhileShesGettingReady()
        {
            var at = new Vector3(0f, 0f, 14f);
            Assert.IsTrue(Until(ToadMove.Watching, at));
            toad.Ring(toad.Bells[0], Vector3.forward);
            Assert.AreEqual(ToadMove.Watching, toad.Move);
            Assert.IsTrue(Until(ToadMove.LashWindup, at));
            Step(at, 0.2f);
            toad.Ring(toad.Bells[1], Vector3.forward);
            Assert.AreEqual(ToadMove.Stunned, toad.Move);
            Assert.IsTrue(toad.Open);
            Assert.IsTrue(Until(ToadMove.LashWindup, at));
            Step(at, 0.2f);
            toad.Ring(toad.Bells[1], Vector3.forward);
            Assert.AreEqual(ToadMove.LashWindup, toad.Move, "The same bell again too soon.");
        }

        [Test]
        public void ShootingABellRingsIt()
        {
            var bell = toad.Bells[0];
            int rang = 0;
            toad.Rang += b => rang++;
            Vector3 from = bell.middle + new Vector3(0f, 0f, 10f);
            run.Bullets.Fire(from, Vector3.back * 160f, 1f, 0.1f, 1f);
            Step(new Vector3(0f, 0f, 60f), 0.2f);
            Assert.AreEqual(1, rang);
        }

        [Test]
        public void HalfDeadSheLeapsInThreesAndTheLastOneWindsHer()
        {
            var at = new Vector3(0f, 0f, 12f);
            Assert.IsTrue(Until(ToadMove.Watching, at));
            run.Horde.Health[Body()] = cfg.health * 0.45f;
            moves.Clear();
            Assert.IsTrue(Until(ToadMove.Winded, at));
            Assert.AreEqual(cfg.leaps, moves.FindAll(m => m == ToadMove.Leaping).Count);
        }

        [Test]
        public void EggsRunOut()
        {
            var at = new Vector3(0f, 0f, 12f);
            Assert.IsTrue(Until(ToadMove.Watching, at));
            int hatched = 0;
            toad.Hatched += e => hatched++;
            for (float t = 0f; t < 240f; t += Dt)
            {
                run.Health.Heal(100f);
                run.Tick(Dt, at, at, null);
                // The player keeps her brood down.
                for (int k = run.Horde.Count - 1; k >= 0; k--) { int id = run.Horde.Live[k]; if (!run.Horde.Driven[id]) run.Horde.Kill(id, true); }
            }
            Assert.AreEqual(cfg.eggs, hatched);
            Assert.AreEqual(0, toad.EggsLeft);
        }

        [Test]
        public void LeavingLetsHerSleepAndHeal()
        {
            Assert.IsTrue(Until(ToadMove.Watching, new Vector3(0f, 0f, 12f)));
            run.Horde.Health[Body()] = cfg.health * 0.4f;
            Step(new Vector3(0f, 0f, cfg.leaveRange + 10f), cfg.forgetSeconds + 5f);
            Assert.AreEqual(ToadMove.Asleep, toad.Move);
            Assert.AreEqual(1f, toad.Health01, 1e-3f);
            Assert.AreEqual(cfg.eggs, toad.EggsLeft);
        }

        // Somewhere she'll lash at with a raft between them.
        Vector3 Behind(ToadSim.Raft raft) => raft.at.normalized * (raft.at.magnitude + cfg.raftRadius + 1.6f);

        [Test]
        public void HerTongueSticksInARaftAndBreaksIt()
        {
            Assert.IsTrue(toad.Flood(true));
            var raft = toad.Rafts[0];
            Vector3 at = Behind(raft);
            Assert.IsTrue(Until(ToadMove.LashWindup, at));
            while (toad.Move == ToadMove.LashWindup) { run.Health.Heal(200f); run.Tick(Dt, at, at, null); }
            Assert.AreSame(raft, toad.Held);
            Assert.AreEqual(0f, run.Horde.PlayerHits.Count, "Nothing gets past the raft");
            Assert.Greater(toad.Left, cfg.stuckSeconds);
            Assert.IsTrue(toad.Open);
            Assert.IsFalse(toad.Flood(false), "Not with her awake");
            Step(at, cfg.raftStuck + 0.1f);
            Assert.IsFalse(raft.Afloat);
            Step(new Vector3(0f, 0f, cfg.leaveRange + 20f), 1f);
            Step(at, cfg.raftBack);
            Assert.IsTrue(raft.Afloat, "There's always another");
        }

        [Test]
        public void ARaftIsNoGoodToSomebodyStoodOnIt()
        {
            toad.Flood(true);
            Vector3 at = toad.Rafts[0].at + Vector3.up * cfg.raftHeight;
            Assert.IsTrue(Until(ToadMove.LashWindup, at));
            bool hit = false;
            while (toad.Move == ToadMove.LashWindup) { run.Health.Heal(200f); run.Tick(Dt, at, at, null); hit |= run.Horde.PlayerHits.Count > 0; }
            Assert.IsTrue(hit);
        }

        [Test]
        public void ALandingMakesAWaveAndAJumpClearsIt()
        {
            foreach (bool jump in new[] { true, false })
            {
                SetUp();
                toad.Flood(true);
                var at = new Vector3(0f, 0f, 14f);
                Assert.IsTrue(Until(ToadMove.Leaping, at));
                // Well out of the way of her, but not of the water.
                at = toad.LandAt + (toad.LandAt.z > 0f ? Vector3.back : Vector3.forward) * (cfg.landRadius + 6f);
                while (toad.Waves.Count == 0) run.Tick(Dt, at, at, null);
                run.Health.Heal(500f);
                float health = run.Health.Current;
                if (jump) at += Vector3.up * (cfg.waveHeight + 0.1f);
                for (int i = 0; i < 50; i++) run.Tick(Dt, at, at, null);
                Assert.AreEqual(jump ? 0f : cfg.waveDamage, health - run.Health.Current, 0.01f);
            }
        }

        [Test]
        public void NothingWashesAboutWithTheWaterOut()
        {
            var at = new Vector3(0f, 0f, 14f);
            Assert.IsTrue(Until(ToadMove.Landed, at));
            Assert.AreEqual(0, toad.Waves.Count);
            Assert.IsTrue(Until(ToadMove.LashStuck, Behind(toad.Rafts[0])));
            Assert.IsNull(toad.Held);
        }

        [Test]
        public void EggsTakenBeforehandNeverHatch()
        {
            toad.TakeEggs(3);
            Assert.AreEqual(cfg.eggs - 3, toad.EggsLeft);
            Assert.IsTrue(Until(ToadMove.Watching, new Vector3(0f, 0f, 12f)));
            Step(new Vector3(0f, 0f, cfg.leaveRange + 10f), cfg.forgetSeconds + 5f);
            Assert.AreEqual(ToadMove.Asleep, toad.Move);
            Assert.AreEqual(cfg.eggs - 3, toad.EggsLeft, "Not even when she's slept on it");
        }

        [Test]
        public void SheDiesOnceAndTakesHerBroodWithHer()
        {
            int died = 0;
            toad.Died += () => died++;
            var at = new Vector3(0f, 0f, 12f);
            Assert.IsTrue(Until(ToadMove.Croaking, at, 120f));
            Assert.IsTrue(Until(ToadMove.Watching, at));
            Assert.Greater(run.Horde.Count, 1);
            run.Horde.Damage(Body(), 1e6f, byPlayer: true);
            Step(at, 1f);
            Assert.AreEqual(1, died);
            Assert.AreEqual(0, run.Horde.Count);
        }

        [Test]
        public void NothingCarriesTurnsOrStunsHer()
        {
            int id = Body();
            Assert.IsTrue(run.Horde.IsElder(id));
            run.Horde.Stun(id, 5f);
            run.Horde.Charm(id, 5f, 1f, false);
            run.Horde.Throw(id, Vector3.up * 10f, 1f, 1f, 10f);
            Assert.AreEqual(0f, run.Horde.StunLeft[id]);
            Assert.AreEqual(0f, run.Horde.CharmLeft[id]);
            Assert.IsFalse(run.Horde.Flying[id]);
        }
    }
}
