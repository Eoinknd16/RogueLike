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
        public bool slidePressed;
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

        public PlayerMotor(PlayerConfig config) => cfg = config;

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
            dashCooldownLeft = Mathf.Max(0f, dashCooldownLeft - dt);
            slideBoostCooldownLeft = Mathf.Max(0f, slideBoostCooldownLeft - dt);
            timeSinceGrounded = grounded ? 0f : timeSinceGrounded + dt;
            timeSinceJumpPressed = input.jumpPressed ? 0f : timeSinceJumpPressed + dt;
            timeSinceSlidePressed = input.slidePressed ? 0f : timeSinceSlidePressed + dt;

            // Dash, also out of a slide.
            if (input.dashPressed && DashReady && State != MoveState.Dash)
                StartDash(input.wishDir, facing);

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
                Vertical = Mathf.Sqrt(2f * cfg.gravity * cfg.jumpHeight);
                timeSinceJumpPressed = float.MaxValue;
                timeSinceGrounded = float.MaxValue;
                Jumped?.Invoke();
            }

            switch (State)
            {
                case MoveState.Dash: UpdateDash(dt); break;
                case MoveState.Slide: UpdateSlide(dt, input.wishDir); break;
                default: UpdateRun(dt, input.wishDir, grounded); break;
            }

            Vertical -= cfg.gravity * dt;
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
                slideDir = Vector3.RotateTowards(slideDir, Flat(wishDir), cfg.slideSteerSpeed * Mathf.Deg2Rad * dt, 0f);
            slideSpeed = Mathf.Max(0f, slideSpeed - cfg.slideFriction * dt);
            Planar = slideDir * slideSpeed;

            // Ends when it runs out of speed or time, or slides off an edge. The speed carries on.
            bool offGround = timeSinceGrounded > cfg.coyoteTime;
            if (slideSpeed <= cfg.slideEndSpeed || slideTime >= cfg.slideMaxTime || offGround)
                State = MoveState.Run;
        }

        void UpdateRun(float dt, Vector3 wishDir, bool grounded)
        {
            bool steering = wishDir.sqrMagnitude > 0.01f;
            float speed = Speed;

            // Momentum: above run speed, bleed it off gradually and turn towards the stick,
            // unless you let go on the ground, which stops you as normal.
            if (speed > cfg.moveSpeed + 0.01f && (steering || !grounded))
            {
                float decel = grounded ? cfg.groundOverspeedDecel : cfg.airOverspeedDecel;
                float newSpeed = Mathf.Min(Mathf.Max(cfg.moveSpeed, speed - decel * dt), cfg.maxCarrySpeed);
                Vector3 dir = Planar / speed;
                if (steering)
                {
                    float turn = grounded ? cfg.overspeedTurnSpeed : cfg.airTurnSpeed;
                    dir = Vector3.RotateTowards(dir, Flat(wishDir), turn * Mathf.Deg2Rad * dt, 0f);
                }
                Planar = dir * newSpeed;
                return;
            }

            Vector3 target = wishDir * cfg.moveSpeed;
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
