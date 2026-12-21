using UnityEngine;

namespace Roguelike
{
    /// <summary>Frog mutation: every few seconds the tongue yanks an enemy to the gun and eats it.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Tongue", fileName = "Tongue")]
    public class TongueMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Seconds between lashes.")]
        public float[] cooldown = { };
        [Tooltip("How far the tongue reaches from the player, metres.")]
        public float[] range = { };

        [Header("Feel")]
        [Tooltip("How fast the tongue shoots out to its target, m/s. 0 = it grabs instantly.")]
        [Min(0)] public float lashSpeed;
        [Tooltip("How fast a grabbed enemy is pulled in, m/s.")]
        [Min(0.1f)] public float pullSpeed;
        [Tooltip("The enemy is eaten when its centre is this close to the gun's mouth, metres.")]
        [Min(0.01f)] public float eatDistance;
        [Min(0.01f)] public float tongueWidth;
        public Color tongueColor;
    }
}

