using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Low third-person chase camera behind the player, as in horde-key-art.png. The mouse or the
    /// right stick turns and tilts it, within CameraConfig's pitch limits.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ThirdPersonCamera : MonoBehaviour
    {
        CameraConfig cfg;
        GameInput input;
        Transform target;
        Vector3 smoothedPivot;
        Camera cam;
        FeelConfig feel;
        float shake;      // 0..1, felt as shake squared so small knocks stay subtle
        float fovExtra;
        float noiseTime;
        float pulledIn = 1f;   // fraction of the full camera line that is clear, eased back out after a hit
        readonly RaycastHit[] hits = new RaycastHit[16];

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        public void Init(CameraConfig config, GameInput gameInput, Transform followTarget)
        {
            cfg = config;
            input = gameInput;
            target = followTarget;
            Yaw = target.eulerAngles.y;
            Pitch = cfg.pitch;
            cam = GetComponent<Camera>();
            cam.fieldOfView = cfg.fieldOfView;
            smoothedPivot = target.position;
            Apply(0f);
        }

        /// <summary>Turns on shake and kicks. Null turns them off.</summary>
        public void SetFeel(FeelConfig feelConfig) => feel = feelConfig;

        /// <summary>Adds screen shake. The total is capped at 1.</summary>
        public void AddShake(float amount)
        {
            if (feel != null && amount > 0f) shake = Mathf.Min(1f, shake + amount);
        }

        /// <summary>Widens the view for a moment, e.g. when a dash starts.</summary>
        public void KickFov(float degrees)
        {
            if (feel != null) fovExtra += degrees;
        }

        void LateUpdate()
        {
            if (cfg == null || target == null) return;
            float dt = Time.deltaTime;

            if (Cursor.lockState == CursorLockMode.Locked)
                Yaw += input.LookMouse.x * cfg.mouseSensitivity * GameSettings.MouseSensitivity;
            Yaw += input.LookStick.x * cfg.stickYawSpeed * GameSettings.StickSensitivity * dt;
            Yaw = Mathf.Repeat(Yaw, 360f);

            float ySign = cfg.invertY != GameSettings.InvertY ? 1f : -1f;
            if (Cursor.lockState == CursorLockMode.Locked)
                Pitch += input.LookMouse.y * cfg.mouseSensitivity * GameSettings.MouseSensitivity * ySign;
            Pitch += input.LookStick.y * cfg.stickPitchSpeed * GameSettings.StickSensitivity * dt * ySign;
            Pitch = Mathf.Clamp(Pitch, Mathf.Min(cfg.minPitch, cfg.maxPitch), Mathf.Max(cfg.minPitch, cfg.maxPitch));

            float t = 1f - Mathf.Exp(-cfg.followSharpness * dt);
            smoothedPivot = Vector3.Lerp(smoothedPivot, target.position, t);
            Apply(dt);

            if (feel != null)
            {
                fovExtra = Mathf.Lerp(fovExtra, 0f, 1f - Mathf.Exp(-feel.fovReturnSharpness * dt));
                cam.fieldOfView = cfg.fieldOfView + fovExtra;

                if (shake > 0f)
                {
                    noiseTime += dt * feel.shakeFrequency;
                    float s = shake * shake;
                    Vector3 offset = new Vector3(Noise(0f), Noise(10f), Noise(20f)) * (feel.shakeMaxOffset * s);
                    transform.position += transform.rotation * offset;
                    transform.rotation *= Quaternion.Euler(0f, 0f, Noise(30f) * feel.shakeMaxRoll * s);
                    shake = Mathf.Max(0f, shake - feel.shakeDecay * dt);
                }
            }
        }

        /// <summary>
        /// Sweeps a ball from the player's head to the camera and pulls the camera in front of the
        /// first wall or rock in the way, so it never ends up inside the map. Eases back out when clear.
        /// </summary>
        Vector3 KeepClear(Vector3 pos, float dt)
        {
            Vector3 head = smoothedPivot + Vector3.up * cfg.pivotHeight;
            Vector3 line = pos - head;
            float length = line.magnitude;
            if (length < 1e-4f) return pos;
            Vector3 dir = line / length;

            float clear = 1f;
            int count = Physics.SphereCastNonAlloc(head, cfg.collisionRadius, dir, hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                // Skip the player's own body, and anything the ball already starts inside.
                if (h.distance <= 0f || h.collider.transform.IsChildOf(target)) continue;
                clear = Mathf.Min(clear, Mathf.Max(h.distance, cfg.collisionMinDistance) / length);
            }

            pulledIn = clear < pulledIn || dt <= 0f ? clear : Mathf.Lerp(pulledIn, clear, 1f - Mathf.Exp(-cfg.collisionReturnSharpness * dt));
            return head + dir * (length * pulledIn);
        }

        float Noise(float seed) => Mathf.PerlinNoise(noiseTime, seed) * 2f - 1f;

        void Apply(float dt)
        {
            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 pivot = smoothedPivot + Vector3.up * cfg.pivotHeight + Quaternion.Euler(0f, Yaw, 0f) * Vector3.right * cfg.shoulderOffset;
            Vector3 pos = pivot - rot * Vector3.forward * cfg.distance;
            // Looking up from low down would put the camera under the sand.
            pos.y = Mathf.Max(pos.y, smoothedPivot.y + cfg.groundClearance);
            pos = KeepClear(pos, dt);
            transform.SetPositionAndRotation(pos, rot);
        }
    }
}
