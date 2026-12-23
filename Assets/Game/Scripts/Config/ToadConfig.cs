using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The Mother Toad: the Basin's warden. Where she sleeps, how she fights, what she guards and what killing her pays.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Mother Toad")]
    public class ToadConfig : ScriptableObject
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id = "mother_toad";
        public string displayName = "The Mother Toad";
        [Tooltip("Under her name when she wakes.")]
        public string line;
        [Tooltip("Empty in the map she sleeps at: the middle of her arena.")]
        public string marker = "The Crown";
        public EnemyFamilyConfig family;
        [Tooltip("Her family's rig in her own colours. Empty: she looks like a big one of them.")]
        public CreatureRig rig;
        [Tooltip("Times her family's size.")]
        [Min(1)] public float scale = 5.5f;
        [Min(1)] public float health = 2600f;
        [Tooltip("Share of damage that gets through her hide, and through her throat while it hangs open.")]
        [Min(0)] public float hide = 0.7f, open = 2f;

        [Tooltip("Share of a blast that gets through at all (Bomb Sacs, dodge mines). They're made for crowds.")]
        [Range(0, 1)] public float blasts = 0.3f;

        [Header("When she fights")]
        [Tooltip("Wakes when the player is this close, or when she's hurt, metres.")]
        [Min(0)] public float wakeRange = 17f;
        [Min(0)] public float wakeSeconds = 2.2f;
        [Tooltip("How far from the middle she'll go, metres.")]
        [Min(1)] public float roam = 26f;
        [Tooltip("The player this far from the middle for Forget Seconds: she goes back to sleep, whole again.")]
        [Min(1)] public float leaveRange = 62f;
        [Min(0)] public float forgetSeconds = 4f;
        [Tooltip("Seconds she watches between moves, in the first and the second half of her health.")]
        public Vector2 pause = new(1.25f, 0.7f);
        [Tooltip("Degrees a second.")]
        [Min(1)] public float turnSpeed = 130f;
        [Min(0)] public float bumpDamage = 10f, bumpEvery = 1f;

        [Header("Tongue lash")]
        [Tooltip("From her middle, metres.")]
        [Min(1)] public float lashRange = 19f;
        [Min(0.1f)] public float lashWidth = 1.7f;
        [Min(0.1f)] public float lashWindup = 1.05f;
        [Tooltip("Share of the wind-up she still follows the player for.")]
        [Range(0, 1)] public float lashFollows = 0.62f;
        [Min(0)] public float lashDamage = 28f;
        [Tooltip("Seconds the tongue stays stuck in the ground. Her throat is open the whole time.")]
        [Min(0)] public float stuckSeconds = 2.2f;

        [Header("Tongue sweep (second half)")]
        [Min(1)] public float sweepRange = 15f;
        [Tooltip("Degrees.")]
        [Range(10, 360)] public float sweepArc = 230f;
        [Min(0.1f)] public float sweepWindup = 1f, sweepSeconds = 0.85f;
        [Tooltip("Feet higher than this are over it, metres.")]
        [Min(0)] public float sweepHeight = 0.75f;
        [Min(0)] public float sweepDamage = 20f;

        [Header("Leap")]
        [Min(0.1f)] public float crouchSeconds = 0.7f;
        [Min(0.1f)] public float airSeconds = 0.95f;
        [Min(0)] public float leapHeight = 8f;
        [Min(0.5f)] public float landRadius = 6.5f;
        [Min(0)] public float landDamage = 32f;
        [Tooltip("Seconds between landing and the next thing.")]
        [Min(0)] public float landSeconds = 0.75f;
        [Tooltip("In the second half she leaps this many times in a row, and the last one knocks the wind out of her.")]
        [Min(1)] public int leaps = 3;
        [Tooltip("Share of the crouch and flight each leap in a row takes.")]
        [Range(0.2f, 1)] public float hurried = 0.72f;
        [Min(0)] public float windedSeconds = 3.2f;

        [Header("Her eggs")]
        [Min(0)] public int eggs = 8;
        [Tooltip("How far out they lie, metres.")]
        [Min(1)] public float eggRing = 24f;
        [Min(0.1f)] public float croakSeconds = 1.5f;
        [Tooltip("Seconds between croaks.")]
        [Min(0)] public float croakEvery = 17f;
        [Tooltip("Eggs that hatch at once, and the most of her brood alive before she stops calling.")]
        [Min(1)] public int hatches = 2;
        [Min(1)] public int mostBrood = 5;

        [Header("The bells")]
        [Min(0)] public int bells = 3;
        [Min(1)] public float bellRing = 21f;
        [Min(0)] public float bellHeight = 2.55f;
        [Tooltip("Shots this close to its middle ring it, metres.")]
        [Min(0.1f)] public float bellRadius = 0.95f;
        [Min(0)] public float bellCooldown = 16f;
        [Tooltip("Seconds the noise stuns her, if it catches her getting ready for something.")]
        [Min(0)] public float bellStun = 3f;

        [Header("High water: once the pump's running, a wheel at the way in fills her arena")]
        [Tooltip("How deep, how far out the kerb is, and how long it takes to fill.")]
        [Min(0)] public float waterDepth = 0.34f, poolRadius = 45f, fillSeconds = 5f;
        [Tooltip("How fast anybody goes in it, as a share.")]
        [Range(0.3f, 1)] public float wade = 0.86f;
        [Tooltip("Share of her crouch she still follows the player for, now her shadow shows on the water. It's 0.8 when it's dry.")]
        [Range(0, 1)] public float floodFollows = 0.45f;
        [Tooltip("Every landing sends a wave out: how fast, how far, how high feet have to be to miss it, and what it does.")]
        [Min(0)] public float waveSpeed = 12f, waveReach = 27f, waveHeight = 0.7f, waveDamage = 12f;
        [Tooltip("Rafts to stand on or behind. Her tongue sticks fast in one, and she breaks it getting loose.")]
        [Min(0)] public int rafts = 3;
        [Min(1)] public float raftRing = 13.5f;
        [Min(0.1f)] public float raftRadius = 1.9f, raftHeight = 0.95f;
        [Min(0)] public float raftStuck = 3.6f, raftBack = 14f;
        public PrefabModel raft, kerb, sluice, sluiceWheel;
        [Tooltip("Where the wheel stands, from the middle of the arena (x and z), and the way it faces.")]
        public Vector2 sluiceAt = new(9f, 57f);
        public float sluiceYaw;
        [Tooltip("The hub of the wheel on it.")]
        public Vector3 wheelAt = new(0f, 1.35f, 0.45f);
        [Min(0.5f)] public float sluiceReach = 2.6f;
        public Material water;
        [Tooltip("The foam round things standing in it, metres of depth. Any more than a fifth of the water's depth and the whole pool froths at once, being the same depth all over.")]
        [Min(0.01f)] public float foam = 0.065f;
        public string sluiceDry, sluiceIn, sluiceOut, sluiceBusy, floodTitle, floodLine, drainTitle, drainLine;
        public SoundSet gush, wash, raftBreaks;

        [Header("What it pays (once)")]
        [Min(0)] public int research = 50;
        [Tooltip("Banner when she's dead.")]
        public string deadTitle;
        public string deadLine;

        [Header("How she looks (in her model's own units, facing +Z)")]
        public PrefabModel crown;
        public PrefabModel warts;
        public Vector3 throatAt = new(0f, 0.34f, 0.42f);
        [Tooltip("Throat width when calm and when full.")]
        public Vector2 throatSize = new(0.42f, 0.86f);
        public Color throat = new(1f, 0.72f, 0.6f), throatOpen = new(1f, 0.45f, 0.1f);
        public Vector3 mouthAt = new(0f, 0.5f, 0.52f);
        public Color tongue = new(1f, 0.35f, 0.42f);
        [Min(0)] public float tongueWidth = 0.62f;
        [Tooltip("One for each egg, in order.")]
        public List<PrefabModel> eggModels = new();
        public PrefabModel nest, bell, bellPost;
        public Color shell = new(0.75f, 0.95f, 0.85f);
        [Tooltip("Seconds she swells up for before she bursts, and how big.")]
        [Min(0)] public float burstSeconds = 1.9f;
        [Min(1)] public float burstSwell = 1.5f;

        [Header("Sounds")]
        public SoundSet roar;
        public SoundSet croak, swell, lash, leap, land, sweep, bellSound, crack, burst;
    }
}
