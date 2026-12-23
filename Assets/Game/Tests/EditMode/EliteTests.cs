using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The creatures that have learned one new trick, without graphics.</summary>
    public class EliteTests
    {
        const float Dt = 1f / 60f;
        GameConfig config;
        EliteConfig cfg;
        RunSim run;
        EliteSim elites;

        [SetUp]
        public void SetUp()
        {
            config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            cfg = config.campaign.elites;
            run = new RunSim(config, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            run.Shots = new HostileShots(run.Horde);
            elites = run.Elites = new EliteSim(cfg, run.Horde, null, run.Shots, run.Bullets, config.families);
        }

        void Step(Vector3 at, float seconds = Dt)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += Dt) { run.Health.Heal(200f); run.Tick(Dt, at, at + Vector3.up, null); }
        }

        EliteSim.Elite Awake(EliteKind kind, Vector3 at)
        {
            var e = elites.Add(kind, at, 5f);
            run.Horde.WakeUp(e.id);
            return e;
        }

        // A shot from the player at its middle.
        void Shoot(EliteSim.Elite e, Vector3 from)
        {
            Vector3 mid = run.Horde.Center(e.id), way = (mid - from).normalized;
            run.Bullets.Fire(mid - way * (run.Horde.Radius(e.id) + 0.4f), way * 30f, 5f, 0.1f, 1f);
        }

        [Test]
        public void TheCatcherSwallowsShotsAndGivesThemBack()
        {
            var e = Awake(EliteKind.Catcher, Vector3.zero);
            Vector3 at = new(0f, 0f, 12f);
            for (float t = 0f; t < 10f && e.doing != EliteSim.Doing.Gaping; t += Dt) Step(at);
            Assert.AreEqual(EliteSim.Doing.Gaping, e.doing);
            Step(at, 0.3f);
            float health = run.Horde.Health[e.id];
            for (int i = 0; i < cfg.holds; i++) { Shoot(e, at + Vector3.up); Step(at, 0.1f); }
            Assert.AreEqual(health, run.Horde.Health[e.id], 1e-3f, "Nothing hurts it from the front");
            Assert.AreEqual(EliteSim.Doing.Aiming, e.doing);
            Assert.AreEqual(cfg.holds, e.held);
            Assert.Greater(run.Horde.Scale[e.id], cfg.scale * 1.2f, "And it shows");
            Step(at, cfg.aimSeconds + 0.05f);
            Assert.AreEqual(1, run.Shots.Live.Count);
            Assert.AreEqual(Mathf.Min(cfg.spitMost, cfg.spitHurts + cfg.spitPerShot * cfg.holds), run.Shots.Live[0].damage, 1e-3f);
            Assert.AreEqual(EliteSim.Doing.Nothing, e.doing);
            Assert.IsFalse(run.Horde.Led[e.id], "An ordinary frog again");
        }

        [Test]
        public void HoldingFireGetsYouNothingBack()
        {
            var e = Awake(EliteKind.Catcher, Vector3.zero);
            int spat = 0;
            elites.Spat += _ => spat++;
            Vector3 at = new(0f, 0f, 12f);
            for (float t = 0f; t < 10f && e.doing != EliteSim.Doing.Gaping; t += Dt) Step(at);
            Step(at, cfg.gapeSeconds + 0.1f);
            Assert.AreEqual(EliteSim.Doing.Nothing, e.doing);
            Assert.AreEqual(0, spat);
        }

        [Test]
        public void FullItGoesOffAndTakesItsFriendsWithIt()
        {
            var e = Awake(EliteKind.Catcher, Vector3.zero);
            Vector3 at = new(0f, 0f, 12f);
            for (float t = 0f; t < 10f && e.doing != EliteSim.Doing.Gaping; t += Dt) Step(at);
            for (int i = 0; i < cfg.holds; i++) { Shoot(e, at + Vector3.up); Step(at, 0.1f); }
            int friend = run.Horde.Spawn(config.families.IndexOf(cfg.catcher), e.at + Vector3.right * 3f);
            int generation = run.Horde.Generation[friend];
            bool popped = false;
            elites.Popped += _ => popped = true;
            run.Horde.Damage(e.id, 1e5f, byPlayer: true);
            Step(at, 0.1f);
            Assert.IsTrue(popped);
            Assert.IsFalse(run.Horde.IsAlive(friend) && run.Horde.Generation[friend] == generation);
            Assert.IsEmpty(elites.All);
        }

        [Test]
        public void TheDoormanStandsBetweenYouAndSomebodyElse()
        {
            int frog = config.families.IndexOf(cfg.catcher);
            int friend = run.Horde.SpawnLed(frog, Vector3.zero);
            run.Horde.LetGo(friend);
            run.Horde.Stun(friend, 60f);   // stays put
            var e = Awake(EliteKind.Bracer, new Vector3(5f, 0f, 0f));
            Vector3 at = new(0f, 0f, 14f);
            Step(at, 4f);
            Assert.AreEqual(EliteSim.Doing.Bracing, e.doing);
            Assert.AreEqual(friend, e.ward);
            Assert.Greater(e.at.z, run.Horde.Position[friend].z + 1f, "On your side of them");
            Assert.AreEqual(cfg.braceWard, run.Horde.Softness[friend], 1e-3f);
            Assert.AreEqual(cfg.braceFront, run.Horde.Softness[e.id] * cfg.bracer.damageTakenMultiplier, 1e-3f);
            // Round the back, quicker than he turns.
            Step(e.at - e.facing * 3f);
            Assert.AreEqual(cfg.braceBack, run.Horde.Softness[e.id] * cfg.bracer.damageTakenMultiplier, 1e-3f);
            run.Horde.Damage(e.id, 1e5f, byPlayer: true);
            Step(at);
            Assert.AreEqual(1f, run.Horde.Softness[friend], 1e-3f, "Nobody's looking after them now");
        }

        [Test]
        public void ThereAreSomeInTheDens()
        {
            var full = new RunSim(config, territories: true) { Waves = false };
            full.UseCampaignRules(false);
            full.Shots = new HostileShots(full.Horde);
            full.Elites = new EliteSim(cfg, full.Horde, full.Territory, full.Shots, full.Bullets, config.families);
            full.Tick(Dt, Vector3.zero, Vector3.up, null);
            Assert.Greater(full.Elites.All.Count, 0);
            Assert.LessOrEqual(full.Elites.All.Count(e => e.kind == EliteKind.Catcher), cfg.catchers);
            Assert.LessOrEqual(full.Elites.All.Count(e => e.kind == EliteKind.Bracer), cfg.bracers);
        }
    }
}
