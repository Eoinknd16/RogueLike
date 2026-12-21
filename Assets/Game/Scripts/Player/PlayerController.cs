using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Third-person movement: run relative to the camera, dash on a cooldown, jump.
    /// The body turns to face where it's moving. The gun aims on its own, so the
    /// player never needs to face enemies.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        PlayerConfig cfg;
        GameInput input;
        ThirdPersonCamera cam;
        CharacterController cc;

        Vector3 planarVelocity;
        float verticalVelocity;
        float dashTimeLeft;
        float dashCooldownLeft;
        Vector3 dashDirection;
        float timeSinceGrounded;
        float timeSinceJumpPressed = float.MaxValue;

        public bool ControlEnabled { get; set; } = true;
        public bool IsDashing => dashTimeLeft > 0f;
        /// <summary>Raised the moment a dash starts.</summary>
        public event System.Action Dashed;
        /// <summary>1 right after a dash, 0 when the dash is ready.</summary>
        public float DashCooldown01 => cfg.dashCooldown > 0f ? dashCooldownLeft / cfg.dashCooldown : 0f;
        public Vector3 Velocity => planarVelocity + Vector3.up * verticalVelocity;

        /// <summary>
        /// The body model's animator, if any. Gets a "Speed" float: 0 standing, 1 at run speed,
        /// above 1 while dashing.
        /// </summary>
        public Animator Animator { get; set; }

        /// <summary>Debug: when set, this bot moves and dashes the player instead of the input.</summary>
        public BotPlayer Autopilot { get; set; }
        static readonly int SpeedParam = Animator.StringToHash("Speed");

        public void Init(PlayerConfig config, GameInput gameInput, ThirdPersonCamera followCamera)
        {
            cfg = config;
            input = gameInput;
            cam = followCamera;
            cc = GetComponent<CharacterController>();
            cc.height = cfg.capsuleHeight;
            cc.radius = cfg.capsuleRadius;
            cc.center = Vector3.up * (cfg.capsuleHeight * 0.5f);
        }

        void Update()
        {
            if (cfg == null) return;
            float dt = Time.deltaTime;

            // Input direction on the ground plane, relative to the camera's yaw.
            Vector2 stick = ControlEnabled ? input.Move : Vector2.zero;
            Vector3 wishDir = Quaternion.Euler(0f, cam.Yaw, 0f) * new Vector3(stick.x, 0f, stick.y);
            bool dashPressed = ControlEnabled && input.DashPressed;

            // Debug autopilot: the pacing bot steers instead of the player.
            dashCooldownLeft = Mathf.Max(0f, dashCooldownLeft - dt);
            if (Autopilot != null && ControlEnabled)
            {
                var (move, dash) = Autopilot.Steer(dt, transform.position, dashCooldownLeft <= 0f);
                wishDir = move;
                dashPressed = dash;
            }

            // Dash.
            if (dashPressed && dashCooldownLeft <= 0f)
            {
                dashDirection = wishDir.sqrMagnitude > 0.01f ? wishDir.normalized : transform.forward;
                dashTimeLeft = cfg.dashDuration;
                dashCooldownLeft = cfg.dashCooldown;
                Dashed?.Invoke();
            }

            if (dashTimeLeft > 0f)
            {
                dashTimeLeft -= dt;
                // Leave the dash at run speed so it flows straight back into running.
                planarVelocity = dashDirection * (dashTimeLeft > 0f ? cfg.dashSpeed : cfg.moveSpeed);
            }
            else
            {
                Vector3 target = wishDir * cfg.moveSpeed;
                float rate = target.sqrMagnitude >= planarVelocity.sqrMagnitude ? cfg.acceleration : cfg.deceleration;
                planarVelocity = Vector3.MoveTowards(planarVelocity, target, rate * dt);
            }

            // Jump with coyote time and a short input buffer, so jumps don't get eaten.
            bool grounded = cc.isGrounded;
            timeSinceGrounded = grounded ? 0f : timeSinceGrounded + dt;
            timeSinceJumpPressed = ControlEnabled && input.JumpPressed ? 0f : timeSinceJumpPressed + dt;

            if (grounded && verticalVelocity < 0f)
                verticalVelocity = -cfg.groundStickVelocity;

            if (timeSinceJumpPressed <= cfg.jumpBufferTime && timeSinceGrounded <= cfg.coyoteTime && verticalVelocity <= 0f)
            {
                verticalVelocity = Mathf.Sqrt(2f * cfg.gravity * cfg.jumpHeight);
                timeSinceJumpPressed = float.MaxValue;
                timeSinceGrounded = float.MaxValue;
            }

            verticalVelocity -= cfg.gravity * dt;

            CollisionFlags flags = cc.Move((planarVelocity + Vector3.up * verticalVelocity) * dt);
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
                verticalVelocity = 0f;

            if (Animator != null)
                Animator.SetFloat(SpeedParam, cfg.moveSpeed > 0f ? planarVelocity.magnitude / cfg.moveSpeed : 0f);

            // Face the direction of travel.
            Vector3 face = planarVelocity;
            if (face.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(face, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, cfg.turnSpeed * dt);
            }
        }
    }
}
