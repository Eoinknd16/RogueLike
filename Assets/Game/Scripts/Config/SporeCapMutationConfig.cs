using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Mushroom mutation: drops a spore cloud at the player's feet that hurts enemies inside it. Level 2
    /// clouds are bigger. At level 3 creatures in a cloud may be infected and fight for the player for a while.
    /// </summary>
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
        [Tooltip("Chance per second that a creature in a cloud is turned to the player's side. 0 = never (below level 3).")]
        public float[] charmChance = { };
        [Tooltip("In the campaign, standing in two clouds is no worse than standing in one.")]
        public bool campaignOneCloud;

        [Header("Allies (level 3)")]
        [Tooltip("Seconds a turned creature fights for the player.")]
        [Min(0)] public float allyTime = 6f;
        [Tooltip("Damage of each of its bites.")]
        [Min(0)] public float allyBite = 4f;
        [Tooltip("When its time is up the spores burst it (it dies and counts as eaten). Off: it just turns hostile again.")]
        public bool allyBursts = true;

        [Header("Look")]
        public Color cloudColor = new(0.7f, 0.5f, 0.9f);
        [Tooltip("Cloud height as a fraction of its width. Low keeps it a ground mist that doesn't hide the player.")]
        [Range(0.05f, 1f)] public float cloudHeight = 0.2f;
        [Tooltip("Colour of the haze around a turned creature.")]
        public Color allyColor = new(0.85f, 0.55f, 1f);
    }
}
