using UnityEngine;

namespace Roguelike
{
    /// <summary>Beetle mutation: bullet hits poison enemies, hurting them over time.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Venom Sacs", fileName = "VenomSacs")]
    public class VenomSacsMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Poison damage per second. A new hit refreshes the poison; it doesn't stack.")]
        public float[] damagePerSecond = { };
        [Tooltip("Seconds the poison lasts after the last hit.")]
        public float[] duration = { };

        [Header("Look")]
        [Tooltip("Colour of the bubble drawn around poisoned enemies.")]
        public Color poisonColor = new(0.4f, 1f, 0.2f);
        [Tooltip("Bubble size as a multiple of the enemy's body size.")]
        [Min(0)] public float bubbleScale = 1.2f;
    }
}
