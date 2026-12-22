using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Cactus Hopper mutation: thorns on the gun. Level 1: each bullet that hits splits into needles that
    /// fly on through the crowd. Level 2: needles ricochet from creature to creature. Level 3: every few
    /// shots the gun also fires a fan of needles.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Cactus Thorns", fileName = "CactusThorns")]
    public class CactusThornsMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Needles a bullet splits into when it hits.")]
        public float[] needles = { };
        [Tooltip("Damage of each needle.")]
        public float[] needleDamage = { };
        [Tooltip("Times each needle ricochets on to another creature. 0 below level 2.")]
        public float[] ricochets = { };
        [Tooltip("Every this many shots, the gun also fires a volley. 0 = no volleys (below level 3).")]
        public float[] volleyEvery = { };
        [Tooltip("Needles in each volley.")]
        public float[] volleyNeedles = { };

        [Header("Needles")]
        [Tooltip("How wide the split needles fan out, degrees either side of the bullet's path.")]
        [Range(0, 90)] public float splitSpread = 35f;
        [Tooltip("How wide a volley fans out, degrees either side of the aim.")]
        [Range(0, 90)] public float volleySpread = 18f;
        [Min(0)] public float needleSpeed = 34f;
        [Min(0)] public float needleRadius = 0.12f;
        [Min(0)] public float needleLifetime = 0.45f;
        [Tooltip("A ricocheting needle looks this far for its next creature, metres.")]
        [Min(0)] public float ricochetRange = 7f;
    }
}
