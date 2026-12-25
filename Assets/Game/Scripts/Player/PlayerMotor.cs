using System;
using UnityEngine;

namespace Roguelike
{
    public enum MoveState
    {
        Run,
        Dash,
        Slide,
    }

    /// <summary>One frame of movement input. Directions are on the ground plane.</summary>
    public struct MotorInput
    {
        /// <summary>Camera-relative stick direction, length 0 to 1.</summary>
        public Vector3 wishDir;
        public bool dashPressed;
        public bool jumpPressed;
        /// <summary>Jump held down. Keeps a flight going.</summary>
        public bool jumpHeld;
        public bool slidePressed;
        /// <summary>Sprint held (campaign).</summary>
        public bool sprintHeld;
    }

    /// <summary>
    /// The player's movement rules as plain C#, so they can be tested without a scene.
    /// Run, dash, jump and slide, with momentum: speed above run speed bleeds off gradually
    /// instead of snapping back, so moves chain. Cancels: jump or dash out of a slide,
    /// slide out of a dash, and slide again to stand up.
    /// The caller moves the CharacterController by <see cref="Velocity"/> each frame.
    /// </summary>
    public sealed class PlayerMotor
    {
        readonly PlayerConfig cfg;

        public Vector3 Planar;
        public float Vertical;
        public MoveState State { get; private set; }
        public bool Grounded { get; private set; }

        float dashTimeLeft;
        float dashCooldownLeft;
        float dashExitSpeed;
        Vector3 dashDir;

        float slideSpeed;
        float slideTime;
        Vector3 slideDir;
        float slideBoostCooldownLeft;

        float timeSinceGrounded = float.MaxValue;
        float timeSinceJumpPressed = float.MaxValue;
        float timeSinceSlidePressed = float.MaxValue;

        public event Action Dashed;
        public event Action Slid;
        public event Action Jumped;
        /// <summary>A jump in mid-air (wings).</summary>
        public event Action AirJumped;
        /// <summary>Touched down after a jump or fall. The downward speed at impact, m/s.</summary>
        public event Action<float> Landed;

        /// <summary>Wings: extra jumps allowed in mid-air, refilled on landing.</summary>
        public int AirJumps { get; set; }
        /// <summary>Wings: height of each mid-air jump, metres.</summary>
        public float AirJumpHeight { get; set; }
        /// <summary>Wings: extra dashes allowed in mid-air while the dash is cooling down, refilled on landing.</summary>
        public int AirDashes { get; set; }
        /// <summary>Wings: seconds of flight per trip into the air (hold jump once airborne), and the climb speed, m/s.</summary>
        public float FlightSeconds { get; set; }
        public float FlightLift { get; set; }
        /// <summary>True while flying.</summary>
        public bool Flying { get; private set; }
        /// <summary>Flight left this trip, 0 to 1.</summary>
        public float Flight01 => FlightSeconds > 0f ? flightLeft / FlightSeconds : 0f;

        /// <summary>Multiple of the normal jump height, set by whoever knows the ground (cactus legs on a slope).</summary>
        public float JumpScale { get; set; } = 1f;

        int airJumpsLeft, airDashesLeft;
        float flightLeft;
        bool wasGrounded = true;
        float lastVertical;

        /// <summary>Stamina now, and 0 to 1 of the pool. Always full when the config has no stamina.</summary>
        public float Stamina { get; private set; }
        public float Stamina01 => cfg.staminaMax > 0f ? Stamina / StaminaMax : 1f;
        float StaminaMax => cfg.staminaMax + staminaBonus;
        float staminaBonus, sprintBonus, dodgeSaving;

        /// <summary>What the character's attributes add: stamina, a share of sprint speed, and a share off a dodge's cost.</summary>
        public void SetStats(float extraStamina, float fasterSprint, float cheaperDodge)
        {
            if (cfg.staminaMax > 0f) Stamina = Mathf.Clamp(Stamina + Mathf.Max(0f, extraStamina - staminaBonus), 0f, cfg.staminaMax + extraStamina);
            (staminaBonus, sprintBonus, dodgeSaving) = (extraStamina, fasterSprint, cheaperDodge);
        }
        /// <summary>Choices at 20 points: jumps in mid-air on top of any wings, free seconds at the start of a sprint, how much harder a slide steers, and a dodge's opening times this.</summary>
        public int AirSteps { get; set; }
        public float FreeSprint { get; set; }
        public float FreeSlide { get; set; }
        public float DodgeOpening { get; set; } = 1f;
        float sprintFor;
        float DodgeCost => cfg.dodgeCost * (1f - Mathf.Clamp01(dodgeSaving));
        public bool UsesStamina => cfg.staminaMax > 0f;
        /// <summary>Held to this share of walking speed, with no sprinting (steadying a gun). 1: free.</summary>
        public float Pace { get; set; } = 1f;
        /// <summary>Sprinting this frame.</summary>
        public bool Sprinting { get; private set; }
        /// <summary>Share of its usual speed their stamina comes back at.</summary>
        public float Breath { get; set; } = 1f;
        /// <summary>Ran out of stamina; sprint waits until it refills to the resume level.</summary>
        public bool Exhausted { get; private set; }
        /// <summary>In the opening of a dodge, when hits don't land.</summary>
        public bool Invulnerable => State == MoveState.Dash && cfg.dodgeInvulnerable > 0f && cfg.dashDuration - dashTimeLeft < cfg.dodgeInvulnerable * DodgeOpening;
        float sinceSpent = float.MaxValue;

