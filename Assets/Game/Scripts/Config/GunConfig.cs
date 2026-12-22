using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>A part of the gun model that appears once all mutation levels together reach a total.</summary>
    [System.Serializable]
    public struct GrowthModule
    {
        public string module;
        [Min(0)] public int totalLevels;
    }

    /// <summary>The base gun. Mutations add to this later; they never replace it.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Gun Config", fileName = "GunConfig")]
    public class GunConfig : ScriptableObject
    {
        [Header("Firing")]
        [Tooltip("The player aims and fires by hand. These start the run with the gun's own aiming or firing " +
                 "switched on; normally they're upgrades earned later. The pacing bot always uses both.")]
        public bool startAutoAim;
        public bool startAutoFire;
        [Tooltip("Auto-aim only targets enemies within this distance of the player, metres. Also how far the crosshair " +
                 "looks for something to hit.")]
        [Min(0)] public float range;
        [Tooltip("While the fire button is held, and for this many seconds after, the scavenger turns to face where the camera looks.")]
        [Min(0)] public float aimFaceHold = 0.6f;
        [Tooltip("Seconds between shots.")]
        [Min(0.01f)] public float fireInterval;
        [Min(0)] public float bulletSpeed;
        [Min(0)] public float bulletDamage;
        [Min(0.01f)] public float bulletRadius;
        [Tooltip("Seconds before a bullet that hits nothing disappears.")]
        [Min(0.01f)] public float bulletLifetime;
        [Tooltip("Maximum bullets in flight. Slots are preallocated.")]
        [Min(1)] public int bulletCapacity;
        public Color bulletColor;
        [Tooltip("Draws a bullet as a streak this many seconds of its flight long. 0: a ball.")]
        [Min(0)] public float bulletStreak;
        [Tooltip("Shaken this much by each shot, 0 to 1.")]
        [Range(0, 1)] public float shotShake;
        [Tooltip("This gun's own shot. Empty: the usual one.")]
        public SoundSet shotSound = new();

        [Header("Breath (a sniper)")]
        [Tooltip("Set: holding the trigger draws a breath, and the shot leaves on letting go.")]
        public BreathConfig breath;

        [Header("Bursts (a carbine)")]
        [Tooltip("Set: it fires in bursts, and Fire Interval isn't used.")]
        public BurstConfig burst;

        [Header("Spin and heat (a heavy gun)")]
        [Tooltip("Set: it spins up before it fires and heats as it does, and Fire Interval isn't used.")]
        public SpinConfig spin;

        [Header("Something other than bullets")]
        [Tooltip("Set: each shot lobs one of these. Fire Interval is the reload.")]
        public PayloadConfig payload;
        [Tooltip("Set: each shot is a blast of ink. Fire Interval is the time between them.")]
        public JetConfig jet;

        [Header("Living feed (sprays instead of shooting)")]
        [Tooltip("Set: the trigger works this feed, and the shot settings below aren't used.")]
        public SporeFeedConfig spores;

        [Header("Spread (a shotgun)")]
        [Tooltip("Pellets in each shot. Only the first sets off things like Bomb Sacs.")]
        [Min(1)] public int pellets = 1;
        [Tooltip("Half the width of the cone, degrees: straight away, and when fully squeezed.")]
        [Range(0, 60)] public float spread;
        [Range(0, 60)] public float tightSpread;
        [Tooltip("Hold the trigger this long to squeeze the cone tight; it fires on letting go. 0: fires while held.")]
        [Min(0)] public float squeezeSeconds;
        [Tooltip("How many times further a fully squeezed shot carries.")]
        [Min(1)] public float squeezedReach = 1f;
        [Tooltip("Each pellet shoves what it hits this far, metres.")]
        [Min(0)] public float pelletPush;

        [Header("Holding")]
        [Tooltip("Where the right hand holds the gun, relative to the player's feet, in the player's local space. Keep it within arm's reach (about 0.43 m from the shoulder) or the hand comes off the handle.")]
        public Vector3 holdOffset;
        [Tooltip("How fast the gun swings to aim, degrees per second.")]
        [Min(0)] public float aimTurnSpeed;

        [Header("Body")]
        [Tooltip("The shared gun body. The barrel points along +Z.")]
        public List<PartDef> parts = new();
        [Tooltip("Optional real model, barrel along +Z. Replaces the placeholder parts. Child objects named " +
                 "\"Socket_<name>\" (e.g. Socket_Mouth) move the matching socket to their position.")]
        public PrefabModel model;
        [Tooltip("Moves the gun body relative to the hand, in the gun's local space, after the model's Socket_Grip is lined up with the hand. Positive Y lifts the body above the fist, leaving room for the grip.")]
        public Vector3 bodyOffsetFromHand;
        [Tooltip("The grip the hand closes around, built from shapes under the body. Offsets are from the hand, in the gun's local space. The Stage 5 model has no grip of its own.")]
        public List<PartDef> grip = new();
        [Tooltip("Name prefix of the model mesh that is the gun's main body. Sockets without a Socket_ marker in the model are placed relative to its centre, and procedural spikes cover it.")]
        public string bodyMesh = "Chassis";
        [Header("Parts built into the model")]
        [Tooltip("Text in front of every part name in the model, e.g. Living_Gun__ for Living_Gun__BombSacs_Mesh. Mutations use the short name. " +
                 "With a prefix set, every built-in part stays hidden until something turns it on.")]
        public string modulePrefix = "";
        [Tooltip("Another gun's model to borrow parts from that this one doesn't have, like Pip's eye. Both have the grip at their origin, so parts land in the right place.")]
        public GameObject spareModel;
        public string sparePrefix = "";
        [Tooltip("Parts that always show, by short name.")]
        public List<string> baseModules = new();
        [Tooltip("What's left when there's no creature in it (the campaign's opening), by short name.")]
        public List<string> chassisModules = new();
        [Tooltip("Parts that only change the look, shown as Pip's mutation levels add up.")]
        public List<GrowthModule> growthModules = new();
        [Tooltip("The grip is part of the model, so Pip grows around the hand instead of sliding away from it.")]
        public bool gripInModel;

        [Tooltip("Named attachment points. Mutation parts snap onto these. With a model, positions are from the centre of its body mesh (see Body Mesh); a Socket_<name> marker in the model overrides them.")]
        public List<SocketDef> sockets = new();
        [Tooltip("Moves sockets the model has marked, by name, for a gun with something in the way (a rotor). In the gun's space, metres.")]
        public List<SocketDef> socketShifts = new();
        [Tooltip("Name of the socket bullets fire from.")]
        public string muzzleSocket;

        [Header("Rig (optional, for an animated model)")]
        [Tooltip("Looping clip from the gun model played while nothing else is happening.")]
        public AnimationClip idleClip;
        [Tooltip("Bone that the tongue mesh is weighted to. Its local Y axis runs along the tongue.")]
        public string tongueBone;
        [Tooltip("How thick the tongue gets while it's out, as a multiple of its rest thickness.")]
        [Min(0.1f)] public float tongueThickness = 1f;
        [Tooltip("Jaw bones that swing open while the tongue is out.")]
        public string jawUpperBone;
        public string jawLowerBone;
        [Tooltip("How far each jaw swings at 'fully open', degrees. Springs can overshoot it.")]
        public float jawOpenDegrees;
        [Tooltip("The eye looks out to the side instead of ahead, so glances up and down turn the other way.")]
        public bool eyeSideways;
        public string eyeBoneL = "Eye_L", eyeBoneR = "Eye_R";

        [Header("Mouth animation")]
        [Tooltip("Jaw spring. Stiffer snaps faster; less damping wobbles more.")]
        [Min(0)] public float jawStiffness = 400f;
        [Min(0)] public float jawDamping = 18f;
        [Tooltip("Widest the jaw can gape (1 = fully open). Stops stacked shots and chomps tearing the mesh.")]
        [Min(0)] public float maxJaw = 1.6f;
        [Tooltip("How far the jaw flicks open on each shot (1 = fully open), so it spits the ball out.")]
        [Min(0)] public float spitJaw = 1.2f;
        [Tooltip("How far the gun jolts back on each shot, metres. It squashes as it does.")]
        [Min(0)] public float spitRecoil = 0.09f;
        [Tooltip("Squash at full recoil, as a share of length.")]
        [Range(0, 0.5f)] public float spitSquash = 0.14f;
        [Min(0)] public float recoilStiffness = 300f;
        [Min(0)] public float recoilDamping = 15f;
        [Tooltip("Jaw opening while the tongue flies out, and while it reels something in.")]
        public float reachJaw = 1.3f;
        public float pullJaw = 0.8f;
        [Tooltip("How far the gun lurches forward when the tongue sticks to something, metres.")]
        [Min(0)] public float stickLurch = 0.1f;
        [Tooltip("Swallowing: number of chomps, the gap between them, and how hard each one opens the jaw.")]
        [Min(0)] public int swallowChomps = 3;
        [Min(0.02f)] public float chompInterval = 0.11f;
        [Min(0)] public float chompJaw = 0.55f;
        [Tooltip("How far the gun tips its head back to gulp, degrees.")]
        public float swallowTilt = 20f;
        [Min(0)] public float tiltStiffness = 110f;
        [Min(0)] public float tiltDamping = 9f;
        [Tooltip("Eyes grow this much while the tongue is out, and squash to this share of their height when it swallows.")]
        [Min(0.1f)] public float eyeWide = 1.3f;
        [Range(0.05f, 1)] public float eyeSquint = 0.35f;

        [Header("Waiting tongue")]
        [Tooltip("Gun model part that is the tongue. While a mutation shows it, the tongue hangs out of the mouth, ready to strike.")]
        public string tongueModule = "Tongue_Mesh";
        [Tooltip("The tongue is part of the creature: it always hangs out of the mouth, even before the Tongue mutation. The mutation makes it lash out and grab, and grows it.")]
        public bool tongueAlwaysOut = true;
        [Tooltip("Length of the hanging tongue before the Tongue mutation, as a multiple of its rest length. It grows to Loll Stretch on unlock.")]
        [Min(0.1f)] public float lollStretchLocked = 5f;
        [Tooltip("Length of the hanging tongue as a multiple of its rest length, plus extra per tongue level above 1.")]
        [Min(0.1f)] public float lollStretch = 7.5f;
        [Min(0)] public float lollStretchPerLevel = 1f;
        [Tooltip("Thickness of the hanging tongue, as a multiple of its rest thickness.")]
        [Min(0.1f)] public float lollThickness = 4.5f;
        [Tooltip("How far it droops below straight out of the mouth, degrees.")]
        public float lollDroop = 2f;
        [Tooltip("Jaw opening while the tongue hangs out (1 = fully open).")]
        [Min(0)] public float lollJaw = 0.6f;
        [Tooltip("Slow floaty drift: how far it wanders, degrees, and how fast.")]
        [Min(0)] public float lollFloat = 12f;
        [Min(0)] public float lollFloatRate = 1.1f;
        [Tooltip("How far it trails behind movement, degrees per metre per second of gun velocity, up to a limit.")]
        [Min(0)] public float lollDrag = 5f;
        [Min(0)] public float lollMaxDrag = 55f;
        [Tooltip("Spring the hanging tongue swings on. Low stiffness and damping make it floaty.")]
        [Min(0)] public float lollStiffness = 40f;
        [Min(0)] public float lollDamping = 5f;
        [Tooltip("How fast it grows back out to full length after a strike, lengths per second.")]
        [Min(0.1f)] public float lollRegrow = 12f;

        [Header("Eye moods")]
        [Tooltip("Seconds between blinks (random in this range).")]
        public Vector2 blinkEvery = new(2.5f, 6f);
        [Min(0.02f)] public float blinkTime = 0.14f;
        [Tooltip("How far the eyes glance about, degrees, and how often (seconds, random in this range).")]
        [Min(0)] public float dartAngle = 10f;
        public Vector2 dartEvery = new(0.7f, 2.4f);
        [Tooltip("How fast the eyes snap to a new glance. Higher is snappier.")]
        [Min(1)] public float dartSpeed = 28f;
        [Tooltip("Squint when the scavenger gets hit (share of the eye closed) and how long it lasts.")]
        [Range(0, 1)] public float hurtSquint = 0.55f;
        [Min(0.01f)] public float hurtTime = 0.35f;
        [Tooltip("Eyes pop wide on a mutation level-up: extra size, and seconds.")]
        [Min(0)] public float startleWiden = 0.45f;
        [Min(0.01f)] public float startleTime = 0.7f;

        [Header("Crazed eyes (rise with Pip's hunger)")]
        [Tooltip("Extra eye size at full hunger.")]
        [Min(0)] public float crazedWiden = 0.3f;
        [Tooltip("At full hunger one eye is this much bigger, the other a bit smaller.")]
        [Range(0, 0.6f)] public float crazedMismatch = 0.22f;
        [Tooltip("Twitching: size jitter and angle jitter (degrees) at full hunger.")]
        [Range(0, 0.3f)] public float crazedTwitch = 0.07f;
        [Min(0)] public float crazedTwitchAngle = 7f;
        [Tooltip("Glances at full hunger: wider (degrees), much more often, and each eye on its own.")]
        [Min(0)] public float crazedDartAngle = 28f;
        [Range(0.05f, 1)] public float crazedDartEvery = 0.22f;
        [Tooltip("Chance at full hunger that a blink becomes a nervous flutter of three.")]
        [Range(0, 1)] public float crazedFlutter = 0.6f;
        [Tooltip("The amber flushes toward this colour as hunger rises, and glows.")]
        public Color crazedTint = new(1f, 0.22f, 0.12f);
        [Range(0, 1)] public float crazedTintAmount = 0.75f;
        [Min(0)] public float crazedGlow = 0.6f;
        [Tooltip("Name of the eye material whose colour flushes (matched by prefix).")]
        public string eyeColorMaterial = "amber";

        [Header("Fear and pain (on the surgery table)")]
        [Tooltip("How far a terrified Pip shakes, metres and degrees, and how fast.")]
        [Min(0)] public float fearShake = 0.006f;
        [Min(0)] public float fearShakeAngle = 1.6f;
        [Min(0)] public float fearShakeRate = 19f;
        [Tooltip("Extra eye size at full fear, and how far the eye turns to watch what's coming, degrees.")]
        [Min(0)] public float fearWiden = 0.3f;
        [Min(0)] public float watchAngle = 26f;
        [Tooltip("Teeth chattering (1 = fully open).")]
        [Min(0)] public float fearChatter = 0.16f;
        [Tooltip("Share of the hanging tongue that's pulled back in.")]
        [Range(0, 1)] public float fearTongueIn = 0.45f;
        [Tooltip("A jolt of pain: jaw flung open, head thrown about (degrees), and how long it lasts.")]
        [Min(0)] public float painJaw = 1.5f;
        [Min(0)] public float painTilt = 16f;
        [Min(0.05f)] public float painSeconds = 1.1f;

        [Header("Growth")]
        [Tooltip("Extra gun scale per mutation level, summed over all mutations. 0.1 = 10% bigger per level.")]
        [Min(0)] public float growthPerLevel;
        [Tooltip("Largest the gun gets, as a multiple of its base size, however many levels it has.")]
        [Min(1)] public float maxScale = 2f;
        [Tooltip("The point of the gun body that stays put as it grows, from -1 to 1 on each axis of the body's box. " +
                 "(-1, -1, -1) is the left, bottom, back corner: the one nearest the player, so the gun grows out and away.")]
        public Vector3 growthAnchor = new(-1f, -1f, -1f);

        [Header("Mutation parts")]
        [Tooltip("Spring every mutation part's size rides on. A new part grows in from nothing on it and overshoots; " +
                 "low damping makes it wobble more.")]
        [Min(0)] public float partStiffness = 170f;
        [Min(0)] public float partDamping = 9f;
        [Tooltip("When a part gains a level, it dips to this share of its new size, then springs out past it.")]
        [Range(0, 1)] public float partLevelUpDip = 0.55f;
    }
}
