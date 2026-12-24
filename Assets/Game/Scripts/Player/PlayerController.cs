using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Third-person movement: run relative to the camera, dash, slide and jump, with momentum
    /// that carries between them (the rules live in <see cref="PlayerMotor"/>). The body turns
    /// to face where it's moving; CharacterAnimator does the rest of the animation. While the player aims, the body
    /// faces the camera's direction instead.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour, IMover
    {
        PlayerConfig cfg;
        public float Gravity => cfg != null ? cfg.gravity : 32f;
        /// <summary>Share of their speed they have while they're shooting.</summary>
        public float FiringPace => cfg != null ? cfg.firingPace : 1f;
        GameInput input;
        ThirdPersonCamera cam;
        CharacterController cc;

        public PlayerMotor Motor { get; private set; }
        public bool ControlEnabled { get; set; } = true;
        public bool Fallen { get; set; }
        public bool Kneeling { get; set; }
        public bool Drinking { get; set; }
        public bool IsDashing => Motor != null && Motor.State == MoveState.Dash;
        public bool IsSliding => Motor != null && Motor.State == MoveState.Slide;
        /// <summary>Raised the moment a dash starts.</summary>
        public event System.Action Dashed;
        /// <summary>Raised the moment a slide starts.</summary>
        public event System.Action Slid;
        /// <summary>1 right after a dash, 0 when the dash is ready.</summary>
        public float DashCooldown01 => Motor != null ? Motor.DashCooldown01 : 0f;
        public Vector3 Velocity => Motor != null ? Motor.Velocity : Vector3.zero;

        /// <summary>
        /// The body model's animator, if any. Gets a "Speed" float: 0 standing, 1 at run speed,
        /// above 1 while dashing. 0 while sliding, so the body holds still as it leans.
        /// </summary>
        public Animator Animator { get; set; }

        /// <summary>Debug: when set, this bot moves and dashes the player instead of the input.</summary>
        public BotPlayer Autopilot { get; set; }
        public GameInput Input => input;
        /// <summary>While set, the body turns to face where the camera looks (aiming) instead of where it moves.</summary>
        public bool FaceAim { get; set; }
        /// <summary>Somewhere they're facing whatever the camera's doing. Null: the usual way.</summary>
        public Vector3? LookHere { get; set; }
        /// <summary>Debug and tests: when set, replaces player input entirely.</summary>
        public System.Func<MotorInput> InputOverride { get; set; }
        /// <summary>Campaign controls: sprint and a separate dodge button instead of Shift dashing.</summary>
        bool campaign;
        bool sprintLatched;

        static readonly int SpeedParam = Animator.StringToHash("Speed");

        public void Init(PlayerConfig config, GameInput gameInput, ThirdPersonCamera followCamera, bool campaignControls = false)
        {
            cfg = config;
            input = gameInput;
            cam = followCamera;
            cc = GetComponent<CharacterController>();
            cc.height = cfg.capsuleHeight;
            cc.radius = cfg.capsuleRadius;
            cc.center = Vector3.up * (cfg.capsuleHeight * 0.5f);
            cc.stepOffset = Mathf.Min(cfg.stepOffset, cfg.capsuleHeight * 0.5f);
            cc.slopeLimit = cfg.slopeLimit;
            campaign = campaignControls;

            Motor = new PlayerMotor(cfg);
            Motor.Dashed += () => Dashed?.Invoke();
            Motor.Slid += () => Slid?.Invoke();

        }

        /// <summary>Puts the player somewhere else at once, standing still, with the camera behind them.</summary>
        public void Warp(Vector3 feet, float yaw)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
            cc.enabled = true;
            Motor.Halt();
            cam.Warp(yaw);
        }

        /// <summary>How steep the ground under the player is, degrees. Keeps the last value in the air.</summary>
        public float GroundSlope { get; private set; }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y > 0.3f && hit.point.y < transform.position.y + cfg.capsuleRadius) GroundSlope = Vector3.Angle(hit.normal, Vector3.up);
        }

        void Update()
        {
            if (cfg == null) return;
            float dt = Time.deltaTime;

            // Input direction on the ground plane, relative to the camera's yaw.
            Vector2 stick = ControlEnabled ? input.Move : Vector2.zero;
            var frame = new MotorInput
            {
                wishDir = Quaternion.Euler(0f, cam.Yaw, 0f) * new Vector3(stick.x, 0f, stick.y),
                dashPressed = ControlEnabled && (campaign ? input.DodgePressed : input.DashPressed),
                jumpPressed = ControlEnabled && input.JumpPressed,
                jumpHeld = ControlEnabled && input.JumpHeld,
                slidePressed = ControlEnabled && input.SlidePressed,
            };
            if (campaign)
            {
                // A pad clicks the stick to sprint until it stops or runs dry; the keyboard holds Shift.
                if (ControlEnabled && input.SprintTogglePressed) sprintLatched = !sprintLatched;
                if (stick.sqrMagnitude < 0.04f || Motor.Exhausted) sprintLatched = false;
                frame.sprintHeld = ControlEnabled && (input.SprintHeld || sprintLatched);
            }

            // Debug autopilot: the pacing bot steers instead of the player.
            if (Autopilot != null && ControlEnabled)
            {
                var (move, dash) = Autopilot.Steer(dt, transform.position, Motor.DashReady);
                frame.wishDir = move;
                frame.dashPressed = dash;
            }

            if (InputOverride != null) frame = InputOverride();
            Motor.Tick(dt, frame, cc.isGrounded, transform.forward);
            CollisionFlags flags = cc.Move(Motor.Velocity * dt);
            if ((flags & CollisionFlags.Above) != 0) Motor.HitCeiling();

            if (Animator != null)
                Animator.SetFloat(SpeedParam, IsSliding || cfg.moveSpeed <= 0f ? 0f : Motor.Speed / cfg.moveSpeed);

            // Face where the camera looks while aiming, otherwise the direction of travel.
            Vector3 face = LookHere is { } here ? Vector3.ProjectOnPlane(here - transform.position, Vector3.up) : FaceAim && Autopilot == null ? Quaternion.Euler(0f, cam.Yaw, 0f) * Vector3.forward : Motor.Planar;
            if (face.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(face, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, cfg.turnSpeed * dt);
            }
        }
    }
}
