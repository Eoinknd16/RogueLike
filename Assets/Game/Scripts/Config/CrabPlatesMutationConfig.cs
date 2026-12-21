using UnityEngine;

namespace Roguelike
{
    /// <summary>Crab mutation: armour plates cut damage taken, and claws hit enemies touching the player.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Crab Plates", fileName = "CrabPlates")]
    public class CrabPlatesMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Fraction of incoming damage removed. 0.3 = take 30% less.")]
        public float[] damageReduction = { };
        [Tooltip("Damage each claw snap deals to every enemy within reach.")]
        public float[] clawDamage = { };
        [Tooltip("Seconds between claw snaps.")]
        public float[] clawInterval = { };

        [Header("Claws")]
        [Tooltip("Reach beyond the player's body, metres.")]
        [Min(0)] public float clawReach;
        public Color clawFxColor;
        [Min(0.01f)] public float clawFxDuration;
    }
}

