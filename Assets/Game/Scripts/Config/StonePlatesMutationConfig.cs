using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Stone Mimic mutation: rock plates. Level 1: less damage taken. Level 2: the scavenger can't be
    /// knocked back by blasts, slams or bites. Level 3: landing from a jump slams the ground, hurting and
    /// flinging creatures around.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Stone Plates", fileName = "StonePlates")]
    public class StonePlatesMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Multiplier on damage the player takes. Stacks with Crab Plates.")]
        public float[] damageMultiplier = { };
        [Tooltip("1 = immune to knockback at this level.")]
        public float[] knockbackImmune = { };
        [Tooltip("Ground slam damage on landing. 0 = no slam (below level 3).")]
        public float[] slamDamage = { };
        [Tooltip("Ground slam radius, metres.")]
        public float[] slamRadius = { };

        [Header("Ground slam")]
        [Tooltip("Only landings at least this fast (m/s downward) slam. A plain jump lands at about 7.")]
        [Min(0)] public float slamMinFallSpeed = 5f;
        [Tooltip("Seconds before the next slam.")]
        [Min(0)] public float slamCooldown = 0.8f;
        [Tooltip("Creatures caught are flung outward this fast, m/s, and up.")]
        [Min(0)] public float slamPush = 7f;
        [Min(0)] public float slamLift = 5f;
        [Min(0.1f)] public float slamGravity = 25f;
    }
}
