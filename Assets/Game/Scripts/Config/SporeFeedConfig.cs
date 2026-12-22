using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A living feed, for a gun that sprays spores instead of firing shots. Holding the trigger paints the
    /// ground and builds pressure; a tap spends the pressure on a cloud.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Spore Feed Config", fileName = "SporeFeed")]
    public class SporeFeedConfig : ScriptableObject
    {
        [Header("Trigger")]
        [Tooltip("Let go sooner than this and it's a tap: a cloud. Held longer, it sprays. Seconds.")]
        [Min(0.02f)] public float tapSeconds = 0.17f;

        [Header("Spraying (held)")]
        [Min(0.02f)] public float sprayInterval = 0.11f;
        [Tooltip("How far the spray reaches, metres.")]
        [Min(0.5f)] public float sprayRange = 9f;
        [Tooltip("Damage of each glob that hits something on the way.")]
        [Min(0)] public float globDamage = 2f;
        [Min(1)] public float globSpeed = 19f;
        [Min(0.01f)] public float globRadius = 0.16f;
        [Range(0, 30)] public float globSpread = 5f;
        [Tooltip("One glob in this many sets off things like Bomb Sacs.")]
        [Min(1)] public int procEvery = 5;

        [Header("Painted ground")]
        [Min(0.1f)] public float patchRadius = 1.35f;
        [Min(0.1f)] public float patchSeconds = 7f;
        [Tooltip("Damage a second to anything standing in it. Standing in several is no worse than one.")]
        [Min(0)] public float patchDamage = 7f;
        [Tooltip("How fast creatures move in it, as a share of normal.")]
        [Range(0.05f, 1)] public float patchPace = 0.55f;
        [Tooltip("The oldest patch withers when there are more than this.")]
        [Min(1)] public int maxPatches = 48;

        [Header("Pressure")]
        [Tooltip("Seconds of spraying to fill it.")]
        [Min(0.1f)] public float fillSeconds = 2.4f;
        [Tooltip("A cloud needs at least this much, 0 to 1.")]
        [Range(0, 1)] public float cloudNeeds = 0.3f;

        [Header("Cloud (tapped)")]
        [Min(1)] public float cloudRange = 17f;
        [Tooltip("Seconds in the air.")]
        [Min(0.02f)] public float cloudFlight = 0.4f;
        [Tooltip("Radius with the least pressure, and with a full sac, metres.")]
        public Vector2 cloudRadius = new(2.2f, 4.4f);
        [Tooltip("Damage a second, the same way.")]
        public Vector2 cloudDamage = new(12f, 24f);
        [Min(0.1f)] public float cloudSeconds = 4.5f;

        [Header("Look and sound")]
        public Color sporeColor = new(0.55f, 0.85f, 0.25f);
        public Color mossColor = new(0.3f, 0.5f, 0.16f);
        [Tooltip("The cloud's sunny side, with how solid it is, and its shaded side.")]
        public Color puffColor = new(0.72f, 0.92f, 0.32f, 0.6f);
        public Color puffShade = new(0.36f, 0.62f, 0.24f);
        [Tooltip("Roguelike/Puff. Empty: flat see-through balls.")]
        public Shader puffShader;
        public Color stemColor = new(0.94f, 0.88f, 0.7f);
        public Color capColor = new(0.12f, 0.58f, 0.55f);
        [Tooltip("How much the sac swells when it's full, as a share of its size, and which bone it is.")]
        [Min(0)] public float swell = 0.55f;
        public string sacBone = "Reservoir";
        [Tooltip("Kick of each glob as a share of a full shot's.")]
        [Range(0, 1)] public float sprayKick = 0.12f;
        public SoundSet spraySound = new();
        public SoundSet emptySound = new();
        public SoundSet burstSound = new();
    }
}
