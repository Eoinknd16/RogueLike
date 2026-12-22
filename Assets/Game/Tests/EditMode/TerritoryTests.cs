using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Main mode's territories: calm residents wake on sight, noise and hurt, wake their neighbours, and calm down when the player is long gone.</summary>
    public class TerritoryTests
    {
        TerritoryConfig terr;

        [TearDown]
        public void TearDown()
        {
            if (terr != null) Object.DestroyImmediate(terr);
        }

        HordeSim NewHorde(GroundMap ground = null)
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            if (config == null) Assert.Ignore("Needs Assets/Game/Data/GameConfig.asset.");
            terr = ScriptableObject.CreateInstance<TerritoryConfig>();
            terr.sightRange = 10f;
            terr.alertRadius = 5f;
            terr.loseRange = 30f;
            terr.loseSeconds = 2f;
            terr.eyeHeight = 1f;
            var horde = new HordeSim(config.horde, config.families, 100f, 1);
            horde.Ground = ground;
            horde.Territory = terr;
            return horde;
        }

        static PlayerTarget At(Vector3 p) => new() { position = p, radius = 0.4f, height = 1.8f };

        int Crab(HordeSim h) => h.FamilyCount > 2 ? 2 : 0;

        [Test]
        public void ResidentStaysCalmOutOfSightAndWakesInSight()
        {
            var h = NewHorde();
            int id = h.SpawnResident(Crab(h), new Vector3(0, 0, 0), Vector3.zero, 3f);
            h.Tick(0.1f, At(new Vector3(20, 0, 0)));
            Assert.IsFalse(h.Awake[id], "20 m away is out of sight.");
            h.Tick(0.1f, At(new Vector3(8, 0, 0)));
            Assert.IsTrue(h.Awake[id], "8 m away is in sight.");
        }

        [Test]
        public void WakingSpreadsToNeighboursButNotFarAway()
        {
            var h = NewHorde();
            int a = h.SpawnResident(Crab(h), new Vector3(0, 0, 0), Vector3.zero, 3f);
            int b = h.SpawnResident(Crab(h), new Vector3(3, 0, 0), Vector3.zero, 3f);
            int far = h.SpawnResident(Crab(h), new Vector3(40, 0, 0), new Vector3(40, 0, 0), 3f);
            var away = At(new Vector3(0, 0, -60));
            h.Tick(0.02f, away);
            h.WakeUp(a);
            h.Tick(0.02f, away);
            h.Tick(0.02f, away);
            Assert.IsTrue(h.Awake[b], "A neighbour within the alert radius wakes.");
            Assert.IsFalse(h.Awake[far], "One 40 m away doesn't.");
        }

        [Test]
        public void ARockBlocksTheLineOfSight()
        {
            // A 20 x 3 strip with a tall rock (9) between the creature and the player.
            var heights = new float[60];
            var walkable = new bool[60];
            for (int i = 0; i < 60; i++) walkable[i] = true;
            for (int z = 0; z < 3; z++) { heights[z * 20 + 10] = 9f; walkable[z * 20 + 10] = false; }
            var ground = new GroundMap(0f, 0f, 1f, 20, 3, heights, walkable, 1f, new Vector3(2, 0, 1.5f));
            var h = NewHorde(ground);
            int id = h.SpawnResident(Crab(h), new Vector3(6.5f, 0, 1.5f), new Vector3(6.5f, 0, 1.5f), 1f);
            h.Tick(0.1f, At(new Vector3(14.5f, 0, 1.5f)));
            Assert.IsFalse(h.Awake[id], "The rock hides the player.");
            Assert.IsTrue(ground.LineClear(new Vector3(2, 1, 1.5f), new Vector3(8, 1, 1.5f)), "Open ground doesn't block.");
        }

        [Test]
        public void NoiseAndHurtWakeCreatures()
        {
            var h = NewHorde();
            int a = h.SpawnResident(Crab(h), new Vector3(0, 0, 0), Vector3.zero, 3f);
            int b = h.SpawnResident(Crab(h), new Vector3(50, 0, 0), new Vector3(50, 0, 0), 3f);
            var away = At(new Vector3(0, 0, -60));
            h.Tick(0.02f, away);
            h.Noise(new Vector3(2, 0, 0), 5f);
            Assert.IsTrue(h.Awake[a]);
            h.Damage(b, 0.01f, byPlayer: true);
            Assert.IsTrue(h.Awake[b]);
        }

        [Test]
        public void AwakeResidentCalmsDownWhenThePlayerIsLongGone()
        {
            var h = NewHorde();
            int id = h.SpawnResident(Crab(h), Vector3.zero, Vector3.zero, 3f);
            h.WakeUp(id);
            var gone = At(new Vector3(0, 0, 90));
            for (int i = 0; i < 10; i++) h.Tick(0.1f, gone);
            Assert.IsTrue(h.Awake[id], "Still hunting after 1 s.");
            for (int i = 0; i < 15; i++) h.Tick(0.1f, gone);
            Assert.IsFalse(h.Awake[id], "Calm after 2.5 s that far away.");
        }

        [Test]
        public void HuntersFromTheSpawnerAreAlwaysAwake()
        {
            var h = NewHorde();
            int id = h.Spawn(Crab(h), new Vector3(0, 0, 0));
            Assert.IsTrue(h.Awake[id]);
        }

        [Test]
        public void RandomDensStayInsideTheirArea()
        {
            var h = NewHorde();
            const int size = 200;
            var walkable = new bool[size * size];
            System.Array.Fill(walkable, true);
            h.Ground = new GroundMap(-100f, -100f, 1f, size, size, new float[size * size], walkable, 1f, Vector3.zero);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            terr.safeRadius = 5f;
            terr.territoryRadius = 20f;
            terr.minDenSpacing = 2f;
            terr.entries.Add(new TerritoryEntry { family = config.families[0], dens = 4, residentsMin = 1, residentsMax = 1, denRadius = 2f });
            var area = new Rect(-60f, -50f, 80f, 60f);
            var sim = new TerritorySim(terr, h, config.families, 100f) { Area = area };
            sim.Tick(0.02f, Vector3.zero, 1f);
            Assert.Greater(sim.Dens.Count, 6);
            foreach (var den in sim.Dens)
                Assert.IsTrue(area.Contains(new Vector2(den.center.x, den.center.z)), $"Den at {den.center} is outside.");
        }

        [Test]
        public void TheCreatureGridHoldsExactlyWhatWasPutIn()
        {
            var grid = new SpatialGrid(50f, 2f, 100);
            var at = new Vector3[100];
            var ids = new int[100];
            var random = new System.Random(3);
            for (int round = 0; round < 5; round++)
            {
                int count = 100 - round * 20;
                for (int i = 0; i < count; i++)
                {
                    ids[i] = i;
                    at[i] = new Vector3(random.Next(-12, 12), 0f, random.Next(-12, 12));
                }
                grid.Build(at, ids, count);
                int seen = 0;
                for (int z = 0; z < grid.Height; z++)
                for (int x = 0; x < grid.Width; x++)
                {
                    grid.CellRange(x, z, out int start, out int end);
                    for (int k = start; k < end; k++, seen++)
                    {
                        Vector3 p = at[grid.Item(k)];
                        Assert.IsTrue(grid.CellX(p.x) == x && grid.CellZ(p.z) == z, "Listed in the wrong cell.");
                    }
                }
                Assert.AreEqual(count, seen, "Nothing left over from the round before.");
            }
        }
    }
}
