using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// How the gun eats: a kill drops a morsel of meat, and the gun has to get its mouth close to slurp
    /// it up before it rots. Only eaten morsels feed mutations. The tongue reaches further.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Eating Config", fileName = "EatingConfig")]
    public class EatingConfig : ScriptableObject
    {
        [Header("Morsels")]
        [Tooltip("Seconds a morsel lies there before it rots away. It blinks for the last Blink Seconds.")]
        [Min(0.5f)] public float lifetime = 7f;
        [Min(0)] public float blinkSeconds = 2f;
        [Tooltip("Size of a morsel, metres, and the extra size per point of worth above 1 (an elder's is big).")]
        [Min(0.05f)] public float size = 0.35f;
        [Min(0)] public float sizePerWorth = 0.04f;
        [Tooltip("Extra size per mutation level an elder's morsel grants, metres.")]
        [Min(0)] public float sizePerLevel = 0.5f;
        [Tooltip("Seconds an elder's morsel lasts before it rots.")]
        [Min(0.5f)] public float elderLifetime = 30f;
        [Tooltip("How hard a morsel is thrown up out of the body, m/s, and the pull of gravity on it, m/s².")]
        [Min(0)] public float popSpeed = 4f;
        [Min(0)] public float gravity = 20f;
        [Tooltip("How much a morsel's colour is darkened towards raw meat (0 = the family's colour).")]
        [Range(0, 1)] public float meatTint = 0.35f;
        public Color meatColor = new(0.55f, 0.1f, 0.12f);
        [Tooltip("Wet shine, 0 to 1, and how long the bone sticking out of it is as a multiple of its size.")]
        [Range(0, 1)] public float meatShine = 0.6f;
        [Min(0)] public float boneLength = 0.75f;
        public Color boneColor = new(0.95f, 0.88f, 0.72f);
        [Tooltip("Most morsels at once. The oldest are dropped when it's full.")]
        [Min(1)] public int capacity = 400;

        [Header("Slurping")]
        [Tooltip("Morsels within this distance of the gun's mouth get sucked in, metres.")]
        [Min(0)] public float slurpRadius = 2.5f;
        [Tooltip("Extra slurp reach for each Tongue level, metres.")]
        [Min(0)] public float slurpRadiusPerTongueLevel = 2.5f;
        [Tooltip("How fast a morsel is pulled into the mouth: starting speed, and acceleration, m/s and m/s².")]
        [Min(0)] public float slurpSpeed = 6f;
        [Min(0)] public float slurpAcceleration = 60f;
        [Tooltip("A morsel this close to the mouth is eaten, metres.")]
        [Min(0.05f)] public float eatDistance = 0.5f;
    }
}
