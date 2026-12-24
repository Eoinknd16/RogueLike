using UnityEngine;
using UnityEngine.Serialization;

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
        [Tooltip("In the campaign: what it soaks up, seconds before it refills, and how fast. Empty: as above and below.")]
        public float[] campaignShield = { }, campaignDelay = { }, campaignRate = { };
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
        [Tooltip("The little shells that circle the player: the model (standing in YZ, facing +X), how many when full, and how thick they are for their width.")]
        public ModelDef plate;
        [Min(1)] public int plates = 7;
        [Min(0.01f)] public float plateThick = 0.6f;
        [Tooltip("Colour of the bits when they shatter.")]
        public Color shieldColor = new(0.69f, 0.28f, 0.19f);
        [Tooltip("Size of the ring they make, metres across, how high it is and how fast it turns, degrees a second. Low, so it clears the gun.")]
        [FormerlySerializedAs("bubbleSize"), Min(0)] public float ringSize = 1.7f;
        [Min(0)] public float plateHeight = 0.5f;
        public float plateSpin = 70f;
        [Tooltip("How long the plates jump outwards on a hit, seconds.")]
        [Min(0)] public float hitFlash = 0.25f;
    }
}
