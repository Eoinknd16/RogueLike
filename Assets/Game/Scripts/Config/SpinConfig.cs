using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A rotor and its heat, for a heavy gun. Holding the trigger spins it up, then it fires faster and faster.
    /// Every round heats it, the heat stays between bursts, and too much locks it until it has cooled.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Spin Config", fileName = "Spin")]
    public class SpinConfig : ScriptableObject
    {
        [Header("Spinning")]
        [Tooltip("Seconds from still to full speed, and back.")]
        [Min(0.02f)] public float spinUp = 1f;
        [Min(0.02f)] public float spinDown = 1.3f;
        [Tooltip("The first round leaves at this share of full speed.")]
        [Range(0, 1)] public float firesFrom = 0.55f;
        [Tooltip("Rounds a second when it starts firing, and at full speed.")]
        public Vector2 rounds = new(6f, 13f);
        [Tooltip("One round in this many sets off things like Bomb Sacs.")]
        [Min(1)] public int procEvery = 4;
        [Tooltip("Walking speed at full spin, as a share of normal. No sprinting while it turns.")]
        [Range(0.05f, 1)] public float pace = 0.5f;

        [Header("Heat")]
        [Tooltip("Heat of each round. It locks at 1.")]
        [Range(0.001f, 1)] public float heatEach = 0.014f;
        [Tooltip("Seconds without a round before it starts to cool, then how much it loses a second.")]
        [Min(0)] public float coolsAfter = 0.5f;
        [Min(0.01f)] public float cooling = 0.13f;
        [Tooltip("The same once it has locked, and how cool it has to get before it works again.")]
        [Min(0.01f)] public float venting = 0.32f;
        [Range(0, 0.95f)] public float readyAt = 0.25f;
        [Tooltip("How far off a round can go when it's cold and when it's red hot, degrees.")]
        public Vector2 spread = new(1f, 4.2f);

        [Header("Look and sound")]
        [Tooltip("Bone that turns about the barrel, and how many times a second at full speed.")]
        public string rotorBone = "BarrelRotor";
        [Min(0)] public float turns = 4.5f;
        [Tooltip("Part that glows with the heat, by short name.")]
        public string hotModule = "Barrels_Mesh";
        [ColorUsage(false, true)] public Color hotGlow = new(1.1f, 0.22f, 0.05f);
        [Tooltip("Steam while it's locked: its colour, with how solid it is, how big it gets, and the Roguelike/Puff shader.")]
        public Color steamColor = new(0.97f, 0.94f, 0.92f, 0.5f);
        [Min(0)] public float steamSize = 0.42f;
        public Shader puffShader;
        [Tooltip("How much overheating hurts Pip (his face only), 0 to 1.5.")]
        [Range(0, 1.5f)] public float burn = 0.9f;
        public SoundSet spinSound = new();
        public SoundSet overheatSound = new();
        public SoundSet readySound = new();
    }
}
