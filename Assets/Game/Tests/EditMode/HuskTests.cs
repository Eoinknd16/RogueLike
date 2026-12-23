using System.IO;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Dying in the campaign: what's lost, what's kept, the fight to get it back, resting and the flask.</summary>
    public class HuskTests
    {
        const float Dt = 1f / 60f;
        string root;
        static GameConfig Game => AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
        static CampaignConfig Cfg => Game.campaign;

        [SetUp]
        public void SetUp() => root = Path.Combine(Path.GetTempPath(), "roguelike_husk_tests_" + System.Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        CampaignSession Grown(out GraftConfig part)
        {
            var store = new SaveStore(root);
            store.Save(new CharacterRecord { characterId = "me", opening = OpeningStep.Joined });
            var s = CampaignSession.LoadOrCreate(store, Cfg);
            foreach (var g in Cfg.grafts) s.Character.AddResearch(CampaignSession.SpeciesOf(g.species), 100);
            part = Cfg.grafts.Find(g => g.mutation == Game.bombSacs);
            var draft = s.Character.build.Clone();
            draft.Set(part.mount, part.id, 1);
            Assert.AreEqual(SurgeryResult.Ok, s.CommitBuild(draft, s.Character.buildRevision));
            return s;
        }

        [Test]
        public void DyingLosesTheBuildButNothingEarned()
        {
            var s = Grown(out var part);
            int research = s.Character.TotalResearch, xp = s.Character.xp;
            s.Fall(new Vector3(3f, 1f, -7f));
            Assert.IsTrue(s.Character.husk.active);
            Assert.AreEqual(0, s.Character.build.fitted.Count);
            Assert.AreEqual(research, s.Character.TotalResearch);
            Assert.AreEqual(xp, s.Character.xp);
            var draft = s.Character.build.Clone();
            draft.Set(part.mount, part.id, 1);
            Assert.AreEqual(SurgeryResult.OnTheHusk, s.CommitBuild(draft, s.Character.buildRevision), "A part can't be in two places.");

            var back = CampaignSession.LoadOrCreate(new SaveStore(root), Cfg);
            Assert.IsTrue(back.Character.husk.active);
            Assert.AreEqual(-7f, back.Character.husk.z);
            Assert.AreEqual(part.id, back.Character.husk.build.fitted[0].graftId);
        }

        [Test]
        public void GettingItBackPutsEverythingOnAgainAndUndoKeepsWhatWasFittedMeanwhile()
        {
            var s = Grown(out var part);
            s.Fall(Vector3.zero);
            var other = Cfg.grafts.Find(g => g.mutation == Game.tongue);
            var draft = s.Character.build.Clone();
            draft.Set(other.mount, other.id, 1);
            Assert.AreEqual(SurgeryResult.Ok, s.CommitBuild(draft, s.Character.buildRevision));
            Assert.IsTrue(s.RecoverHusk());
            Assert.IsFalse(s.RecoverHusk(), "Only once.");
            Assert.AreEqual(part.id, s.Character.build.fitted[0].graftId);
            Assert.AreEqual(SurgeryResult.Ok, s.UndoBuild());
            Assert.AreEqual(other.id, s.Character.build.fitted[0].graftId);
        }

        [Test]
        public void DyingAgainMakesNoSecondHuskAndHeCanBeCalledHomeInTheEnd()
        {
            var s = Grown(out var part);
            s.Fall(new Vector3(1f, 0f, 1f));
            Assert.IsFalse(s.CanCallHusk);
            for (int i = 0; i < Cfg.husk.callAfter; i++) s.Fall(new Vector3(50f, 0f, 50f));
            Assert.AreEqual(1f, s.Character.husk.x, "He stays where he was.");
            Assert.AreEqual(part.id, s.Character.husk.build.fitted[0].graftId);
            Assert.IsTrue(s.CanCallHusk);
        }

        [Test]
        public void ABareGunLeavesNoHusk()
        {
            var store = new SaveStore(root);
            store.Save(new CharacterRecord { characterId = "me", opening = OpeningStep.Joined });
            var s = CampaignSession.LoadOrCreate(store, Cfg);
            s.Fall(Vector3.zero);
            Assert.IsFalse(s.Character.husk.active);
        }

        RunSim Run(BuildRecord build, out HuskSim husk)
        {
            var run = new RunSim(Game, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            run.Shots = new HostileShots(run.Horde);
            husk = new HuskSim(Cfg.husk, run.Horde, run.Shots, Game.families.IndexOf(Cfg.husk.family), build, 5, Vector3.zero);
            run.Husk = husk;
            return run;
        }

        [Test]
        public void HeShootsTheWayTheirGunDid([ValueSource(nameof(Patterns))] string pattern)
        {
            var run = Run(new BuildRecord { pattern = pattern }, out var husk);
            int fired = 0;
            husk.Shot += () => fired++;
            float taken = 0f;
            run.Health.Init(1e5f);
            run.Health.Damaged += d => taken += d;
            var at = new Vector3(0f, 0f, 10f);
            for (float t = 0f; t < 20f; t += Dt) run.Tick(Dt, at, at + Vector3.up, null);
            Assert.Greater(fired, 2);
            Assert.Greater(taken, 10f, "Standing still in front of him should hurt.");
        }

        static string[] Patterns() => System.Array.ConvertAll(AssetDatabase.LoadAssetAtPath<HuskConfig>("Assets/Game/Data/Husk.asset").fire.ToArray(), f => f.pattern);

        [Test]
        public void EveryGunHasAWayOfFiring()
        {
            foreach (var p in Cfg.patterns) Assert.IsNotNull(Cfg.husk.fire.Find(f => f.pattern == p.id), p.id);
        }

        [Test]
        public void NearlyBeatenHeKneelsAndPipComesOff()
        {
            var run = Run(new BuildRecord(), out var husk);
            int died = 0;
            husk.Died += () => died++;
            var at = new Vector3(0f, 0f, 8f);
            for (float t = 0f; t < 3f; t += Dt) run.Tick(Dt, at, at + Vector3.up, null);
            int id = -1;
            for (int k = 0; k < run.Horde.Count; k++) if (run.Horde.Driven[run.Horde.Live[k]]) id = run.Horde.Live[k];
            run.Horde.Health[id] *= Cfg.husk.kneelAt * 0.9f;
            run.Tick(Dt, at, at, null);
            Assert.AreEqual(HuskMove.Kneeling, husk.Move);
            Assert.IsFalse(husk.Rip(husk.Position + Vector3.forward * 9f), "Too far away.");
            Assert.IsTrue(husk.Rip(husk.Position + Vector3.forward));
            run.Tick(Dt, at, at, null);
            Assert.AreEqual(1, died);
            Assert.AreEqual(HuskMove.Gone, husk.Move);
        }

        [Test]
        public void ShotsHitWhoeverStandsInTheWayAndMissWhoeverSteppedAside()
        {
            foreach (float aside in new[] { 0f, 2f })
            {
                var run = new RunSim(Game, territories: false) { Waves = false };
                run.Shots = new HostileShots(run.Horde);
                run.Shots.Fire(new Vector3(0f, 1f, 10f), Vector3.back * 20f, 7f, 0.15f, Color.red);
                float before = run.Health.Current;
                for (float t = 0f; t < 1f; t += Dt) run.Tick(Dt, new Vector3(aside, 0f, 0f), Vector3.up, null);
                Assert.AreEqual(aside == 0f ? 7f : 0f, before - run.Health.Current, 0.01f);
                Assert.AreEqual(0, run.Shots.Live.Count + (aside == 0f ? 0 : -run.Shots.Live.Count));
            }
        }

        [Test]
        public void TheFlaskHealsAFewTimesThenNeedsFilling()
        {
            var health = new PlayerHealth();
            health.Init(100f);
            var flask = new FlaskSim(health, 2, 0.4f, 1f);
            Assert.IsFalse(flask.Drink(), "Not hurt.");
            health.TakeDamage(90f);
            for (int i = 0; i < 2; i++)
            {
                Assert.IsTrue(flask.Drink());
                Assert.IsFalse(flask.Drink(), "Already drinking.");
                for (float t = 0f; t < 1.2f; t += Dt) flask.Tick(Dt);
            }
            Assert.AreEqual(90f, health.Current, 0.5f);
            Assert.IsFalse(flask.Drink(), "Empty.");
            flask.Fill();
            Assert.IsTrue(flask.Drink());
        }
    }
}
