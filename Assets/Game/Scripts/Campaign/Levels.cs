using System;
using UnityEngine;

namespace Roguelike.Campaign
{
    /// <summary>The rules for levels and attribute points, as plain functions over the record and the config.</summary>
    public static class Levels
    {
        /// <summary>Total XP needed to be this level.</summary>
        public static int XpAt(int level, LevelConfig cfg)
        {
            int n = Mathf.Clamp(level, 1, cfg.maxLevel) - 1;
            return cfg.firstLevel * n + cfg.eachMore * n * (n - 1) / 2;
        }

        public static int LevelFor(int xp, LevelConfig cfg)
        {
            int level = 1;
            while (level < cfg.maxLevel && xp >= XpAt(level + 1, cfg)) level++;
            return level;
        }

        /// <summary>How far through the current level, 0 to 1. Full at the last one.</summary>
        public static float Progress01(int xp, LevelConfig cfg)
        {
            int level = LevelFor(xp, cfg);
            if (level >= cfg.maxLevel) return 1f;
            int from = XpAt(level, cfg);
            return Mathf.InverseLerp(from, XpAt(level + 1, cfg), xp);
        }

        public static int PointsEarned(CharacterRecord c, LevelConfig cfg) => (LevelFor(c.xp, cfg) - 1) * cfg.pointsPerLevel;

        public static int PointsFree(CharacterRecord c, LevelConfig cfg)
        {
            int spent = 0;
            foreach (var a in c.attributes) spent += a.points;
            return Math.Max(0, PointsEarned(c, cfg) - spent);
        }

        /// <summary>What this many points are worth: the first in full, then half, then a quarter.</summary>
        public static float Worth(AttributeGain gain, int points, LevelConfig cfg)
        {
            float counted = Mathf.Min(points, cfg.fullPoints)
                + 0.5f * Mathf.Clamp(points - cfg.fullPoints, 0, cfg.fullPoints)
                + 0.25f * Mathf.Max(0, Mathf.Min(points, cfg.mostPoints) - cfg.fullPoints * 2);
            float total = counted * gain.perPoint;
            if (gain.most > 0f) total = Mathf.Min(total, gain.most);
            return gain.whole ? Mathf.Floor(total + 1e-4f) : total;
        }

        /// <summary>Everything a character's points add to one thing.</summary>
        public static float Total(CharacterRecord c, AttributeEffect effect, LevelConfig cfg)
        {
            if (cfg == null) return 0f;
            float total = 0f;
            foreach (var a in cfg.attributes)
                foreach (var g in a.gains)
                    if (g.effect == effect) total += Worth(g, c.Points(a.id), cfg);
            foreach (var k in cfg.keepsakes) if (k.effect == effect && c.unlocks.Contains(CampaignSession.KeepsakeKey(k.id))) total += k.amount;
            if (effect == AttributeEffect.Health) total += (LevelFor(c.xp, cfg) - 1) * cfg.healthPerLevel;
            return total;
        }

        /// <summary>Which of an attribute's choices they've made, or null: none, or not enough points for one.</summary>
        public static AttributeChoice Choice(CharacterRecord c, AttributeDef a, LevelConfig cfg)
        {
            if (c.Points(a.id) < cfg.choiceAt) return null;
            foreach (var choice in a.choices) if (c.unlocks.Contains(CampaignSession.ChoiceKey(a.id, choice.id))) return choice;
            return null;
        }

        public static System.Collections.Generic.List<AttributeChoice> Chosen(CharacterRecord c, LevelConfig cfg)
        {
            var all = new System.Collections.Generic.List<AttributeChoice>();
            foreach (var a in cfg.attributes) if (Choice(c, a, cfg) is { } made) all.Add(made);
            return all;
        }

        /// <summary>What an attribute does at this many points, in words.</summary>
        public static string Describe(AttributeGain gain, int points, LevelConfig cfg) => Write(gain, Worth(gain, points, cfg));

        /// <summary>What each of the first points does, in words.</summary>
        public static string DescribeOne(AttributeGain gain) => Write(gain, gain.perPoint);

        static string Write(AttributeGain gain, float worth) =>
            string.Format(System.Globalization.CultureInfo.InvariantCulture, gain.text ?? "{0}", gain.percent ? worth * 100f : worth);
    }

    /// <summary>What a character's level and points add up to, ready to put on a run.</summary>
    public struct CharacterStats
    {
        public float health, stamina, sprintSpeed, dodgeCost, heavyPace, steadiness, fireRate, tongueSpeed, mealHealing;
        /// <summary>What they've chosen at 20 points.</summary>
        public System.Collections.Generic.List<AttributeChoice> perks;
        public int flaskSwigs;
        public float flaskEase;
        /// <summary>Share nearer they get before they're seen.</summary>
        public float quiet;

        public static CharacterStats Of(CharacterRecord c, LevelConfig cfg)
        {
            if (c == null || cfg == null) return default;
            float T(AttributeEffect e) => Levels.Total(c, e, cfg);
            var perks = Levels.Chosen(c, cfg);
            float Extra(Perk p) => perks.Find(x => x.perk == p)?.amount ?? 0f;
            return new CharacterStats
            {
                perks = perks,
                health = T(AttributeEffect.Health), stamina = T(AttributeEffect.Stamina), sprintSpeed = T(AttributeEffect.SprintSpeed),
                dodgeCost = T(AttributeEffect.DodgeCost), heavyPace = perks.Exists(x => x.perk == Perk.StrongWrist) ? 1f : T(AttributeEffect.HeavyPace), steadiness = T(AttributeEffect.Steadiness),
                quiet = Mathf.Clamp(T(AttributeEffect.Quiet), 0f, 0.8f),
                flaskSwigs = (int)T(AttributeEffect.FlaskSwigs), flaskEase = Mathf.Clamp01(T(AttributeEffect.FlaskEase)),
                fireRate = T(AttributeEffect.FireRate), tongueSpeed = T(AttributeEffect.TongueSpeed), mealHealing = T(AttributeEffect.MealHealing) + Extra(Perk.GoodMeal),
            };
        }
    }
}
