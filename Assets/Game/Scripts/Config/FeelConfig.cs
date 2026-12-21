using UnityEngine;

namespace Roguelike
{
    /// <summary>Game feel: hit sparks, death bursts, screen shake, hurt flash, dash kick and the gun's gulp.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Feel Config", fileName = "FeelConfig")]
    public class FeelConfig : ScriptableObject
    {
        [Header("Hit sparks")]
        public Color hitSparkColor = new(1f, 0.95f, 0.6f);
        [Tooltip("Spark size at its biggest, metres.")]
        [Min(0)] public float hitSparkSize = 0.5f;
        [Min(0.01f)] public float hitSparkDuration = 0.08f;

        [Header("Death bursts")]
        [Tooltip("Shards thrown out when an enemy dies. 0 = none.")]
        [Min(0)] public int deathShards = 5;
        [Tooltip("Shard size as a multiple of the enemy's radius.")]
        [Min(0)] public float shardSize = 0.35f;
        [Tooltip("Shard launch speed, m/s.")]
        [Min(0)] public float shardSpeed = 6f;
        [Tooltip("Extra upward launch speed, m/s.")]
        [Min(0)] public float shardLift = 4f;
        [Tooltip("Downward pull on shards, m/s².")]
        [Min(0)] public float shardGravity = 20f;
        [Min(0.01f)] public float shardDuration = 0.45f;

        [Header("Screen shake")]
        [Tooltip("Largest camera offset at full shake, metres.")]
        [Min(0)] public float shakeMaxOffset = 0.35f;
        [Tooltip("Largest camera roll at full shake, degrees.")]
        [Min(0)] public float shakeMaxRoll = 2f;
        [Tooltip("How fast the shake wobbles.")]
        [Min(0)] public float shakeFrequency = 25f;
        [Tooltip("Shake lost per second (shake runs 0 to 1).")]
        [Min(0)] public float shakeDecay = 2.5f;
        [Tooltip("Shake added per point of damage the player takes.")]
        [Min(0)] public float shakePerDamage = 0.04f;
        [Tooltip("Shake added by an explosion right next to the player. Fades to 0 at shakeExplosionRange.")]
        [Min(0)] public float shakeExplosion = 0.45f;
        [Min(0)] public float shakeExplosionRange = 18f;

        [Header("Hurt flash")]
        public Color hurtFlashColor = new(0.9f, 0.05f, 0.05f, 0.35f);
        [Min(0.01f)] public float hurtFlashDuration = 0.25f;

        [Header("Dash")]
        [Tooltip("Field of view added the moment a dash starts, degrees.")]
        public float dashFovKick = 8f;
        [Tooltip("Field of view added the moment a slide starts, degrees.")]
        public float slideFovKick = 5f;
        [Tooltip("How fast the field of view returns. Higher is snappier.")]
        [Min(0)] public float fovReturnSharpness = 8f;

        [Header("Gun gulp")]
        [Tooltip("Extra gun scale the moment it eats.")]
        [Min(0)] public float gulpScale = 0.18f;
        [Min(0.01f)] public float gulpDuration = 0.18f;
    }
}
