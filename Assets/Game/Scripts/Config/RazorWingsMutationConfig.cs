using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Razorbird mutation: wings on the gun carry the scavenger. Level 1: a double jump. Level 2: extra
    /// dashes in mid-air. Level 3: hold jump in the air to fly for a few seconds.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Razor Wings", fileName = "RazorWings")]
    public class RazorWingsMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Jumps allowed in mid-air, refilled on landing.")]
        public float[] airJumps = { };
        [Tooltip("Extra dashes allowed in mid-air while the dash cools down, refilled on landing. 0 below level 2.")]
        public float[] airDashes = { };
        [Tooltip("Seconds of flight per trip into the air. 0 below level 3.")]
        public float[] flightSeconds = { };

        [Header("Moves")]
        [Tooltip("Height of a mid-air jump, metres.")]
        [Min(0.1f)] public float airJumpHeight = 1.8f;
        [Tooltip("Climb speed while flying, m/s.")]
        [Min(0)] public float flightLift = 3f;

        [Header("Look")]
        [Tooltip("Puff of feathers on a mid-air jump.")]
        public Color featherColor = new(0.95f, 0.55f, 0.45f, 1f);
    }
}