        public PlayerMotor(PlayerConfig config)
        {
            cfg = config;
            Stamina = cfg.staminaMax;
        }

        // Spends stamina. False if there is none (only when the config uses stamina).
        bool Spend(float amount)
        {
            if (cfg.staminaMax <= 0f) return true;
            if (Stamina <= 0f) return false;
            Stamina = Mathf.Max(0f, Stamina - amount);
            sinceSpent = 0f;
            if (Stamina <= 0f) Exhausted = true;
            return true;
        }

        // Sprint drain, refill after a pause, and the exhausted lockout.
        void UpdateStamina(float dt, MotorInput input, bool grounded)
        {
            bool wantSprint = cfg.sprintSpeed > 0f && input.sprintHeld && input.wishDir.sqrMagnitude > 0.25f && State == MoveState.Run && !Exhausted;
            Sprinting = wantSprint && Pace >= 1f && (cfg.staminaMax <= 0f || Stamina > 0f);
            if (cfg.staminaMax <= 0f) return;
            sinceSpent += dt;
            sprintFor = Sprinting ? sprintFor + dt : 0f;
            if (Sprinting && grounded && sprintFor > FreeSprint) Spend(cfg.sprintDrain * dt);
            else if (sinceSpent >= cfg.staminaRegenDelay) Stamina = Mathf.Min(StaminaMax, Stamina + cfg.staminaRegen * Breath * dt);
            if (Exhausted && Stamina >= Mathf.Min(cfg.sprintResume, cfg.staminaMax)) Exhausted = false;
            if (Exhausted) Sprinting = false;
        }

        public Vector3 Velocity => Planar + Vector3.up * Vertical;
        public float Speed => Planar.magnitude;
        /// <summary>Off the ground for longer than coyote time. Steadier than Grounded, which flickers at speed.</summary>
        public bool Airborne => timeSinceGrounded > cfg.coyoteTime;
        public bool DashReady => dashCooldownLeft <= 0f;
        public float DashCooldown01 => cfg.dashCooldown > 0f ? dashCooldownLeft / cfg.dashCooldown : 0f;

