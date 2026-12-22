using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Campaign records, the save store and research earning.</summary>
    public class CampaignSaveTests
    {
        string root;
        readonly List<Object> created = new();

        [SetUp]
        public void SetUp() => root = Path.Combine(Path.GetTempPath(), "roguelike_save_tests_" + System.Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        T Make<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            created.Add(so);
            return so;
        }

        [Test]
        public void Character_RoundTrips()
        {
            var store = new SaveStore(root);
            var c = new CharacterRecord { characterId = "abc", level = 4, xp = 250 };
            c.AddResearch("frog", 3);
            c.AddResearch("frog", 2);
            c.AddResearch("crab", 1);
            store.Save(c);

            var back = store.LoadCharacter("abc");
            Assert.AreEqual(4, back.level);
            Assert.AreEqual(250, back.xp);
            Assert.AreEqual(5, back.Research("frog"));
            Assert.AreEqual(1, back.Research("crab"));
            Assert.AreEqual(CharacterRecord.CurrentVersion, back.schemaVersion);
        }

        [Test]
        public void World_FlagsAreKeyedAndVersioned()
        {
            var w = new WorldRecord { worldId = "w1" };
            var f = w.Set(WorldKey.Of("basin", "dry_lock_open"), 1);
            Assert.AreEqual(1, f.version);
            w.Set("basin/dry_lock_open", 1);
            Assert.AreEqual(1, f.version, "Setting the same state again isn't a change.");
            w.Set("basin/dry_lock_open", 2);
            Assert.AreEqual(2, f.version);

            var store = new SaveStore(root);
            store.Save(w);
            var back = store.LoadWorld("w1");
            Assert.AreEqual(2, back.Get("basin/dry_lock_open"));
            Assert.AreEqual(7, back.Get("basin/missing", 7));
        }

        [Test]
        public void CorruptSave_FallsBackToTheBackup()
        {
            var store = new SaveStore(root);
            store.Save(new CharacterRecord { characterId = "abc", level = 2 });
            store.Save(new CharacterRecord { characterId = "abc", level = 3 });   // level 2 is now the backup
            File.WriteAllText(Path.Combine(root, "characters", "abc.json"), "{ not json");
            Assert.AreEqual(2, store.LoadCharacter("abc").level);
        }

        [Test]
        public void Session_ContinuesTheSameCharacterAndWorld()
        {
            var cfg = Make<CampaignConfig>();
            var first = CampaignSession.LoadOrCreate(new SaveStore(root), cfg);
            first.Character.AddResearch("frog", 4);
            first.SetFlag("basin", "pump", 1);
            first.Save();

            var again = CampaignSession.LoadOrCreate(new SaveStore(root), cfg);
            Assert.AreEqual(first.Character.characterId, again.Character.characterId);
            Assert.AreEqual(first.World.worldId, again.World.worldId);
            Assert.AreEqual(4, again.Character.Research("frog"));
            Assert.AreEqual(1, again.GetFlag("basin", "pump"));
        }

        [Test]
        public void Session_EarnsResearchFromKillsAndEating()
        {
            var cfg = Make<CampaignConfig>();
            cfg.researchPerKill = 1;
            cfg.researchPerEat = 2;
            var frog = Make<EnemyFamilyConfig>();
            frog.name = "Frog";
            frog.speciesId = "frog";
            frog.radius = 0.5f; frog.maxHealth = 5f; frog.damageTakenMultiplier = 1f;
            var families = new List<EnemyFamilyConfig> { frog };

            var h = Make<HordeConfig>();
            h.capacity = 16; h.gridCellSize = 2f; h.separationSpacing = 1f;
            var horde = new HordeSim(h, families, 50f);
            var eating = new EatingTracker(families.Count);

            var session = CampaignSession.LoadOrCreate(new SaveStore(root), cfg);
            session.Bind(horde, eating, families);
            int id = horde.Spawn(0, Vector3.zero);
            horde.Damage(id, 10f, byPlayer: true);
            eating.Eat(0);
            eating.Eat(0, 2);
            Assert.AreEqual(1 + 2 * 3, session.Character.Research("frog"));
        }
    }
}
