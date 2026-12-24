using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Crab mutation: armour plates cut damage taken, and claws hit enemies touching the player. Level 2: the
    /// claws grab enemies and squeeze them. Level 3: then throw them at other enemies.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Crab Plates", fileName = "CrabPlates")]
    public class CrabPlatesMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Fraction of incoming damage removed. 0.3 = take 30% less.")]
        public float[] damageReduction = { };
        [Tooltip("The same in the campaign. Empty: as above.")]
        public float[] campaignReduction = { };
        [Tooltip("How many the claws can hold at once in the campaign, and seconds between snaps. Empty: as below.")]
        public float[] campaignGrabs = { }, campaignInterval = { };
        [Tooltip("Damage each claw snap deals to every enemy within reach.")]
        public float[] clawDamage = { };
        [Tooltip("Seconds between claw snaps.")]
        public float[] clawInterval = { };
        [Tooltip("Enemies the claws can hold at once. 0 = no grabbing (level 1).")]
        public float[] grabCount = { };
        [Tooltip("Damage per second to each held enemy as the claws squeeze.")]
        public float[] squeezeDamage = { };
        [Tooltip("Damage of the crash when a thrown enemy lands, to it and everything near. 0 = held enemies are dropped, not thrown (below level 3).")]
        public float[] throwDamage = { };

        [Header("Claws")]
        [Tooltip("Reach beyond the player's body, metres.")]
        [Min(0)] public float clawReach;

        [Header("Grab and throw")]
        [Tooltip("Seconds an enemy is held before it's dropped or thrown.")]
        [Min(0.1f)] public float holdTime = 1.5f;
        [Tooltip("Held enemies dangle this far out from the player's body and this high up, metres.")]
        [Min(0)] public float holdGap = 0.3f;
        [Min(0)] public float holdHeight = 0.9f;
        [Tooltip("Throws aim at the nearest enemy within this range, metres; with none, they go the way the held one was.")]
        [Min(0)] public float throwRange = 14f;
        [Tooltip("Throw speed, m/s, and the upward part of it.")]
        [Min(0)] public float throwSpeed = 14f;
        [Min(0)] public float throwLift = 5f;
        [Min(0)] public float throwGravity = 20f;
        [Tooltip("Crash radius where a thrown enemy lands, metres.")]
        [Min(0)] public float throwRadius = 2f;
        public Color clawFxColor;
        [Min(0.01f)] public float clawFxDuration;
    }
}

