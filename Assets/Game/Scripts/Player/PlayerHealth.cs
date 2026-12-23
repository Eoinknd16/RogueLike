using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The player's health. Plain C#, so headless runs use it too.</summary>
    public sealed class PlayerHealth
    {
        public float Max { get; private set; }
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;
        /// <summary>Debug toggle. Blocks all damage.</summary>
        public bool Invincible { get; set; }
        /// <summary>Multiplier on incoming damage. Crab plates lower it.</summary>
        public float DamageMultiplier { get; set; } = 1f;

        /// <summary>Damage actually taken, after multipliers.</summary>
        public event Action<float> Damaged;
        public event Action Died;
        /// <summary>Asked as they'd be killed: true if somebody could still get them up.</summary>
        public Func<bool> Spared { get; set; }
        /// <summary>On the ground with nothing left, but not dead yet. Everything treats them as dead meanwhile.</summary>
        public bool Down { get; private set; }
        public event Action WentDown, GotUp;

        /// <summary>Somebody's got them up, with this share of their health.</summary>
        public void GetUp(float share)
        {
            if (!Down) return;
            Down = false;
            Current = Mathf.Clamp(Max * share, 1f, Max);
            GotUp?.Invoke();
        }

        /// <summary>Nobody did.</summary>
        public void GiveUp()
        {
            if (!Down) return;
            Down = false;
            Died?.Invoke();
        }

        /// <summary>Woken somewhere else, whole again.</summary>
        public void Wake() => (Down, Current) = (false, Max);

        public void Init(float maxHealth)
        {
            Max = maxHealth;
            Current = maxHealth;
        }

        /// <summary>A new maximum. What it adds is health you have; what it takes away only shortens the bar.</summary>
        public void Resize(float maxHealth)
        {
            if (maxHealth <= 0f || Mathf.Approximately(maxHealth, Max)) return;
            if (!IsDead) Current = Mathf.Clamp(Current + Mathf.Max(0f, maxHealth - Max), 1f, maxHealth);
            Max = maxHealth;
        }

        /// <summary>Carries health over from another world build.</summary>
        public void Restore(float current) => Current = Mathf.Clamp(current, 1f, Max);

        /// <summary>Gives health back, up to the maximum. Does nothing for the dead.</summary>
        public void Heal(float amount)
        {
            if (!IsDead && amount > 0f) Current = Mathf.Min(Max, Current + amount);
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || Invincible || amount <= 0f) return;
            float taken = Mathf.Min(Current, amount * DamageMultiplier);
            Current -= taken;
            Damaged?.Invoke(taken);
            if (!IsDead) return;
            if (Spared != null && Spared())
            {
                Down = true;
                WentDown?.Invoke();
            }
            else Died?.Invoke();
        }
    }
}
