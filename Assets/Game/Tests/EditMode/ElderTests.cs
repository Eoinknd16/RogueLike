using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Family elders: big, tough lair bosses that wind up a ground slam and can't be swallowed by the tongue.</summary>
    public class ElderTests
    {
        TerritoryConfig terr;

        [TearDown]
        public void TearDown()
        {
            if (terr != null) Object.DestroyImmediate(terr);
        }

        HordeSim NewHorde()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            if (config == null) Assert.Ignore("Needs Assets/Game/Data/GameConfig.asset.");
            terr = ScriptableObject.CreateInstance<TerritoryConfig>();
            terr.sightRange = 10f;
            terr.loseRange = 100f;
            terr.loseSeconds = 100f;
            var def = ElderDef.Default(config.families[0]);
            def.scale = 3f;
            def.healthMultiplier = 40f;
            def.slamRange = 6f;
            def.slamRadius = 8f;
            def.slamWindup = 0.5f;
            def.slamDamage = 30f;
            def.slamCooldown = 4f;
            terr.elders.Add(def);
            var horde = new HordeSim(config.horde, config.families, 100f, 1);
            horde.Territory = terr;
            return horde;
        }

        static PlayerTarget At(Vector3 p) => new() { position = p, radius = 0.4f, height = 1.8f };

        [Test]
        public void ElderIsBiggerAndTougherThanItsFamily()
        {
            var h = NewHorde();
            int normal = h.Spawn(0, new Vector3(-20, 0, 0));
            int elder = h.SpawnElder(0, 0, new Vector3(20, 0, 0));
            Assert.IsTrue(h.IsElder(elder));
            Assert.IsFalse(h.IsElder(normal));
            Assert.AreEqual(h.Radius(normal) * 3f, h.Radius(elder), 1e-4f);
            Assert.AreEqual(h.MaxHealth(normal) * 40f, h.MaxHealth(elder), 1e-3f);
        }

        [Test]
        public void TongueTargetingSkipsElders()
        {
            var h = NewHorde();
            int elder = h.SpawnElder(0, 0, new Vector3(3, 0, 0));
            Assert.AreEqual(elder, h.FindNearest(Vector3.zero, 10f));
            Assert.AreEqual(-1, h.FindNearest(Vector3.zero, 10f, includeElders: false));
        }

        [Test]
        public void SlamWarnsThenHitsAfterTheWindup()
        {
            var h = NewHorde();
            int elder = h.SpawnElder(0, 0, Vector3.zero);
            var player = At(new Vector3(h.Radius(elder) + 3f, 0, 0));
            int started = 0;
            h.SlamStarted += (id, r, w) => started++;
            h.WakeUp(elder);

            float early = h.Tick(0.1f, player);
            Assert.AreEqual(1, started, "In range, it starts winding up.");
            Assert.Less(early, 30f, "No slam damage during the windup.");

            float total = 0f;
            for (int i = 0; i < 6; i++) total += h.Tick(0.1f, player);
            Assert.GreaterOrEqual(total, 30f, "The slam lands once the windup ends.");
            Assert.AreEqual(1, started, "Then it cools down instead of slamming again.");
        }

        [Test]
        public void OnlyABombElderSlamsWithFire()
        {
            var h = NewHorde();
            bool? slam = null;
            h.Exploded += (at, r) => slam = h.BlastIsSlam;
            int elder = h.SpawnElder(0, 0, Vector3.zero);
            var player = At(new Vector3(h.Radius(elder) + 3f, 0, 0));
            h.WakeUp(elder);
            for (int i = 0; i < 8; i++) h.Tick(0.1f, player);
            Assert.AreEqual(true, slam, "A frog's slam is dust and stones.");
            Assert.IsFalse(h.BlastIsSlam, "Only while it lands.");
            h.Explode(Vector3.zero, 3f, 0f, 0f, false, player);
            Assert.AreEqual(false, slam, "Any other blast is an explosion.");
        }

        [Test]
        public void KillingAnElderReportsWhichOne()
        {
            var h = NewHorde();
            int seen = -2;
            h.Killed += (f, p, byPlayer) => seen = h.KillElder;
            int elder = h.SpawnElder(0, 0, Vector3.zero);
            h.Kill(elder, true);
            Assert.AreEqual(0, seen, "Read during the Killed event.");
            int normal = h.Spawn(0, new Vector3(10, 0, 0));
            h.Kill(normal, true);
            Assert.AreEqual(-1, seen);
        }
    }
}
