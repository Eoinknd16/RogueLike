using System;
using UnityEngine;

namespace Roguelike
{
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
        public Color mineColor = new(1f, 0.55f, 0.15f);

        public int MaxRank => cost.Length;
        public int Cost(int rank) => rank <= 0 || cost.Length == 0 ? 0 : cost[Mathf.Min(rank, cost.Length) - 1];
        public string RankText(int rank) => rank <= 0 || rank > rankText.Length ? "" : rankText[rank - 1];

        public static int PerRank(int[] values, int rank) =>
            values == null || values.Length == 0 || rank <= 0 ? 0 : values[Mathf.Min(rank, values.Length) - 1];
    }
}
