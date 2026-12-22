using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Works a trigger that fires in bursts. GunSim asks it each tick whether a round leaves.</summary>
    public sealed class BurstSim
    {
        int left;
        float next, recover, sinceLast, sinceRelease = float.PositiveInfinity;
        bool wasHeld, judged = true, wanted;

        /// <summary>Rounds of the current burst that have left, and stays there until it has recovered.</summary>
        public int Fired { get; private set; }
        /// <summary>Waiting for the next burst.</summary>
        public bool Recovering => left == 0 && recover > 0f;
        /// <summary>Now's the time to let go.</summary>
        public bool InTime { get; private set; }
        /// <summary>The last burst was let go of in time.</summary>
        public bool Clean { get; private set; }

        /// <summary>The trigger was let go on the last round.</summary>
        public event Action Released;

        /// <summary>Nothing under way, e.g. another gun or a menu.</summary>
        public void Stop()
        {
            left = Fired = 0;
            next = recover = 0f;
            sinceRelease = float.PositiveInfinity;
            wasHeld = wanted = InTime = Clean = false;
            judged = true;
        }

        /// <summary>True when a round leaves this tick.</summary>
        /// <param name="rate">How many times faster than normal it all goes, except the player's own timing.</param>
        public bool Tick(float dt, BurstConfig cfg, bool held, float rate)
        {
            bool letGo = wasHeld && !held, pulled = held && !wasHeld;
            wasHeld = held;
            sinceRelease = letGo ? 0f : sinceRelease + dt;

            if (left > 0)
            {
                next -= dt * rate;
                return next <= 0f && Round(cfg, held);
            }
            if (recover > 0f)
            {
                sinceLast += dt;
                if (!judged && letGo && sinceLast <= cfg.cleanAfter) Judge(cfg, true);
                if (!judged && sinceLast > cfg.cleanAfter) Judge(cfg, false);
                // Pulled again before it's ready: that burst comes as soon as it can.
                wanted |= pulled;
                recover -= dt * rate;
                if (recover > 0f) return false;
            }
            if (!held && !wanted)
            {
                Fired = 0;
                InTime = false;
                return false;
            }
            wanted = InTime = Clean = false;
            judged = true;
            recover = next = 0f;
            Fired = 0;
            left = Mathf.Max(1, cfg.rounds);
            return Round(cfg, held);
        }

        bool Round(BurstConfig cfg, bool held)
        {
            left--;
            Fired++;
            next += cfg.roundGap;
            if (left > 0) return true;
            recover = cfg.recovery;
            sinceLast = 0f;
            judged = false;
            InTime = true;
            if (!held) Judge(cfg, sinceRelease <= cfg.cleanBefore);
            return true;
        }

        void Judge(BurstConfig cfg, bool clean)
        {
            judged = true;
            InTime = false;
            Clean = clean;
            if (!clean) return;
            recover = Mathf.Min(recover, cfg.cleanRecovery);
            Released?.Invoke();
        }
    }
}
