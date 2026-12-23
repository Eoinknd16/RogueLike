using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>What each gun frame does besides carrying parts.</summary>
    public class FrameTests
    {
        const float Dt = 1f / 60f;
        static GameConfig Game => AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
        RunSim run;
        GunFrame frame;

        void Use(string id)
        {
            run = new RunSim(Game, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            run.Frame.Use(frame = Game.campaign.Frame(id));
        }

        void Step(float seconds, bool shoot = false)
        {
            var gi = GunInput.None;
            gi.trigger = shoot;
            gi.aimEnemy = -1;
            gi.aimPoint = new Vector3(0f, 1f, 30f);
            for (float t = 0f; t < seconds; t += Dt) run.Tick(Dt, Vector3.zero, Vector3.up, null, gi);
        }

        [Test]
        public void EveryFrameHasARuleAndSaysWhatItIs()
        {
            foreach (var f in Game.campaign.frames)
            {
                Assert.AreNotEqual(FrameRule.None, f.rule, f.id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(f.ruleText), f.id);
            }
        }

        [Test]
        public void TheScrapframesEighthShotIsLucky()
        {
            Use("scrapframe");
            int shots = 0, lucky = 0;
            run.Gun.Fired += () => shots++;
            run.Frame.LuckyShot += () => { lucky++; Assert.AreEqual(0, (shots + 1) % frame.ruleEvery, "This one hasn't been counted yet."); };
            Step(8f, shoot: true);
            Assert.Greater(shots, frame.ruleEvery * 2);
            Assert.AreEqual(shots / frame.ruleEvery, lucky);
        }

        [Test]
        public void TheScoutFiresFasterAfterASprintAndOnlyForAWhile()
        {
            Use("scout");
            run.Sprinting = true;
            Step(0.2f);
            run.Sprinting = false;
            Step(0.1f);
            Assert.IsFalse(run.Frame.Quick, "That was hardly a sprint.");
            run.Sprinting = true;
            Step(1f);
            run.Sprinting = false;
            Step(0.1f);
            Assert.IsTrue(run.Frame.Quick);
            Assert.AreEqual(frame.ruleAmount, run.Gun.FireRateMultiplier, 1e-3f);
            Step(frame.ruleSeconds);
            Assert.AreEqual(1f, run.Gun.FireRateMultiplier, 1e-3f);
        }

        [Test]
        public void TheIronjawBitesWhatComesTooCloseAndStunsIt()
        {
            Use("ironjaw");
            int bites = 0;
            run.Frame.Snapped += _ => bites++;
            int crab = run.Horde.Spawn(Game.families.IndexOf(Game.crabPlates.family), new Vector3(0f, 0f, 1.6f));
            float before = run.Horde.Health[crab];
            Step(0.1f);
            Assert.AreEqual(1, bites);
            Assert.Less(run.Horde.Health[crab], before);
            Assert.Greater(run.Horde.StunLeft[crab], 0f);
        }

        [Test]
        public void SurvivalHasNoFrameRules()
        {
            run = new RunSim(Game, territories: false) { Waves = false };
            Assert.AreEqual(FrameRule.None, run.Frame.Rule);
            Assert.AreEqual(1f, run.Frame.Damage);
        }
    }
}
