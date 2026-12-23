using UnityEngine;

namespace Roguelike
{
    /// <summary>Blood: how much comes out, how far it flies and how long it stays. Looks only; it never changes the fight.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Gore Config", fileName = "Gore")]
    public class GoreConfig : ScriptableObject
    {
        [Header("Look")]
        public Color blood = new(0.62f, 0.02f, 0.05f);
        [Tooltip("What's dried or pooled.")]
        public Color darkBlood = new(0.36f, 0.01f, 0.04f);
        public Color meat = new(0.75f, 0.16f, 0.2f);
        public Color bone = new(0.95f, 0.88f, 0.72f);
        [Tooltip("Wet shine, 0 to 1.")]
        [Range(0, 1)] public float shine = 0.7f;
        [Tooltip("The same for stains. They lie flat, so any shine lights up the whole stain at once.")]
        [Range(0, 1)] public float stainShine = 0f;

        [Header("Limits (the oldest make way)")]
        [Min(1)] public int maxDrops = 1600;
        [Min(1)] public int maxStains = 420;
        [Min(1)] public int maxChunks = 160;

        [Header("Drops")]
        [Min(0)] public float gravity = 16f;
        [Tooltip("Smallest and largest drop, metres.")]
        public Vector2 dropSize = new(0.03f, 0.11f);
        [Tooltip("Share of the drops that leave a stain where they land.")]
        [Range(0, 1)] public float stainChance = 0.4f;

        [Header("Stains")]
        [Tooltip("Stain width as a multiple of the drop that made it.")]
        public Vector2 stainSpread = new(3f, 6f);
        [Min(0.1f)] public float stainSeconds = 45f;

        [Header("Chunks")]
        public Vector2 chunkSize = new(0.09f, 0.2f);
        [Min(0.1f)] public float chunkSeconds = 14f;
        [Tooltip("Share of the chunks that are bone.")]
        [Range(0, 1)] public float boneShare = 0.35f;
        [Range(0, 1)] public float chunkBounce = 0.35f;

        [Header("A hit")]
        [Min(0)] public int hitDrops = 7;
        [Min(0)] public float hitSpeed = 5f;

        [Header("A kill (for a creature half a metre round; bigger ones bleed more)")]
        [Min(0)] public int killDrops = 34;
        [Min(0)] public int killChunks = 6;
        [Min(0)] public float killSpeed = 6.5f;
        [Tooltip("Width of the pool left under the body, metres.")]
        [Min(0)] public float killPool = 1.5f;
        [Tooltip("Blood reaches walls this close, metres.")]
        [Min(0)] public float wallReach = 3f;
        [Tooltip("Most times bigger an elder's death is.")]
        [Min(1)] public float biggest = 4f;

        [Header("The player")]
        [Tooltip("Drops per point of damage taken.")]
        [Min(0)] public float hurtDropsPerDamage = 1.2f;
        [Min(0)] public int hurtMaxDrops = 30;
        [Tooltip("Killed, blood spreads from under them: seconds before it starts, seconds it goes on, and how wide it gets, metres.")]
        [Min(0)] public float poolAfter = 0.8f, poolSeconds = 2.2f, poolWidth = 1.7f;
        [Tooltip("Splashes on the screen when hurt, and how long they take to run off, seconds.")]
        [Min(0)] public int screenSplashes = 4;
        [Min(0.1f)] public float screenSeconds = 1.6f;
        [Tooltip("Drops from Pip's mouth when he swallows something.")]
        [Min(0)] public int eatDrops = 8;
    }
}
