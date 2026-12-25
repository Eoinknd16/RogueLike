using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>A place a graft can be fitted: on Pip, or on the scavenger's body. Holds one graft.</summary>
    [Serializable]
    public class GraftMount
    {
        [Tooltip("Stable save ID, e.g. mouth. Never change it once saves exist.")]
        public string id;
        public string displayName;
        [Tooltip("On: the scavenger's body, paid in stability. Off: Pip, paid in biomass.")]
        public bool body;
    }

    /// <summary>Somewhere flat on top of a rock: a ring hangs off its edge, and there's a chest on it.</summary>
    [Serializable]
    public class LedgeDef
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        [Tooltip("The middle of it, in the map's metres (x and z), and which edge the ring hangs over, degrees. Height and the edge's place are worked out.")]
        public Vector2 at;
        public float yaw;
        public string title, line;
    }

    /// <summary>The Mother Toad's prize: Pip's tongue takes hold of a ring and pulls them both up to it.</summary>
    [Serializable]
    public class GrappleConfig
    {
        [Tooltip("The keepsake it comes as (its ID in Levels).")]
        public string keepsake = "brood_reel";
        public string title, line;
        public List<LedgeDef> ledges = new();
        [Tooltip("How far a ring can be, and how far off the middle of the screen, degrees.")]
        [Min(1)] public float reach = 36f, aim = 20f;
        [Tooltip("Seconds for the tongue to get there, how fast it pulls, and how near is there.")]
        [Min(0)] public float shootSeconds = 0.16f, speed = 24f, letGo = 1.7f, mostSeconds = 2.6f;
        [Tooltip("Let go: how fast on, and how fast up.")]
        [Min(0)] public float carry = 8.5f, hop = 11f;
        [Min(0.01f)] public float tongueWidth = 0.16f;
        public PrefabModel post, chest, chestOpen;
        [Tooltip("How far back from the edge the post stands, and where its ring is from its foot.")]
        [Min(0)] public float postBack = 0.7f;
        public Vector3 ringAt = new(0f, 3.1f, 1.9f);
        [Min(0.5f)] public float chestReach = 2.4f;
        [Min(0)] public int xp = 40, research = 10;
        public SoundSet shoot, latch, opened;
    }

    /// <summary>A second way through a vault room, once its puzzle's solved: a ladder in the room and a hatch in a district.</summary>
    [Serializable]
    public class Shortcut
    {
        [Tooltip("The room, by its door's marker, e.g. Way_1.")]
        public string room;
        [Tooltip("Where the hatch is: a marker in the map, and metres from it (x and z).")]
        public string marker;
        public Vector2 offset;
        [Tooltip("What the ladder and the hatch say.")]
        public string upText, downText;
    }

    /// <summary>The page that ends a chapter, and what points to it and on from it.</summary>
    [Serializable]
    public class ChapterEnd
    {
        [Tooltip("Stable save ID. Empty: no ending.")]
        public string id;
        public string kicker, title;
        [TextArea] public string line, next;
        [Tooltip("At the lit socket.")]
        public string prompt;
        [Min(0.5f)] public float reach = 2.4f;
        public SoundSet touched;
        [Tooltip("The lead to it once the warden's dead, and the one that takes its place when it's been read.")]
        public string leadTitle, leadLine, nextTitle, nextLine, nextMarker;
    }

    /// <summary>One of the big ones, as the way ahead tells it.</summary>
    [Serializable]
    public class BossGoal
    {
        [Tooltip("Its ID: the warden's, the Brassback's or the Pack Thief's.")]
        public string id;
        [Tooltip("Under its name on the screen: where it is and what it's worth.")]
        public string line;
        [Tooltip("On the map, before they've been there and after, and once it's dead.")]
        public string unmetTitle, unmetLine, metLine, deadLine;
    }

    /// <summary>What to do next. There's always a line of it on the screen.</summary>
    [Serializable]
    public class GoalConfig
    {
        [Tooltip("Whoever explains the first parts (an ID in People).")]
        public string firstTalkTo = "mara";
        public string talkTitle, talkLine;
        public string huntTitle, huntLine;
        public string huskTitle = "Get your body back", huskLine = "Pip's walking about in it with all your parts. Beat him";
        public string fitTitle, fitLine, fitLabel;
        [Tooltip("{0} is which it is, {1} how many there are, {2} its name.")]
        public string bossTitle = "Boss {0} of {1}: {2}";
        [Tooltip("In the order they're best met.")]
        public List<BossGoal> bosses = new();
    }

    /// <summary>What the camp shows for what you've done. Places are metres from its marker (x and z), and the way each faces in degrees.</summary>
    [Serializable]
    public class CampConfig
    {
        public string marker = "Trailhead";
        [Tooltip("Every gun you've found hangs on it, but for the one in use.")]
        public PrefabModel rack;
        public Vector2 rackAt;
        public float rackYaw;
        [Min(0.1f)] public float rackGunScale = 1.15f;
        [Tooltip("For the Mother Toad's crown.")]
        public PrefabModel post;
        public Vector2 postAt;
        [Min(0.1f)] public float crownScale = 0.85f;
        [Tooltip("For her eggs, if they're brought home: they hatch.")]
        public PrefabModel pen;
        public Vector2 penAt;
        public float penYaw;
        [Min(0.5f)] public float penRadius = 2.5f;
        [Min(0.1f)] public float toadletScale = 0.62f;
        [Tooltip("Seconds between one's hops, and how near you get before they'd rather be over there.")]
        public Vector2 toadletRests = new(0.8f, 3.2f);
        [Min(0)] public float toadletShy = 2.6f;
        [Tooltip("And how near once you've got a gun.")]
        [Min(0)] public float toadletAfraid = 9f;
        public SoundSet toadletCroak;
        [Tooltip("The Brassback's, mended.")]
        public Vector2 bathAt;
        public float bathYaw;
        [Min(0.1f)] public float bathScale = 1.45f;
        public Color bathWater = new(0.35f, 0.85f, 0.9f);
        public SoundSet splash;
        [Tooltip("What was in the Pack Thief's pack.")]
        public Vector2 packAt;
        [Tooltip("Near enough to one of her eggs to pick them up, or to get in the bath.")]
        [Min(0.5f)] public float reach = 2.8f;
    }

    /// <summary>One of the metals and leathers every gun's made of, by its material's name, and its colour on a frame.</summary>
    [Serializable]
    public struct FramePaint
    {
        public string material;
        public Color color;
    }

    /// <summary>Something bolted to a frame.</summary>
    [Serializable]
    public struct FramePiece
    {
        public PrefabModel model;
        [Tooltip("From the middle of the barrel, metres: X out to the side, Y up, Z towards the muzzle.")]
        public Vector3 at;
        [Tooltip("The same again on the other side.")]
        public bool bothSides;
    }

    /// <summary>A gun frame: which mounts Pip has and how much he can carry.</summary>
    [Serializable]
    public class GunFrame
    {
        [Tooltip("Stable save ID, e.g. scrapframe. Never change it once saves exist.")]
        public string id;
        public string displayName;
        [TextArea] public string summary;
        [Min(0)] public int biomass;
        [Tooltip("Mount ids this frame has. Body mounts are always there.")]
        public List<string> mounts = new();
        [Tooltip("Total research over every species that unlocks it. -1: it can only be won.")]
        [Min(-1)] public int unlockResearch;
        [Tooltip("Who has it and where, for one that has to be won. Said at the table.")]
        [TextArea] public string wonFrom;
        [Tooltip("What it does besides carrying parts.")]
        public FrameRule rule;
        [Tooltip("In words, for the table.")]
        public string ruleText;
        [Tooltip("Lucky seed: its damage multiplier. Quick draw: the fire rate multiplier. Snap: the bite's damage.")]
        [Min(0)] public float ruleAmount = 1f;
        [Tooltip("Lucky seed: one shot in this many.")]
        [Min(1)] public int ruleEvery = 8;
        [Tooltip("Quick draw: how long it lasts. Snap: how long between bites.")]
        [Min(0)] public float ruleSeconds = 2f;
        [Tooltip("Snap: how close to Pip's mouth, metres, and seconds stunned.")]
        [Min(0)] public float ruleReach = 2.4f;
        [Min(0)] public float ruleStun = 1.3f;
        [Tooltip("What it's painted, on any gun. Empty: as it was made.")]
        public List<FramePaint> paint = new();
        public List<FramePiece> pieces = new();
    }

    /// <summary>A gun Pip can be put in: how it looks and fires, and where it's found.</summary>
    [Serializable]
    public class GunPattern
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        public string displayName;
        [TextArea] public string summary;
        public GunConfig gun;
        [Tooltip("Empty in the map it lies at. Empty: it isn't found anywhere (the first gun is always owned).")]
        public string marker;
        public Vector3 offset;
        [Tooltip("Which way it lies on its crate, degrees.")]
        public float showYaw;
        [Tooltip("Shown at the table while it's still out there.")]
        public string hint;
    }

    /// <summary>Somewhere worth finding: a marker in the map, and how close counts.</summary>
    [Serializable]
    public struct Place
    {
        [Tooltip("The map's marker, which is also its name on screen. Saved, so never change it once saves exist.")]
        public string marker;
        [Min(1)] public float radius;
        [Tooltip("The line under its name when it's found.")]
        public string line;
    }

    /// <summary>A den that's always in the same place, so a new player can find a species.</summary>
    [Serializable]
    public struct StarterDen
    {
        [Tooltip("Empty in the map that places it. Falls back to Position when the map has none.")]
        public string marker;
        public EnemyFamilyConfig family;
        public Vector3 position;
        [Min(1)] public float radius;
        [Min(1)] public int residents;
    }

    /// <summary>A character the player can choose. They all play the same for now; only the model differs.</summary>
    [Serializable]
    public class HeroDef
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        public string displayName;
        public PrefabModel model;
    }

    /// <summary>What Pip minds, and what he looks at, while he's carried about. Looks and a whimper only: it never touches how he shoots.</summary>
    [Serializable]
    public class PipFeelings
    {
        [Tooltip("With anything awake this near he's got other things to think about, metres.")]
        [Min(0)] public float calmFrom = 20f;
        [Tooltip("How near an operating table has to be, metres, and how frightened he gets right beside it, 0 to 1.")]
        [Min(0)] public float tableWithin = 7f;
        [Range(0f, 1f)] public float tableDread = 0.75f;
        [Tooltip("Whose hands he watches, by their ID in People, from how near, and how much he minds.")]
        public string surgeon = "mara";
        [Min(0)] public float surgeonWithin = 6f;
        [Range(0f, 1f)] public float surgeonDread = 0.5f;
        [Tooltip("From how near he'll look at a flower nobody's wearing any more, and at the pen, metres.")]
        [Min(0)] public float flowerWithin = 7f, penWithin = 9f;
        [Tooltip("Seconds between looking up at whoever's carrying him, when they're standing about, and for how long.")]
        public Vector2 looksUpEvery = new(7f, 15f);
        [Min(0)] public float looksUpFor = 1.7f;
        [Tooltip("How frightened he has to be to say so, and how often he does, seconds.")]
        [Range(0f, 1f)] public float whimpersAt = 0.35f;
        public Vector2 whimperEvery = new(9f, 18f);
        public SoundSet whimper = new();
    }

    /// <summary>The start of the campaign: a chassis to find, then Pip, then the surgery that joins them.</summary>
    [Serializable]
    public class CampaignOpening
    {
        [Tooltip("Empty in the map the chassis lies near, and where from it, metres.")]
        public string chassisMarker = "Trailhead";
        public Vector3 chassisOffset;
        public Vector3 chassisRotation;
        public float chassisLift = 0.15f;
        public Color chassisGlow = new(1f, 0.75f, 0.4f);
        [Min(0)] public float chassisGlowRange = 5f;
        [Min(0)] public float chassisGlowIntensity = 3f;
        [Tooltip("Empty in the map Pip waits near, and where from it, metres.")]
        public string pipMarker = "Way_1_Back";
        public Vector3 pipOffset;
        [Tooltip("How close the player must be to pick up the chassis or reach Pip, metres.")]
        [Min(0)] public float reach = 2.5f;

        [Header("Pip as a creature")]
        [Tooltip("His model. Without it, the shapes below stand in.")]
        public LoosePipLook pipLook = new();
        [Tooltip("His height in the world and on the table, times the model's own 0.9 metres.")]
        [Min(0.01f)] public float pipLookScale = 1f;
        [Tooltip("Placeholder shapes until there's a model, facing +Z with the feet at zero.")]
        public List<PartDef> pipParts = new();
        [Min(0.01f)] public float pipScale = 1f;
        [Min(0)] public float pipFollowDistance = 2.2f;
        [Min(1)] public float pipCatchUpDistance = 25f;
        [Min(0.1f)] public float pipHopLength = 4f;
        [Min(0)] public float pipHopHeight = 0.5f;
        [Min(0.05f)] public float pipHopSeconds = 0.35f;
        [Min(0)] public float pipRestSeconds = 0.08f;
        [Min(0)] public float pipTurnSharpness = 8f;
        [Range(0, 0.5f)] public float pipSquash = 0.15f;
        [Range(0, 0.5f)] public float pipBreath = 0.03f;
        [Min(0)] public float pipBreathsPerSecond = 0.7f;
    }

    /// <summary>
    /// A door in the map that leads to a room built elsewhere. The map marks it with four empties:
    /// marker + _Front (outside the door), _In (where you arrive), _Door (the way out) and _Back (outside again).
    /// </summary>
    [Serializable]
    public struct Passage
    {
        public string marker;
        public string displayName;
        [Tooltip("The way in is shut. Shows Locked Text instead.")]
        public bool locked;
        public string lockedText;
    }

    [Serializable]
    public struct RangeTarget
    {
        public EnemyFamilyConfig family;
        [Min(0)] public int count;
    }

    /// <summary>
    /// The campaign mode: its own copy of the Basin, its save folder, how research is earned, and the
    /// surgery table with everything it can fit. Survival keeps GameConfig's own map and rules untouched.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Campaign Config")]
    public class CampaignConfig : ScriptableObject
    {
        [Header("Pip's feelings")]
        public PipFeelings feelings = new();
        [Tooltip("Who lives here, what they say, and the fires. Empty: nobody.")]
        public PeopleConfig people;
        [Tooltip("What there is to do before there's a gun: petting, flowers, lost toadlets. Empty: nothing.")]
        public BeforeConfig before;
        [Tooltip("The campaign's copy of the map. Same art as survival; campaign-only layers go on top.")]
        public MapConfig map;
        [Tooltip("Campaign movement: sprint, stamina, dodge. Empty uses survival's player config.")]
        public PlayerConfig player;
        [Tooltip("Campaign camera, with shoulder swap. Empty uses survival's camera.")]
        public CameraConfig camera;
        [Tooltip("Folder under the player's save directory.")]
        public string saveFolder = "campaign";
        [Tooltip("Seconds between autosaves while playing.")]
        public float autosaveSeconds = 60f;
        [Tooltip("Survival waves in the campaign. Off: creatures only live in their dens and roam.")]
        public bool waves;
        [Tooltip("Survival's hunger in the campaign. Off: grafts never make Pip disobey.")]
        public bool survivalHunger;

        [Header("Characters")]
        [Tooltip("Who the player can choose for a new campaign. The first is the default.")]
        public List<HeroDef> heroes = new();

        [Header("Opening")]
        public CampaignOpening opening = new();

        [Header("Levels")]
        [Tooltip("The level curve, attributes and what pays XP. Empty: no levels.")]
        public LevelConfig levels;
        [Tooltip("Places on the map (its markers) that count as found when the player gets this close, metres.")]
        public List<Place> places = new();

        [Header("Dying and resting")]
        [Tooltip("What walks off when the player dies. Empty: dying only sends them back to the last table.")]
        public HuskConfig husk;
        [Tooltip("How far in front of the last table they wake, metres.")]
        [Min(0)] public float wakeDistance = 2.6f;
        [Tooltip("Swigs in the healing flask, the share of full health each gives back, and how long it takes.")]
        [Min(0)] public int flaskSwigs = 2;
        [Range(0, 1)] public float flaskHeals = 0.45f;
        [Min(0.05f)] public float flaskSeconds = 1f;
        [Tooltip("Seconds it takes to go dark on the way through a door, and to be able to see again on the other side.")]
        [Min(0.02f)] public float doorDarkens = 0.18f, doorLightens = 0.4f;
        [Tooltip("Seconds something they've picked up takes to get into the bag.")]
        [Min(0.02f)] public float takeSeconds = 0.34f;
        [Tooltip("Share of walking speed while drinking.")]
        [Range(0.1f, 1)] public float flaskPace = 0.55f;

        [Header("Map screen")]
        [Tooltip("The world from above, north (-Z) at the top and west (+X) on the left. Empty: no map screen.")]
        public Texture2D mapPicture;
        [Tooltip("What the picture covers (x and z, metres).")]
        public Rect mapArea = new(-960f, -720f, 1920f, 1440f);
        [Tooltip("How far round the player the fog clears, metres.")]
        [Min(1)] public float mapReveal = 85f;

        [Header("Wardens")]
        [Tooltip("The Basin's. Empty: none.")]
        public ToadConfig toad;
        [Tooltip("The Basin's other boss, for whoever goes looking. Empty: none.")]
        public BrassbackConfig brassback;
        [Tooltip("The one under the plaza. He only comes if somebody reaches for his bait. Empty: none.")]
        public PackThiefConfig thief;
        [Tooltip("The Salt Flats' warden, and the Hollowroot's. Empty: none.")]
        public KingConfig king;
        public ShepherdConfig shepherd;
        [Tooltip("The prizes with a button of their own. Empty: none.")]
        public ToolConfig tools;
        [Tooltip("What the screen says to do next.")]
        public GoalConfig goals = new();
        public CampConfig camp = new();
        public GrappleConfig grapple = new();
        [Header("Shortcuts through the rooms")]
        public List<Shortcut> shortcuts = new();
        public PrefabModel ladder, hatch;
        [Tooltip("Where the ladder stands in every room, from the middle of it: X across, Z towards the door.")]
        public Vector3 ladderAt = new(7.4f, 0f, 1.5f);
        [Min(0.5f)] public float shortcutReach = 2.2f;
        [Tooltip("Creatures in the dens that have learned one new trick. Empty: none.")]
        public EliteConfig elites;
        [Tooltip("The land outside the Basin. Empty: it's only scenery.")]
        public RegionConfig regions;
        [Tooltip("What there is on the roads between districts. Empty: nothing.")]
        public RoadConfig roads;
        [Tooltip("Day, night and the weather. Empty: the look the player chose, and nothing ever changes.")]
        public SkyConfig sky;
        [Tooltip("How creatures attack here, and how hard they are. Empty: the way they do in Survival.")]
        public ThreatConfig threat;
        [Tooltip("What lights the roads at night. Empty: nothing does.")]
        public LampConfig lamps;
        [Tooltip("Playing with friends. Empty: there's no such thing.")]
        public CoopConfig coop;
        [Tooltip("A trial for each species, and the board of posters at the camp. Empty: neither.")]
        public HuntConfig hunts;
        public ChapterEnd chapter = new();
        [Tooltip("Where the sockets stand: one lights for every warden beaten.")]
        public string socketMarker = "Sun Gate";
        public PrefabModel socket;
        [Min(0)] public int sockets = 5;
        [Tooltip("How far out they stand, metres, the middle of the row (degrees, 0 is +Z) and the row's width (degrees).")]
        [Min(0)] public float socketRing = 9f;
        public float socketYaw;
        public float socketSpread = 110f;
        [Tooltip("What burns in each, in the order they're lit.")]
        public List<Color> socketColors = new();

        [Header("Research (per species)")]
        public int researchPerKill = 1;
        public int researchPerEat = 2;
        [Tooltip("Research from a specimen found in the world. Each pays once.")]
        public int researchPerSpecimen = 10;
        [Tooltip("Once they know this much about a species, ordinary ones teach less: this for a kill, and this for a meal. 0: never.")]
        [Min(0)] public int researchNewUntil;
        [Min(0)] public int researchPerKillAfter, researchPerEatAfter;
        [Tooltip("And past this, ordinary ones teach nothing: it takes the trial, the elder, a poster or a boss. 0: no limit.")]
        [Min(0)] public int researchOrdinaryUntil;
        [Tooltip("Total species research that unlocks rank 1, 2, 3...")]
        public int[] researchForRank = Array.Empty<int>();

        [Header("Surgery")]
        public List<GraftMount> mounts = new();
        public List<GraftConfig> grafts = new();
        [Tooltip("Gun frames. The first is the starting one and is always owned.")]
        public List<GunFrame> frames = new();
        [Tooltip("Guns Pip can be put in. The first is the one he starts in.")]
        public List<GunPattern> patterns = new();
        [Min(0)] public float patternReach = 2.6f;
        [Tooltip("How big a gun looks where it lies, against its size in the hand.")]
        [Min(0.1f)] public float patternShowScale = 1.25f;
        [Tooltip("How big the crate under it is.")]
        [Min(0.1f)] public float patternCrateScale = 1.15f;
        [Tooltip("Room for grafts on the body.")]
        [Min(0)] public int stability = 30;
        [Tooltip("The operating room: its set, light, camera and how rough the work is.")]
        public SurgeryConfig surgery;

        [Header("Surgery table in the world")]
        [Tooltip("Region ID used in saved keys, e.g. basin. Never change it once saves exist.")]
        public string region = "basin";
        [Tooltip("Every empty in the map whose name starts with this gets a table, facing the way the empty does.")]
        public string tableMarker = "Surgery_Table";
        [Tooltip("The height comes from the ground.")]
        public Vector3 tablePosition;
        public float tableYaw;
        public List<PartDef> tableParts = new();
        [Serializable]
        public struct LooseBone { public Vector3 at, rotation; [Min(0.01f)] public float length; }
        [Tooltip("Models standing round every table, from its middle. They come down to the ground, then up by their Y.")]
        public List<PrefabModel> tableProps = new();
        [Tooltip("Old blood on the bench and the ground. Below 0.1 m it lies on the ground, however that slopes.")]
        public List<SurgeryConfig.DriedStain> tableStains = new();
        public List<LooseBone> tableBones = new();
        public Color boneColor = new(0.95f, 0.88f, 0.72f);
        [Tooltip("What found guns lie on, and jars stand on. Its lid is this high at scale 1, metres.")]
        public PrefabModel crate;
        [Min(0.1f)] public float crateHeight = 0.72f;
        public Vector3 lampOffset = new(0f, 2.2f, 0f);
        public Color lampColor = new(1f, 0.75f, 0.4f);
        [Min(0)] public float lampRange = 7f;
        [Min(0)] public float lampIntensity = 3f;
        [Min(0)] public float interactRange = 3f;
        [Tooltip("The HUD points to the nearest table within this distance, metres.")]
        [Min(0)] public float tableMarkerRange = 300f;
        [Tooltip("The table can't be used while an awake creature is this close, metres.")]
        [Min(0)] public float tableDangerRadius = 14f;
        [Tooltip("No den this close to the table, metres.")]
        [Min(0)] public float tableClearRadius = 20f;

        [Header("Dens")]
        [Tooltip("Random dens stay inside this part of the map (x and z, metres). Zero size: the whole map.")]
        public Rect denArea;
        public List<StarterDen> starterDens = new();

        [Header("Doors to rooms")]
        [Tooltip("What's in the rooms. Empty: they're only scenery.")]
        public VaultConfig vaults;
        public List<Passage> passages = new();
        [Min(0)] public float passageReach = 3.5f;

        [Header("Falling out of the map")]
        [Tooltip("This far below the lowest part of the map, the player goes back to where they last stood, metres.")]
        [Min(0)] public float fallMargin = 5f;
        [Tooltip("Markers point along the way there, round the rocks: this many metres ahead at most. If that's within this many degrees of straight there, they point straight there.")]
        [Min(10)] public float guideAhead = 55f;
        [Range(0, 90)] public float guideWithin = 22f;
        [Tooltip("Seconds between remembering where the player stands.")]
        [Min(0.1f)] public float safeSpotSeconds = 1f;

        [Header("Specimen vault")]
        [Tooltip("Saved with the vault's state and its specimens. Never change it once saves exist.")]
        public string vaultId = "specimen_vault";
        [Tooltip("Empty in the map that places the vault. Falls back to Vault Position.")]
        public string vaultMarker = "Specimen_Vault";
        public Vector3 vaultPosition;
        [Tooltip("Inside width, metres. 0: no vault.")]
        [Min(0)] public float vaultSize;
        [Tooltip("Wall height above the highest ground beside it. Above a single jump, below a second one.")]
        [Min(0)] public float vaultWallHeight = 2.3f;
        [Min(0.1f)] public float vaultWallThickness = 0.5f;
        [Min(0.5f)] public float vaultDoorWidth = 1.8f;
        [Tooltip("Shots stop at the edge of a wall's ground cell. A Bomb Sacs shot heading for the cracked wall this close breaks it, metres.")]
        [Min(0)] public float crackReach = 3.5f;
        [Tooltip("What it's built of: a stretch of brick two metres wide, a corner pillar, the archway, a floor tile, and one of the rocks that block the archway.")]
        public PrefabModel vaultWall, vaultPillar, vaultArch, vaultFloor, vaultRock;
        [Tooltip("What shows in the joints between the bricks.")]
        public Color vaultMortar = new(0.45f, 0.27f, 0.2f);
        [Tooltip("The bits that fly when the rocks are blown out.")]
        public Color crackedColor = new(0.8f, 0.6f, 0.45f);
        [Header("Specimen jars")]
        [Tooltip("Width and height, metres.")]
        public Vector2 jarSize = new(0.5f, 0.75f);
        public Color jarMetal = new(0.47f, 0.32f, 0.22f), jarFluid = new(0.55f, 0.95f, 0.6f, 0.42f);
        [Min(0)] public float specimenReach = 1.4f;
        public List<EnemyFamilyConfig> vaultSpecimens = new();

        [Header("Practice range")]
        [Tooltip("Steps, ledges and markers on the range's flat floor. The player starts at the origin facing +Z.")]
        public List<PartDef> rangeParts = new();
        public List<RangeTarget> rangeTargets = new();
        [Min(1)] public float rangeTargetDistance = 14f;
        [Min(0)] public float rangeRespawnSeconds = 2f;

        /// <summary>A hero by ID. An empty or unknown ID is the first one. Null if there are none.</summary>
        public HeroDef Hero(string id)
        {
            foreach (var h in heroes) if (h.id == id) return h;
            return heroes.Count > 0 ? heroes[0] : null;
        }

        public GraftConfig Graft(string id)
        {
            foreach (var g in grafts) if (g != null && g.id == id) return g;
            return null;
        }

        /// <summary>A build's frame; an empty ID is the starting frame. Null if it isn't known.</summary>
        public GunFrame Frame(string id)
        {
            if (string.IsNullOrEmpty(id)) return frames.Count > 0 ? frames[0] : null;
            foreach (var f in frames) if (f.id == id) return f;
            return null;
        }

        /// <summary>A build's gun; an empty ID is the first one. Null if it isn't known.</summary>
        public GunPattern Pattern(string id)
        {
            if (string.IsNullOrEmpty(id)) return patterns.Count > 0 ? patterns[0] : null;
            foreach (var p in patterns) if (p.id == id) return p;
            return null;
        }

        /// <summary>True when the mount is on the body or on this build's frame.</summary>
        public bool HasMount(string frameId, GraftMount mount) =>
            mount != null && (mount.body || (Frame(frameId)?.mounts.Contains(mount.id) ?? false));

        public GraftMount Mount(string id)
        {
            foreach (var m in mounts) if (m.id == id) return m;
            return null;
        }
    }
}
