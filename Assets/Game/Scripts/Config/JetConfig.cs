using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A blast of ink: throws back everything in front, and kicks. Fired at the ground it kicks hard enough to jump.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Jet Config", fileName = "Jet")]
    public class JetConfig : ScriptableObject
    {
        [Header("Blast")]
        [Min(0.5f)] public float range = 7.5f;
        [Tooltip("Half the width of the blast, degrees.")]
        [Range(1, 90)] public float angle = 32f;
        [Min(0)] public float damage = 14f;
        [Tooltip("Share of the damage and the push left at the far end.")]
        [Range(0, 1)] public float farShare = 0.45f;

        [Header("What it does to them")]
        [Tooltip("How fast creatures are thrown, out and up, metres a second, and how fast they fall.")]
        [Min(0)] public float push = 13f;
        [Min(0)] public float lift = 5f;
        [Min(0)] public float throwGravity = 16f;
        [Tooltip("Damage when one lands on others, and how wide.")]
        [Min(0)] public float impactDamage = 12f;
        [Min(0)] public float impactRadius = 1.4f;
        [Tooltip("Inked: they move at this share of their speed, for this long.")]
        [Range(0.05f, 1)] public float inkPace = 0.6f;
        [Min(0)] public float inkSeconds = 2.5f;

        [Header("What it does to you")]
        [Tooltip("Pushed back this hard, metres a second.")]
        [Min(0)] public float kick = 4f;
        [Tooltip("Aimed this far down or more (0 level, 1 straight down), it's a jump: this fast up, and this hard back.")]
        [Range(0, 1)] public float jumpFrom = 0.42f;
        [Min(0)] public float jump = 15f;
        [Min(0)] public float jumpKick = 8f;

        [Header("Look")]
        public Color ink = new(0.36f, 0.12f, 0.5f, 0.75f);
        public Color drops = new(0.22f, 0.06f, 0.34f);
        [Min(0)] public int puffs = 16;
        public Shader puffShader;
        [Tooltip("Part of the gun that fills up again before the next blast, and by how much (share of its size).")]
        public string fillBone = "SquidHead";
        [Min(0)] public float fill = 0.3f;
    }
}
