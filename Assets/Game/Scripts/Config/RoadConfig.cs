using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public enum RoadKind { Bell, Convoy, Caps, Twins, Puffer, Pump, Choir, Worm, Belt, Mirrors, Plume, Rescue, Caravans, Beam, Song, Escort, Horns }

    /// <summary>One thing to meet on a road between districts.</summary>
    [Serializable]
    public class RoadDef
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        public RoadKind kind;
        [Tooltip("Where, in the map's metres (x and z). Height comes from the ground.")]
        public Vector2 at;
        [Tooltip("Which way it faces, degrees.")]
        public float yaw;
        [Tooltip("Convoy: the way they march. Caps: a landing place, then every cap, then the other landing place.")]
        public List<Vector2> path = new();
        [Tooltip("Shown the first time it's near, in a few words.")]
        public string hint;
        public string doneTitle, doneLine;
        [Tooltip("Rescue: what the list beside the map says about it.")]
        public string lead;
        [Tooltip("For the ones that can end another way. The line alone is for one that leads up to a boss who's already dead.")]
        public string otherTitle, otherLine;
        [Tooltip("Rescue: who's going round it and how many, and what whoever it is has climbed on, how high that is and how wide, metres. Empty and 0: the usual.")]
        public EnemyFamilyConfig family;
        [Min(0)] public int howMany;
        public PrefabModel perch;
        [Min(0)] public float perchHeight, perchRadius;
        [Tooltip("The caravans' three ways, and the pollen beetle's one.")]
        public List<RoadRoute> routes = new();
        [Tooltip("The lamp and its mirrors, the singers, or the horns.")]
        public List<RoadSpot> spots = new();
        [Tooltip("It isn't there until this one's done, by its ID. Empty: always there.")]
        public string needs;
        [Tooltip("What it pays, if that isn't the usual.")]
        [Min(0)] public int xp;
    }

    /// <summary>The Basin's roads: what's on them and every number in it.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Roads")]
    public partial class RoadConfig : ScriptableObject
    {
        public List<RoadDef> sights = new();
        [Tooltip("Within this far of the player a sight is awake, metres. Left alone this long, it goes back to how it was.")]
        [Min(1)] public float wakeRange = 55f, resetSeconds = 12f;
        [Tooltip("How near the hint shows, metres.")]
        [Min(1)] public float hintRange = 17f;
        [Tooltip("Pays the first time only.")]
        [Min(0)] public int xp = 25;

        [Header("Somebody up a mushroom")]
        [Tooltip("What's going round it, how many, how far out and how fast, metres a second.")]
        public EnemyFamilyConfig rescuers;
        [Range(1, 12)] public int rescueCount = 6;
        [Min(1f)] public float rescueRing = 3.4f, rescuePace = 1.1f;
        [Tooltip("How near somebody gets before they'd sooner have them, metres.")]
        [Min(1f)] public float rescueNotices = 11f;
        public PrefabModel perch;
        [Tooltip("How high whoever it is sits, and how wide it is, metres.")]
        [Min(0)] public float perchHeight = 1.5f, perchRadius = 2.4f;
        [Tooltip("Torn off on the way, at each place on the path: what it's tied to, and what blows about.")]
        public PrefabModel scarfPole, scarf;
        [Min(0)] public float scarfHigh = 1.62f;

        [Header("The fallen bell")]
        public PrefabModel bell;
        [Min(0.1f)] public float bellRadius = 1.5f;
        [Tooltip("Struck, everything this near stands stunned this long. It can ring again after so many seconds.")]
        [Min(0)] public float bellReach = 24f, bellStuns = 2.8f, bellRests = 6f;
        public EnemyFamilyConfig bellGuards;
        [Min(0)] public int bellGuardCount = 4;
        [Tooltip("Creatures caught by one ring for it to count.")]
        [Min(1)] public int bellCatch = 3;

        [Header("The bomb convoy")]
        public EnemyFamilyConfig marchers;
        [Min(1)] public int marcherCount = 11;
        [Min(0.1f)] public float marchGap = 1.9f, marchPace = 2.1f;
        [Tooltip("How far to each side of the way they keep, so they pass each other at the ends.")]
        [Min(0)] public float marchSide = 1f;
        [Tooltip("One going off: seconds after it dies, how wide, and what it does to creatures and to the player.")]
        [Min(0)] public float marchFuse = 0.12f, marchBlast = 3.1f, marchDamage = 60f, marchHurts = 18f;
        [Tooltip("This near, they break ranks and come for you.")]
        [Min(0)] public float marchNotices = 7f;
        [Tooltip("How many in one go for it to count, and the seconds they've got.")]
        [Min(1)] public int marchTogether = 7;
        [Min(0.1f)] public float marchWithin = 3f;
        public PrefabModel pod;
        [Tooltip("What a pod hangs from: stands at the roadside (x = 0) and reaches over it.")]
        public PrefabModel podStalk;
        [Min(0)] public float podStalkReach = 3.4f;
        [Tooltip("Pods hang this high over the way. Shot, they drop and burst.")]
        [Min(0)] public float podHeight = 5.2f, podRadius = 0.75f, podFall = 0.4f, podBlast = 4.2f, podGrows = 25f;
        [Range(0, 6)] public int pods = 3;

        [Header("The sorting belt")]
        public PrefabModel belt;
        public PrefabModel beltStamp, beltLatch, beltBasket, beltSlat;
        public List<PrefabModel> beltEggs = new();
        [Tooltip("How long and high it is, how fast it goes and how far apart the eggs are, metres.")]
        [Min(0.1f)] public float beltLength = 8f, beltHeight = 1.05f, beltPace = 0.8f, beltGap = 1.36f;
        [Tooltip("Seconds from one stamp to the next, and the share of that it's up for (from, to).")]
        [Min(0.2f)] public float stampSeconds = 1.7f;
        public Vector2 stampUp = new(0.38f, 0.93f);
        [Tooltip("How high it lifts, metres.")]
        [Min(0)] public float stampLift = 1.35f;
        [Tooltip("The latch, behind the stamp: across, up and towards the road from the middle of the belt. Hit within Radius of it while the stamp's up.")]
        public Vector3 latchAt = new(0f, 2.55f, -0.2f);
        [Min(0.05f)] public float latchRadius = 0.5f;
        [Tooltip("How many eggs it costs her, and where they roll to (across, and towards the road).")]
        [Min(0)] public int beltTakes = 3;
        public Vector2 basketAt = new(1.9f, 2.3f);
        [Min(0.5f)] public float basketReach = 2.2f;
        public string basketPrompt, basketTitle, basketLine;
        public SoundSet stampLands, stampClangs, latchGoes, eggLands;

        [Header("The mirrors")]
        [Tooltip("One of these, and a reflection of it for every mirror. Only the real one has a shadow.")]
        public EnemyFamilyConfig vain;
        [Min(0.1f)] public float vainScale = 2.2f, vainHealth = 140f;
        [Tooltip("The circle they keep to: how wide, how high, and degrees a second.")]
        [Min(0)] public float vainRing = 8.5f, vainHigh = 4.6f, vainTurns = 55f;
        [Tooltip("Seconds going round before they all come at you, the warning, the dive, and getting back up.")]
        public Vector2 vainCircles = new(2.4f, 4f);
        [Min(0.1f)] public float vainRears = 0.85f, vainDives = 0.7f, vainClimbs = 0.9f;
        [Tooltip("Share of the warning they still follow you for.")]
        [Range(0, 1)] public float vainFollows = 0.7f;
        [Min(0)] public float vainHurts = 16f, vainReach = 1.5f;
        [Tooltip("Nobody further than this from the middle is worth diving at, metres.")]
        [Min(1)] public float vainMinds = 26f;
        public PrefabModel mirrorFrame, mirrorGlass;
        [Tooltip("Where they stand from the middle (across, and along the road). Each turns to face it.")]
        public List<Vector2> mirrors = new();
        [Min(0.1f)] public float mirrorHigh = 1.75f, mirrorRadius = 1.25f;
        [Min(1)] public int mirrorHits = 4;
        public SoundSet vainCalls, vainSwoops, mirrorTinks, mirrorBreaks;

        [Header("The plume")]
        public PrefabModel plumeGrate;
        public PrefabModel plumeSlat, plumeLever, plumeHandle;
        [Tooltip("The two grates are the sight's path. How near the middle of one throws you, and how high over.")]
        [Min(0.1f)] public float plumeRadius = 1.7f, plumeRise = 9f;
        [Tooltip("How far past the other grate you come down.")]
        [Min(0)] public float plumePast = 4.5f;
        [Tooltip("The spores between them: how far to each side, how high, how far short of the grates they stop, and what a breath of them does, how often.")]
        [Min(0)] public float sporeWide = 16f, sporeTall = 3.4f, sporeShort = 5f, sporeHurts = 3f;
        [Min(0.1f)] public float sporeEvery = 0.5f;
        [Tooltip("Where the lever is, from the first grate: across, and back from it.")]
        public Vector2 leverAt = new(3.2f, 1.5f);
        [Min(0.5f)] public float leverReach = 2.4f;
        public string plumeShut, plumeOpen;
        public Color sporeColor = new(0.45f, 1f, 0.75f, 0.34f);
        public SoundSet plumeBlows, plumeCloses, sporeCough;

        [Header("Spring caps")]
        public PrefabModel cap;
        [Min(0.1f)] public float capRadius = 1.9f, capHeight = 1.05f;
        [Tooltip("How far over the higher end of a hop you go, metres.")]
        [Min(0.5f)] public float capRise = 8.5f;
        [Tooltip("Creatures that step on one go this fast, any way at all, and land this hard.")]
        [Min(0)] public float capThrows = 15f, capThrowDamage = 14f;

        [Header("The two caches")]
        public EnemyFamilyConfig twins;
        [Min(1)] public float twinScale = 2.6f, twinHealth = 420f;
        [Tooltip("How far apart they stand.")]
        [Min(2)] public float twinGap = 17f;
        [Range(0, 1)] public float twinShut = 0.08f;
        [Tooltip("Seconds to work one up, how much quicker each time, and the shortest.")]
        [Min(0)] public float twinWindup = 0.85f, twinQuicker = 0.84f, twinShortest = 0.28f;
        [Min(1)] public float twinSpitSpeed = 15f;
        [Min(0)] public float twinSpitRadius = 0.75f, twinSpitHurts = 22f;
        [Tooltip("Spits one of them can take.")]
        [Min(1)] public int twinTakes = 4;
        public Color twinSpit = new(0.75f, 0.95f, 0.35f);

        [Header("The puffer")]
        public EnemyFamilyConfig puffer;
        [Min(1)] public float pufferScale = 3.3f, pufferHealth = 460f;
        [Min(0)] public float pufferSees = 25f, pufferBreath = 1.5f, pufferFlat = 2.6f;
        [Min(1)] public int pufferRings = 3, pufferSpines = 22;
        [Min(0)] public float pufferRingGap = 0.28f, pufferSpineSpeed = 11f, pufferSpineHurts = 11f;
        [Tooltip("What gets through while it's round, and while it's flat.")]
        [Min(0)] public float pufferRound = 0.15f, pufferSoft = 2f;
        public Color pufferSpine = new(1f, 0.72f, 0.25f);
        [Tooltip("Something to stand behind, and where (metres from it).")]
        public PrefabModel wheel;
        public List<Vector2> wheels = new();
        [Min(0)] public float wheelHeight = 2.3f;

        [Header("The worm")]
        public EnemyFamilyConfig worm;
        [Min(1)] public float wormScale = 3f, wormHealth = 260f;
        [Tooltip("How far his sand goes, along the road and across it.")]
        public Vector2 wormSand = new(26f, 9f);
        [Tooltip("Faster than a walk and slower than a sprint.")]
        [Min(0)] public float wormSpeed = 7.6f, wormFar = 1.8f;
        [Tooltip("Share of the wind-up he keeps after you for. Then he's coming up there, whatever's there.")]
        [Range(0, 1)] public float wormFollows = 0.25f;
        [Min(0)] public float wormWindup = 0.7f, wormRadius = 2.6f, wormHurts = 18f, wormUp = 1.5f, wormRests = 1.6f;
        [Tooltip("Slabs to stand on, from the middle (across, along), and how big each is. He can't feel you on one.")]
        public List<Vector2> slabs = new();
        [Min(0.5f)] public float slabSize = 3f;
        public PrefabModel slab, cart, cartBroken, wormMound, wormHole;
        [Tooltip("Where the cart's buried (across, along), and how near it he has to come up.")]
        public Vector2 cartAt = new(4.5f, 3f);
        [Min(0.5f)] public float cartReach = 3.4f;

        [Header("The choir")]
        public EnemyFamilyConfig singers;
        [Min(1)] public float singerScale = 2.3f, singerHealth = 130f;
        [Tooltip("Seconds a beat. Each lane's part: x for a croak, . for a rest, a letter a beat, all the same length.")]
        [Min(0.1f)] public float beatSeconds = 0.62f;
        public List<string> parts = new();
        [Tooltip("How far each lane's note is raised.")]
        public List<float> pitches = new();
        [Tooltip("Metres from one lane to the next, how wide a lane is, and how far it reaches from side to side.")]
        [Min(1)] public float laneGap = 7.5f, laneWide = 4f, laneAcross = 17f;
        [Tooltip("A croak hurts this much and throws you back, unless you're this far off the ground.")]
        [Min(0)] public float croakHurts = 9f, croakClears = 0.55f;

        [Header("The pump")]
        public EnemyFamilyConfig plug;
        [Min(1)] public float plugScale = 3.2f, plugHealth = 520f;
        [Tooltip("What gets through: his shield, his back, and all over once the shield's gone.")]
        [Min(0)] public float plugShield = 0.05f, plugBack = 1.8f, plugBare = 1.25f, plugDazed = 1.8f;
        [Tooltip("Blasts go round the shield.")]
        [Min(0)] public float plugBlasts = 0.9f;
        [Tooltip("How far to either side the shield covers, degrees, and how fast he keeps it on you, degrees a second.")]
        [Range(10, 170)] public float plugCovers = 68f;
        [Min(0)] public float plugTurns = 62f;
        [Min(0)] public float plugSees = 17f, plugLeaves = 34f, plugWalks = 2.6f;
        [Tooltip("Bash: how near, the wind-up, how far ahead it lands, how wide, and what it does.")]
        [Min(0)] public float bashReach = 4.6f, bashWindup = 0.6f, bashAhead = 2.6f, bashRadius = 2.7f, bashDamage = 16f, bashRests = 1.1f;
        [Tooltip("Ram: from how far, the wind-up, how fast, how far and how wide, what it does, and how long he's dazed for if he hits something.")]
        [Min(0)] public float ramFrom = 7.5f, ramWindup = 0.95f, ramSpeed = 17f, ramLength = 24f, ramWidth = 3.2f, ramDamage = 22f, ramDazed = 3.4f, ramRests = 3.5f;
        [Tooltip("Parts of Pip's that can take hold of the shield, and how near.")]
        public List<MutationConfig> plugPullers = new();
        [Min(0)] public float pullReach = 9f;
        public string pullPrompt = "Pull his shield off", fillPrompt = "Fill your flask";
        [Tooltip("More than the other sights pay.")]
        [Min(0)] public int plugXp = 60;
        public PrefabModel pumpBody, pumpValve, pumpShield;
        [Tooltip("From where he stands to the pump (side and ahead of him, metres), and where its valve and spout are on it.")]
        public Vector2 pumpAt = new(0f, -5.5f);
        public Vector3 valveAt, spoutAt;
        public Color water = new(0.35f, 0.85f, 0.95f);
        [Min(0.5f)] public float fillReach = 3.4f;

        [Header("Sounds")]
        public SoundSet ring;
        public SoundSet done, podDrop, bounce, spit, spitHit, inhale, volley, sigh, march;
        public SoundSet clang, bash, ram, crash, pull, gush, croak, applause, wormRumble, wormErupt;
    }
}
