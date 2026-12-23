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
            if (IsDead) Died?.Invoke();
        }
    }
}
