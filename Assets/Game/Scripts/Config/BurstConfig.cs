using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Bursts, for a gun with a rhythm. Holding the trigger fires them one after another with a long recovery
    /// between; letting go just as the last round leaves cuts the recovery short.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Burst Config", fileName = "Burst")]
    public class BurstConfig : ScriptableObject
    {
        [Header("Timing")]
        [Min(1)] public int rounds = 3;
        [Tooltip("Seconds between the rounds of a burst.")]
        [Min(0.02f)] public float roundGap = 0.075f;
        [Tooltip("Seconds after a burst before the next.")]
        [Min(0.02f)] public float recovery = 0.6f;
        [Tooltip("The same, when the trigger was let go on the last round.")]
        [Min(0)] public float cleanRecovery = 0.2f;
        [Tooltip("How early and how late letting go still counts, seconds either side of the last round.")]
        [Min(0)] public float cleanBefore = 0.06f;
        [Min(0)] public float cleanAfter = 0.17f;

        [Header("Look and sound")]
        public Color cleanColor = new(0.7f, 1f, 0.35f);
        [Tooltip("Bone that flares on a clean release, by how much (share of its size), and for how long.")]
        public string flareBone = "Wings";
        [Min(0)] public float flare = 0.45f;
        [Min(0.02f)] public float flareSeconds = 0.3f;
        public SoundSet cleanSound = new();
    }
}
