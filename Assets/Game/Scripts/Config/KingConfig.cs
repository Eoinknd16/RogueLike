using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The Thousand-Legged King: the Salt Flats' warden. A windmill that walks, on fourteen legs, round and round the
    /// flats with the only shade there is under him.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Thousand-Legged King")]
    public class KingConfig : ScriptableObject
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id = "thousand_king";
        public string displayName = "The Thousand-Legged King";
        [Tooltip("What it says as he wakes, and as he makes off for his court.")]
        public string line, comingTitle, comingLine;
        public string gaveUp = "He has sat back down";
        [Tooltip("Whose body his is made of, as far as anything hitting it knows, and whose research he pays.")]
        public EnemyFamilyConfig family;
        [Min(1)] public float health = 5200f;

        [Header("How he's put together (metres)")]
        [Range(3, 12)] public int segments = 7;
        [Min(1)] public float gap = 4.2f, high = 4.6f, sags = 2.1f, legOut = 3f, segmentRadius = 1.5f, headRadius = 1.4f;
        [Tooltip("The one the brake hangs from.")]
        [Min(0)] public int brakeOn = 3;
        [Min(0.5f)] public float brakeReach = 2.8f;

        [Header("His rounds")]
        [Tooltip("The way he goes, over and over (x and z).")]
        public List<Vector2> route = new();
        [Min(0)] public float pace = 3.4f, comes = 15f;
        [Tooltip("Where he fights.")]
        public Vector2 court;
        [Min(1)] public float roam = 19f, leaveRange = 60f;
        [Min(0)] public float forgetSeconds = 5f, wakeSeconds = 2.4f;

        [Header("What gets through (shares of damage)")]
        [Min(0)] public float hide = 0.12f;
        [Min(0)] public float joint = 1.7f, head = 0.35f;
        [Range(0, 1)] public float blasts = 0.45f;

        [Header("Feet")]
        [Tooltip("Metres he goes for each foot to have come down once, and the share of that it's in the air for.")]
        [Min(0.5f)] public float stride = 5.2f;
        [Range(0.1f, 0.9f)] public float swings = 0.55f;
        [Min(0)] public float stampRadius = 1.6f, stampDamage = 15f;
        [Tooltip("What it does to anything else he treads on.")]
        [Min(0)] public float tramples = 90f;

        [Header("Going round, and marching")]
        [Min(0)] public float circles = 6f;
        [Min(0)] public float circleRing = 15f, turnSpeed = 95f;
        [Tooltip("Seconds between one thing and the next, before and after he changes.")]
        public Vector2 pause = new(3f, 1.9f);
        [Min(0)] public float marchPace = 8.5f, marchMetres = 34f;
        [Tooltip("How far from the middle of his court he'll go after somebody who's standing well back, metres.")]
        [Min(0)] public float chases = 46f;
        [Tooltip("Seconds he has to stand there afterwards, and how many joints come open.")]
        [Min(0)] public float winded = 4.4f;
        [Range(1, 6)] public int joints = 2;

        [Header("Sacks of salt")]
        [Range(0, 16)] public int sacks = 5;
        [Min(0)] public float sackEvery = 7f, sackSeconds = 1.35f, sackDamage = 14f, sackBurst = 2.3f, sackSpread = 5f;
        public Color sackColor = new(0.95f, 0.97f, 1f);

        [Header("The wall of legs")]
        [Range(0, 1)] public float changesAt = 0.45f;
        [Min(0)] public float spinEvery = 17f, spinWindup = 1.7f, spinSpeed = 40f, spinSeconds = 6.5f, whistles = 0.95f, reverses = 4.5f, dizzy = 5.5f;
        [Tooltip("What the wall does, how thick it is each side, and half the width of the way through it, metres.")]
        [Min(0)] public float wallDamage = 20f;
        [Min(0)] public float wallThick = 1.1f, gapHalf = 2.3f;

        [Header("Whoever was driving")]
        [Min(1)] public float driverHealth = 260f;
        [Min(0)] public float driverRadius = 0.55f, driverPace = 6.4f, driverSeconds = 22f, topples = 3.4f;
        public string driverTitle, driverLine, driverName = "The King";

        [Header("What it pays (once)")]
        [Min(0)] public int research = 50;
        public string keepsake = "walker_legs";
        public string deadTitle, deadLine, escapedLine, giftTitle, giftLine;

        [Header("How he looks")]
        public PrefabModel headModel;
        public PrefabModel segmentModel, jointModel, millModel, sailsModel, tailModel, thighModel, shinModel, brakeModel, driverModel;
        [Tooltip("How long the leg models are, hip to knee and knee to foot, metres.")]
        [Min(0.1f)] public float thigh = 3.4f;
        [Min(0.1f)] public float shin = 4.4f;

        [Header("Sounds")]
        public SoundSet stamp = new();
        public SoundSet roar = new(), windup = new(), march = new(), toss = new(), whistle = new(), spin = new(), groan = new(), crash = new(), squeal = new(), pull = new();

        [Header("Using him")]
        public string pullPrompt = "Pull his brake";
        [Tooltip("What his wheelhouse says once he's nobody's, and what comes of it.")]
        public string freePrompt, anchorPrompt, freeTitle, freeLine, anchorTitle, anchorLine;
        [Min(0.5f)] public float wheelReach = 3f;
    }
}
