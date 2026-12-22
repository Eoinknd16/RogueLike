using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Sandworm mutation: a ring of teeth round the gun's mouth. Level 1: the gun bites and swallows a
    /// weakened creature near the mouth, and slurps morsels from further. Level 2: it eats several at
    /// once, and less hurt ones. Level 3: it sucks nearby creatures toward the mouth.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Sandworm Jaws", fileName = "SandwormJaws")]
    public class SandwormJawsMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Creatures within this distance of the gun's mouth can be bitten, metres.")]
        public float[] biteRange = { };
        [Tooltip("A creature can be swallowed once its health is at or below this share of what it spawned with.")]
        public float[] biteHealthShare = { };
        [Tooltip("Creatures swallowed in each bite.")]
        public float[] biteCount = { };
        [Tooltip("Extra morsel slurp reach, metres.")]
        public float[] slurpBonus = { };
        [Tooltip("Creatures within this distance are pulled toward the mouth, metres. 0 below level 3.")]
        public float[] vacuumRadius = { };
        [Tooltip("Pull speed at the edge of the vacuum, m/s. Stronger closer in.")]
        public float[] vacuumSpeed = { };

        [Header("Biting")]
        [Tooltip("Seconds between bites.")]
        [Min(0.05f)] public float biteInterval = 0.9f;
        [Tooltip("Elders are too big to swallow.")]
        public bool biteElders;
    }
}
