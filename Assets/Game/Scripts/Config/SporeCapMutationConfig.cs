using UnityEngine;

namespace Roguelike
{
    /// <summary>Mushroom mutation: drops a spore cloud at the player's feet that hurts enemies inside it.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Mutations/Spore Cap", fileName = "SporeCap")]
    public class SporeCapMutationConfig : MutationConfig
    {
        [Header("Per level (index 0 = level 1)")]
        [Tooltip("Seconds between clouds.")]
        public float[] interval = { };
        [Tooltip("Cloud radius, metres.")]
        public float[] radius = { };
        [Tooltip("Damage per second to each enemy inside.")]
        public float[] damagePerSecond = { };
        [Tooltip("Seconds a cloud lasts.")]
        public float[] duration = { };

        [Header("Look")]
        public Color cloudColor = new(0.7f, 0.5f, 0.9f);
        [Tooltip("Cloud height as a fraction of its width. Low keeps it a ground mist that doesn't hide the player.")]
        [Range(0.05f, 1f)] public float cloudHeight = 0.2f;
    }
}
