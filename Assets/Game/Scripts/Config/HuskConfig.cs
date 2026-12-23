using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>How the husk fires one kind of gun.</summary>
    [Serializable]
    public class HuskFire
    {
        [Tooltip("The gun's pattern ID. The first in the list is used for any gun that isn't in it.")]
        public string pattern;
        [Tooltip("Seconds he takes aim, mouth opening, before the first shot, and between one go and the next.")]
        [Min(0)] public float windup = 0.6f, rest = 1.4f;
        [Tooltip("Shots in a go, and seconds between them.")]
        [Min(1)] public int shots = 3;
        [Min(0)] public float gap = 0.18f;
        [Tooltip("Pellets in each shot, and how wide they fan out, degrees.")]
        [Min(1)] public int pellets = 1;
        [Range(0, 120)] public float fan;
        [Tooltip("How far each shot strays, degrees.")]
        [Range(0, 45)] public float stray = 2f;
        [Min(0.1f)] public float speed = 17f;
        [Min(0)] public float damage = 9f;
        [Min(0.02f)] public float radius = 0.16f;
        [Tooltip("Lobbed: it arcs down on where the player stood and bursts this wide, with a ring to warn. 0: it flies straight.")]
        [Min(0)] public float burst;
        [Tooltip("How far away he likes to stand, metres.")]
        public Vector2 distance = new(7f, 12f);
    }

    /// <summary>
    /// The husk: what walks off when the player dies in the campaign. Pip, wearing their body, with every part
    /// they had fitted. How tough he is, how he fights and what he's called.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Husk Config")]
    public class HuskConfig : ScriptableObject
    {
        public string displayName = "Your body";
        [Tooltip("Lends him its size and how he bleeds. Only its radius matters.")]
        public EnemyFamilyConfig family;
        [Min(0.1f)] public float scale = 1.5f;

        [Header("Getting up")]
        [Tooltip("Seconds after the player's been killed that Pip goes for the neck, how long the jump takes, and how high it goes, metres.")]
        [Min(0)] public float takenAfter = 1.3f;
        [Min(0.05f)] public float takenSeconds = 0.36f;
        [Min(0)] public float takenHigh = 0.85f;
        [Tooltip("Seconds it takes him to stand up in it.")]
        [Min(0.1f)] public float riseSeconds = 2.8f;

        [Header("How tough")]
        [Min(1)] public float health = 380f;
        [Min(0)] public float healthPerLevel = 22f;
        [Tooltip("More for each part he's wearing, as a share.")]
        [Min(0)] public float healthPerPart = 0.08f;
        [Tooltip("At this share of his health he goes down on his knees for Kneel Seconds, once. Rip Pip off then, or keep shooting.")]
        [Range(0, 1)] public float kneelAt = 0.35f;
        [Min(0)] public float kneelSeconds = 5f;
        [Min(0)] public float ripReach = 2.6f;

        [Header("How he moves")]
        [Min(0)] public float wanderSpeed = 1.3f, wanderRadius = 9f;
        [Min(0)] public float fightSpeed = 4.4f;
        [Tooltip("Notices the player this close, and gives up this far from where he roams, metres.")]
        [Min(0)] public float sight = 17f;
        [Min(0)] public float giveUp = 48f;
        [Min(0)] public float screamSeconds = 1.3f;
        [Min(0)] public float rollSpeed = 11f, rollSeconds = 0.34f, rollEvery = 3.4f;
        [Tooltip("Close enough to bite, seconds he rears back first, and the damage.")]
        [Min(0)] public float biteReach = 2.1f, biteWindup = 0.45f, biteDamage = 16f, biteEvery = 1.8f;

        [Header("What he fires")]
        public List<HuskFire> fire = new();
        [Tooltip("With one of these fitted every shot bursts, this wide and for this share of its damage.")]
        public List<GraftConfig> blastParts = new();
        [Min(0)] public float blastRadius = 1.6f;
        [Tooltip("With one of these he drags the player in when they're far off, every so often.")]
        public List<GraftConfig> pullParts = new();
        [Min(0)] public float pullEvery = 7f, pullRange = 14f, pullSpeed = 17f, pullWindup = 0.7f, pullDamage = 6f;
        [Tooltip("With one of these less gets through.")]
        public List<GraftConfig> toughParts = new();
        [Range(0, 1)] public float tough = 0.72f;
        public Color shot = new(1f, 0.25f, 0.55f);

        [Header("Taking it back")]
        [Tooltip("After losing to him, or dying again, this many times, a table offers to call Pip home without a fight.")]
        [Min(0)] public int callAfter = 2;

        [Header("How he looks")]
        [Tooltip("Pip's size on the neck, against his size in the hand, and where he sits from the head bone in the body's own space.")]
        [Min(0.1f)] public float pipScale = 1.9f;
        public Vector3 pipAt = new(0f, 0.12f, 0.1f);
        public Vector3 pipTurn;
        [Tooltip("Degrees his arms hang out in front.")]
        public float armsOut = 62f;

        [Header("Words")]
        public string wokeTitle = "That's your body";
        public string wokeLine = "Pip is wearing it";
        public string backTitle = "Pip is back";
        public string backLine = "Everything you'd fitted came with him";

        [Header("Sounds")]
        public SoundSet scream;
        public SoundSet shoot, bite, kneel, rip;
    }
}
