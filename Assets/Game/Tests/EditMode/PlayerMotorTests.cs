using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    public class PlayerMotorTests
    {
        const float Dt = 1f / 60f;
        PlayerConfig cfg;

        [SetUp]
        public void SetUp()
        {
            cfg = ScriptableObject.CreateInstance<PlayerConfig>();
            cfg.moveSpeed = 7f; cfg.acceleration = 60f; cfg.deceleration = 45f; cfg.turnSpeed = 900f;
            cfg.dashSpeed = 24f; cfg.dashDuration = 0.16f; cfg.dashCooldown = 1.2f;
            cfg.jumpHeight = 1.4f; cfg.gravity = 32f; cfg.groundStickVelocity = 2f;
            cfg.coyoteTime = 0.1f; cfg.jumpBufferTime = 0.12f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(cfg);

        static MotorInput Hold(Vector3 dir) => new() { wishDir = dir };

        PlayerMotor RunningForward(float seconds = 0.5f)
        {
            var m = new PlayerMotor(cfg);
            for (float t = 0; t < seconds; t += Dt) m.Tick(Dt, Hold(Vector3.forward), true, Vector3.forward);
            return m;
        }

        [Test]
        public void Slide_FromRun_BoostsAboveRunSpeed()
        {
            var m = RunningForward();
            Assert.AreEqual(cfg.moveSpeed, m.Speed, 0.01f);
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, slidePressed = true }, true, Vector3.forward);
            Assert.AreEqual(MoveState.Slide, m.State);
            Assert.Greater(m.Speed, cfg.moveSpeed + cfg.slideBoost - 0.5f);
        }

        [Test]
        public void Slide_NeedsSpeed_StandingStillDoesNothing()
        {
            var m = new PlayerMotor(cfg);
            m.Tick(Dt, new MotorInput { slidePressed = true }, true, Vector3.forward);
            Assert.AreEqual(MoveState.Run, m.State);
        }

        [Test]
        public void Slide_SlowsDownAndEnds()
        {
            var m = RunningForward();
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, slidePressed = true }, true, Vector3.forward);
            for (int i = 0; i < 120 && m.State == MoveState.Slide; i++) m.Tick(Dt, Hold(Vector3.forward), true, Vector3.forward);
            Assert.AreEqual(MoveState.Run, m.State);
        }

        [Test]
        public void SlideJump_KeepsSlideSpeedInTheAir()
        {
            var m = RunningForward();
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, slidePressed = true }, true, Vector3.forward);
            float slideSpeed = m.Speed;
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, jumpPressed = true }, true, Vector3.forward);
            Assert.AreEqual(MoveState.Run, m.State);
            Assert.Greater(m.Vertical, 0f);
            for (int i = 0; i < 18; i++) m.Tick(Dt, Hold(Vector3.forward), false, Vector3.forward);
            Assert.Greater(m.Speed, slideSpeed - 1f, "Momentum should carry through the air.");
        }

        [Test]
        public void SlideBoost_HasACooldown()
        {
            var m = RunningForward();
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, slidePressed = true }, true, Vector3.forward);
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, slidePressed = true }, true, Vector3.forward); // stand up
            Assert.AreEqual(MoveState.Run, m.State);
            float before = m.Speed;
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, slidePressed = true }, true, Vector3.forward);
            Assert.AreEqual(MoveState.Slide, m.State);
            Assert.LessOrEqual(m.Speed, before + 0.01f, "A second slide straight away gets no boost.");
        }

        [Test]
        public void DashIntoSlide_CancelsTheDash_CappedAtSlideMax()
        {
            var m = RunningForward();
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, dashPressed = true }, true, Vector3.forward);
            Assert.AreEqual(MoveState.Dash, m.State);
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, slidePressed = true }, true, Vector3.forward);
            Assert.AreEqual(MoveState.Slide, m.State);
            Assert.LessOrEqual(m.Speed, cfg.slideMaxSpeed + 0.01f);
            Assert.Greater(m.Speed, cfg.moveSpeed + 5f);
        }

        [Test]
        public void DashOutOfSlide_CancelsTheSlide_AndKeepsTheSpeedAfter()
        {
            var m = RunningForward();
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, slidePressed = true }, true, Vector3.forward);
            float slideSpeed = m.Speed;
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, dashPressed = true }, true, Vector3.forward);
            Assert.AreEqual(MoveState.Dash, m.State);
            for (int i = 0; i < 12; i++) m.Tick(Dt, Hold(Vector3.forward), true, Vector3.forward);
            Assert.AreEqual(MoveState.Run, m.State);
            Assert.Greater(m.Speed, cfg.moveSpeed + 1f, "Leaving the dash keeps the speed it started with.");
            Assert.LessOrEqual(m.Speed, slideSpeed);
        }

        [Test]
        public void Overspeed_BleedsOffGradually_NotInstantly()
        {
            var m = RunningForward();
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, slidePressed = true }, true, Vector3.forward);
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, slidePressed = true }, true, Vector3.forward); // stand up fast
            float fast = m.Speed;
            m.Tick(Dt, Hold(Vector3.forward), true, Vector3.forward);
            Assert.Greater(m.Speed, fast - 0.5f);
            for (int i = 0; i < 120; i++) m.Tick(Dt, Hold(Vector3.forward), true, Vector3.forward);
            Assert.AreEqual(cfg.moveSpeed, m.Speed, 0.05f);
        }

        [Test]
        public void SlidePressedJustBeforeLanding_SlidesOnLanding()
        {
            var m = RunningForward();
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, slidePressed = true }, false, Vector3.forward);
            Assert.AreEqual(MoveState.Run, m.State);
            m.Tick(Dt, Hold(Vector3.forward), true, Vector3.forward);
            Assert.AreEqual(MoveState.Slide, m.State);
        }
    }
}
