using System.IO;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The Pack Thief's fight without graphics: when he can be hurt, what he takes, and how it comes back.</summary>
    public class PackThiefTests
    {
        const float Dt = 1f / 60f;
        RunSim run;
        PackThiefSim boss;
        PackThiefConfig cfg;
        LevelConfig levels;
        int taken;

        [SetUp]
        public void SetUp()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            cfg = config.campaign.thief;
            levels = config.campaign.levels;
            run = new RunSim(config, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            run.Shots = new HostileShots(run.Horde);
            taken = 0;
            boss = new PackThiefSim(cfg, run.Horde, run.Shots, run.Strikes, config.families.IndexOf(cfg.family), Vector3.zero) { Take = () => { taken++; return "Bomb Sacs"; } };
            run.Thief = boss;
        }

        int Body() { for (int k = 0; k < run.Horde.Count; k++) if (run.Horde.Driven[run.Horde.Live[k]]) return run.Horde.Live[k]; return -1; }

        void Step(Vector3 at)
        {
            run.Health.Heal(200f);
            run.Tick(Dt, at, at + Vector3.up, null);
        }

        bool Until(ThiefMove move, System.Func<Vector3> at, float most = 60f)
        {
            for (float t = 0f; t < most; t += Dt)
            {
                if (boss.Move == move) return true;
                Step(at());
            }
            return false;
        }

        float Hit()
        {
            float before = run.Horde.Health[Body()];
            run.Horde.Damage(Body(), 10f, byPlayer: true);
            return (before - run.Horde.Health[Body()]) / 10f;
        }

        // Stands in front of him until he lunges, and is somewhere else when he does.
        Vector3 StepAside() => boss.Position + (boss.Move == ThiefMove.Lunging || boss.Move == ThiefMove.Aiming && boss.T > 0.9f ? Vector3.Cross(Vector3.up, boss.Facing) : boss.Facing) * 7f;

        Vector3 InHisFace() => boss.Position + boss.Facing * 7f;

        [Test]
        public void HeWaitsUntilSomebodyReachesForThePack()
        {
            for (float t = 0f; t < 5f; t += Dt) Step(new Vector3(0f, 0f, 1f));
            Assert.AreEqual(ThiefMove.Waiting, boss.Move);
            Assert.IsFalse(run.Horde.Hostile(Body()), "Nothing should aim at him under there");
            boss.Reach();
            Assert.AreEqual(ThiefMove.Swallowing, boss.Move);
            Assert.IsTrue(Until(ThiefMove.Up, () => new Vector3(0f, 0f, 9f)));
            Assert.IsTrue(run.Horde.Hostile(Body()));
        }

        [Test]
        public void AMissedSnatchLeavesHimStuckWithThePackInTheOpen()
        {
            boss.Reach();
            Assert.IsTrue(Until(ThiefMove.Up, () => new Vector3(0f, 0f, 7f)));
            Assert.AreEqual(cfg.hide, Hit(), 0.01f);
            Assert.IsTrue(Until(ThiefMove.Stuck, StepAside));
            Step(StepAside());
            Assert.AreEqual(cfg.pack, Hit(), 0.01f);
            Assert.AreEqual(0, taken);
        }

        [Test]
        public void ADodgeGoesRightThroughTheLunge()
        {
            boss.Slipped = () => true;
            boss.Reach();
            Assert.IsTrue(Until(ThiefMove.Stuck, InHisFace));
            Assert.AreEqual(0, taken);
        }

        [Test]
        public void HeKeepsWhatHeSnatchesUntilHesHurt()
        {
            string back = null;
            boss.Coughed += what => back = what;
            boss.Reach();
            for (float t = 0f; t < 30f && boss.Loot == null; t += Dt) Step(InHisFace());
            Assert.AreEqual("Bomb Sacs", boss.Loot);
            Assert.AreEqual(1, taken);
            Assert.IsTrue(Until(ThiefMove.Up, () => new Vector3(0f, 0f, 9f)));
            run.Horde.Damage(Body(), cfg.health * cfg.coughAt * 0.5f / cfg.hide, byPlayer: true);
            Step(new Vector3(0f, 0f, 9f));
            Assert.IsNull(back, "Not hurt enough yet");
            run.Horde.Damage(Body(), cfg.health * cfg.coughAt / cfg.hide, byPlayer: true);
            Step(new Vector3(0f, 0f, 9f));
            Assert.AreEqual("Bomb Sacs", back);
            Assert.IsNull(boss.Loot);
        }

        [Test]
        public void ShootingTheLumpBringsHimUpDazed()
        {
            boss.Reach();
            Assert.IsTrue(Until(ThiefMove.Under, StepAside));
            bool dazed = false;
            for (float t = 0f; t < 40f && !dazed; t += Dt)
            {
                if (boss.Buried) run.Strikes.At(boss.Position, 0.2f);
                Step(StepAside());
                dazed = boss.Move == ThiefMove.Dazed;
            }
            Assert.IsTrue(dazed);
            Assert.IsFalse(boss.Split, "It wasn't the end of a run");
        }

        [Test]
        public void HurtEnoughThePackSplitsAndHePloughs()
        {
            boss.Reach();
            Assert.IsTrue(Until(ThiefMove.Up, () => new Vector3(0f, 0f, 9f)));
            run.Horde.Damage(Body(), cfg.health * 0.55f / cfg.hide, byPlayer: true);
            Step(new Vector3(0f, 0f, 9f));
            Assert.IsTrue(boss.Split);
            int runs = 0;
            boss.Began += m => { if (m == ThiefMove.Ploughing) runs++; };
            Assert.IsTrue(Until(ThiefMove.Ploughing, StepAside));
            Assert.IsTrue(Until(ThiefMove.Dazed, StepAside));
            Assert.AreEqual(cfg.ploughs, runs);
        }

        [Test]
        public void WalkingAwayGivesItBackAndHealsHim()
        {
            string back = null;
            boss.Coughed += what => back = what;
            boss.Reach();
            for (float t = 0f; t < 30f && boss.Loot == null; t += Dt) Step(InHisFace());
            Assert.IsNotNull(boss.Loot);
            Assert.IsTrue(Until(ThiefMove.Waiting, () => new Vector3(0f, 0f, cfg.leaveRange + 10f)));
            Assert.AreEqual("Bomb Sacs", back);
            Assert.AreEqual(1f, boss.Health01, 1e-3f);
            Assert.AreEqual(boss.Bait, boss.Position);
        }

        [Test]
        public void ThePocketMakesTheFlaskQuicker()
        {
            string dir = Path.Combine(Path.GetTempPath(), "thief-tests");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            var session = CampaignSession.Create(new SaveStore(dir), config.campaign, "scavenger");
            Assert.AreEqual(0f, CharacterStats.Of(session.Character, levels).flaskEase);
            session.FinishHunt(cfg.id, cfg.displayName, CampaignSession.SpeciesOf(cfg.family), cfg.research, cfg.xp, cfg.frame, cfg.keepsake);
            Assert.IsTrue(session.HuntDone(cfg.id));
            float ease = CharacterStats.Of(session.Character, levels).flaskEase;
            Assert.Greater(ease, 0.3f);

            run.Health.Init(100f);
            run.Health.TakeDamage(80f);
            var flask = new FlaskSim(run.Health, 2, 0.45f, 1f);
            flask.Ease(ease);
            Assert.IsTrue(flask.Drink());
            for (float t = 0f; t < 1f - ease + 0.05f; t += Dt) flask.Tick(Dt);
            Assert.IsFalse(flask.Drinking);
            Assert.AreEqual(65f, run.Health.Current, 0.5f, "Quicker, but just as good");
            Directory.Delete(dir, true);
        }
    }
}
