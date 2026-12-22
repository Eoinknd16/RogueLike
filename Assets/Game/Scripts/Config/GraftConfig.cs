using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Roguelike
{
    /// <summary>One piece of a creature sewn onto the hero. Directions are the hero's own: +X their right, +Z ahead.</summary>
    [Serializable]
    public struct WornPiece
    {
        [Tooltip("The model and its size and turn, in metres and the hero's own directions. Its offset moves it once it's resting on them.")]
        public PrefabModel model;
        [Tooltip("The bone it rides on. The heroes share names: Body, Head, UpperArm_L, Thigh_L, Shin_L, Foot_L.")]
        public string bone;
        [Tooltip("One on the other side too, mirrored.")]
        public bool both;
        [Tooltip("Where from the bone it's aimed, and the way it's pressed until it touches the body, starting that far out. Zero: it stays there.")]
        public Vector3 from, press;
        [Tooltip("How much it tilts to lie along the surface it lands on.")]
        [Range(0, 1)] public float follow;
        [Tooltip("Width of the raw, stapled edge it's set in, metres. 0: none.")]
        [Min(0)] public float raw;
        [Tooltip("How much bigger each rank above the first makes it.")]
        [Min(0)] public float growthPerRank;
        public PartMotion motion;
    }

    /// <summary>What a body graft does. The numbers live on the graft's asset.</summary>
    public enum BodyTrait
    {
        None,
        /// <summary>Frog legs: an extra jump in mid-air; at the top rank a hard landing staggers.</summary>
        SecondJump,
        /// <summary>Crab skin: every so often a hit is mostly shrugged off.</summary>
        Brace,
        /// <summary>Bomb legs: a dodge leaves a mine behind.</summary>
        DodgeMine,
        /// <summary>Puffer back: being hurt bursts quills out all round.</summary>
        Quills,
        /// <summary>Beetle stomach: whatever bites the scavenger is poisoned, and poisoned kills heal.</summary>
        AcidBlood,
        /// <summary>Mushroom heart: health comes back after a while without being hurt.</summary>
        Mend,
        /// <summary>Cactus legs: jumps off a slope go much higher.</summary>
        SlopeSpring,
        /// <summary>Razorbird eyes: shots bend towards prey and hit harder while the scavenger is in the air.</summary>
        PreyEyes,
        /// <summary>Sandworm spine: feels creatures through walls and sand.</summary>
        Tremors,
        /// <summary>Jellyfish skin: a dodge jolts what's around.</summary>
        DodgeStun,
        /// <summary>Stone skin: stand still and creatures stop seeing the scavenger.</summary>
        Stillness,
        /// <summary>Snail shell: hits from behind do much less.</summary>
        RearGuard,
    }

    /// <summary>
    /// One thing the surgery table can fit (campaign only). A weapon graft turns on one of Pip's
    /// mutations at the chosen rank; a body graft changes the scavenger. Saves refer to it by
    /// <see cref="id"/>, never by its place in a list, so never change an id once it has shipped.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Campaign Graft", fileName = "Graft")]
    public class GraftConfig : ScriptableObject
    {
        [Tooltip("Stable save ID, e.g. frog_tongue. Never change it once saves exist.")]
        public string id;
        public string displayName;
        [TextArea] public string summary;
        [Tooltip("The species whose research unlocks it.")]
        public EnemyFamilyConfig species;
        [Tooltip("The mount it fits (a GraftMount id in the campaign config).")]
        public string mount;
        [Tooltip("Room it takes at each rank: biomass on the weapon, stability on the body.")]
        public int[] cost = Array.Empty<int>();
        [Tooltip("What each rank does, in the player's words. One line per rank.")]
        [TextArea] public string[] rankText = Array.Empty<string>();

        [Header("Weapon graft")]
        [Tooltip("The gun mutation it switches on. Rank 1 is mutation level 1. Empty for a body graft.")]
        public MutationConfig mutation;

        [Header("Body graft")]
        public BodyTrait trait;
        [Tooltip("What it looks like on the hero.")]
        public List<WornPiece> worn = new();
        [Tooltip("Colour of its effects.")]
        [FormerlySerializedAs("mineColor")] public Color graftColor = new(1f, 0.55f, 0.15f);

        [Header("Second jump (per rank)")]
        public int[] airJumps = Array.Empty<int>();
        [Tooltip("Height of the extra jump, metres.")]
        public float[] airJumpHeight = Array.Empty<float>();
        [Tooltip("A hard landing staggers creatures within this many metres. 0: no stagger.")]
        public float[] stompRadius = Array.Empty<float>();
        [Tooltip("Seconds they're staggered for.")]
        [Min(0)] public float stompStun = 1.2f;
        [Tooltip("Falls slower than this don't stomp, m/s.")]
        [Min(0)] public float stompMinFall = 11f;

        [Header("Brace (per rank)")]
        [Tooltip("Share of a braced hit that's ignored.")]
        public float[] braceReduction = Array.Empty<float>();
        [Tooltip("Seconds before it can brace again.")]
        public float[] braceCooldown = Array.Empty<float>();
        [Tooltip("From this rank a braced hit doesn't shove either. 0: never.")]
        [Min(0)] public int braceFirmRank = 3;

        [Header("Dodge mine (per rank)")]
        public float[] mineDamage = Array.Empty<float>();
        public float[] mineRadius = Array.Empty<float>();
        [Tooltip("Mines that can lie armed at once. The oldest fizzles when a new one is dropped.")]
        public int[] mineCount = Array.Empty<int>();
        [Tooltip("Seconds before a dropped mine is armed.")]
        [Min(0)] public float mineArmTime = 0.4f;
        [Tooltip("An armed mine goes off when a creature comes this close, metres.")]
        [Min(0)] public float mineTrigger = 1.6f;
        [Min(0.1f)] public float mineLife = 12f;
        [Tooltip("The bomb itself. Its cap and spark are the graft's colour.")]
        public Color mineSkin = new(0.24f, 0.2f, 0.3f);

        [Header("Quills when hurt (per rank)")]
        public float[] quillDamage = Array.Empty<float>();
        public float[] quillRadius = Array.Empty<float>();
        [Tooltip("Seconds before they can burst again.")]
        public float[] quillCooldown = Array.Empty<float>();

        [Header("Acid blood (per rank)")]
        [Tooltip("Poison on whatever bites the scavenger, damage per second.")]
        public float[] bloodPoison = Array.Empty<float>();
        [Min(0)] public float bloodPoisonSeconds = 4f;
        [Tooltip("Health back for each poisoned creature that dies.")]
        public float[] poisonedKillHeal = Array.Empty<float>();

        [Header("Mend (per rank)")]
        [Tooltip("Seconds without being hurt before it starts.")]
        public float[] mendDelay = Array.Empty<float>();
        public float[] mendPerSecond = Array.Empty<float>();
        [Tooltip("It stops at this share of full health.")]
        public float[] mendUpTo = Array.Empty<float>();

        [Header("Slope spring (per rank)")]
        [Tooltip("Jump height off a slope, as a multiple of a normal jump.")]
        public float[] springHeight = Array.Empty<float>();
        [Tooltip("Ground at least this steep counts as a slope, degrees.")]
        [Range(0, 60)] public float springMinSlope = 12f;
        [Tooltip("Springing off throws spines this far, metres. 0: none.")]
        public float[] springRadius = Array.Empty<float>();
        [Min(0)] public float springDamage = 10f;

        [Header("Prey eyes (per rank)")]
        [Tooltip("Shots bend to a creature within this many degrees of the crosshair.")]
        public float[] assistAngle = Array.Empty<float>();
        [Tooltip("Extra shot damage while the scavenger is in the air. 0.25 = a quarter more.")]
        public float[] airborneDamage = Array.Empty<float>();

        [Header("Tremors (per rank)")]
        [Tooltip("Creatures within this distance show through walls and sand, metres.")]
        public float[] senseRange = Array.Empty<float>();
        [Tooltip("Damage multiplier on a creature that hasn't noticed the scavenger yet. 1: no change.")]
        public float[] surpriseMultiplier = Array.Empty<float>();

        [Header("Dodge jolt (per rank)")]
        public float[] joltRadius = Array.Empty<float>();
        [Tooltip("Seconds creatures are stunned for.")]
        public float[] joltStun = Array.Empty<float>();
        public float[] joltDamage = Array.Empty<float>();

        [Header("Stillness (per rank)")]
        [Tooltip("Seconds of standing still before creatures stop seeing the scavenger.")]
        public float[] stillSeconds = Array.Empty<float>();
        [Tooltip("Moving slower than this counts as still, m/s.")]
        [Min(0)] public float stillSpeed = 0.3f;
        [Tooltip("Share of their normal sight creatures keep.")]
        [Range(0, 1)] public float hiddenSight = 0.12f;
        [Tooltip("Hunters that aren't right on top of the scavenger give up after this many seconds. 0: they don't.")]
        public float[] forgetSeconds = Array.Empty<float>();

        [Header("Rear guard (per rank)")]
        [Tooltip("Share of a hit from behind that's ignored.")]
        public float[] guardReduction = Array.Empty<float>();
        [Tooltip("How wide \"behind\" is, degrees.")]
        [Range(0, 360)] public float guardAngle = 150f;
        [Tooltip("From this rank a guarded hit doesn't shove, and stuns what did it. 0: never.")]
        [Min(0)] public int guardFirmRank = 3;
        [Min(0)] public float guardStun = 1f;

        public int MaxRank => cost.Length;
        public int Cost(int rank) => rank <= 0 || cost.Length == 0 ? 0 : cost[Mathf.Min(rank, cost.Length) - 1];
        public string RankText(int rank) => rank <= 0 || rank > rankText.Length ? "" : rankText[rank - 1];

        public static int PerRank(int[] values, int rank) =>
            values == null || values.Length == 0 || rank <= 0 ? 0 : values[Mathf.Min(rank, values.Length) - 1];
    }
}
