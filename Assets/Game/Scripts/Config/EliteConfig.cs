using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Ordinary creatures that have learned one new trick. The plan allows a region two of these rules. Each changes a
    /// decision, not a health bar: when to stop shooting, and which side to stand on.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Elites")]
    public class EliteConfig : ScriptableObject
    {
        [Min(1)] public float scale = 1.6f, health = 7f;
        [Tooltip("None nearer than this to where the player starts, metres.")]
        [Min(0)] public float awayFromStart = 60f;
        [Tooltip("Research for killing one, on top of the usual, and XP for the first of each kind.")]
        [Min(0)] public int research = 5, firstXp = 25;

        [Header("The one that catches shots")]
        public EnemyFamilyConfig catcher;
        [Min(0)] public int catchers = 5;
        public string catcherName = "The Catcher", catcherHint;
        [Tooltip("How near and how far away you are when it opens up, how long for, and how long between.")]
        public Vector2 gapeRange = new(4f, 20f);
        [Min(0)] public float gapeSeconds = 2.8f, gapeRests = 3.5f;
        [Tooltip("Shots it can hold before it has to give them back.")]
        [Min(1)] public int holds = 5;
        [Tooltip("How far to either side of its mouth a shot's caught, degrees.")]
        [Range(10, 170)] public float mouthful = 65f;
        [Min(0.1f)] public float aimSeconds = 0.95f;
        [Range(0, 1)] public float aimFollows = 0.6f;
        [Min(0)] public float spitSpeed = 21f, spitLength = 26f, spitHurts = 8f, spitPerShot = 4f, spitMost = 30f, spitRadius = 0.55f;
        [Tooltip("Killed with a mouthful, it goes off: how wide, and what it does to its friends and to you.")]
        [Min(0)] public float popRadius = 4.5f, popDamage = 55f, popHurts = 12f;
        public Color spit = new(1f, 0.85f, 0.35f);
        [Tooltip("What it catches them in, from its middle in its own size: up, and out in front.")]
        public PrefabModel funnel;
        public Vector2 funnelAt = new(1.05f, 0.75f);

        [Header("The one that covers somebody else")]
        public EnemyFamilyConfig bracer;
        [Min(0)] public int bracers = 5;
        public string bracerName = "The Doorman", bracerHint;
        [Tooltip("Whose dens they stand in.")]
        public List<EnemyFamilyConfig> bracesFor = new();
        [Min(0)] public float braceRange = 10f, braceSpeed = 4.6f, braceAhead = 2.3f, braceTurns = 75f;
        [Tooltip("How far round the shield covers him, what gets through it, and what gets through behind.")]
        [Range(10, 170)] public float braceCovers = 65f;
        [Min(0)] public float braceFront = 0.07f, braceBack = 2.2f;
        [Tooltip("What gets through to whoever he's covering while he's beside them.")]
        [Range(0, 1)] public float braceWard = 0.2f;
        [Min(0)] public float braceNear = 5f;
        public PrefabModel shield;
        [Tooltip("From his middle in his own size: up, and out in front.")]
        public Vector2 shieldAt = new(0.85f, 1.15f);

        [Header("Sounds")]
        public SoundSet gulp;
        public SoundSet swell, spitSound, pop, clang;
    }
}
