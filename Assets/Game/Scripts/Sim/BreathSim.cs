using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>One breath after another: drawn, held for a moment, lost. GunSim draws it while the trigger is held.</summary>
    public sealed class BreathSim
    {
        /// <summary>What a shot let go now would be.</summary>
        public struct Shot
        {
            public float damage, wobble, keeps;
            public int pierce;
            public bool timed, pastArmour;
        }

        float t;
        bool wasHeld;

        /// <summary>True from the first moment of drawing until the shot.</summary>
        public bool Drawing { get; private set; }
        /// <summary>0 to 1: how much air is in.</summary>
        public float Air { get; private set; }
        /// <summary>It's being held: the moment to let go.</summary>
        public bool Held { get; private set; }

        /// <summary>The moment has passed and it's running out.</summary>
        public bool Slipping { get; private set; }

        public event Action Started;
        /// <summary>Full, and held.</summary>
        public event Action Caught;
        /// <summary>Held too long. The next breath starts at once.</summary>
        public event Action Lost;

        public void Draw(BreathConfig cfg, float dt)
        {
            if (!Drawing)
            {
                Drawing = true;
                t = 0f;
                Started?.Invoke();
            }
            t += dt;
            float slipping = t - cfg.drawSeconds - cfg.heldSeconds;
            if (slipping >= cfg.slipSeconds)
            {
                t = 0f;
                slipping = -1f;
                Lost?.Invoke();
                Started?.Invoke();
            }
            Held = t >= cfg.drawSeconds && slipping <= 0f;
            Slipping = slipping > 0f;
            Air = slipping > 0f ? 1f - slipping / cfg.slipSeconds : Mathf.Clamp01(t / cfg.drawSeconds);
            if (Held && !wasHeld) Caught?.Invoke();
            wasHeld = Held;
        }

        /// <summary>Breathes out without a shot.</summary>
        public void Drop()
        {
            t = Air = 0f;
            Drawing = Held = Slipping = wasHeld = false;
        }

        public Shot Release(BreathConfig cfg) => new()
        {
            timed = Held,
            damage = Held ? cfg.timedDamage : Mathf.Lerp(cfg.damage.x, cfg.damage.y, Air),
            wobble = Held ? 0f : cfg.wobble * (1f - Air),
            pierce = Held ? cfg.timedPierce : 0,
            keeps = cfg.pierceKeeps,
            pastArmour = Held && cfg.timedPastArmour,
        };
    }
}
