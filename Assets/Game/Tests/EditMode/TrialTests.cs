using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>A trial for each species, each passed the way it says, and the posters on the board.</summary>
    public class TrialTests
    {
        const float Dt = 1f / 60f;
        GameConfig config;
        HuntConfig cfg;
        RunSim run;
        TrialSim trials;
        readonly Dictionary<SpeciesHunt, int> have = new();
        SpeciesHunt passed;
        string root;

        [SetUp]
        public void SetUp()
        {
            config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            cfg = config.campaign.hunts;
            run = new RunSim(config, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            have.Clear();
            passed = null;
            trials = run.Trials = new TrialSim(cfg, run.Horde, config.families) { Have = h => have.TryGetValue(h, out int n) ? n : 0 };
            trials.Counted += (h, now) => { have[h] = now; if (now >= h.count) passed = h; };
            root = Path.Combine(Path.GetTempPath(), "roguelike_trials_" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(root)) Directory.Delete(root, true); }

        SpeciesHunt Hunt(TrialRule rule) => cfg.species.Find(h => h.rule == rule);
        int Family(SpeciesHunt h) => config.families.IndexOf(h.species);

        void Step(Vector3 at, float seconds = Dt)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += Dt) { run.Health.Heal(200f); run.Tick(Dt, at, at + Vector3.up, null); }
        }

        int Put(SpeciesHunt h, Vector3 at) => run.Horde.Spawn(Family(h), at);
        void Shoot(int id) => run.Horde.Damage(id, 1e5f, byPlayer: true);

        [Test]
        public void EverySpeciesHasOneTrialAndSomethingToBeWantedFor()
        {
            var rules = new HashSet<TrialRule>();
            foreach (var family in config.families)
            {
                var all = cfg.species.FindAll(h => h.species == family);
                Assert.AreEqual(1, all.Count, family.displayName);
                Assert.IsTrue(rules.Add(all[0].rule), "Two of the same: " + all[0].rule);
                Assert.IsNotEmpty(all[0].title);
                Assert.IsNotEmpty(all[0].note, family.displayName + " has nothing written about it");
                StringAssert.DoesNotContain("{", string.Format(all[0].text, all[0].count, all[0].amount));
                Assert.IsNotEmpty(all[0].crimes, family.displayName);
            }
            Assert.IsTrue(cfg.names.Distinct().Count() == cfg.names.Count && cfg.names.Count >= 12);
            Assert.IsTrue(cfg.board.IsSet && cfg.hats.Count > 0 && cfg.hats.All(h => h.IsSet));
        }

        [Test]
        public void AFrogOnlyCountsInTheAir()
        {
            var h = Hunt(TrialRule.InTheAir);
            Vector3 me = Vector3.zero;
            int sat = Put(h, new Vector3(0f, 0f, 9f));
            run.Horde.RestTime[sat] = 5f;
            Step(me);
            Shoot(sat);
            Assert.AreEqual(0, trials.Have(h));
            for (int i = 0; i < h.count; i++)
            {
                int id = Put(h, new Vector3(0f, 0f, 12f));
                for (int k = 0; k < 600 && run.Horde.HopTime[id] < 0.05f; k++) Step(me);
                Shoot(id);
            }
            Assert.AreSame(h, passed);
        }

        [Test]
        public void OneBombTakesTheOthers()
        {
            var h = Hunt(TrialRule.OneBang);
            for (int i = 0; i < h.count + 1; i++) Put(h, new Vector3(0.9f * i, 0f, 2f));
            Step(Vector3.zero, 4f);
            Assert.AreSame(h, passed, "They go off beside each other");
        }

        [Test]
        public void ACrabIsShotAsItRearsUp()
        {
            var h = Hunt(TrialRule.RearingUp);
            for (int i = 0; i < h.count; i++)
            {
                int id = Put(h, new Vector3(0f, 0f, 1.4f));
                for (int k = 0; k < 600 && run.Horde.AttackLeft[id] < 0f; k++) Step(Vector3.zero);
                Shoot(id);
            }
            Assert.AreSame(h, passed);
        }

        [Test]
        public void DistanceCountsBothWays()
        {
            var far = Hunt(TrialRule.FarOff);
            var near = Hunt(TrialRule.UpClose);
            Step(Vector3.zero);
            Shoot(Put(far, new Vector3(0f, 0f, far.amount - 1f)));
            Shoot(Put(near, new Vector3(0f, 0f, near.amount + 1f)));
            Assert.AreEqual(0, trials.Have(far) + trials.Have(near));
            for (int i = 0; i < far.count; i++) Shoot(Put(far, new Vector3(0f, 0f, far.amount + 1f)));
            Assert.AreSame(far, passed);
            for (int i = 0; i < near.count; i++) Shoot(Put(near, new Vector3(0f, 0f, near.amount - 0.5f)));
            Assert.AreSame(near, passed);
        }

        [Test]
        public void BeingHurtStartsItAgain()
        {
            var h = Hunt(TrialRule.Untouched);
            for (int i = 0; i < h.count - 1; i++) Shoot(Put(h, new Vector3(0f, 0f, 9f)));
            Assert.AreEqual(h.count - 1, trials.Have(h));
            int biter = Put(h, new Vector3(0f, 0f, 1.2f));
            Step(Vector3.zero, 2f);
            Assert.AreEqual(0, trials.Have(h), "It bit them");
            Shoot(biter);
            Assert.IsNull(passed);
            for (int i = 1; i < h.count; i++) Shoot(Put(h, new Vector3(0f, 0f, 9f)));
            Assert.AreSame(h, passed);
        }

        [Test]
        public void ABirdCountsOnTheWayIn()
        {
            var h = Hunt(TrialRule.Charging);
            int far = Put(h, new Vector3(0f, 0f, h.species.chargeRange + 6f));
            Step(Vector3.zero);
            Shoot(far);
            Assert.AreEqual(0, trials.Have(h));
            for (int i = 0; i < h.count; i++)
            {
                int id = Put(h, new Vector3(0f, 0f, h.species.chargeRange - 1f));
                Step(Vector3.zero, Dt * 2f);
                Shoot(id);
            }
            Assert.AreSame(h, passed);
        }

        [Test]
        public void BothHaveToBeOffTheGround()
        {
            var h = Hunt(TrialRule.BothInTheAir);
            for (int i = 0; i <= h.count; i++)
            {
                int id = Put(h, new Vector3(0f, 0f, 12f));
                for (int k = 0; k < 600 && run.Horde.HopTime[id] < 0.05f; k++) Step(Vector3.zero);
                trials.Airborne = i > 0;
                Shoot(id);
                Assert.AreEqual(i, trials.Have(h));
            }
            Assert.AreSame(h, passed);
        }

        [Test]
        public void AWormCountsJustAfterItComesUp()
        {
            var h = Hunt(TrialRule.JustUp);
            int late = Put(h, new Vector3(0f, 0f, h.species.surfaceRange - 1f));
            Step(Vector3.zero, h.amount + 1.5f);
            Shoot(late);
            Assert.AreEqual(0, trials.Have(h));
            for (int i = 0; i < h.count; i++)
            {
                int id = Put(h, new Vector3(0f, 0f, h.species.surfaceRange - 1f));
                Step(Vector3.zero, 0.6f);
                Shoot(id);
            }
            Assert.AreSame(h, passed);
        }

        [Test]
        public void TogetherMeansTogether()
        {
            var h = Hunt(TrialRule.Together);
            for (int i = 0; i < h.count; i++) { Shoot(Put(h, new Vector3(0f, 0f, 15f))); Step(Vector3.zero, h.amount * 0.6f); }
            Assert.IsNull(passed, "Too slow");
            Step(Vector3.zero, h.amount + 0.1f);
            Assert.AreEqual(0, trials.Have(h));
            for (int i = 0; i < h.count; i++) { Shoot(Put(h, new Vector3(0f, 0f, 15f))); Step(Vector3.zero, h.amount * 0.2f); }
            Assert.AreSame(h, passed);
        }

        [Test]
        public void ARockIsShotBeforeItMoves()
        {
            var h = Hunt(TrialRule.Pretending);
            int up = Put(h, new Vector3(0f, 0f, 3f));
            Step(Vector3.zero, 0.2f);
            Shoot(up);
            Assert.AreEqual(0, trials.Have(h), "It had already got up");
            for (int i = 0; i < h.count; i++)
            {
                int id = Put(h, new Vector3(0f, 0f, 12f));
                Step(Vector3.zero, 0.2f);
                run.Horde.Damage(id, 1f, byPlayer: true);
                Step(Vector3.zero, 0.3f);
                Shoot(id);
            }
            Assert.AreSame(h, passed);
        }

        [Test]
        public void TheDodgeHasToBeRecent()
        {
            var h = Hunt(TrialRule.AfterADodge);
            trials.SinceDodge = h.amount + 0.5f;
            Shoot(Put(h, new Vector3(0f, 0f, 9f)));
            Assert.AreEqual(0, trials.Have(h));
            trials.SinceDodge = 0.3f;
            for (int i = 0; i < h.count; i++) Shoot(Put(h, new Vector3(0f, 0f, 9f)));
            Assert.AreSame(h, passed);
        }

        [Test]
        public void ATrialOpensPaysOnceAndIsKept()
        {
            var store = new SaveStore(root);
            var s = CampaignSession.Create(store, config.campaign, "");
            string frog = CampaignSession.SpeciesOf(cfg.species[0].species);
            Assert.IsFalse(s.TrialOpen(frog));
            s.Character.AddResearch(frog, cfg.opensAt);
            Assert.IsTrue(s.TrialOpen(frog));
            s.CountTrial(frog, 3);
            s.Save();
            var again = CampaignSession.LoadOrCreate(store, config.campaign);
            Assert.AreEqual(3, again.TrialCount(frog));
            Assert.IsTrue(again.PassTrial(frog, "x"));
            Assert.AreEqual(cfg.opensAt + cfg.pays, again.Character.Research(frog));
            Assert.IsFalse(again.PassTrial(frog, "x"));
            Assert.IsFalse(again.TrialOpen(frog));
        }

        [Test]
        public void APosterIsKeptAndPaysEveryTime()
        {
            var store = new SaveStore(root);
            var s = CampaignSession.Create(store, config.campaign, "");
            string bomb = CampaignSession.SpeciesOf(cfg.species[1].species);
            Assert.IsNull(s.FinishContract(), "Nobody's wanted yet");
            s.TakeContract(bomb, "Gerald", "one loud remark");
            var again = CampaignSession.LoadOrCreate(store, config.campaign);
            Assert.IsTrue(again.Character.contract.Active);
            Assert.AreEqual("Gerald", again.Character.contract.who);
            for (int i = 1; i <= 3; i++)
            {
                again.TakeContract(bomb, "Gerald", "one loud remark");
                Assert.AreEqual(bomb, again.FinishContract());
                Assert.AreEqual(i * cfg.wantedPays, again.Character.Research(bomb));
                Assert.AreEqual(i, again.Character.contractsDone);
                Assert.IsFalse(again.Character.contract.Active);
            }
        }
    }
}
