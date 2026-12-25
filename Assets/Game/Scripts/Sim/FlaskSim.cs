using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The healing flask (campaign): a few swigs between tables. Drinking takes a moment, and slows you down while it does.</summary>
    public sealed class FlaskSim
    {
        readonly PlayerHealth health;
        readonly float share, slowest;
        float left, seconds;

        public int Most { get; private set; }
        public int Left { get; private set; }
        public bool Drinking => left > 0f;
        /// <summary>A swig was taken.</summary>
        public event Action Drunk;
        /// <summary>They want one for something besides being hurt (they're dry).</summary>
        public Func<bool> Thirsty { get; set; }

        /// <param name="shareHealed">Of full health, from each swig.</param>
        public FlaskSim(PlayerHealth playerHealth, int swigs, float shareHealed, float drinkSeconds)
        {
            health = playerHealth;
            Most = Left = Mathf.Max(0, swigs);
            share = shareHealed;
            slowest = seconds = Mathf.Max(0.05f, drinkSeconds);
        }

        /// <summary>Easier to get at: a swig takes this share less time.</summary>
        public void Ease(float less) => seconds = Mathf.Max(0.05f, slowest * (1f - Mathf.Clamp01(less)));

        /// <summary>One swig's worth gone, or back.</summary>
        public bool Lose()
        {
            if (Left <= 0) return false;
            Left--;
            return true;
        }

        public void Regain() => Left = Mathf.Min(Most, Left + 1);

        public void Fill() => Left = Most;

        /// <summary>A bigger flask. The new room comes full.</summary>
        public void Hold(int swigs)
        {
            Left = Mathf.Clamp(Left + swigs - Most, 0, swigs);
            Most = swigs;
        }

        /// <summary>Starts a swig. False with none left, already drinking, dead or in no need of it.</summary>
        public bool Drink()
        {
            if (Left <= 0 || Drinking || health.IsDead || health.Current >= health.Max - 0.01f && Thirsty?.Invoke() != true) return false;
            Left--;
            left = seconds;
            Drunk?.Invoke();
            return true;
        }

        public void Tick(float dt)
        {
            if (!Drinking) return;
            float step = Mathf.Min(dt, left);
            left -= step;
            health.Heal(health.Max * share * step / seconds);
        }
    }
}
