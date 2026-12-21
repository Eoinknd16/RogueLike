using UnityEngine;

namespace Roguelike
{
    [CreateAssetMenu(menuName = "Roguelike/Camera Config", fileName = "CameraConfig")]
    public class CameraConfig : ScriptableObject
    {
        [Tooltip("Distance from the pivot to the camera, metres.")]
        [Min(0)] public float distance;
        [Tooltip("Height of the look pivot above the player's feet, metres.")]
        public float pivotHeight;
        [Tooltip("Starting downward tilt in degrees. Higher looks more top-down.")]
        [Range(-30, 89)] public float pitch;
        [Tooltip("Mouse Y and the right stick tilt the camera between these, degrees.")]
        [Range(-30, 89)] public float minPitch = -5f;
        [Range(-30, 89)] public float maxPitch = 45f;
        public bool invertY;
        [Tooltip("Sideways offset of the look pivot, metres. Positive puts the player left of centre, over-the-shoulder style.")]
        public float shoulderOffset;
        [Tooltip("The camera never goes lower than this above the ground, metres.")]
        [Min(0)] public float groundClearance = 0.4f;
        [Range(10, 120)] public float fieldOfView;

        [Header("Turning")]
        [Tooltip("Degrees of yaw per pixel of mouse movement.")]
        [Min(0)] public float mouseSensitivity;
        [Tooltip("Degrees per second of yaw at full right-stick tilt.")]
        [Min(0)] public float stickYawSpeed;
        [Tooltip("Degrees per second of pitch at full right-stick tilt.")]
        [Min(0)] public float stickPitchSpeed = 120f;

        [Header("Follow")]
        [Tooltip("How tightly the camera follows. Higher is snappier.")]
        [Min(0)] public float followSharpness;

        [Header("Collision")]
        [Tooltip("The camera is a ball this wide (metres) that pulls in towards the player when something is in the way.")]
        [Min(0)] public float collisionRadius = 0.3f;
        [Tooltip("How fast the camera eases back out once the way is clear. Pulling in is instant.")]
        [Min(0)] public float collisionReturnSharpness = 5f;
        [Tooltip("Closest the camera gets to the pivot when pulled in, metres.")]
        [Min(0)] public float collisionMinDistance = 0.6f;
    }
}
