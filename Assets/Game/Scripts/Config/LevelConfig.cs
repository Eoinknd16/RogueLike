using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What an attribute point changes. Saved nowhere, so the order can change; the attributes' ids can't.</summary>
    public enum AttributeEffect
    {
        Health,
        Stamina,
        /// <summary>Share faster at a sprint.</summary>
        SprintSpeed,
        /// <summary>Share less stamina for a dodge.</summary>
        DodgeCost,
        /// <summary>Share of a heavy gun's slowness that's gone.</summary>
        HeavyPace,
        /// <summary>Share less shoved about by hits.</summary>
        Steadiness,
        /// <summary>Share faster between shots.</summary>
        FireRate,
        Biomass,
        Stability,
        /// <summary>Chance that a kill teaches twice as much.</summary>
        ResearchLuck,
        /// <summary>Share shorter between tongue grabs.</summary>
        TongueSpeed,
        /// <summary>Health back for every creature eaten.</summary>
        MealHealing,
        /// <summary>More swigs in the healing flask.</summary>
        FlaskSwigs,
        /// <summary>Share quicker to drink from the flask, and less slowed down by it.</summary>
        FlaskEase,
        /// <summary>Share nearer they get before anything that's minding its own business sees them.</summary>
        Quiet,
    }

    /// <summary>Something found once that helps from then on.</summary>
    [Serializable]
    public class Keepsake
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        [Tooltip("With its article, as in \"Take the filter scarf\".")]
        public string displayName;
        [Tooltip("What it does, in words.")]
        public string line;
        public AttributeEffect effect;
        public float amount;
    }

    [Serializable]
    public struct AttributeGain
    {
        public AttributeEffect effect;
        [Tooltip("What each of the first points gives. Shares are 0 to 1.")]
        public float perPoint;
        [Tooltip("It never adds up to more than this. 0: no limit.")]
        [Min(0)] public float most;
        [Tooltip("How it's written, with {0} for the number. Use {0:0.#}% together with Percent.")]
        public string text;
        [Tooltip("Show it times a hundred.")]
        public bool percent;
        [Tooltip("Only whole numbers count (room for parts).")]
        public bool whole;
    }

    [Serializable]
    public class AttributeDef
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        public string displayName;
        [TextArea] public string summary;
        public List<AttributeGain> gains = new();
        [Tooltip("One of these, once it has enough points.")]
        public List<AttributeChoice> choices = new();
    }

    /// <summary>
    /// Levels in the campaign: how much each costs, what points buy, and what pays. Everything that pays does
    /// it once per character, so nothing is worth killing over and over for levels (research is for that).
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Level Config")]
    public class LevelConfig : ScriptableObject
    {
        [Header("The curve")]
        [Tooltip("XP from level 1 to 2, and how much more each level after that costs.")]
        [Min(1)] public int firstLevel = 100;
        [Min(0)] public int eachMore = 20;
        [Min(1)] public int maxLevel = 60;
        [Min(0)] public int pointsPerLevel = 3;
        [Tooltip("Health every level adds by itself.")]
        [Min(0)] public float healthPerLevel = 2f;
        [Tooltip("Points can be taken back for free below this level.")]
        [Min(0)] public int freeRespecBelow = 15;

        [Header("Points")]
        [Tooltip("This many points in one attribute count in full, the next as many for half, the next for a quarter.")]
        [Min(1)] public int fullPoints = 20;
        [Min(1)] public int mostPoints = 60;
        [Tooltip("Points in an attribute before it offers a choice. It can be changed whenever they like.")]
        [Min(1)] public int choiceAt = 20;
        public List<AttributeDef> attributes = new();

        [Header("Keepsakes")]
        public List<Keepsake> keepsakes = new();

        [Header("What pays, once each")]
        [Min(0)] public int chassis = 100;
        [Min(0)] public int foundPip = 200;
        [Min(0)] public int joined = 300;
        [Min(0)] public int place = 15;
        [Tooltip("The first of a species the player kills.")]
        [Min(0)] public int species = 10;
        [Tooltip("The first elder of a species.")]
        [Min(0)] public int elder = 25;
        [Min(0)] public int gun = 40;
        [Min(0)] public int specimen = 10;
        [Min(0)] public int vault = 60;
        [Min(0)] public int warden = 480;

        public Keepsake Keepsake(string id)
        {
            foreach (var k in keepsakes) if (k.id == id) return k;
            return null;
        }

        public AttributeDef Attribute(string id)
        {
            foreach (var a in attributes) if (a.id == id) return a;
            return null;
        }
    }
}
