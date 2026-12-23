using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The clock, the weather and the looks in between.</summary>
    public class SkyTests
    {
        SkyConfig cfg;
        SkyRecord record;
        SkyClock sky;
        CampaignConfig campaign;

        [SetUp]
        public void SetUp()
        {
            campaign = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset").campaign;
            cfg = campaign.sky;
            record = new SkyRecord();
            sky = new SkyClock(cfg, record, 5);
        }

        void Pass(float minutes, bool held = false) { for (float t = 0f; t < minutes * 60f; t += 0.25f) sky.Tick(0.25f, held); }

        [Test]
        public void ItAllStartsAtNight()
        {
            Assert.IsNotNull(cfg.night);
            Assert.IsNotNull(cfg.day);
            Assert.AreEqual(1f, sky.Night01);
            Assert.AreSame(cfg.night, sky.Looks().from);
            Assert.AreSame(cfg.weathers[0], sky.Weather);
        }

        [Test]
        public void ItStaysNightHoweverLongTheOpeningTakes()
        {
            Pass(cfg.minutesPerDay * 2f, held: true);
            Assert.AreEqual(1f, sky.Night01);
            Assert.AreEqual(cfg.heldAt, sky.Hour, 0.02f);
            Assert.AreSame(cfg.weathers[0], sky.Weather, "And calm");
        }

        [Test]
        public void MorningComesNotLongAfter()
        {
            Pass(5f, held: true);
            float waited = 0f;
            while (sky.Night01 > 0f && waited < 60f) { Pass(0.5f); waited += 0.5f; }
            Assert.That(waited, Is.InRange(2f, 18f), "Real minutes from Pip's surgery to full daylight");
        }

        [Test]
        public void ADayTakesAsLongAsItSays()
        {
            float hour = sky.Hour;
            Pass(cfg.minutesPerDay);
            Assert.AreEqual(1, sky.Day);
            Assert.AreEqual(hour, sky.Hour, 0.05f);
        }

        [Test]
        public void TheLightGoesDownBetweenTheSunAndTheMoon()
        {
            float least = 1f, most = 0f;
            for (float h = 0f; h < 24f; h += 0.05f)
            {
                record.hour = h;
                var (round, high, light) = sky.Sun();
                Assert.That(high, Is.InRange(Mathf.Min(cfg.sunHeight.x, cfg.moonHeight.x) - 0.1f, Mathf.Max(cfg.sunHeight.y, cfg.moonHeight.y) + 0.1f));
                Assert.That(Mathf.Abs(round), Is.LessThanOrEqualTo(cfg.sweep * 0.5f + 0.1f));
                (least, most) = (Mathf.Min(least, light), Mathf.Max(most, light));
            }
            Assert.Less(least, cfg.dimTo + 0.08f);
            Assert.AreEqual(1f, most, 1e-3f);
        }

        [Test]
        public void NothingRoughWhileItsStillNewAndNeverTwiceRunning()
        {
            for (int seed = 0; seed < 12; seed++)
            {
                var clock = new SkyClock(cfg, new SkyRecord(), seed);
                var was = clock.Weather;
                var seen = new HashSet<string>();
                for (float t = 0f; t < 6f * 3600f; t += 1f)
                {
                    clock.Tick(1f, held: false);
                    if (t < cfg.calmMinutes * 60f) Assert.IsFalse(clock.Weather.rough);
                    if (clock.Weather == was) continue;
                    Assert.IsFalse(clock.Weather.rough && was.rough);
                    was = clock.Weather;
                    seen.Add(was.id);
                }
                Assert.AreEqual(cfg.weathers.Count, seen.Count, "Six hours sees one of everything");
            }
        }

        [Test]
        public void HalfwayBetweenTwoLooksIsHalfwayInEverything()
        {
            var mixer = new LookMixer();
            try
            {
                foreach (var (t, like) in new[] { (0f, cfg.night), (1f, cfg.day) })
                {
                    var mix = mixer.Mix(cfg.night, cfg.day, t);
                    foreach (var f in typeof(LookStyle).GetFields(BindingFlags.Public | BindingFlags.Instance)) Assert.AreEqual(f.GetValue(like), f.GetValue(mix), f.Name);
                }
                var half = mixer.Mix(cfg.night, cfg.day, 0.5f);
                Assert.AreEqual((cfg.night.stars + cfg.day.stars) * 0.5f, half.stars, 1e-4f);
                Assert.AreEqual((cfg.night.skyTop.b + cfg.day.skyTop.b) * 0.5f, half.skyTop.b, 1e-4f);
            }
            finally { mixer.Dispose(); }
        }

        [Test]
        public void WeatherNeverChangesTheLooksThemselves()
        {
            string before = EditorJsonUtility.ToJson(cfg.night) + EditorJsonUtility.ToJson(cfg.day);
            var mixer = new LookMixer();
            foreach (var w in cfg.weathers) LookMixer.Lay(mixer.Mix(cfg.night, cfg.day, 0.3f), w, 1f, 0.7f);
            mixer.Dispose();
            Assert.AreEqual(before, EditorJsonUtility.ToJson(cfg.night) + EditorJsonUtility.ToJson(cfg.day));
        }

        [Test]
        public void EveryWeatherHasAnIdOfItsOwnAndTheFirstIsCalm()
        {
            Assert.AreEqual(cfg.weathers.Count, cfg.weathers.Select(w => w.id).Distinct().Count());
            Assert.IsFalse(cfg.weathers[0].rough);
            foreach (var w in cfg.weathers) { Assert.IsNotEmpty(w.id); Assert.IsNotEmpty(w.displayName); Assert.Greater(w.dayWeight + w.nightWeight, 0f, w.id); }
        }

        [Test]
        public void TheTimeIsSavedWithTheWorld()
        {
            string root = Path.Combine(Path.GetTempPath(), "roguelike_sky_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SaveStore(root);
                var s = CampaignSession.Create(store, campaign, "");
                Assert.AreEqual(1f, s.Sky.Night01);
                s.Sky.Skip(13f);
                s.Sky.Turn(cfg.weathers[^1]);
                s.Save();
                var again = CampaignSession.LoadOrCreate(store, campaign);
                Assert.AreEqual(s.Sky.Hour, again.Sky.Hour, 1e-3f);
                Assert.AreEqual(s.Sky.Day, again.Sky.Day);
                Assert.AreSame(cfg.weathers[^1], again.Sky.Weather);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
