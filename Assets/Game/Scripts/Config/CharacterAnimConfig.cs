using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Procedural, cartoony animation for the player: bouncy run, squash and stretch, jump,
    /// land, dash and slide poses, a scarf that flaps, and both hands on the gun.
    /// Angles are degrees, distances metres. Bone names match the Scavenger rig.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Character Anim Config", fileName = "CharacterAnimConfig")]
    public class CharacterAnimConfig : ScriptableObject
    {
        [Header("Bones")]
        public string body = "Body";
        public string head = "Head";
        public string scarf = "ScarfTail";
        public string thighL = "Thigh_L", shinL = "Shin_L";
        public string thighR = "Thigh_R", shinR = "Shin_R";
        [Tooltip("The arm whose hand holds the grip. On this rig, the _L arm is on the gun's side.")]
        public string gripUpperArm = "UpperArm_L", gripForearm = "Forearm_L", gripHand = "Hand_L";
        public string supportUpperArm = "UpperArm_R", supportForearm = "Forearm_R", supportHand = "Hand_R";

        [Header("Run")]
        [Tooltip("Metres travelled per full stride (two steps).")]
        [Min(0.1f)] public float strideLength = 2.6f;
        [Tooltip("Most strides per second. Faster than this, the legs reach further instead of cycling faster.")]
        [Min(0.1f)] public float maxStrideRate = 2.3f;
        public float legSwing = 40f;
        public float kneeBend = 65f;
        [Tooltip("Hop height per step at run speed. The bounce is what makes it whimsical.")]
        [Min(0)] public float bobHeight = 0.1f;
        [Tooltip("Squash kick on each footfall.")]
        [Min(0)] public float stepSquash = 0.9f;
        [Tooltip("Forward lean per m/s of speed, and the most it leans.")]
        public float leanPerSpeed = 2.2f;
        public float maxLean = 24f;
        [Tooltip("Roll into turns per m/s² of sideways acceleration, and the most it rolls.")]
        public float turnRollPerAccel = 0.5f;
        public float maxTurnRoll = 16f;
        [Tooltip("Body sway side to side per step.")]
        public float stepSway = 6f;

        [Header("Idle")]
        public float breathRate = 1.6f;
        [Min(0)] public float breathSquash = 0.025f;
        public float idleSway = 3f;

        [Header("Air")]
        public float airThigh = 50f;
        public float airShin = 85f;
        [Tooltip("The same on a running jump: the leading leg, the trailing one, and both as they reach for the ground. Thigh forward and knee bend, degrees.")]
        public float leapThigh = 74f, leapShin = 98f, leapTrail = 34f, leapTrailShin = 62f, reachThigh = 30f, reachShin = 14f;
        [Tooltip("Going up (or down) this fast it's all the one or all the other, m/s.")]
        [Min(0.5f)] public float leapFullAt = 5f;
        [Tooltip("Stretch kick on take-off.")]
        [Min(0)] public float jumpStretch = 2.6f;
        [Tooltip("Squash kick on landing per m/s of fall speed.")]
        [Min(0)] public float landSquashPerSpeed = 0.28f;

        [Header("Dash")]
        [Tooltip("Stretch along the dash while it lasts.")]
        [Min(0)] public float dashStretch = 0.18f;
        public float dashLean = 30f;
        public float dashLegSpread = 45f;

        [Header("Slide")]
        [Tooltip("How far the body leans back while sliding.")]
        public float slideLean = 32f;
        [Tooltip("How far the body drops while sliding.")]
        [Min(0)] public float slideDrop = 0.28f;
        public float slideLeadThigh = 75f;
        public float slideTuckThigh = 20f, slideTuckShin = 100f;

        [Header("Falling down dead")]
        [Tooltip("Seconds it takes: down on both knees, then flat on the face. And getting up again, with help.")]
        [Min(0.1f)] public float fallSeconds = 0.85f;
        [Min(0.1f)] public float riseSeconds = 0.7f;
        [Tooltip("Share of that spent going down on the knees, and how far down that is, metres.")]
        [Range(0.05f, 0.9f)] public float fallKnees = 0.42f;
        [Min(0)] public float fallKneel = 0.2f;
        [Tooltip("How far over they end up, degrees, and how high the middle of the body lies, metres: it's as thick as it is.")]
        public float fallTilt = 84f;
        [Min(0)] public float fallRaise = 0.27f;
        [Tooltip("Degrees they lean over somebody they're getting up.")]
        public float tendLean = 20f;
        [Tooltip("Degrees it bounces when it lands, and how hard one leg kicks afterwards.")]
        public float fallBounce = 9f, fallKick = 62f;
        [Tooltip("The gun, out of their hand: how fast it goes (right, up, forward), m/s, how high above the ground it lies, metres, and how it lies, degrees.")]
        public Vector3 dropThrow = new(1.5f, 2.6f, 1.9f);
        public float dropLies = -0.09f;
        public Vector3 dropTurn = new(-6f, 118f, 68f);

        [Header("Being hit, drinking, reaching")]
        [Tooltip("Most the body's knocked over by a hit, degrees, how fast it comes back (a spring), and how much of its wobble goes each second.")]
        public float joltMost = 24f;
        [Tooltip("How hard a scratch and a real blow knock it, degrees a second.")]
        public Vector2 joltKick = new(190f, 640f);
        [Min(1)] public float joltStiffness = 210f, joltDamping = 15f;
        [Tooltip("Where something small's held up in the other hand, from the shoulder (to its own side, up, forward), metres, and how far it leans.")]
        public Vector3 carryAt = new(0.04f, -0.2f, 0.34f);
        public float carryLean = 12f;
        [Tooltip("Where the flask is while they drink, from the head bone (to its own side, up, forward), metres. How far the head goes back, and how far the flask's tipped up by the end, degrees.")]
        public Vector3 drinkAt = new(0.07f, 0.02f, 0.4f);
        public float drinkHead = 26f, drinkTip = 118f;
        [Tooltip("Seconds a hand's out for something, and how far they lean for it, degrees.")]
        [Min(0.05f)] public float reachSeconds = 0.42f;
        public float reachLean = 13f;
        [Tooltip("Seconds it takes to get up in the morning.")]
        [Min(0.1f)] public float wakeSeconds = 1.5f;

        [Header("Feet on slopes and steps")]
        public string footL = "Foot_L", footR = "Foot_R";
        [Tooltip("Most a boot tilts to lie along the ground, degrees.")]
        [Range(0, 60)] public float footTilt = 35f;
        [Tooltip("How much each foot stands on the ground under it. 0: both stay level with the body.")]
        [Range(0, 1)] public float footPlant = 1f;
        [Tooltip("Most a foot goes up or down for that, metres, and how quickly it gets there.")]
        [Min(0)] public float footReach = 0.4f;
        [Min(0)] public float footFollow = 16f;
        [Tooltip("How far in front of the knee the middle of the boot is, metres.")]
        public float soleAhead = 0.06f;

        [Header("Squash and stretch spring")]
        [Min(0)] public float springStiffness = 170f;
        [Min(0)] public float springDamping = 11f;
        [Tooltip("Most the body squashes or stretches either way, as a share of its height.")]
        [Range(0, 0.6f)] public float maxSquash = 0.3f;
        [Tooltip("How fast poses (air, slide, dash) blend in and out, per second.")]
        [Min(0.1f)] public float poseBlendSpeed = 12f;

        [Header("Head and scarf")]
        [Tooltip("Share of the body lean the head undoes, so it keeps looking ahead.")]
        [Range(0, 1)] public float headCounterLean = 0.6f;
        [Tooltip("Share of the aim the head turns towards, on top of the torso.")]
        [Range(0, 1)] public float headAimFollow = 0.4f;
        public float scarfLiftPerSpeed = 7f;
        public float scarfMaxLift = 70f;
        [Tooltip("Which way the scarf's tail points in the model, and which way it hangs when standing, in the character's space (right, up, forward).")]
        public Vector3 scarfPoints = new(0.65f, -0.2f, -0.38f);
        public Vector3 scarfHangs = new(0.32f, -0.8f, -0.5f);
        [Tooltip("How quickly it swings to a new direction. Lower floats more.")]
        [Min(0.1f)] public float scarfFollow = 7f;
        public float scarfFlap = 14f;
        public float scarfFlapRate = 11f;

        [Header("Holding the gun")]
        [Tooltip("Most the torso twists towards where the gun aims. Past this the hips turn too, so the gun never swings through the body.")]
        public float maxTwist = 75f;
        [Tooltip("How fast the hips turn to follow an aim past the twist limit, degrees per second.")]
        [Min(0)] public float twistSpeed = 540f;
        [Tooltip("Both hands on the gun. Off: only the grip hand holds it, and the other arm swings freely as you run.")]
        public bool supportHandOnGun = true;
        [Tooltip("Free arm: how far it swings forward and back while running, and how far out from the side it hangs, degrees.")]
        public float freeArmSwing = 45f;
        public float freeArmSpread = 15f;
        [Tooltip("With no gun yet, how far out from the sides both arms hang, standing and running, and how far in front standing, degrees. Enough to clear the widest coat.")]
        public float emptyArmSpread = 30f, emptyArmRunSpread = 24f, emptyArmForward = 12f;
        [Tooltip("Free arm elbow bend, degrees, more while running.")]
        public float freeArmElbow = 20f;
        public float freeArmRunElbow = 60f;
        [Tooltip("Where the support hand grips, in the gun's local space (before gun growth).")]
        public Vector3 supportGrip = new(-0.3f, 0f, 0.1f);
        [Tooltip("Elbows bend towards this, relative to the shoulder in body space: out, down and back.")]
        public Vector3 elbowHint = new(0.6f, -0.6f, -0.5f);
        [Tooltip("How much the gun follows the body's bob.")]
        [Range(0, 1.5f)] public float gunBobFollow = 0.8f;
        [Tooltip("How far the gun swings back per m/s² of acceleration, and the most.")]
        public float gunLagPerAccel = 0.006f;
        public float maxGunLag = 0.18f;
        [Min(0)] public float gunSpringStiffness = 140f;
        [Min(0)] public float gunSpringDamping = 9f;

        [Header("Loose parts (antennae, wings)")]
        [Tooltip("Bones whose name starts with one of these bob and trail on their own.")]
        public string[] looseBones = { "Antenna", "Wing" };
        [Tooltip("Degrees they sway while standing, how many times a second, and degrees they're thrown back for each m/s of speed.")]
        [Min(0)] public float looseSway = 6f;
        [Min(0)] public float looseRate = 0.7f;
        [Min(0)] public float loosePerSpeed = 2.4f;
        [Min(0)] public float looseMost = 34f;

        [Header("Moving one way, facing another")]
        [Tooltip("How far the hips turn towards where the feet are going while the aim is elsewhere, degrees. Further round than a right angle they run backwards instead.")]
        [Range(0, 90)] public float travelTwist = 62f;
        [Tooltip("How much the gun goes with the body as it dives into a dodge, 0 to 1, so the head never dips into it.")]
        [Range(0, 1)] public float gunDashFollow = 1f;
        [Tooltip("Metres further from the body the gun is held for each time its size it has grown.")]
        [Min(0)] public float gunGrowthOut = 0.2f;
    }
}
