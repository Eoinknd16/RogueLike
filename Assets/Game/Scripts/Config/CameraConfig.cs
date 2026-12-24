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
        [Range(-85, 89)] public float pitch;
        [Tooltip("Mouse Y and the right stick tilt the camera between these, degrees.")]
        [Range(-85, 89)] public float minPitch = -65f;
        [Range(-85, 89)] public float maxPitch = 70f;
        [Tooltip("Looking right up, the camera comes this close, this far to the side and this much higher, metres, to see past the player.")]
        [Min(0.3f)] public float lookUpDistance = 2.4f;
        public float lookUpShoulder = 0.95f;
        public float lookUpRise = 0.25f;
        public bool invertY;
        [Tooltip("Sideways offset of the look pivot, metres. Positive puts the player left of centre, over-the-shoulder style.")]
        public float shoulderOffset;
        [Tooltip("Swap shoulders with Q or the right stick (campaign).")]
        public bool shoulderSwap;
        [Tooltip("How fast the camera crosses over on a swap (shoulder widths per second).")]
        [Min(0.1f)] public float shoulderSwapSpeed = 6f;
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
        [Tooltip("How gentle the stick is near its middle. 1: a straight line. 2: half way over turns at a quarter of the speed.")]
        [Range(1f, 3f)] public float stickCurve = 1.7f;
        [Tooltip("With a pad, how much slower it turns while the crosshair's on something hostile, and from how far off it that starts, degrees. It never turns by itself.")]
        [Range(0f, 0.9f)] public float stickSlows = 0.45f;
        [Range(0f, 15f)] public float stickSlowsWithin = 5f;

        [Header("Follow")]
        [Tooltip("How tightly the camera follows. Higher is snappier.")]
        [Min(0)] public float followSharpness;

        [Header("Over a body")]
        [Tooltip("When they're killed it draws back this far, looks down this much and goes round this fast (degrees a second), taking this long about it.")]
        [Min(1)] public float mournDistance = 5.4f;
        [Range(-20, 80)] public float mournPitch = 27f;
        public float mournTurns = 5f;
        [Min(0.1f)] public float mournSeconds = 1.6f;
        [Tooltip("Busy with somebody: how far round to the side it goes and how far down it looks, degrees, how far off it is and how high its middle, metres, and how long it takes.")]
        [Range(0, 120)] public float besideAngle = 68f;
        [Range(-20, 80)] public float besidePitch = 11f;
        [Min(1)] public float besideDistance = 4.3f;
        [Min(0)] public float besideHeight = 0.95f;
        [Min(0.05f)] public float besideSeconds = 0.7f;
        [Tooltip("How high it looks, and how far to the side. Below 0 puts them on the right, clear of the menu. Metres.")]
        [Min(0)] public float mournHeight = 0.6f;
        public float mournSide = -1.7f;

        [Header("Collision")]
        [Tooltip("The camera is a ball this wide (metres) that pulls in towards the player when something is in the way.")]
        [Min(0)] public float collisionRadius = 0.3f;
        [Tooltip("How fast the camera eases back out once the way is clear. Pulling in is instant.")]
        [Min(0)] public float collisionReturnSharpness = 5f;
        [Tooltip("Closest the camera gets to the pivot when pulled in, metres.")]
        [Min(0)] public float collisionMinDistance = 0.6f;
        [Tooltip("Pushed closer than this to the player, the camera stops seeing their body (only the gun and their shadow), and sees it again past the second. Metres. 0: never.")]
        [Min(0)] public float hideBodyWithin = 1.2f;
        [Min(0)] public float showBodyBeyond = 1.45f;
        [Tooltip("The player's own gun fades only when it's this close, metres.")]
        [Min(0)] public float gunNearFade = 0.4f;
        [Tooltip("Retract before impact: a wider sweep, this many metres fatter, starts easing the camera in before it touches anything. 0: off (snaps in).")]
        [Min(0)] public float collisionLookahead;
        [Tooltip("How quickly it eases in toward the wider sweep. The hard stop still snaps if needed.")]
        [Min(0)] public float collisionPullSharpness = 12f;
        [Tooltip("Also sweep from where the player will be this many seconds ahead at their current speed. 0: off.")]
        [Min(0)] public float collisionPredict;
        [Tooltip("When something blocks the view but the camera itself is in the open, it glides in at this speed, m/s, instead of snapping. 0: always snaps.")]
        [Min(0)] public float collisionBlockedSpeed;
        [Tooltip("Near clip plane, metres. Its corners must fit inside Collision Radius or walls get cut open. 0: leaves the camera default.")]
        [Min(0)] public float nearClip;
    }
}
