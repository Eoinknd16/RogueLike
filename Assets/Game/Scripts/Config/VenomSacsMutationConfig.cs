using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Beetle mutation: bullet hits poison enemies, hurting them over time. Level 2: poisoned creatures
    /// leave acid puddles when they die, poisoning whatever walks through. Level 3: poison spreads from
    /// creature to creature.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Venom Sacs", fileName = "VenomSacs")]
    public class VenomSacsMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Poison damage per second. A new hit refreshes the poison; it doesn't stack.")]
        public float[] damagePerSecond = { };
        [Tooltip("Seconds the poison lasts after the last hit.")]
        public float[] duration = { };
        [Tooltip("Radius of the acid puddle a poisoned creature leaves when it dies, metres. 0 = no puddles (level 1).")]
        public float[] puddleRadius = { };
        [Tooltip("Seconds a puddle lasts.")]
        public float[] puddleDuration = { };
        [Tooltip("Poison spreads to creatures this close to a poisoned one, metres. 0 = no spreading (below level 3).")]
        public float[] spreadRadius = { };

        [Header("Spreading")]
        [Tooltip("Seconds between spreads.")]
        [Min(0.05f)] public float spreadInterval = 0.8f;
        [Tooltip("A creature caught by the spread is poisoned for this share of the usual time.")]
        [Range(0, 1)] public float spreadDurationShare = 0.6f;

        [Header("Look")]
        [Tooltip("Colour of the bubble drawn around poisoned enemies, and of acid puddles.")]
        public Color poisonColor = new(0.4f, 1f, 0.2f);
        [Tooltip("Bubble size as a multiple of the enemy's body size.")]
        [Min(0)] public float bubbleScale = 1.2f;
        [Tooltip("Puddle height as a share of its width.")]
        [Range(0.01f, 0.5f)] public float puddleHeight = 0.05f;
    }
}