        /// <param name="facing">Direction to dash or slide in when there's no input or speed.</param>
        public void Tick(float dt, MotorInput input, bool grounded, Vector3 facing)
        {
            Grounded = grounded;
            if (grounded)
            {
                if (!wasGrounded && timeSinceGrounded > cfg.coyoteTime) Landed?.Invoke(-lastVertical);
                airJumpsLeft = AirJumps + AirSteps;
                airDashesLeft = AirDashes;
                flightLeft = FlightSeconds;
            }
            wasGrounded = grounded;
            if (pull is { } along)
            {
                pull = null;
                Planar = new Vector3(along.x, 0f, along.z);
                Vertical = along.y;
                lastVertical = 0f;
                flungLeft = 0f;
                timeSinceGrounded = cfg.coyoteTime + dt;
                Flying = Sprinting = false;
                State = MoveState.Run;
                return;
            }
            dashCooldownLeft = Mathf.Max(0f, dashCooldownLeft - dt);
            slideBoostCooldownLeft = Mathf.Max(0f, slideBoostCooldownLeft - dt);
            timeSinceGrounded = grounded ? 0f : timeSinceGrounded + dt;
            timeSinceJumpPressed = input.jumpPressed ? 0f : timeSinceJumpPressed + dt;
            timeSinceSlidePressed = input.slidePressed ? 0f : timeSinceSlidePressed + dt;

            // Dash, also out of a slide. In the air, wings give extra dashes while it cools down.
            if (input.dashPressed && State != MoveState.Dash)
            {
                if (DashReady) { if (Spend(DodgeCost)) StartDash(input.wishDir, facing); }
                else if (!grounded && airDashesLeft > 0 && Spend(DodgeCost))
                {
                    airDashesLeft--;
                    float cool = dashCooldownLeft;
                    StartDash(input.wishDir, facing);
                    dashCooldownLeft = cool;
                }
            }

            // Slide: pressing again stands up. Otherwise start one on the ground, from a run
            // that's fast enough or out of a dash. Buffered, so a press just before landing counts.
            if (input.slidePressed && State == MoveState.Slide)
            {
                State = MoveState.Run;
                timeSinceSlidePressed = float.MaxValue;
            }
            else if (timeSinceSlidePressed <= cfg.slideBufferTime && grounded && State != MoveState.Slide
                     && (State == MoveState.Dash || Speed >= cfg.slideMinSpeed))
            {
                StartSlide(input.wishDir, facing);
            }

            // Jump, with coyote time and a buffer. Out of a slide it keeps the slide's speed.
            if (grounded && Vertical < 0f) Vertical = -cfg.groundStickVelocity;
            if (timeSinceJumpPressed <= cfg.jumpBufferTime && timeSinceGrounded <= cfg.coyoteTime && Vertical <= 0f)
            {
                if (State == MoveState.Slide)
                {
                    Planar = slideDir * Mathf.Min(slideSpeed + cfg.slideJumpBoost, cfg.maxCarrySpeed);
                    State = MoveState.Run;
                }
                Vertical = Mathf.Sqrt(2f * cfg.gravity * cfg.jumpHeight * JumpScale);
                timeSinceJumpPressed = float.MaxValue;
                timeSinceGrounded = float.MaxValue;
                Jumped?.Invoke();
            }
            // Wings: a jump in mid-air.
            else if (input.jumpPressed && Airborne && airJumpsLeft > 0)
            {
                airJumpsLeft--;
                Vertical = Mathf.Sqrt(2f * cfg.gravity * Mathf.Max(AirSteps > 0 ? cfg.jumpHeight : 0.1f, AirJumpHeight));
                timeSinceJumpPressed = float.MaxValue;
                AirJumped?.Invoke();
            }

            // Wings: hold jump in the air (once the jumps are spent or while falling) to fly.
            Flying = !grounded && Airborne && input.jumpHeld && flightLeft > 0f && (airJumpsLeft == 0 || Vertical < 0f) && !input.jumpPressed;
            if (Flying)
            {
                flightLeft = Mathf.Max(0f, flightLeft - dt);
                Vertical = Mathf.MoveTowards(Vertical, FlightLift, cfg.gravity * 2f * dt) + cfg.gravity * dt;   // gravity below is cancelled
            }

            UpdateStamina(dt, input, grounded);

            if (flungLeft > 0f)
            {
                flungLeft -= dt;
                flungFor += dt;
                if (State == MoveState.Dash || grounded && flungFor > 0.15f) flungLeft = 0f;
                else Planar = flung;
            }
            if (flungLeft <= 0f) switch (State)
            {
                case MoveState.Dash: UpdateDash(dt); break;
                case MoveState.Slide: UpdateSlide(dt, input.wishDir); break;
                default: UpdateRun(dt, input.wishDir, grounded); break;
            }

            Vertical -= cfg.gravity * dt;
            lastVertical = Vertical;
        }

        /// <summary>A shove (knockback): adds to the ground speed and lifts at least this much.</summary>
        public void Push(Vector3 velocity)
        {
            Planar += new Vector3(velocity.x, 0f, velocity.z);
            if (velocity.y > 0f) Vertical = Mathf.Max(Vertical, velocity.y);
            if (State == MoveState.Slide) State = MoveState.Run;
        }

        /// <summary>Thrown: goes exactly this way for this long, unless they land or dodge out of it.</summary>
        public void Fling(Vector3 velocity, float seconds)
        {
            Vertical = velocity.y;
            flung = Planar = new Vector3(velocity.x, 0f, velocity.z);
            flungLeft = seconds;
            flungFor = 0f;
            State = MoveState.Run;
            timeSinceGrounded = float.MaxValue;   // no jumping out of it
            airJumpsLeft = AirJumps + AirSteps;
            airDashesLeft = AirDashes;
            dashCooldownLeft = 0f;
        }
        Vector3 flung;
        float flungLeft, flungFor;

        /// <summary>Hauled along by something: for this frame, exactly this way, with nothing to say about it.</summary>
        public void Pull(Vector3 velocity) => pull = velocity;
        Vector3? pull;

        /// <summary>
        /// Somebody else's, going by what's heard from them: no rules, only what it's doing, so the same animation works.
        /// </summary>
        public void Follow(Vector3 velocity, bool airborne, MoveState state)
        {
            bool jumped = airborne && !Airborne && velocity.y > 1f, dashed = state == MoveState.Dash && State != state, slid = state == MoveState.Slide && State != state;
            Planar = new Vector3(velocity.x, 0f, velocity.z);
            Vertical = airborne ? velocity.y : 0f;
            timeSinceGrounded = airborne ? cfg.coyoteTime + 1f : 0f;
            (Grounded, State) = (!airborne, state);
            if (jumped) Jumped?.Invoke();
            if (dashed) Dashed?.Invoke();
            if (slid) Slid?.Invoke();
        }

