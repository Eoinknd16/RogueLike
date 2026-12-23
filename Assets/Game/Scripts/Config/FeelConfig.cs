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
        [Tooltip("Puff where a bullet hits rock or ground, so missed shots read.")]
        public Color wallHitColor = new(0.95f, 0.8f, 0.65f);
        [Min(0)] public float wallHitSize = 0.35f;

        [Header("Hit markers")]
        [Tooltip("The crosshair flashes a marker for this long when a shot hits, and longer and red on a kill, seconds.")]
        [Min(0)] public float hitMarkerDuration = 0.12f;
        [Min(0)] public float killMarkerDuration = 0.25f;
        public Color hitMarkerColor = Color.white;
        public Color killMarkerColor = new(1f, 0.3f, 0.25f);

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
        [Tooltip("How strong it is round the edges of the screen, and over the middle of it, against that colour's own strength.")]
        [Range(0, 4)] public float hurtFlashEdge = 2.4f;
        [Range(0, 1)] public float hurtFlashMiddle = 0.2f;
        [Tooltip("Claw marks round the crosshair, on the side a hit came from: how long they last, and how far out, in 1080p pixels.")]
        [Min(0.05f)] public float scratchSeconds = 1.3f;
        [Min(0)] public float scratchRing = 150f;
        public Color scratchColor = new(1f, 0.16f, 0.12f, 0.95f);
        [Tooltip("A faint tick for anything about to spring, or go off, that you can't see, from this close (campaign). Metres. 0: none.")]
        [Min(0)] public float tickWithin = 11f;
        public Color tickColor = new(1f, 0.78f, 0.3f, 0.9f);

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

        [Header("Mutation unlock")]
        [Tooltip("The gun's big swell when a mutation gains a level.")]
        [Min(0)] public float unlockGulpScale = 0.35f;
        [Min(0.01f)] public float unlockGulpDuration = 0.45f;
        [Tooltip("Burst of the family's colour where the part grows: size at its biggest, metres, and how long it lasts.")]
        [Min(0)] public float unlockBurstSize = 1.6f;
        [Min(0.01f)] public float unlockBurstDuration = 0.4f;
        [Tooltip("Shards thrown off the part, their size, metres, and launch speed, m/s.")]
        [Min(0)] public int unlockShards = 16;
        [Min(0)] public float unlockShardSize = 0.12f;
        [Min(0)] public float unlockShardSpeed = 5f;
        public float unlockShake = 0.35f;
        public float unlockFovKick = 5f;
        [Tooltip("Game speed during the unlock moment, and how long it lasts in real seconds. It eases back over the second half.")]
        [Range(0.05f, 1)] public float unlockSlowMo = 0.3f;
        [Min(0)] public float unlockSlowMoSeconds = 0.5f;
        [Tooltip("The same as they're killed.")]
        [Min(0)] public float deathSlowSeconds = 0.6f;
    }
}
