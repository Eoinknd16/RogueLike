using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Snail mutation: a shield that takes hits before health does. Level 1: a small shield that comes back
    /// a good while after it breaks. Level 2: it regenerates soon after each hit. Level 3: bites that hit
    /// the shield are thrown back at the biter, hurting it and knocking it away.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Snail Shell", fileName = "SnailShell")]
    public class SnailShellMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Damage the shield soaks up when full.")]
        public float[] shield = { };
        [Tooltip("Seconds without being hit before the shield starts to refill.")]
        public float[] rechargeDelay = { };
        [Tooltip("Shield refilled per second once it starts.")]
        public float[] rechargeRate = { };
        [Tooltip("Damage dealt back to a creature whose bite hits the shield. 0 = no reflecting (below level 3).")]
        public float[] reflectDamage = { };

        [Header("Reflecting")]
        [Tooltip("How hard a reflected biter is flung away, m/s, and how high.")]
        [Min(0)] public float reflectPush = 9f;
        [Min(0)] public float reflectLift = 4f;
        [Tooltip("Gravity on the flung biter, m/s².")]
        [Min(0.1f)] public float reflectGravity = 25f;

        [Header("Look")]
        public Color shieldColor = new(0.55f, 0.85f, 1f, 0.22f);
        [Tooltip("Bubble size around the player, metres across.")]
        [Min(0)] public float bubbleSize = 2.4f;
        [Tooltip("Bubble flash on a hit, seconds.")]
        [Min(0)] public float hitFlash = 0.25f;
    }
}
