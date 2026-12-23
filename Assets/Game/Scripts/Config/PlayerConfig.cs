using UnityEngine;

namespace Roguelike
{
    [CreateAssetMenu(menuName = "Roguelike/Player Config", fileName = "PlayerConfig")]
    public class PlayerConfig : ScriptableObject
    {
        [Header("Movement")]
        [Tooltip("Top run speed, metres per second.")]
        [Min(0)] public float moveSpeed;
        [Tooltip("Share of that while shooting. 1: it makes no difference.")]
        [Range(0.2f, 1)] public float firingPace = 1f;
        [Tooltip("How fast the player speeds up, m/s per second.")]
        [Min(0)] public float acceleration;
        [Tooltip("How fast the player slows down with no input, m/s per second.")]
        [Min(0)] public float deceleration;
        [Tooltip("How fast the body turns to face the movement direction, degrees per second.")]
        [Min(0)] public float turnSpeed;

        [Header("Dash")]
        [Min(0)] public float dashSpeed;
        [Tooltip("Seconds the dash lasts.")]
        [Min(0)] public float dashDuration;
        [Tooltip("Seconds from the start of one dash until the next is allowed.")]
        [Min(0)] public float dashCooldown;

        [Header("Slide")]
        [Tooltip("Slowest you can be moving and still start a slide, m/s. Sliding out of a dash always works.")]
        [Min(0)] public float slideMinSpeed = 4f;
        [Tooltip("Speed added when a slide starts, m/s, if the boost is off cooldown.")]
        [Min(0)] public float slideBoost = 4f;
        [Tooltip("Seconds before another slide gets the boost. Stops slide-spamming for speed.")]
        [Min(0)] public float slideBoostCooldown = 1f;
        [Tooltip("Fastest a slide can start, m/s. Caps dash-into-slide.")]
        [Min(0)] public float slideMaxSpeed = 15f;
        [Tooltip("How fast a slide loses speed, m/s per second.")]
        [Min(0)] public float slideFriction = 7f;
        [Tooltip("The slide ends when it slows to this, m/s.")]
        [Min(0)] public float slideEndSpeed = 5f;
        [Tooltip("Longest a slide lasts, seconds.")]
        [Min(0.05f)] public float slideMaxTime = 1.2f;
        [Tooltip("How fast the stick steers a slide, degrees per second.")]
        [Min(0)] public float slideSteerSpeed = 110f;
        [Tooltip("Extra speed when jumping out of a slide, m/s.")]
        [Min(0)] public float slideJumpBoost = 0.5f;
        [Tooltip("A slide pressed this long before landing still happens on landing, seconds.")]
        [Min(0)] public float slideBufferTime = 0.15f;

        [Header("Momentum")]
        [Tooltip("Speed above run speed bleeds off this fast on the ground, m/s per second.")]
        [Min(0)] public float groundOverspeedDecel = 10f;
        [Tooltip("Speed above run speed bleeds off this fast in the air, m/s per second.")]
        [Min(0)] public float airOverspeedDecel = 1.5f;
        [Tooltip("How fast the stick turns you while above run speed on the ground, degrees per second.")]
        [Min(0)] public float overspeedTurnSpeed = 360f;
        [Tooltip("How fast the stick turns you while above run speed in the air, degrees per second.")]
        [Min(0)] public float airTurnSpeed = 140f;
        [Tooltip("Share of normal acceleration you get in the air at normal speeds.")]
        [Range(0, 1)] public float airControl = 0.7f;
        [Tooltip("Hard cap on carried speed outside a dash, m/s.")]
        [Min(0)] public float maxCarrySpeed = 18f;

        [Header("Jump")]
        [Tooltip("Peak jump height in metres.")]
        [Min(0)] public float jumpHeight;
        [Tooltip("Downward acceleration, m/s².")]
        [Min(0)] public float gravity;
        [Tooltip("Small downward speed while grounded so the controller stays snapped to the floor.")]
        [Min(0)] public float groundStickVelocity;
        [Tooltip("Seconds after walking off a ledge during which a jump still works.")]
        [Min(0)] public float coyoteTime;
        [Tooltip("Seconds a jump press is remembered before landing.")]
        [Min(0)] public float jumpBufferTime;

        [Header("Health")]
        [Header("Sprint, stamina and dodge (campaign; 0 turns each off)")]
        [Tooltip("Speed while sprint is held, m/s. 0: no sprint.")]
        [Min(0)] public float sprintSpeed;
        [Tooltip("Stamina pool. 0: no stamina, dashes only use their cooldown.")]
        [Min(0)] public float staminaMax;
        [Tooltip("Stamina a dodge (dash) costs.")]
        [Min(0)] public float dodgeCost = 25f;
        [Tooltip("Stamina per second while sprinting.")]
        [Min(0)] public float sprintDrain = 12f;
        [Tooltip("Stamina refilled per second once it starts refilling.")]
        [Min(0)] public float staminaRegen = 30f;
        [Tooltip("Seconds after spending stamina before it refills.")]
        [Min(0)] public float staminaRegenDelay = 0.8f;
        [Tooltip("After running dry, sprint comes back once stamina is this high.")]
        [Min(0)] public float sprintResume = 25f;
        [Tooltip("Seconds at the start of a dodge when hits don't land. 0: none.")]
        [Min(0)] public float dodgeInvulnerable;

        [Header("Character controller")]
        [Tooltip("Tallest step walked up without jumping, metres.")]
        [Min(0)] public float stepOffset = 0.3f;
        [Tooltip("Steepest walkable slope, degrees.")]
        [Range(0, 89)] public float slopeLimit = 45f;

        [Min(1)] public float maxHealth;

        [Header("Body")]
        [Tooltip("Collision capsule. Also the placeholder body when no model is set.")]
        [Min(0.1f)] public float capsuleHeight;
        [Min(0.05f)] public float capsuleRadius;
        public Color color;
        [Tooltip("Optional real model, facing +Z with its origin at the feet. Replaces the placeholder capsule.")]
        public PrefabModel model;
        [Tooltip("Animator controller for the model. Receives a \"Speed\" float: 0 standing, 1 at run speed.")]
        public RuntimeAnimatorController animatorController;
        [Tooltip("Procedural cartoon animation and two-handed gun hold. Replaces the animator's clips when set.")]
        public CharacterAnimConfig animation;
    }
}
