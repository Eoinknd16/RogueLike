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
        [Tooltip("Downward tilt in degrees. Higher looks more top-down.")]
        [Range(0, 89)] public float pitch;
        [Range(10, 120)] public float fieldOfView;

        [Header("Turning")]
        [Tooltip("Degrees of yaw per pixel of mouse movement.")]
        [Min(0)] public float mouseSensitivity;
        [Tooltip("Degrees per second of yaw at full right-stick tilt.")]
        [Min(0)] public float stickYawSpeed;

        [Header("Follow")]
        [Tooltip("How tightly the camera follows. Higher is snappier.")]
        [Min(0)] public float followSharpness;
    }
}
