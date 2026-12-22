using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A family's cartoon body animation. Horde enemies have no skeletons, so the whole body moves:
    /// waddles, bounces, leans, squashes and stretches. Distances are shares of the creature's radius,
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
    }
}
