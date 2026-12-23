using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The campaign's creatures: they warn you, then they spring. Survival's don't.</summary>
    public class ThreatTests
    {
        const float Step = 1f / 60f;
        readonly List<Object> created = new();
        ThreatConfig threat;
        EnemyFamilyConfig family;
        HordeSim horde;
        Vector3 feet;
        float hurt;

        T Make<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            created.Add(so);
            return so;
        }

        [SetUp]
        public void SetUp()
        {
            family = Make<EnemyFamilyConfig>();
            family.radius = 0.5f; family.maxHealth = 20f; family.damageTakenMultiplier = 1f; family.moveSpeed = 2f;
            family.contactDamage = 5f; family.contactCooldown = 1f; family.attackWindup = 0.3f;
            threat = Make<ThreatConfig>();
            (threat.farHealth, threat.farDamage, threat.farSpeed) = (1f, 1f, 1f);
            threat.springs.Add(new ThreatConfig.Spring { family = family, speed = 5f, damage = 10f, range = 3.5f, windup = 0.6f, lungeSpeed = 14f, lungeMetres = 11f, rest = 1f });
            var h = Make<HordeConfig>();
            h.capacity = 64; h.gridCellSize = 2f; h.separationSpacing = 1f; h.contactReach = 0.15f; h.attackLunge = 0.5f;
            var territory = Make<TerritoryConfig>();
            territory.sightRange = 40f; territory.loseRange = 200f; territory.loseSeconds = 50f;
            horde = new HordeSim(h, new List<EnemyFamilyConfig> { family }, 200f, 1) { Territory = territory, Threat = threat };
            (feet, hurt) = (Vector3.zero, 0f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        void Tick() => hurt += horde.Tick(Step, new PlayerTarget { position = feet, radius = 0.35f, height = 1.7f });

        // Runs until one rears up. Gives its number.
        int Rear(Vector3 going)
        {
            int id = horde.Spawn(0, new Vector3(12f, 0f, 0f));
            for (int i = 0; i < 1200 && horde.AttackLeft[id] < 0f; i++) { feet += going * Step; Tick(); }
            Assert.GreaterOrEqual(horde.AttackLeft[id], 0f, "it never came for them");
            return id;
        }

        [Test]
        public void ItWarnsYouAndThenItsOnYou()
        {
            Rear(Vector3.zero);
            float warned = 0f;
            for (int i = 0; i < 300 && hurt <= 0f; i++) { Tick(); warned += Step; }
            Assert.AreEqual(10f, hurt, "one spring, one hit");
            Assert.GreaterOrEqual(warned, 0.6f, "seconds from rearing up to landing");
        }

        [Test]
        public void BackingStraightOffDoesntSaveYou()
        {
            Rear(new Vector3(-4.5f, 0f, 0f));
            for (int i = 0; i < 90; i++) { feet += new Vector3(-4.5f, 0f, 0f) * Step; Tick(); }
            Assert.Greater(hurt, 0f);
        }

        [Test]
        public void SteppingAsideAsItLeapsDoes()
        {
            int id = Rear(Vector3.zero);
            while (!horde.Springing(id)) Tick();
            for (int i = 0; i < 60; i++) { if (i < 20) feet += new Vector3(0f, 0f, 14f) * Step; Tick(); }
            Assert.AreEqual(0f, hurt);
        }

        [Test]
        public void OnlySoManyAtOnce()
        {
            threat.mostAtOnce = 3;
            for (int i = 0; i < 16; i++) horde.Spawn(0, Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * 9f);
            int most = 0;
            for (int t = 0; t < 600; t++)
            {
                Tick();
                int n = 0;
                for (int k = 0; k < horde.Count; k++) if (horde.AttackLeft[horde.Live[k]] >= 0f || horde.Springing(horde.Live[k])) n++;
                most = Mathf.Max(most, n);
            }
            Assert.AreEqual(3, most);
        }

        [Test]
        public void ThoseThatCanShootFromFurtherOff()
        {
            var s = threat.springs[0];
            (s.speed, s.spits, s.spitRange, s.spitWindup, s.spitSpeed) = (0f, 5, new Vector2(5f, 20f), 0.8f, 12f);
            var spat = new List<HordeSim.Spit>();
            horde.Spat += spat.Add;
            horde.Spawn(0, new Vector3(12f, 0f, 0f));
            for (int t = 0; t < 360 && spat.Count == 0; t++) Tick();
            Assert.AreEqual(5, spat.Count);
            Assert.AreEqual(12f, spat[0].velocity.magnitude, 0.01f);
            Assert.Less(Vector3.Angle(spat[2].velocity, Vector3.left), 12f, "the middle one's at them");
        }

        [Test]
        public void TheyreTougherFurtherOut()
        {
            (threat.farHealth, threat.farMetres) = (3f, 100f);
            int near = horde.Spawn(0, Vector3.zero), far = horde.Spawn(0, new Vector3(100f, 0f, 0f));
            Assert.AreEqual(20f, horde.Health[near], 0.01f);
            Assert.AreEqual(60f, horde.Health[far], 0.01f);
        }

        [Test]
        public void SurvivalKnowsNothingOfIt()
        {
            horde.Threat = null;
            int id = horde.Spawn(0, new Vector3(6f, 0f, 0f));
            for (int i = 0; i < 600; i++) { Tick(); Assert.IsFalse(horde.Springing(id)); }
            Assert.AreEqual(20f, horde.Health[id]);
            Assert.Greater(hurt, 0f, "it walks up and bites");
            Assert.AreEqual(0.3f, horde.WindupOf(id));
        }

        // The numbers in the game itself.
        [Test]
        public void EverythingInTheBasinGivesFairWarning()
        {
            var game = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            var t = game.campaign.threat;
            Assert.IsNotNull(t);
            foreach (var f in game.families)
            {
                var s = t.springs.Find(x => x.family == f);
                Assert.IsNotNull(s, f.name + " has no way to attack");
                if (s.damage > 0f) Assert.GreaterOrEqual(s.windup, 0.6f, f.name + ": the plan wants 0.6 s before contact");
                if (s.spits > 0) Assert.GreaterOrEqual(s.spitWindup, 0.6f, f.name);
                Assert.Less(s.damage * t.farDamage, game.campaign.player.maxHealth * 0.55f, f.name + " mustn't kill in two");
            }
            Assert.AreEqual(1f, game.player.firingPace, "Survival's player shoots on the run");
        }
    }
}
