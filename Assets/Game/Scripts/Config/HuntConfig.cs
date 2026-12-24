using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What a kill has to be to count towards a species' trial.</summary>
    public enum TrialRule
    {
        /// <summary>It was off the ground.</summary>
        InTheAir,
        /// <summary>One of them going off took this many others with it, in one bang.</summary>
        OneBang,
        /// <summary>It was rearing up to bite.</summary>
        RearingUp,
        /// <summary>From at least Amount metres away.</summary>
        FarOff,
        /// <summary>One after another, without being hurt by anything.</summary>
        Untouched,
        /// <summary>It was coming at them.</summary>
        Charging,
        /// <summary>Both of them were off the ground.</summary>
        BothInTheAir,
        /// <summary>Within Amount seconds of it coming up out of the sand.</summary>
        JustUp,
        /// <summary>All within Amount seconds.</summary>
        Together,
        /// <summary>From within Amount metres.</summary>
        UpClose,
        /// <summary>It was shot while it was still passing for a rock.</summary>
        Pretending,
        /// <summary>Within Amount seconds of a dodge.</summary>
        AfterADodge,
    }

    /// <summary>One species: the trial that teaches the most about it, and what it's wanted for.</summary>
    [Serializable]
    public class SpeciesHunt
    {
        public EnemyFamilyConfig species;
        [Tooltip("What somebody who'd met a few would write down about it.")]
        [TextArea] public string note;
        [Tooltip("What the trial's called, and what to do. {0} is how many.")]
        public string title, text;
        public TrialRule rule;
        [Min(1)] public int count = 3;
        [Tooltip("Metres or seconds, for the rules that have one.")]
        [Min(0)] public float amount;
        [Tooltip("Reasons for a poster that only fit this species. Follows the word FOR.")]
        public List<string> crimes = new();
        [Tooltip("How far down the hat's pulled on one of these, in radii.")]
        [Min(0)] public float hatSunk = 0.12f;
    }

    /// <summary>
    /// Ways to learn about a species that aren't killing a hundred of it: one trial each, and posters on the board at
    /// the camp for one creature at a time, as often as anybody likes.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Hunts")]
    public class HuntConfig : ScriptableObject
    {
        [Header("Trials")]
        [Tooltip("Research in a species that opens its trial, and what passing pays, once.")]
        [Min(0)] public int opensAt = 30, pays = 30, xp = 15;
        public List<SpeciesHunt> species = new();
        public SoundSet counted, passed;
        [Tooltip("Research for the first elder of a species, once.")]
        [Min(0)] public int elderPays;

        [Header("Wanted")]
        [Tooltip("Research for each, and XP for the first of a species.")]
        [Min(0)] public int wantedPays = 15, wantedXp = 10;
        public List<string> names = new();
        [Tooltip("What anybody might be wanted for. Follows the word FOR.")]
        public List<string> crimes = new();
        [Tooltip("How much bigger than its friends, and how many times their health.")]
        [Min(0.1f)] public float scale = 1.45f, health = 5f;
        [Tooltip("How near to and how far from the camp it might be, metres.")]
        public Vector2 away = new(50f, 420f);
        [Min(0)] public float roam = 5f;
        [Tooltip("What it wears, so it's plain which one it is.")]
        public List<PrefabModel> hats = new();
        [Tooltip("The hat's size for each metre of the wearer's radius.")]
        [Min(0)] public float hatSize = 1.1f;

        [Header("The board")]
        public PrefabModel board;
        [Tooltip("Metres from the camp's marker, and the way it faces.")]
        public Vector2 boardAt;
        public float boardYaw;
        [Tooltip("Where the posters hang on it: the middle one, how far apart, and how big.")]
        public Vector3 posterAt = new(0f, 1.45f, 0.1f);
        [Min(0.1f)] public float posterGap = 0.95f;
        public Vector2 posterSize = new(0.82f, 1.15f);
        [Min(0.5f)] public float reach = 1.9f;
        public Color paper = new(0.96f, 0.86f, 0.62f), ink = new(0.24f, 0.11f, 0.1f);
        public SoundSet taken, paid;
    }
}
