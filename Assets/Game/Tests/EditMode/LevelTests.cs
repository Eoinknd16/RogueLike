using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Levels: the plan's curve, one-off pay, points and what they do.</summary>
    public class LevelTests
    {
        string root;
        static CampaignConfig Cfg => AssetDatabase.LoadAssetAtPath<CampaignConfig>("Assets/Game/Data/Campaign.asset");

        [SetUp]
        public void SetUp() => root = Path.Combine(Path.GetTempPath(), "roguelike_level_tests_" + System.Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        [TestCase(5, 520)]
        [TestCase(10, 1620)]
        [TestCase(20, 5320)]
        [TestCase(40, 18720)]
        [TestCase(60, 40120)]
        public void TheCurveIsThePlans(int level, int xp)
        {
            CheckCurve(level, xp);
        }

        /// <summary>Everything the first region ever pays, against the plan's 600 for the opening and 1,200 for the region, with a little over for whoever finds the lot.</summary>
        [Test]
        public void TheWholeBasinIsWorthAboutTenLevels()
        {
            var c = Cfg;
            var l = c.levels;
            int opening = l.chassis + l.foundPip + l.joined;
            Assert.AreEqual(600, opening);
            Assert.AreEqual(480, l.warden, "Two fifths of the region's 1,200");
            int rest = c.brassback.xp + c.thief.xp + l.place * c.places.Count + (l.species + l.elder + c.hunts.xp + c.hunts.wantedXp) * c.hunts.species.Count
                + l.gun * (c.patterns.Count - 1) + l.specimen * c.vaultSpecimens.Count + l.vault * c.vaults.rooms.Count
                + c.roads.xp * (c.roads.sights.FindAll(s => s.xp == 0).Count - 1) + c.roads.plugXp + c.grapple.xp * c.grapple.ledges.Count + c.elites.firstXp * 2;
            Assert.That(rest, Is.InRange(720, 1050), "Three fifths, and some over. Added something? Take it off something else");
            Assert.That(Levels.LevelFor(opening + l.warden + rest, l), Is.InRange(10, 11));
        }

        void CheckCurve(int level, int xp)
        {
            Assert.AreEqual(xp, Levels.XpAt(level, Cfg.levels));
            Assert.AreEqual(level, Levels.LevelFor(xp, Cfg.levels));
            Assert.AreEqual(level - 1, Levels.LevelFor(xp - 1, Cfg.levels));
        }

        [Test]
        public void SixtyLevelsGive177Points() =>
            Assert.AreEqual(177, Levels.PointsEarned(new CharacterRecord { xp = 1000000 }, Cfg.levels));

        [Test]
        public void EverythingPaysOnceAndIsSaved()
        {
            var store = new SaveStore(root);
            var s = CampaignSession.LoadOrCreate(store, Cfg);
            Assert.IsTrue(s.Award("place/x", 90, "x"));
            Assert.IsFalse(s.Award("place/x", 90, "x"));
            int level = 0;
            s.LevelledUp += l => level = l;
            Assert.IsTrue(s.Award("place/y", 90, "y"));
            Assert.AreEqual(2, level);
            var back = CampaignSession.LoadOrCreate(store, Cfg);
            Assert.AreEqual(180, back.Character.xp);
            Assert.AreEqual(2, back.Character.level);
            Assert.IsFalse(back.Award("place/x", 90, "x"), "Paid again after a reload.");
        }

        [Test]
        public void SomeoneFromBeforeLevelsIsPaidForWhatTheyDid()
        {
            var store = new SaveStore(root);
            var old = new CharacterRecord { characterId = "old", schemaVersion = 3, opening = OpeningStep.Joined };
            old.AddResearch("frog", 12);
            store.Save(old);
            var s = CampaignSession.LoadOrCreate(store, Cfg);
            var l = Cfg.levels;
            Assert.AreEqual(l.chassis + l.foundPip + l.joined + l.species, s.Character.xp);
            Assert.AreEqual(Levels.LevelFor(s.Character.xp, l), s.Character.level);
            int xp = s.Character.xp;
            Assert.AreEqual(xp, CampaignSession.LoadOrCreate(store, Cfg).Character.xp, "Paid twice.");
        }

        [Test]
        public void PointsRunOutAndComeBack()
        {
            var s = CampaignSession.LoadOrCreate(new SaveStore(root), Cfg);
            Assert.IsFalse(s.SpendPoint("vitality"), "A new character has no points.");
            s.Award("a", Levels.XpAt(2, Cfg.levels), "a");
            for (int i = 0; i < Cfg.levels.pointsPerLevel; i++) Assert.IsTrue(s.SpendPoint("vitality"));
            Assert.IsFalse(s.SpendPoint("vitality"));
            Assert.IsFalse(s.SpendPoint("no such thing"));
            float health = CharacterStats.Of(s.Character, Cfg.levels).health;
            Assert.AreEqual(3 * 4f + Cfg.levels.healthPerLevel, health, 1e-3f);
            Assert.AreEqual(SurgeryResult.Ok, s.Respec());
            Assert.AreEqual(Cfg.levels.pointsPerLevel, Levels.PointsFree(s.Character, Cfg.levels));
        }

        [Test]
        public void BiologyMakesRoomAndCantBeTakenBackWhileItsUsed()
        {
            var s = CampaignSession.LoadOrCreate(new SaveStore(root), Cfg);
            int room = Surgery.Room(s.Character, "", Cfg, body: true);
            s.Award("a", Levels.XpAt(8, Cfg.levels), "a");
            for (int i = 0; i < 20; i++) Assert.IsTrue(s.SpendPoint("biology"));
            Assert.AreEqual(room + 10, Surgery.Room(s.Character, "", Cfg, body: true));
            // The three dearest body parts that need the extra room.
            foreach (var g in Cfg.grafts) if (g.species != null) s.Character.AddResearch(CampaignSession.SpeciesOf(g.species), 100);
            var draft = s.Character.build.Clone();
            var taken = new HashSet<string>();
            var body = new List<GraftConfig>();
            foreach (var g in Cfg.grafts) if (Cfg.Mount(g.mount).body) body.Add(g);
            body.Sort((a, b) => b.Cost(1).CompareTo(a.Cost(1)));
            foreach (var g in body)
                if (taken.Add(g.mount) && Surgery.Load(draft, Cfg, true) <= room) draft.Set(g.mount, g.id, 1);
            Assert.Greater(Surgery.Load(draft, Cfg, true), room);
            Assert.AreEqual(SurgeryResult.Ok, s.CommitBuild(draft, s.Character.buildRevision));
            Assert.AreEqual(SurgeryResult.OverStability, s.Respec());
            Assert.AreEqual(20, s.Character.Points("biology"));
        }

        [Test]
        public void TheMapRemembersWhereTheyveBeen()
        {
            var store = new SaveStore(root);
            var s = CampaignSession.LoadOrCreate(store, Cfg);
            var here = new Vector3(256f, 0f, 0f);
            Assert.IsFalse(s.Explored(here));
            s.Explore(here, 85f);
            s.Save();
            var back = CampaignSession.LoadOrCreate(store, Cfg);
            Assert.IsTrue(back.Explored(here));
            Assert.IsTrue(back.Explored(here + Vector3.forward * 60f));
            Assert.IsFalse(back.Explored(here + Vector3.forward * 200f));
            Assert.IsFalse(back.Explored(new Vector3(-256f, 0f, 0f)), "The other side of the map.");
            Assert.IsFalse(back.Explored(new Vector3(5000f, 0f, 0f)), "Off it altogether.");
            // West, +X, is on the picture's left, and south, +Z, at its foot.
            var fog = back.ExploredPicture();
            var area = Cfg.mapArea;
            Color At(Vector3 p) => fog.GetPixelBilinear((area.xMax - p.x) / area.width, (area.yMax - p.z) / area.height);
            Assert.Less(At(here).a, 0.05f);
            Assert.Greater(At(new Vector3(-256f, 0f, 0f)).a, 0.8f);
            Object.DestroyImmediate(fog);
        }

        [Test]
        public void LaterPointsCountForLess()
        {
            var l = Cfg.levels;
            var health = l.Attribute("vitality").gains[0];
            Assert.AreEqual(80f, Levels.Worth(health, 20, l), 1e-3f);
            Assert.AreEqual(120f, Levels.Worth(health, 40, l), 1e-3f);
            Assert.AreEqual(140f, Levels.Worth(health, 60, l), 1e-3f);
        }

        [Test]
        public void MoreHealthIsHealthYouHave()
        {
            var h = new PlayerHealth();
            h.Init(100f);
            h.TakeDamage(40f);
            h.Resize(120f);
            Assert.AreEqual(80f, h.Current, 1e-3f);
            h.Resize(100f);
            Assert.AreEqual(80f, h.Current, 1e-3f);
            h.Resize(50f);
            Assert.AreEqual(50f, h.Current, 1e-3f);
        }
    }
}
