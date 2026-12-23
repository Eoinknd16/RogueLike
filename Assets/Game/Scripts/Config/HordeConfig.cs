using UnityEngine;

namespace Roguelike
{
    /// <summary>Settings shared by every enemy: capacity, spacing and hit feedback.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Horde Config", fileName = "HordeConfig")]
    public class HordeConfig : ScriptableObject
    {
        [Tooltip("Maximum enemies alive at once. Slots are preallocated.")]
        [Min(1)] public int capacity;
        [Tooltip("Seed for spawn positions and hop timing, so runs can be replayed.")]
        public int randomSeed;

        [Header("Spacing")]
        [Tooltip("Enemies try to keep (radius A + radius B) x this apart.")]
        [Min(0)] public float separationSpacing;
        [Tooltip("How hard enemies push apart, m/s at full overlap.")]
        [Min(0)] public float separationStrength;
        [Tooltip("Spatial grid cell size, metres. Keep it at least twice the largest enemy radius.")]
        [Min(0.1f)] public float gridCellSize;

        [Header("Contact")]
        [Tooltip("Extra reach beyond touching for contact damage, metres.")]
        [Min(0)] public float contactReach;

        [Header("Feedback")]
        [Min(0)] public float hitFlashDuration;
        [Tooltip("Extra scale at the moment of a hit.")]
        [Min(0)] public float hitFlashScale;
        [Tooltip("Vertical stretch at the top of a hop.")]
        [Min(0)] public float hopStretch;
        [Tooltip("Random spread on hop rest time, as a fraction of hopInterval.")]
        [Range(0, 1)] public float hopIntervalJitter;
        [Min(0)] public float fusePulseScale;
        [Tooltip("Fuse pulses per second.")]
        [Min(0)] public float fusePulseSpeed;

        [Header("Effects")]
        [Tooltip("Death pop size as a multiple of the enemy's radius.")]
        [Min(0)] public float deathPopScale;
        [Min(0.01f)] public float deathPopDuration;
        public Color explosionColor;
        [Tooltip("The flash in the middle of an explosion, and the smoke it leaves.")]
        [ColorUsage(true, true)] public Color explosionFlash = new(2.2f, 1.7f, 0.8f, 1f);
        [Tooltip("The fireballs: hot side and cooler side. Above 1 glows.")]
        [ColorUsage(true, true)] public Color explosionFire = new(2f, 0.75f, 0.12f, 0.95f);
        [ColorUsage(true, true)] public Color explosionEmber = new(1.1f, 0.12f, 0.04f, 1f);
        public Color explosionSmoke = new(0.28f, 0.2f, 0.26f, 0.75f);
        [Tooltip("The dust and stones an elder's slam throws up.")]
        public Color slamDust = new(0.78f, 0.56f, 0.42f, 0.75f);
        public Color slamStones = new(0.52f, 0.33f, 0.26f);
        [Min(0.01f)] public float explosionFxDuration;
        [Tooltip("Opacity of effect spheres (explosions, death pops, claw snaps). 1 = solid.")]
        [Range(0.05f, 1f)] public float effectOpacity = 0.35f;

        [Header("Pathfinding (maps only)")]
        [Tooltip("Enemies within this walking distance of the player (metres) follow paths around cliffs and rocks. Further out they head straight for the player.")]
        [Min(5)] public float flowFieldRadius = 60f;
        [Tooltip("Seconds between path updates as the player moves.")]
        [Min(0.02f)] public float flowFieldRefresh = 0.25f;
        [Tooltip("Closer than this (metres), enemies go straight at the player instead of following the path grid.")]
        [Min(0)] public float flowDirectRange = 3f;

        [Tooltip("A winding-up attack still lands if the player is within this much extra distance (metres) when it strikes: the lunge.")]
        [Min(0)] public float attackLunge = 0.5f;

        [Header("Allies (spore cap level 3)")]
        [Tooltip("A charmed creature looks this far (metres) for a hostile one to bite.")]
        [Min(0)] public float allySeekRange = 10f;
        [Tooltip("Seconds between its looks for a new target.")]
        [Min(0.05f)] public float allyRetarget = 0.5f;
        [Tooltip("Seconds between its bites.")]
        [Min(0.05f)] public float allyBiteInterval = 0.6f;
        [Tooltip("With nothing to bite it trots after the player, stopping this far away (metres).")]
        [Min(0)] public float allyFollowDistance = 1.5f;

        [Header("Mutation reactions (look)")]
        [Tooltip("A stunned creature buzzes in place by this share of its radius.")]
        [Min(0)] public float stunJitter = 0.08f;
        [Tooltip("Creatures further from the camera than this aren't drawn, metres (big ones are seen from further). 0: all of them always are, which costs a lot.")]
        [Min(0)] public float drawDistance = 190f;
        [Tooltip("How far off the screen one is still drawn, for the shadow it throws onto it, metres.")]
        [Min(0)] public float shadowMargin = 5f;
        [Tooltip("A thrown creature tumbles this many degrees a second.")]
        public float thrownSpin = 720f;

        [Header("Knocking the player")]
        [Tooltip("How hard a bite shoves the player away, m/s. Stone Plates level 2 makes the player immune.")]
        [Min(0)] public float biteKnockback = 2.5f;
        [Tooltip("How hard a blast or slam throws the player, m/s, and how high.")]
        [Min(0)] public float blastKnockback = 9f;
        [Min(0)] public float blastKnockbackLift = 4f;
    }
}
