using NUnit.Framework;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>Campaign movement: sprint, stamina, the dodge's cost and opening invulnerability.</summary>
    public class CampaignMovementTests
    {
        const float Dt = 1f / 60f;
        PlayerConfig cfg;

        [SetUp]
        public void SetUp()
        {
            cfg = ScriptableObject.CreateInstance<PlayerConfig>();
            cfg.moveSpeed = 6f; cfg.acceleration = 60f; cfg.deceleration = 45f; cfg.turnSpeed = 900f;
            cfg.dashSpeed = 20f; cfg.dashDuration = 0.3f; cfg.dashCooldown = 0.4f;
            cfg.jumpHeight = 1.4f; cfg.gravity = 32f; cfg.groundStickVelocity = 2f;
            cfg.coyoteTime = 0.1f; cfg.jumpBufferTime = 0.12f;
            cfg.groundOverspeedDecel = 10f; cfg.maxCarrySpeed = 18f;
            cfg.sprintSpeed = 9f; cfg.staminaMax = 100f; cfg.dodgeCost = 25f; cfg.sprintDrain = 20f;
            cfg.staminaRegen = 40f; cfg.staminaRegenDelay = 0.5f; cfg.sprintResume = 30f; cfg.dodgeInvulnerable = 0.2f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(cfg);

        static MotorInput Run(bool sprint = false) => new() { wishDir = Vector3.forward, sprintHeld = sprint };

        static void For(PlayerMotor m, float seconds, MotorInput input)
        {
            for (float t = 0; t < seconds; t += Dt) m.Tick(Dt, input, true, Vector3.forward);
        }

        [Test]
        public void Sprint_IsFasterAndDrainsStamina()
        {
            var m = new PlayerMotor(cfg);
            For(m, 0.5f, Run());
            Assert.AreEqual(6f, m.Speed, 0.05f);
            For(m, 1f, Run(sprint: true));
            Assert.AreEqual(9f, m.Speed, 0.05f);
            Assert.IsTrue(m.Sprinting);
            Assert.Less(m.Stamina, 85f);
        }

        [Test]
        public void Sprint_RunsDryThenWaitsForStamina()
        {
            var m = new PlayerMotor(cfg);
            For(m, 5.1f, Run(sprint: true));
            Assert.IsTrue(m.Exhausted);
            Assert.IsFalse(m.Sprinting);
            For(m, 0.4f, Run(sprint: true));
            Assert.IsFalse(m.Sprinting, "Holding sprint does nothing until it refills.");
            Assert.AreEqual(6f, m.Speed, 0.2f, "Back to running speed while exhausted.");
            For(m, 2f, Run());
            Assert.IsFalse(m.Exhausted, "Recovers after resting.");
        }

        [Test]
        public void Dodge_CostsStaminaAndStartsInvulnerable()
        {
            var m = new PlayerMotor(cfg);
            m.Tick(Dt, new MotorInput { wishDir = Vector3.forward, dashPressed = true }, true, Vector3.forward);
            Assert.AreEqual(MoveState.Dash, m.State);
            Assert.AreEqual(75f, m.Stamina, 0.01f);
            Assert.IsTrue(m.Invulnerable);
            For(m, 0.25f, Run());
            Assert.IsFalse(m.Invulnerable, "Only the opening of the dodge.");
        }

        [Test]
        public void Dodge_NeedsSomeStamina()
        {
            var m = new PlayerMotor(cfg);
            for (int i = 0; i < 4; i++)
            {
                m.Tick(Dt, new MotorInput { dashPressed = true }, true, Vector3.forward);
                For(m, 0.45f, new MotorInput());   // past the cooldown, inside the refill delay
            }
            Assert.AreEqual(0f, m.Stamina, 0.01f);
            m.Tick(Dt, new MotorInput { dashPressed = true }, true, Vector3.forward);
            Assert.AreNotEqual(MoveState.Dash, m.State);
        }

        [Test]
        public void Survival_ConfigHasNoStaminaOrSprint()
        {
            cfg.sprintSpeed = 0f; cfg.staminaMax = 0f; cfg.dodgeInvulnerable = 0f;
            var m = new PlayerMotor(cfg);
            For(m, 1f, Run(sprint: true));
            Assert.AreEqual(6f, m.Speed, 0.05f);
            Assert.IsFalse(m.UsesStamina);
            m.Tick(Dt, new MotorInput { dashPressed = true }, true, Vector3.forward);
            Assert.AreEqual(MoveState.Dash, m.State);
            Assert.IsFalse(m.Invulnerable);
        }
    }
}
