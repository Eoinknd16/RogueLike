using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Frog mutation: every few seconds the tongue yanks an enemy to the gun and eats it. Level 2 reaches
    /// further and lashes faster; level 3 grows extra tongues that hunt on their own.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Tongue", fileName = "Tongue")]
    public class TongueMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Seconds between lashes.")]
        public float[] cooldown = { };
        [Tooltip("How far the tongue reaches from the player, metres.")]
        public float[] range = { };
        [Tooltip("Multiplies how fast the tongue shoots out and reels in.")]
        public float[] speedMultiplier = { };
        [Tooltip("Tongues lashing at once, each after its own prey.")]
        public float[] tongues = { };

        [Header("In the campaign (per level). Survival and the party games use the ones above")]
        [Tooltip("The most health something can have left and still be swallowed. Empty: anything.")]
        public float[] campaignSwallows = { };
        [Tooltip("Seconds between lashes. Empty: as above.")]
        public float[] campaignCooldown = { };

        [Header("Feel")]
        [Tooltip("How fast the tongue shoots out to its target, m/s. 0 = it grabs instantly.")]
        [Min(0)] public float lashSpeed;
        [Tooltip("How fast a grabbed enemy is pulled in, m/s.")]
        [Min(0.1f)] public float pullSpeed;
        [Tooltip("The enemy is eaten when its centre is this close to the gun's mouth, metres.")]
        [Min(0.01f)] public float eatDistance;
        [Min(0.01f)] public float tongueWidth;
        public Color tongueColor;
        [Tooltip("Wet shine, 0 to 1.")]
        [Range(0, 1)] public float tongueShine = 0.6f;
    }
}

