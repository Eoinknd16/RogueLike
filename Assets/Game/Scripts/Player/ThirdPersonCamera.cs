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
        Vector3 targetVelocity, lastTargetPos;
        float pulledIn = 1f;   // fraction of the full camera line that is clear, eased back out after a hit
        /// <summary>Fraction of the camera line that is clear (1 = full distance). For tests.</summary>
        public float PulledIn => pulledIn;
        /// <summary>What the last sweep hit, for tests.</summary>
        public string LastBlocker { get; private set; }
        readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>The view narrowed to this share of its width, and how quickly it gets there. 1: normal.</summary>
        public float ZoomTo { get; set; } = 1f;
        public float ZoomSharpness { get; set; } = 8f;
        /// <summary>Where the zoom is now.</summary>
        public float Zoom { get; private set; } = 1f;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        // -1 left shoulder, 1 right; eased toward shoulderSide on a swap.
        float shoulder = 1f, shoulderSide = 1f;

        public void Init(CameraConfig config, GameInput gameInput, Transform followTarget)
        {
            cfg = config;
            input = gameInput;
            target = followTarget;
            Yaw = target.eulerAngles.y;
            Pitch = cfg.pitch;
            cam = GetComponent<Camera>();
            cam.fieldOfView = cfg.fieldOfView;
            if (cfg.nearClip > 0f) cam.nearClipPlane = cfg.nearClip;
            smoothedPivot = target.position;
            lastTargetPos = target.position;
            Apply(0f);
        }

        /// <summary>The target was moved somewhere else: cut there, don't fly.</summary>
        /// <param name="pitch">Up is negative. Null: the usual.</param>
        public void Warp(float yaw, float? pitch = null)
        {
            Yaw = Mathf.Repeat(yaw, 360f);
            Pitch = Mathf.Clamp(pitch ?? cfg.pitch, cfg.minPitch, cfg.maxPitch);
            smoothedPivot = lastTargetPos = target.position;
            targetVelocity = Vector3.zero;
            Mourning = false;
            grief = 0f;
            Zoom = ZoomTo = 1f;
            pulledIn = 1f;
            Physics.SyncTransforms();
            Apply(0f);
        }

        /// <summary>They're dead: it draws back and goes slowly round what's left. Until it's warped.</summary>
        public bool Mourning { get; set; }
        float grief;

        /// <summary>
        /// Something they're busy with: the camera comes round to where both can be seen from the side, and goes back
        /// when it's null. Where they're facing, and what's forwards, don't change.
        /// </summary>
        public Vector3? Beside { get; set; }
        /// <summary>Which side of them to see it from: 1 their right, -1 their left, 0 whichever's nearer.</summary>
        public float BesideFrom { get; set; }
        float beside, besideYaw, besideWants;
        Vector3 besideMiddle;
        bool wasBeside;

        void LookFromTheSide(float dt)
        {
            if (Beside is { } other)
            {
                Vector3 to = other - target.position, middle = Vector3.ProjectOnPlane(to, Vector3.up) * 0.5f;
                // Whichever side's nearer, and then it stays there.
                if (!wasBeside)
                {
                    float line = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, right = Mathf.DeltaAngle(Yaw, line + cfg.besideAngle), left = Mathf.DeltaAngle(Yaw, line - cfg.besideAngle);
                    // Looking off to their right, it's on their left.
                    besideWants = BesideFrom < 0f ? right : BesideFrom > 0f ? left : Mathf.Abs(right) < Mathf.Abs(left) ? right : left;
                }
                // Still on its way back from the last one: round to this one from there.
                float ease = beside <= 0f ? 1f : 1f - Mathf.Exp(-7f * dt);
                besideYaw = Mathf.Lerp(besideYaw, besideWants, ease);
                besideMiddle = Vector3.Lerp(besideMiddle, middle, ease);
            }
            wasBeside = Beside != null;
            beside = Mathf.MoveTowards(beside, Beside != null ? 1f : 0f, dt / Mathf.Max(0.05f, cfg.besideSeconds));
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

        /// <summary>How nearly the crosshair's on something hostile, 0 to 1. A stick turns slower for it.</summary>
        public float OnTarget { get; set; }
        /// <summary>How near is near.</summary>
        public float SlowsWithin => cfg != null ? cfg.stickSlowsWithin : 0f;

        /// <summary>The stick as it counts: gentle near the middle, all of it at the edge.</summary>
        public static Vector2 Bend(Vector2 stick, float curve)
        {
            float far = Mathf.Min(1f, stick.magnitude);
            return far < 1e-4f ? Vector2.zero : stick.normalized * Mathf.Pow(far, Mathf.Max(1f, curve));
        }

        void LateUpdate()
        {
            if (cfg == null || target == null) return;
            float dt = Time.deltaTime;
            if (cfg.shoulderSwap && input.ShoulderSwapPressed) shoulderSide = -shoulderSide;
            shoulder = Mathf.MoveTowards(shoulder, shoulderSide, cfg.shoulderSwapSpeed * dt);

            // Turning slows down with the view, so aiming feels the same.
            Zoom = Mathf.Lerp(Zoom, ZoomTo, 1f - Mathf.Exp(-ZoomSharpness * dt));
            if (Cursor.lockState == CursorLockMode.Locked)
                Yaw += input.LookMouse.x * cfg.mouseSensitivity * GameSettings.MouseSensitivity * Zoom;
            Vector2 stick = Bend(input.LookStick, cfg.stickCurve) * (1f - cfg.stickSlows * Mathf.Clamp01(OnTarget));
            Yaw += stick.x * cfg.stickYawSpeed * GameSettings.StickSensitivity * dt * Zoom;
            Yaw = Mathf.Repeat(Yaw, 360f);

            float ySign = cfg.invertY != GameSettings.InvertY ? 1f : -1f;
            if (Cursor.lockState == CursorLockMode.Locked)
                Pitch += input.LookMouse.y * cfg.mouseSensitivity * GameSettings.MouseSensitivity * ySign * Zoom;
            Pitch += stick.y * cfg.stickPitchSpeed * GameSettings.StickSensitivity * dt * ySign * Zoom;
            Pitch = Mathf.Clamp(Pitch, Mathf.Min(cfg.minPitch, cfg.maxPitch), Mathf.Max(cfg.minPitch, cfg.maxPitch));

            grief = Mathf.MoveTowards(grief, Mourning ? 1f : 0f, dt / Mathf.Max(0.1f, cfg.mournSeconds));
            if (Mourning)
            {
                ZoomTo = 1f;
                Yaw = Mathf.Repeat(Yaw + cfg.mournTurns * grief * dt, 360f);
                Pitch = Mathf.Lerp(Pitch, cfg.mournPitch, 1f - Mathf.Exp(-2.4f * grief * dt));
            }

            float t = 1f - Mathf.Exp(-cfg.followSharpness * dt);
            if (dt > 0f) targetVelocity = Vector3.Lerp(targetVelocity, (target.position - lastTargetPos) / dt, 1f - Mathf.Exp(-10f * dt));
            lastTargetPos = target.position;
            smoothedPivot = Vector3.Lerp(smoothedPivot, target.position, t);
            LookFromTheSide(dt);
            Apply(dt);
            cam.fieldOfView = cfg.fieldOfView * Zoom;

            if (feel != null)
            {
                fovExtra = Mathf.Lerp(fovExtra, 0f, 1f - Mathf.Exp(-feel.fovReturnSharpness * dt));
                cam.fieldOfView += fovExtra;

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

            float clear = Sweep(head, dir, length, cfg.collisionRadius);
            if (cfg.collisionLookahead > 0f && dt > 0f)
            {
                // Ease in toward what a fatter ball would hit, so the camera is already in by the time
                // the real sweep touches; the real sweep stays a hard limit.
                float soon = Mathf.Min(clear, FatSweep(head, dir, length));
                if (cfg.collisionPredict > 0f)
                {
                    // Where the head and camera will be shortly, at the scavenger's current velocity: slopes
                    // and walls it's heading into pull the camera in before they cut the line.
                    Vector3 ahead = targetVelocity * cfg.collisionPredict;
                    Vector3 head2 = head + ahead, line2 = pos + ahead - head2;
                    float len2 = line2.magnitude;
                    if (len2 > 1e-4f) soon = Mathf.Min(soon, Sweep(head2, line2 / len2, len2, cfg.collisionRadius));
                }
                float was = pulledIn;
                pulledIn = soon < pulledIn
                    ? Mathf.Lerp(pulledIn, soon, 1f - Mathf.Exp(-cfg.collisionPullSharpness * dt))
                    : Mathf.Lerp(pulledIn, soon, 1f - Mathf.Exp(-cfg.collisionReturnSharpness * dt));
                if (pulledIn > clear) pulledIn = Hurry(head, dir, length, was, clear, dt);
            }
            else pulledIn = clear < pulledIn || dt <= 0f ? clear : Mathf.Lerp(pulledIn, clear, 1f - Mathf.Exp(-cfg.collisionReturnSharpness * dt));
            return head + dir * (length * pulledIn);
        }

        // Something has cut the view. If the camera itself is in the open it glides in fast; a blocked view
        // for a few frames beats a jump. If it would be inside something, it snaps.
        float Hurry(Vector3 head, Vector3 dir, float length, float was, float clear, float dt)
        {
            if (cfg.collisionBlockedSpeed <= 0f) return clear;
            float next = Mathf.Max(clear, was - cfg.collisionBlockedSpeed * dt / length);
            return Physics.CheckSphere(head + dir * (length * next), cfg.collisionRadius, ~0, QueryTriggerInteraction.Ignore) ? clear : next;
        }

        // The early-warning sweep. A fat ball misses anything it starts inside (a wall right beside
        // the scavenger), so thin balls also run along four lines offset around the camera line; any
        // that start inside the wall skip it, but the others still see it coming.
        float FatSweep(Vector3 head, Vector3 dir, float length)
        {
            float clear = Sweep(head, dir, length, cfg.collisionRadius + cfg.collisionLookahead);
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            right = right.sqrMagnitude > 1e-4f ? right.normalized : Vector3.right;
            Vector3 up = Vector3.Cross(dir, right);
            float off = cfg.collisionLookahead;
            clear = Mathf.Min(clear, Sweep(head + right * off, dir, length, cfg.collisionRadius));
            clear = Mathf.Min(clear, Sweep(head - right * off, dir, length, cfg.collisionRadius));
            clear = Mathf.Min(clear, Sweep(head + up * off, dir, length, cfg.collisionRadius));
            clear = Mathf.Min(clear, Sweep(head - up * off, dir, length, cfg.collisionRadius));
            return clear;
        }

        // How far along the line (0 to 1) a ball of this radius gets before hitting the map.
        float Sweep(Vector3 head, Vector3 dir, float length, float radius)
        {
            float clear = 1f;
            int count = Physics.SphereCastNonAlloc(head, radius, dir, hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                // Skip the player's own body, and anything the ball already starts inside.
                if (h.distance <= 0f || h.collider.transform.IsChildOf(target)) continue;
                if (Mathf.Max(h.distance, cfg.collisionMinDistance) / length < clear) LastBlocker = h.collider.name;
                clear = Mathf.Min(clear, Mathf.Max(h.distance, cfg.collisionMinDistance) / length);
            }
            return clear;
        }

        float Noise(float seed) => Mathf.PerlinNoise(noiseTime, seed) * 2f - 1f;

        void Apply(float dt)
        {
            float b = Mathf.SmoothStep(0f, 1f, beside), yaw = Yaw + besideYaw * b;
            Quaternion rot = Quaternion.Euler(Mathf.Lerp(Pitch, cfg.besidePitch, b), yaw, 0f);
            // Looking up, it comes in close over the shoulder, so the player isn't standing in the way.
            float up = Pitch < 0f && cfg.minPitch < 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Pitch / cfg.minPitch * 1.4f)) : 0f;
            float side = Mathf.Lerp(cfg.shoulderOffset, cfg.lookUpShoulder, up), back = Mathf.Lerp(cfg.distance, cfg.lookUpDistance, up);
            float g = Mathf.SmoothStep(0f, 1f, grief);
            back = Mathf.Lerp(Mathf.Lerp(back, cfg.mournDistance, g), cfg.besideDistance, b);
            float high = Mathf.Lerp(Mathf.Lerp(cfg.pivotHeight + cfg.lookUpRise * up, cfg.mournHeight, g), cfg.besideHeight, b);
            Vector3 pivot = smoothedPivot + Vector3.up * high + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (Mathf.Lerp(side * shoulder, cfg.mournSide, g) * (1f - b)) + besideMiddle * b;
            Vector3 pos = pivot - rot * Vector3.forward * back;
            // It never goes under the sand: it slides up its own line of sight instead, so what you aim at stays put.
            float floor = smoothedPivot.y + cfg.groundClearance;
            if (pos.y < floor && pivot.y > floor) pos = Vector3.Lerp(pivot, pos, (pivot.y - floor) / (pivot.y - pos.y));
            pos = KeepClear(pos, dt);
            transform.SetPositionAndRotation(pos, rot);
        }
    }
}
