using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A family's cartoon animation. The whole body waddles, bounces, leans, squashes and stretches;
    /// with a baked rig (EnemyFamilyConfig.rig) the legs, eyes, mouths and other parts move too. Distances are shares of the creature's radius,
    /// so elders move the same way, only bigger. Angles are degrees. 0 turns a motion off.
    /// </summary>
    [Serializable]
    public class CreatureAnim
    {
        [Header("Walking")]
        [Tooltip("Steps per metre travelled. Higher means quicker little feet.")]
        [Min(0)] public float stepsPerMetre = 1.6f;
        [Tooltip("Hop of the body on each step, as a share of the radius.")]
        [Min(0)] public float stepBounce = 0.08f;
        [Tooltip("Side-to-side roll on each step, degrees.")]
        [Min(0)] public float waddle = 9f;
        [Tooltip("Side-to-side swivel on each step, degrees. Gives crabs and beetles a scuttle.")]
        [Min(0)] public float stepTwist;
        [Tooltip("Squash as each foot lands.")]
        [Range(0, 0.5f)] public float stepSquash = 0.06f;
        [Tooltip("Forward lean at full speed, degrees.")]
        public float lean = 7f;
        [Tooltip("Lean into turns, degrees per radian per second of turning (capped at 18).")]
        [Min(0)] public float turnLean = 4f;

        [Header("Standing")]
        [Tooltip("Breathing: the body swells and settles by this share.")]
        [Range(0, 0.3f)] public float breath = 0.04f;
        [Min(0)] public float breathRate = 1.1f;
        [Tooltip("Looking around while standing or wandering calmly, degrees of turn.")]
        [Min(0)] public float lookAround = 18f;
        [Min(0)] public float lookRate = 0.3f;

        [Header("Floating")]
        [Tooltip("Sway while hovering, degrees.")]
        [Min(0)] public float floatSway;
        [Min(0)] public float floatSwayRate = 0.6f;
        [Tooltip("Jellyfish pulse: squeezes tall and thin, then relaxes, by this share.")]
        [Range(0, 0.4f)] public float pulse;
        [Min(0)] public float pulseRate = 1f;

        [Header("Hopping")]
        [Tooltip("Crouch before each hop, as a squash share.")]
        [Range(0, 0.6f)] public float hopCrouch = 0.25f;
        [Min(0.01f)] public float hopCrouchTime = 0.15f;
        [Tooltip("Splat on landing, as a squash share.")]
        [Range(0, 0.6f)] public float landSquash = 0.3f;
        [Min(0.01f)] public float landTime = 0.16f;
        [Tooltip("Nose up at take-off, nose down for the landing, degrees.")]
        public float hopPitch = 15f;

        [Header("Reactions")]
        [Tooltip("Startled jump when it wakes up and spots the player, as a share of the radius.")]
        [Min(0)] public float wakeJump = 0.7f;
        [Min(0.01f)] public float wakeTime = 0.35f;
        [Tooltip("Rocks back when hit, degrees at the moment of the hit.")]
        public float hitTilt = 14f;
        [Tooltip("Frantic shaking while a fuse burns, degrees.")]
        [Min(0)] public float fuseShake = 8f;
        [Tooltip("Rears back while an elder winds up its slam, degrees.")]
        public float slamRear = 22f;

        [Header("Attacks")]
        [Tooltip("Rears back while winding up an attack, degrees.")]
        public float attackRear = 16f;
        [Tooltip("Coils down while winding up, as a squash share.")]
        [Range(0, 0.5f)] public float attackSquash = 0.15f;
        [Tooltip("Lunges forward on the strike, as a share of the radius.")]
        [Min(0)] public float attackLunge = 0.7f;
        [Tooltip("Dives nose-first on the strike, degrees.")]
        public float attackPitch = 20f;

        [Header("Limbs (rigged models only)")]
        [Tooltip("Legs swing forward and back this far per step, degrees.")]
        public float legSwing = 28f;
        [Tooltip("Each foot lifts this far as it swings forward, degrees.")]
        public float legLift = 22f;
        [Tooltip("Knee bend as the foot lifts, degrees. Flip the sign if knees bend the wrong way.")]
        public float kneeBend = 30f;
        [Tooltip("Hoppers: back legs kick out behind in the air, degrees.")]
        public float hopKick = 60f;
        [Tooltip("Hoppers: front legs reach forward in the air, degrees.")]
        public float hopReach = 35f;
        [Tooltip("Hoppers: legs fold up in the crouch before a hop, degrees.")]
        public float hopFold = 25f;
        [Tooltip("Arms swing against the legs, degrees.")]
        public float armSwing = 22f;
        [Tooltip("Claws lift up, ready to pinch, while hunting, degrees.")]
        public float clawRaise = 18f;
        [Tooltip("Pincers snap open and shut, degrees.")]
        public float clawSnap = 22f;

        [Header("Face (rigged models only)")]
        [Tooltip("Seconds between blinks, on average.")]
        [Min(0.2f)] public float blinkEvery = 3.5f;
        [Min(0.02f)] public float blinkTime = 0.14f;
        [Tooltip("Eyes glance about by this much, degrees.")]
        public float eyeDart = 14f;
        [Tooltip("Glances per second.")]
        [Min(0)] public float eyeDartRate = 0.9f;
        [Tooltip("Eyes go wide when it spots the player, as a share.")]
        [Range(0, 1)] public float eyeWiden = 0.35f;
        [Tooltip("A mouth modelled into the body never gets shorter than this share of its size. 1 for one with a hole behind it, or you can see through the creature.")]
        [Range(0.1f, 1)] public float mouthLeast = 0.3f;
        [Tooltip("Jaws and mouths chatter while hunting, degrees.")]
        public float jawChatter = 7f;
        [Min(0)] public float jawChatterRate = 1.4f;
        [Tooltip("Jaws open wide for each bite, degrees.")]
        public float biteOpen = 38f;
        [Min(0.05f)] public float biteTime = 0.3f;
        [Tooltip("Tongues flick out every few seconds, on average.")]
        [Min(0.2f)] public float tongueEvery = 4f;
        [Tooltip("How far a tongue stretches when it flicks, as a multiple of its length.")]
        [Min(0)] public float tongueFlick = 1.6f;
        [Min(0.05f)] public float tongueTime = 0.35f;

        [Header("Other parts (rigged models only)")]
        [Tooltip("Antennae, fuses, flowers, leaves, caps and heads sway this much, degrees.")]
        public float partSway = 9f;
        [Min(0)] public float partSwayRate = 0.7f;
        [Tooltip("Tentacles wave this much, degrees.")]
        public float tentacleSway = 20f;
        [Min(0)] public float tentacleRate = 0.6f;
        [Tooltip("Tentacles trail back while moving, degrees.")]
        public float tentacleDrag = 25f;
        [Tooltip("Wing flap, degrees.")]
        public float wingFlap = 40f;
        [Min(0)] public float wingRate = 3f;
        [Tooltip("Tail wag, degrees.")]
        public float tailWag = 25f;
        [Min(0)] public float tailRate = 1.3f;
        [Tooltip("Worm body segments wave side to side, degrees each.")]
        public float segmentWave = 12f;
        [Tooltip("A lid creaks open to peek out, degrees.")]
        public float lidOpen = 25f;
        [Tooltip("Drill spin, degrees per second.")]
        public float drillSpin = 540f;
    }
}
