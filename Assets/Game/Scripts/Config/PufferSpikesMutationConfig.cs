using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Puffer mutation: every bullet hit bursts into a ring of spines (spines can't burst again).
    /// Level 2 also puffs up the scavenger, firing a ring of spines all around every so often, sooner
    /// when surrounded. Level 3 adds a steady barrage spinning round and round.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Puffer Spikes", fileName = "PufferSpikes")]
    public class PufferSpikesMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Spines in the ring around each bullet hit.")]
        public float[] spineCount = { };
        [Tooltip("Damage per spine.")]
        public float[] spineDamage = { };
        [Tooltip("Seconds between rings fired from the player. 0 = none (level 1).")]
        public float[] burstInterval = { };
        [Tooltip("Spines in each ring fired from the player.")]
        public float[] burstSpines = { };
        [Tooltip("Shots per second in the spinning barrage, each a pair of spines flying opposite ways. 0 = none (below level 3).")]
        public float[] barrageRate = { };

        [Header("Spines")]
        [Tooltip("Spine speed, m/s.")]
        [Min(0)] public float spineSpeed;
        [Tooltip("Seconds a spine flies. Range = speed x lifetime.")]
        [Min(0.01f)] public float spineLifetime;
        [Tooltip("Spine hit radius, metres.")]
        [Min(0.01f)] public float spineRadius;

        [Header("Rings from the player")]
        [Tooltip("Spines leave the player at this height, metres.")]
        [Min(0)] public float burstHeight = 0.8f;
        [Tooltip("This many enemies within the surround radius fire a ring early.")]
        [Min(1)] public int surroundCount = 5;
        [Tooltip("Metres.")]
        [Min(0)] public float surroundRadius = 3f;
        [Tooltip("Shortest gap between rings, even when surrounded, seconds.")]
        [Min(0.05f)] public float burstMinGap = 1.2f;
        [Tooltip("The barrage turns this many degrees a second.")]
        public float barrageSpin = 260f;
    }
}
