using UnityEngine;

namespace Roguelike
{
    /// <summary>Jellyfish mutation: lightning on a timer strikes the nearest enemy and chains to others near it.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Shock Tentacle", fileName = "ShockTentacle")]
    public class ShockTentacleMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Seconds between strikes.")]
        public float[] interval = { };
        [Tooltip("How far from the player the first strike can reach, metres.")]
        public float[] range = { };
        [Tooltip("Damage to every enemy in the chain.")]
        public float[] damage = { };
        [Tooltip("Extra enemies the lightning jumps to after the first.")]
        public float[] chains = { };
        [Tooltip("Seconds each enemy the lightning hits is stunned. 0 = no stun (level 1).")]
        public float[] stunDuration = { };
        [Tooltip("Seconds between lightning storms. 0 = no storm (below level 3).")]
        public float[] stormInterval = { };
        [Tooltip("Bolts that fall from the sky in each storm.")]
        public float[] stormBolts = { };
        [Tooltip("Damage of each storm bolt.")]
        public float[] stormDamage = { };

        [Header("Chain")]
        [Tooltip("Furthest one jump can reach, metres.")]
        [Min(0)] public float chainRange;
        [Tooltip("Storm bolts strike random enemies within this distance of the player, metres.")]
        [Min(0)] public float stormRadius = 12f;
        [Tooltip("Storm bolts come down from this high above their target, metres.")]
        [Min(0)] public float stormHeight = 9f;

        [Header("Look")]
        public Color boltColor = Color.cyan;
        [Tooltip("Bolt thickness, metres.")]
        [Min(0.01f)] public float boltWidth = 0.12f;
        [Tooltip("Seconds a bolt stays visible.")]
        [Min(0.01f)] public float boltDuration = 0.15f;
    }
}
