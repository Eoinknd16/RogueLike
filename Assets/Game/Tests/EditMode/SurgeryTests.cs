using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The surgery table's rules, saves of builds, and the body grafts.</summary>
    public class SurgeryTests
    {
        string root;
        readonly List<Object> created = new();
        CampaignConfig cfg;
        EnemyFamilyConfig frog, crab;

        T Make<T>(string assetName = "") where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            so.name = assetName;
            created.Add(so);
            return so;
        }

        EnemyFamilyConfig Family(string id)
        {
            var f = Make<EnemyFamilyConfig>(id);
            f.speciesId = id;
            f.radius = 0.5f; f.maxHealth = 20f; f.damageTakenMultiplier = 1f;
            return f;
        }

        GraftConfig Graft(string id, string mount, EnemyFamilyConfig species, params int[] cost)
        {
            var g = Make<GraftConfig>(id);
            g.id = id; g.displayName = id; g.mount = mount; g.species = species; g.cost = cost;
            cfg.grafts.Add(g);
            return g;
        }

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "roguelike_surgery_tests_" + System.Guid.NewGuid().ToString("N"));
            cfg = Make<CampaignConfig>();
            cfg.researchForRank = new[] { 10, 30, 75 };
            cfg.stability = 12;
            cfg.frames.Add(new GunFrame { id = "scrap", displayName = "Scrap", biomass = 30, mounts = { "mouth", "flank" } });
            cfg.frames.Add(new GunFrame { id = "scout", displayName = "Scout", biomass = 50, mounts = { "mouth", "tail" }, unlockResearch = 40 });
            cfg.mounts.Add(new GraftMount { id = "tail", displayName = "Tail" });
            cfg.mounts.Add(new GraftMount { id = "mouth", displayName = "Mouth" });
            cfg.mounts.Add(new GraftMount { id = "flank", displayName = "Flank" });
            cfg.mounts.Add(new GraftMount { id = "body", displayName = "Body", body = true });
            frog = Family("frog"); crab = Family("crab");
            Graft("frog_tongue", "mouth", frog, 10, 10, 12);
            Graft("crab_claws", "flank", crab, 16, 16, 25);
            Graft("frog_legs", "body", frog, 8, 8, 9);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        CampaignSession Open() => CampaignSession.LoadOrCreate(new SaveStore(root), cfg);

        static BuildRecord Build(params (string mount, string graft, int rank)[] parts)
        {
            var b = new BuildRecord();
            foreach (var (mount, graft, rank) in parts) b.Set(mount, graft, rank);
            return b;
        }

        [Test]
        public void Commit_NeedsResearchThenSurvivesAReload()
        {
            var s = Open();
            var draft = Build(("mouth", "frog_tongue", 1), ("body", "frog_legs", 1));
            Assert.AreEqual(SurgeryResult.NeedsResearch, s.CommitBuild(draft, 0));
            Assert.AreEqual(0, s.Character.build.fitted.Count, "A refused surgery changes nothing.");

            s.Character.AddResearch("frog", 10);
            Assert.AreEqual(SurgeryResult.Ok, s.CommitBuild(draft, 0));
            draft.Set("mouth", null, 0);   // the draft is a copy; editing it later mustn't touch the save
            var again = Open();
            Assert.AreEqual("frog_tongue", again.Character.build.Get("mouth").graftId);
            Assert.AreEqual("frog_legs", again.Character.build.Get("body").graftId);
            Assert.AreEqual(10, again.Character.Research("frog"));
        }

        [Test]
        public void Commit_ChecksRankRoomMountAndRevision()
        {
            var s = Open();
            s.Character.AddResearch("frog", 29);
            s.Character.AddResearch("crab", 75);
            Assert.AreEqual(SurgeryResult.NeedsResearch, s.CommitBuild(Build(("mouth", "frog_tongue", 2)), 0));
            Assert.AreEqual(SurgeryResult.OverBiomass, s.CommitBuild(Build(("mouth", "frog_tongue", 1), ("flank", "crab_claws", 3)), 0));
            Assert.AreEqual(SurgeryResult.WrongMount, s.CommitBuild(Build(("flank", "frog_tongue", 1)), 0));
            Assert.AreEqual(SurgeryResult.UnknownGraft, s.CommitBuild(Build(("mouth", "no_such_part", 1)), 0));
            Assert.AreEqual(SurgeryResult.Ok, s.CommitBuild(Build(("mouth", "frog_tongue", 1), ("flank", "crab_claws", 1)), 0));
            Assert.AreEqual(SurgeryResult.Stale, s.CommitBuild(new BuildRecord(), 0));
            Assert.AreEqual(SurgeryResult.NoChange, s.CommitBuild(s.Character.build.Clone(), 1));
        }

        [Test]
        public void Frame_NeedsUnlockingAndDecidesTheMountsAndRoom()
        {
            var s = Open();
            s.Character.AddResearch("frog", 10);
            s.Character.AddResearch("crab", 20);
            var scout = Build(("mouth", "frog_tongue", 1));
            scout.frame = "scout";
            Assert.AreEqual(SurgeryResult.FrameLocked, s.CommitBuild(scout, 0));
            s.Character.AddResearch("crab", 10);
            Assert.AreEqual(SurgeryResult.Ok, s.CommitBuild(scout, 0));
            Assert.AreEqual("scout", Open().Character.build.frame);

            var noFlank = scout.Clone();
            noFlank.Set("flank", "crab_claws", 1);
            Assert.AreEqual(SurgeryResult.WrongMount, s.CommitBuild(noFlank, 1));
            Assert.AreEqual(SurgeryResult.Ok, s.UndoBuild());
            Assert.AreEqual("", s.Character.build.frame, "Undo brings the old frame back too.");
        }

        [Test]
        public void Undo_PutsBackThePreviousBuildEvenAfterAReload()
        {
            var s = Open();
            s.Character.AddResearch("frog", 10);
            s.CommitBuild(Build(("mouth", "frog_tongue", 1)), 0);
            s.CommitBuild(new BuildRecord(), 1);
            var again = Open();
            Assert.AreEqual(0, again.Character.build.fitted.Count);
            Assert.AreEqual(SurgeryResult.Ok, again.UndoBuild());
            Assert.AreEqual(1, again.Character.build.Get("mouth").rank);
            again.UndoBuild();
            Assert.AreEqual(0, again.Character.build.fitted.Count, "Undoing twice redoes it.");
        }

        [Test]
        public void UnknownPart_StaysInTheSaveAndDoesntBlockOtherSurgery()
        {
            var s = Open();
            s.Character.AddResearch("crab", 10);
            s.Character.build.Set("mouth", "part_from_a_newer_version", 2);
            s.Save();
            var again = Open();
            var draft = again.Character.build.Clone();
            draft.Set("flank", "crab_claws", 1);
            Assert.AreEqual(SurgeryResult.Ok, again.CommitBuild(draft, 0));
            Assert.AreEqual("part_from_a_newer_version", Open().Character.build.Get("mouth").graftId);
        }

        [Test]
        public void InterruptedWrite_StillFindsTheCharacter()
        {
            var s = Open();
            s.Character.AddResearch("frog", 10);
            s.CommitBuild(Build(("mouth", "frog_tongue", 1)), 0);
            s.Save();   // the backup now holds the build as well
            string path = Path.Combine(root, "characters", s.Character.characterId + ".json");
            File.Delete(path);
            var again = Open();
            Assert.AreEqual(s.Character.characterId, again.Character.characterId);
            Assert.AreEqual(1, again.Character.build.Get("mouth").rank);
        }

        [Test]
        public void VersionOneSave_LoadsWithAnEmptyBuild()
        {
            new SaveStore(root);
            File.WriteAllText(Path.Combine(root, "characters", "old.json"),
                "{\"schemaVersion\":1,\"characterId\":\"old\",\"level\":3,\"research\":[{\"speciesId\":\"frog\",\"points\":15}]}");
            var s = Open();
            Assert.AreEqual("old", s.Character.characterId);
            Assert.AreEqual(15, s.Character.Research("frog"));
            Assert.AreEqual(CharacterRecord.CurrentVersion, s.Character.schemaVersion);
            Assert.AreEqual(SurgeryResult.Ok, s.CommitBuild(Build(("mouth", "frog_tongue", 1)), 0));
        }

        [Test]
        public void Specimen_PaysOnce()
        {
            cfg.researchPerSpecimen = 10;
            var s = Open();
            Assert.IsTrue(s.CollectSpecimen("basin/vault/frog", "frog"));
            Assert.IsFalse(s.CollectSpecimen("basin/vault/frog", "frog"));
            Assert.IsFalse(Open().CollectSpecimen("basin/vault/frog", "frog"));
            Assert.AreEqual(10, Open().Character.Research("frog"));
        }

        HordeSim Horde()
        {
            var h = Make<HordeConfig>();
            h.capacity = 16; h.gridCellSize = 2f; h.separationSpacing = 1f;
            return new HordeSim(h, new List<EnemyFamilyConfig> { frog }, 50f);
        }

        static PlayerTarget PlayerAt(Vector3 feet) => new() { position = feet, radius = 0.4f, height = 1.8f };

        [Test]
        public void Brace_CutsOneHitThenRecovers()
        {
            var g = Make<GraftConfig>();
            g.trait = BodyTrait.Brace; g.cost = new[] { 1 }; g.braceReduction = new[] { 0.5f }; g.braceCooldown = new[] { 2f }; g.braceFirmRank = 3;
            var body = new BodyGraftSim(Horde());
            Assert.AreEqual(10f, body.Brace(0.1f, 10f), "Nothing fitted: nothing changes.");
            body.Set(g, 1);
            Assert.AreEqual(5f, body.Brace(0.1f, 10f), 1e-4f);
            Assert.IsFalse(body.FirmThisTick);
            Assert.AreEqual(10f, body.Brace(0.1f, 10f), 1e-4f);
            body.Brace(2f, 0f);
            Assert.AreEqual(5f, body.Brace(0.1f, 10f), 1e-4f);
        }

        [Test]
        public void DodgeMine_ArmsThenHurtsWhatComesNear()
        {
            var g = Make<GraftConfig>();
            g.trait = BodyTrait.DodgeMine; g.cost = new[] { 1 };
            g.mineDamage = new[] { 12f }; g.mineRadius = new[] { 2.5f }; g.mineCount = new[] { 1 };
            g.mineArmTime = 0.4f; g.mineTrigger = 1.6f; g.mineLife = 5f;
            var horde = Horde();
            var body = new BodyGraftSim(horde);
            body.Set(g, 1);
            int id = horde.Spawn(0, new Vector3(1f, 0f, 0f));
            var far = PlayerAt(new Vector3(0f, 0f, 30f));
            horde.Tick(0.001f, far);
            body.Dodged(new Vector3(20f, 0f, 0f));
            body.Dodged(Vector3.zero);
            Assert.AreEqual(1, body.Mines.Count, "The first one fizzles: only one can lie armed.");
            body.Tick(0.2f, far);
            Assert.AreEqual(20f, horde.Health[id], "Not armed yet.");
            body.Tick(0.3f, far);
            Assert.AreEqual(8f, horde.Health[id], 1e-3f);
            Assert.AreEqual(0, body.Mines.Count);
        }

        [Test]
        public void EatingDoesntGrowMutationsWhenTheTableSetsThem()
        {
            var tongue = Make<TongueMutationConfig>();
            tongue.family = frog; tongue.thresholds = new[] { 1, 2 };
            var eating = new EatingTracker(1);
            var m = new MutationSystem(new MutationConfig[] { tongue }, new List<EnemyFamilyConfig> { frog }, eating) { GrowsFromEating = false };
            eating.Eat(0, 5);
            Assert.AreEqual(0, m.Level(0));
            m.GrowsFromEating = true;   // survival
            eating.Eat(0);
            Assert.AreEqual(2, m.Level(0));
        }

        [Test]
        public void TheOpeningGoesInOrderAndIsSaved()
        {
            var store = new SaveStore(root);
            var session = CampaignSession.Create(store, cfg, "stalker");
            Assert.AreEqual(OpeningStep.Start, session.Character.opening);
            Assert.IsFalse(session.AdvanceOpening(OpeningStep.FoundPip), "Pip can't be found before the chassis.");
            Assert.IsTrue(session.AdvanceOpening(OpeningStep.HasChassis));
            Assert.IsFalse(session.AdvanceOpening(OpeningStep.HasChassis), "Only once.");
            Assert.IsTrue(session.AdvanceOpening(OpeningStep.FoundPip));

            var again = CampaignSession.LoadOrCreate(store, cfg);
            Assert.AreEqual(OpeningStep.FoundPip, again.Character.opening);
            Assert.AreEqual("stalker", again.Character.heroId);
            Assert.AreEqual(session.World.worldId, again.World.worldId);
        }

        [Test]
        public void ACharacterFromBeforeTheOpeningAlreadyHasPip()
        {
            var store = new SaveStore(root);
            store.Save(new CharacterRecord { characterId = "old", schemaVersion = 2 });
            var session = CampaignSession.LoadOrCreate(store, cfg);
            Assert.AreEqual("old", session.Character.characterId);
            Assert.AreEqual(OpeningStep.Joined, session.Character.opening);
            Assert.AreEqual(CharacterRecord.CurrentVersion, session.Character.schemaVersion);
        }

        [Test]
        public void ANewCampaignKeepsTheOldCharacterOnDisk()
        {
            var store = new SaveStore(root);
            var first = CampaignSession.Create(store, cfg, "scrapper");
            var second = CampaignSession.Create(store, cfg, "alchemist");
            Assert.AreNotEqual(first.Character.characterId, second.Character.characterId);
            Assert.AreNotEqual(first.World.worldId, second.World.worldId);
            Assert.AreEqual("scrapper", store.LoadCharacter(first.Character.characterId).heroId);
        }

        [Test]
        public void CreaturesLeaveAnUnarmedScavengerAlone()
        {
            var game = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            if (game == null) Assert.Ignore("Needs Assets/Game/Data/GameConfig.asset.");
            var horde = new HordeSim(game.horde, game.families, 100f, 1) { Territory = game.territory, Peaceful = true };
            var player = new PlayerTarget { position = Vector3.zero, radius = 0.4f, height = 1.8f };
            for (int f = 0; f < game.families.Count; f++) horde.SpawnResident(f, new Vector3(0.6f, 0f, 0.1f * f), Vector3.zero, 3f);
            float hurt = 0f;
            for (int i = 0; i < 200; i++) hurt += horde.Tick(0.05f, player);
            horde.Noise(Vector3.zero, 20f);
            Assert.AreEqual(0f, hurt);
            for (int k = 0; k < horde.Count; k++) Assert.IsFalse(horde.Awake[horde.Live[k]]);

            horde.Peaceful = false;
            for (int i = 0; i < 200; i++) hurt += horde.Tick(0.05f, player);
            Assert.Greater(hurt, 0f, "And come for them once there's a weapon.");
        }
    }
}
