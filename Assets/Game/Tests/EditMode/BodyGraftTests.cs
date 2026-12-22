using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>What each body part does, one at a time and together.</summary>
    public class BodyGraftTests
    {
        readonly List<Object> created = new();
        HordeSim horde;
        PlayerHealth health;
        BodyGraftSim body;
        TerritoryConfig territory;

        T Make<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            created.Add(so);
            return so;
        }

        [SetUp]
        public void SetUp()
        {
            var family = Make<EnemyFamilyConfig>();
            family.radius = 0.5f; family.maxHealth = 100f; family.damageTakenMultiplier = 1f; family.moveSpeed = 0f;
            var h = Make<HordeConfig>();
            h.capacity = 16; h.gridCellSize = 2f; h.separationSpacing = 1f;
            horde = new HordeSim(h, new List<EnemyFamilyConfig> { family }, 100f, 1);
            territory = Make<TerritoryConfig>();
            territory.sightRange = 20f; territory.alertRadius = 0f; territory.loseRange = 70f; territory.loseSeconds = 8f;
            horde.Territory = territory;
            health = new PlayerHealth();
            health.Init(100f);
            body = new BodyGraftSim(horde, health);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        GraftConfig Graft(BodyTrait trait)
        {
            var g = Make<GraftConfig>();
            g.trait = trait;
            g.cost = new[] { 1, 1, 1 };
            return g;
        }

        static PlayerTarget At(Vector3 feet) => new() { position = feet, radius = 0.4f, height = 1.8f };

        // A hunter standing at a point, already in the creature grid.
        int Hunter(Vector3 at)
        {
            int id = horde.Spawn(0, at);
            horde.Tick(0.0001f, At(new Vector3(0f, 0f, 90f)));
            return id;
        }

        static List<PlayerHit> Bite(int id, Vector3 from, float damage) => new() { new PlayerHit { id = id, from = from, damage = damage } };

        [Test]
        public void SeveralPartsWorkAtOnce()
        {
            var brace = Graft(BodyTrait.Brace);
            brace.braceReduction = new[] { 0.5f }; brace.braceCooldown = new[] { 5f }; brace.braceFirmRank = 1;
            var acid = Graft(BodyTrait.AcidBlood);
            acid.bloodPoison = new[] { 4f }; acid.bloodPoisonSeconds = 3f; acid.poisonedKillHeal = new[] { 5f };
            var frog = Graft(BodyTrait.SecondJump);
            frog.airJumps = new[] { 1 }; frog.airJumpHeight = new[] { 2f };
            body.Set(new[] { (brace, 1), (acid, 1), (frog, 1) });

            int id = Hunter(new Vector3(1f, 0f, 0f));
            var hits = Bite(id, new Vector3(1f, 0f, 0f), 10f);
            Assert.AreEqual(5f, body.Defend(0.1f, 10f, hits, Vector3.zero), 1e-3f);
            body.Hurt(hits, Vector3.zero);
            body.Settle(hits);
            Assert.Greater(horde.PoisonLeft[id], 0f, "A firm brace doesn't hide who bit from the acid.");
            Assert.AreEqual(0, hits.Count, "And it still isn't shoved.");
            Assert.AreEqual(1, body.AirJumps);
        }

        [Test]
        public void Quills_HurtWhatsCloseThenRecover()
        {
            var g = Graft(BodyTrait.Quills);
            g.quillDamage = new[] { 10f }; g.quillRadius = new[] { 3f }; g.quillCooldown = new[] { 2f };
            body.Set(g, 1);
            int close = Hunter(new Vector3(2f, 0f, 0f)), far = Hunter(new Vector3(12f, 0f, 0f));
            var none = new List<PlayerHit>();
            body.Hurt(none, Vector3.zero);
            body.Hurt(none, Vector3.zero);
            Assert.AreEqual(90f, horde.Health[close], 1e-3f, "Once, not twice.");
            Assert.AreEqual(100f, horde.Health[far], 1e-3f);
            body.Tick(2.1f, At(Vector3.zero));
            body.Hurt(none, Vector3.zero);
            Assert.AreEqual(80f, horde.Health[close], 1e-3f);
        }

        [Test]
        public void PoisonedKillsHeal()
        {
            var g = Graft(BodyTrait.AcidBlood);
            g.bloodPoison = new[] { 4f }; g.poisonedKillHeal = new[] { 5f };
            body.Set(g, 1);
            health.TakeDamage(50f);
            body.Killed(poisoned: false);
            Assert.AreEqual(50f, health.Current);
            body.Killed(poisoned: true);
            Assert.AreEqual(55f, health.Current);
        }

        [Test]
        public void Mend_WaitsAndStopsAtItsCap()
        {
            var g = Graft(BodyTrait.Mend);
            g.mendDelay = new[] { 2f }; g.mendPerSecond = new[] { 10f }; g.mendUpTo = new[] { 0.5f };
            body.Set(g, 1);
            health.TakeDamage(80f);
            body.Hurt(new List<PlayerHit>(), Vector3.zero);
            body.Tick(1.5f, At(Vector3.zero));
            Assert.AreEqual(20f, health.Current, "Too soon.");
            body.Tick(1f, At(Vector3.zero));
            Assert.AreEqual(30f, health.Current, 1e-3f);
            for (int i = 0; i < 10; i++) body.Tick(1f, At(Vector3.zero));
            Assert.AreEqual(50f, health.Current, 1e-3f, "Only up to half.");
            body.Hurt(new List<PlayerHit>(), Vector3.zero);
            health.TakeDamage(10f);
            body.Tick(1f, At(Vector3.zero));
            Assert.AreEqual(40f, health.Current, 1e-3f, "Being hurt starts the wait again.");
        }

        [Test]
        public void SlopeSpring_OnlyOnSlopes()
        {
            var g = Graft(BodyTrait.SlopeSpring);
            g.springHeight = new[] { 2f }; g.springMinSlope = 12f;
            Assert.AreEqual(1f, body.JumpScale(30f), "Nothing fitted.");
            body.Set(g, 1);
            Assert.AreEqual(1f, body.JumpScale(5f));
            Assert.AreEqual(2f, body.JumpScale(20f));

            var pc = Make<PlayerConfig>();
            pc.gravity = 20f; pc.jumpHeight = 1.2f; pc.jumpBufferTime = 0.1f; pc.coyoteTime = 0.1f;
            float Apex(float scale)
            {
                var motor = new PlayerMotor(pc) { JumpScale = scale };
                motor.Tick(0.001f, new MotorInput { jumpPressed = true, jumpHeld = true }, true, Vector3.forward);
                return motor.Vertical * motor.Vertical;
            }
            Assert.AreEqual(2f, Apex(2f) / Apex(1f), 0.05f, "Twice the height is twice the speed squared.");
        }

        [Test]
        public void PreyEyes_HitHarderFromTheAir()
        {
            var g = Graft(BodyTrait.PreyEyes);
            g.assistAngle = new[] { 4f }; g.airborneDamage = new[] { 0.5f };
            Assert.AreEqual(0f, body.AimAssist);
            body.Set(g, 1);
            Assert.AreEqual(4f, body.AimAssist);
            Assert.AreEqual(1f, body.ShotDamage);
            body.State = new BodyState { facing = Vector3.forward, airborne = true };
            Assert.AreEqual(1.5f, body.ShotDamage);
        }

        [Test]
        public void Tremors_SurpriseOnlyWhatHasntNoticed()
        {
            var g = Graft(BodyTrait.Tremors);
            g.senseRange = new[] { 25f }; g.surpriseMultiplier = new[] { 2f };
            body.Set(g, 1);
            Assert.AreEqual(25f, body.SenseRange);
            int calm = horde.SpawnResident(0, new Vector3(50f, 0f, 0f), new Vector3(50f, 0f, 0f), 2f);
            horde.Damage(calm, 10f, byPlayer: true);
            Assert.AreEqual(80f, horde.Health[calm], 1e-3f);
            horde.Damage(calm, 10f, byPlayer: true);
            Assert.AreEqual(70f, horde.Health[calm], 1e-3f, "Now it knows.");
            body.Set(null, 0);
            Assert.AreEqual(1f, horde.SurpriseMultiplier, "Gone with the part.");
        }

        [Test]
        public void DodgeStun_JoltsHuntersAndLeavesCalmOnes()
        {
            var g = Graft(BodyTrait.DodgeStun);
            g.joltRadius = new[] { 3f }; g.joltStun = new[] { 1.5f }; g.joltDamage = new[] { 10f };
            body.Set(g, 1);
            int calm = horde.SpawnResident(0, new Vector3(-2f, 0f, 0f), new Vector3(-2f, 0f, 0f), 1f);
            int hunter = Hunter(new Vector3(2f, 0f, 0f));
            Assert.AreEqual(3f, body.Dodged(Vector3.zero));
            Assert.AreEqual(1.5f, horde.StunLeft[hunter], 1e-3f);
            Assert.AreEqual(90f, horde.Health[hunter], 1e-3f);
            Assert.AreEqual(0f, horde.StunLeft[calm]);
            Assert.IsFalse(horde.Awake[calm]);
        }

        [Test]
        public void Stillness_HidesUntilYouMoveOrFire()
        {
            var g = Graft(BodyTrait.Stillness);
            g.stillSeconds = new[] { 1f }; g.hiddenSight = 0.1f; g.forgetSeconds = new[] { 2f };
            body.Set(g, 1);
            var player = At(Vector3.zero);
            int calm = horde.SpawnResident(0, new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 0f), 1f);
            int hunter = horde.SpawnResident(0, new Vector3(0f, 0f, 12f), new Vector3(0f, 0f, 12f), 1f);
            horde.WakeUp(hunter);
            body.Tick(1.1f, player);
            Assert.IsTrue(body.Hidden);
            for (int i = 0; i < 25; i++) { body.Tick(0.1f, player); horde.Tick(0.1f, player); }
            Assert.IsFalse(horde.Awake[calm], "10 m away in plain sight, and it sees a rock.");
            Assert.IsFalse(horde.Awake[hunter], "The hunter gave up.");

            body.State = new BodyState { facing = Vector3.forward, firing = true };
            body.Tick(0.1f, player);
            Assert.IsFalse(body.Hidden);
            horde.Tick(0.1f, player);
            Assert.IsTrue(horde.Awake[calm], "Firing gives you away.");
        }

        [Test]
        public void RearGuard_StopsOnlyWhatsBehind()
        {
            var g = Graft(BodyTrait.RearGuard);
            g.guardReduction = new[] { 0.5f }; g.guardAngle = 150f; g.guardFirmRank = 3; g.guardStun = 1f;
            body.Set(g, 1);
            body.State = new BodyState { facing = Vector3.forward };
            int id = Hunter(new Vector3(0f, 0f, -1f));
            Assert.AreEqual(10f, body.Defend(0.1f, 10f, Bite(id, new Vector3(0f, 0f, 1f), 10f), Vector3.zero), 1e-3f, "From the front.");
            Assert.AreEqual(5f, body.Defend(0.1f, 10f, Bite(id, new Vector3(0f, 0f, -1f), 10f), Vector3.zero), 1e-3f, "From behind.");
            Assert.AreEqual(0f, horde.StunLeft[id]);

            body.Set(g, 3);
            var hits = Bite(id, new Vector3(0f, 0f, -1f), 10f);
            hits.Add(new PlayerHit { id = -1, from = new Vector3(0f, 0f, 2f), damage = 10f });
            Assert.AreEqual(15f, body.Defend(0.1f, 20f, hits, Vector3.zero), 1e-3f, "Half of the half that came from behind.");
            body.Settle(hits);
            Assert.AreEqual(1, hits.Count, "The bite from behind doesn't shove; the one in front does.");
            Assert.Greater(horde.StunLeft[id], 0f);
        }

        [Test]
        public void EveryCampaignPartIsFilledIn()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<CampaignConfig>("Assets/Game/Data/Campaign.asset");
            if (cfg == null) Assert.Ignore("Needs Assets/Game/Data/Campaign.asset.");
            var ids = new HashSet<string>();
            var traits = new HashSet<BodyTrait>();
            foreach (var g in cfg.grafts)
            {
                Assert.IsTrue(ids.Add(g.id), $"Two parts are called {g.id}.");
                Assert.IsNotNull(cfg.Mount(g.mount), $"{g.id} fits nowhere: {g.mount}");
                Assert.IsNotNull(g.species, g.id);
                Assert.AreEqual(3, g.MaxRank, g.id);
                Assert.AreEqual(3, g.rankText.Length, g.id);
                Assert.AreEqual(cfg.Mount(g.mount).body, g.mutation == null, g.id);
                if (g.mutation == null) Assert.IsTrue(g.trait != BodyTrait.None && traits.Add(g.trait), $"{g.id} shares a trait.");
            }
            Assert.AreEqual(System.Enum.GetValues(typeof(BodyTrait)).Length - 1, traits.Count, "A trait has no part.");
        }

        [Test]
        public void AnOldSaveWithOneBodySlotMovesToTheNewOne()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<CampaignConfig>("Assets/Game/Data/Campaign.asset");
            if (cfg == null) Assert.Ignore("Needs Assets/Game/Data/Campaign.asset.");
            string root = Path.Combine(Path.GetTempPath(), "roguelike_body_tests_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SaveStore(root);
                var old = new CharacterRecord { characterId = "old", schemaVersion = 2 };
                old.build.Set("body", "frog_tendons", 2);
                store.Save(old);
                var build = CampaignSession.LoadOrCreate(store, cfg).Character.build;
                Assert.IsNull(build.Get("body"));
                Assert.AreEqual("frog_tendons", build.Get("legs").graftId);
                Assert.AreEqual(2, build.Get("legs").rank);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
