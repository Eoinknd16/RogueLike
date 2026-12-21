using UnityEngine;

namespace Roguelike
{
    [CreateAssetMenu(menuName = "Roguelike/Player Config", fileName = "PlayerConfig")]
    public class PlayerConfig : ScriptableObject
    {
        [Header("Movement")]
        [Tooltip("Top run speed, metres per second.")]
        [Min(0)] public float moveSpeed;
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
    }
}
