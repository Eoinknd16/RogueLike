using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Bomb mutation: bullets explode in a small area where they hit. Level 2 scatters bomblets that pop
    /// a moment later; level 3 makes every creature a blast kills explode too, so kills chain through a crowd.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Bomb Sacs", fileName = "BombSacs")]
    public class BombSacsMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Blast radius around each bullet impact, metres.")]
        public float[] radius = { };
        [Tooltip("Blast damage to every enemy in the radius.")]
        public float[] damage = { };
        [Tooltip("Bomblets scattered by each bullet blast. 0 = none (level 1).")]
        public float[] bomblets = { };
        [Tooltip("Damage of each bomblet's blast.")]
        public float[] bombletDamage = { };
        [Tooltip("Blast radius of a creature that a blast killed. 0 = no chain explosions (below level 3).")]
        public float[] chainRadius = { };
        [Tooltip("Damage of a chain explosion.")]
        public float[] chainDamage = { };

        [Header("In the campaign (per level). Survival and the party games use the ones above")]
        [Tooltip("Empty: as above.")]
        public float[] campaignDamage = { }, campaignBombletDamage = { };
        [Tooltip("Seconds between blasts, on average, however fast the gun fires. 0: every shot's a blast.")]
        [Min(0)] public float campaignGap;
        [Tooltip("Blasts that can be saved up while it isn't firing.")]
        [Min(1)] public float campaignSaves = 3f;

        [Header("Bomblets")]
        [Tooltip("Bomblet blast radius, metres.")]
        [Min(0)] public float bombletRadius = 1.2f;
        [Tooltip("Bomblets land up to this far from the first blast, metres.")]
        [Min(0)] public float bombletSpread = 2.5f;
        [Tooltip("Seconds before the first bomblet pops.")]
        [Min(0)] public float bombletDelay = 0.25f;
        [Tooltip("Extra random wait per bomblet, seconds, so they pop one after another.")]
        [Min(0)] public float bombletJitter = 0.3f;

        [Header("Chain explosions")]
        [Tooltip("Seconds between a kill and its own explosion, so chains ripple outwards.")]
        [Min(0)] public float chainDelay = 0.12f;
    }
}
