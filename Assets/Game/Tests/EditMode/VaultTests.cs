using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The vault rooms, each played through without graphics, and what they pay.</summary>
    public class VaultTests
    {
        const float Dt = 1f / 60f;
        static GameConfig Game => AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
        static VaultConfig Cfg => Game.campaign.vaults;
        RunSim run;
        Vector3 feet;

        T Room<T>(VaultKind kind) where T : VaultSim
        {
            run = new RunSim(Game, territories: false) { Waves = false };
            run.UseCampaignRules(false);
            var sim = VaultSim.Make(Cfg, Cfg.rooms.Find(r => r.kind == kind), Vector3.zero, Game.families);
            run.Vaults.Add(sim);
            feet = new Vector3(0f, 0f, 2f);
            return (T)sim;
        }

        void Step(float seconds) { for (float t = 0f; t < seconds; t += Dt) run.Tick(Dt, feet, feet + Vector3.up, null); }
        void Shoot(Vector3 at) => run.Bullets.Fire(at + Vector3.forward * 0.5f, Vector3.back * 30f, 1f, 0.1f, 0.2f);

        [Test]
        public void TheLungHurtsWhileItDrawsInAndItsFansOnlyBreakWhileItLetsOut()
        {
            var lung = Room<LungVault>(VaultKind.Lung);
            while (!lung.Inward) Step(Dt);
            Shoot(lung.Targets[0].at);
            Step(0.2f);
            Assert.AreEqual(0, lung.Targets[0].hits, "Shut.");
            float before = run.Health.Current;
            Step(2f);
            Assert.Less(run.Health.Current, before);
            feet = lung.Pockets[0];
            before = run.Health.Current;
            Step(1f);
            Assert.AreEqual(before, run.Health.Current, 0.01f, "The air is still there.");
            while (lung.Inward) Step(Dt);
            foreach (var t in lung.Targets)
                for (int i = 0; i < Cfg.fanHits; i++) { Shoot(t.at); Step(0.2f); }
            Assert.IsTrue(lung.Solved);
        }

        [Test]
        public void TheBroodComesInWavesAndLeavingStartsItOver()
        {
            var nursery = Room<NurseryVault>(VaultKind.Nursery);
            Step(1f);
            Assert.AreEqual(0, nursery.Wave);
            Assert.AreEqual(Cfg.broodWaves[0], run.Horde.Count);
            feet = new Vector3(0f, 0f, 90f);
            Step(Cfg.resetSeconds + 1f);
            Assert.AreEqual(-1, nursery.Wave);
            Assert.AreEqual(0, run.Horde.Count);
            feet = new Vector3(0f, 0f, 2f);
            for (int w = 0; w < Cfg.broodWaves.Length; w++)
            {
                Step(Cfg.waveRest + 0.5f);
                Assert.AreEqual(w, nursery.Wave);
                for (int k = run.Horde.Count - 1; k >= 0; k--) run.Horde.Kill(run.Horde.Live[k], true);
            }
            Step(Cfg.waveRest + 0.5f);
            Assert.IsTrue(nursery.Solved);
        }

        [Test]
        public void TheLightBurnsAndTheShadowsDont()
        {
            var shade = Room<ShadeVault>(VaultKind.Shade);
            float lit = 0f, dark = 0f;
            for (int i = 0; i < 1200; i++)
            {
                feet = shade.Lamp + Vector3.right * 5f;
                float before = run.Health.Current;
                run.Health.Heal(100f);
                run.Tick(Dt, feet, feet, null);
                if (shade.Burning) lit += Dt; else dark += Dt;
                if (!shade.Burning) Assert.AreEqual(run.Health.Max, Mathf.Max(before, run.Health.Current), 0.01f);
            }
            Assert.Greater(lit, 1f);
            Assert.Greater(dark, lit, "There has to be more shadow than light.");
            feet = new Vector3(0f, 0f, -10.5f);
            Step(0.1f);
            Assert.IsTrue(shade.Solved);
        }

        [Test]
        public void JumpingTheRingsIsFreeAndTheChainsBringItDown()
        {
            var spill = Room<SpillVault>(VaultKind.Spill);
            feet = new Vector3(4f, 0f, 0f);
            float before = run.Health.Current;
            Step(4f);
            Assert.Less(run.Health.Current, before);
            feet.y = 1f;
            before = run.Health.Current;
            Step(8f);
            Assert.AreEqual(before, run.Health.Current, 0.01f);
            foreach (var t in spill.Targets)
                for (int i = 0; i < Cfg.chainHits; i++) { Shoot(t.at); Step(0.2f); }
            Assert.IsTrue(spill.Solved);
        }

        [Test]
        public void TheRingsCanAlwaysBeLinedUp()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var rings = (RingsVault)VaultSim.Make(Cfg, Cfg.rooms.Find(r => r.kind == VaultKind.Rings), Vector3.zero, Game.families, seed);
                Assert.IsFalse(rings.Right(0) || rings.Right(1) || rings.Right(2));
                // The outer two first, since they drag the middle one.
                foreach (int i in new[] { 0, 2, 1 })
                    for (int n = 0; n < 4 && !rings.Right(i); n++) rings.Interact(rings.Stands[i]);
                Assert.IsTrue(rings.Solved, "Seed " + seed);
            }
        }

        [Test]
        public void SingingItBackOpensTheChoirAndAWrongNoteStartsTheRoundAgain()
        {
            var choir = Room<ChoirVault>(VaultKind.Choir);
            void Listen() { for (int i = 0; i < 1200 && choir.Singing; i++) Step(Dt); }
            Listen();
            int wrong = (choir.Tune[0] + 1) % choir.Targets.Count;
            Shoot(choir.Targets[wrong].at);
            Step(0.2f);
            Assert.IsTrue(choir.Singing, "It sings again.");
            Assert.AreEqual(0, choir.Round);
            for (int r = 0; r < Cfg.tune.Length; r++)
            {
                Listen();
                foreach (int n in new List<int>(choir.Tune)) { Shoot(choir.Targets[n].at); Step(0.5f); }
            }
            Assert.IsTrue(choir.Solved);
        }

        [Test]
        public void TheCanisterBurstsInYourHandsUnlessItsCooled()
        {
            var mail = Room<MailVault>(VaultKind.Mail);
            int burst = 0;
            mail.Burst += _ => burst++;
            feet = mail.Start;
            Step(1f);
            Assert.AreEqual(0f, mail.Heat, "Cold until it's touched.");
            mail.Interact(feet);
            Assert.IsTrue(mail.Carried);
            Assert.Less(mail.Burden, 1f);
            Step(Cfg.heatSeconds + 0.5f);
            Assert.AreEqual(1, burst);
            Assert.AreEqual(mail.Start, mail.Canister);

            // From pool to pool at the pace you can manage with it. Its thieves are somebody else's problem here.
            var way = new List<Vector3>(mail.Pools) { new(0f, 0f, -10f) };
            mail.Interact(feet);
            float pace = Game.campaign.player.moveSpeed * Cfg.carryPace;
            foreach (var goal in way)
            {
                while ((goal - feet).magnitude > 0.2f) { feet = Vector3.MoveTowards(feet, goal, pace * Dt); run.Health.Heal(99f); Step(Dt); }
                if (goal != way[^1]) Step(Cfg.coolSeconds);
            }
            Assert.AreEqual(1, burst, "It should be possible without it going off again.");
            Assert.IsTrue(mail.Solved);
        }

        [Test]
        public void KeepsakesHelpFromThenOnAndRoomsStayOpen()
        {
            string root = Path.Combine(Path.GetTempPath(), "roguelike_vault_tests_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SaveStore(root);
                var s = CampaignSession.LoadOrCreate(store, Game.campaign);
                foreach (var room in Cfg.rooms) Assert.IsNotNull(Game.campaign.levels.Keepsake(room.keepsake), room.id);
                float before = CharacterStats.Of(s.Character, Game.campaign.levels).stamina;
                Assert.IsTrue(s.TakeKeepsake("filter_scarf"));
                Assert.IsFalse(s.TakeKeepsake("filter_scarf"));
                Assert.Greater(CharacterStats.Of(s.Character, Game.campaign.levels).stamina, before);
                s.SolveVault("lung_room", "Lung Room");
                int xp = s.Character.xp;
                s.SolveVault("lung_room", "Lung Room");
                Assert.AreEqual(xp, s.Character.xp);
                var back = CampaignSession.LoadOrCreate(store, Game.campaign);
                Assert.IsTrue(back.VaultSolved("lung_room"));
                Assert.IsTrue(back.HasKeepsake("filter_scarf"));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
