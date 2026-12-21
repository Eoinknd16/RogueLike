using UnityEngine;

namespace Roguelike
{
    /// <summary>Puffer mutation: every bullet hit bursts into a ring of spines. Spines can't burst again.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Puffer Spikes", fileName = "PufferSpikes")]
    public class PufferSpikesMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Spines in the ring around each bullet hit.")]
        public float[] spineCount = { };
        [Tooltip("Damage per spine.")]
        public float[] spineDamage = { };

        [Header("Spines")]
        [Tooltip("Spine speed, m/s.")]
        [Min(0)] public float spineSpeed;
        [Tooltip("Seconds a spine flies. Range = speed x lifetime.")]
        [Min(0.01f)] public float spineLifetime;
        [Tooltip("Spine hit radius, metres.")]
        [Min(0.01f)] public float spineRadius;
    }
}