        /// <summary>Stops dead, for being moved somewhere else.</summary>
        public void Halt()
        {
            Planar = Vector3.zero;
            Vertical = 0f;
            flungLeft = 0f;
            if (State != MoveState.Run) State = MoveState.Run;
        }

        /// <summary>Call when the controller bumped its head, so the jump stops rising.</summary>
        public void HitCeiling()
        {
            if (Vertical > 0f) Vertical = 0f;
        }

        void StartDash(Vector3 wishDir, Vector3 facing)
        {
            dashDir = Flat(wishDir.sqrMagnitude > 0.01f ? wishDir : facing);
            // Leaving the dash keeps whatever speed you came in with, if that beats running.
            dashExitSpeed = Mathf.Clamp(Speed, cfg.moveSpeed, cfg.maxCarrySpeed);
            dashTimeLeft = cfg.dashDuration;
            dashCooldownLeft = cfg.dashCooldown;
            State = MoveState.Dash;
            Dashed?.Invoke();
        }

        void UpdateDash(float dt)
        {
            dashTimeLeft -= dt;
            if (dashTimeLeft > 0f)
            {
                Planar = dashDir * cfg.dashSpeed;
                return;
            }
            Planar = dashDir * dashExitSpeed;
            State = MoveState.Run;
        }

        void StartSlide(Vector3 wishDir, Vector3 facing)
        {
            float speed = Speed;
            slideDir = speed > 0.5f ? Planar / speed : Flat(wishDir.sqrMagnitude > 0.01f ? wishDir : facing);
            if (slideBoostCooldownLeft <= 0f)
            {
                speed += cfg.slideBoost;
                slideBoostCooldownLeft = cfg.slideBoostCooldown;
            }
            slideSpeed = Mathf.Min(speed, cfg.slideMaxSpeed);
            slideTime = 0f;
            dashTimeLeft = 0f;
            timeSinceSlidePressed = float.MaxValue;
            State = MoveState.Slide;
            Planar = slideDir * slideSpeed;
            Slid?.Invoke();
        }

        void UpdateSlide(float dt, Vector3 wishDir)
        {
            slideTime += dt;
            if (wishDir.sqrMagnitude > 0.01f)
                slideDir = Vector3.RotateTowards(slideDir, Flat(wishDir), cfg.slideSteerSpeed * (1f + FreeSlide) * Mathf.Deg2Rad * dt, 0f);
            slideSpeed = Mathf.Max(0f, slideSpeed - cfg.slideFriction / (1f + FreeSlide * 0.5f) * dt);
            Planar = slideDir * slideSpeed;

            // Ends when it runs out of speed or time, or slides off an edge. The speed carries on.
            bool offGround = timeSinceGrounded > cfg.coyoteTime;
            if (slideSpeed <= cfg.slideEndSpeed || slideTime >= cfg.slideMaxTime * (1f + FreeSlide * 0.5f) || offGround)
                State = MoveState.Run;
        }

        void UpdateRun(float dt, Vector3 wishDir, bool grounded)
        {
            float runSpeed = Sprinting ? cfg.sprintSpeed * (1f + sprintBonus) : cfg.moveSpeed * Pace;
            bool steering = wishDir.sqrMagnitude > 0.01f;
            float speed = Speed;

            // Momentum: above run speed, bleed it off gradually and turn towards the stick,
            // unless you let go on the ground, which stops you as normal.
            if (speed > runSpeed + 0.01f && (steering || !grounded))
            {
                float decel = grounded ? cfg.groundOverspeedDecel : cfg.airOverspeedDecel;
                float newSpeed = Mathf.Min(Mathf.Max(runSpeed, speed - decel * dt), cfg.maxCarrySpeed);
                Vector3 dir = Planar / speed;
                if (steering)
                {
                    float turn = grounded ? cfg.overspeedTurnSpeed : cfg.airTurnSpeed;
                    dir = Vector3.RotateTowards(dir, Flat(wishDir), turn * Mathf.Deg2Rad * dt, 0f);
                }
                Planar = dir * newSpeed;
                return;
            }

            Vector3 target = wishDir * runSpeed;
            float rate = target.sqrMagnitude >= Planar.sqrMagnitude ? cfg.acceleration : cfg.deceleration;
            if (!grounded) rate *= cfg.airControl;
            Planar = Vector3.MoveTowards(Planar, target, rate * dt);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }
}
