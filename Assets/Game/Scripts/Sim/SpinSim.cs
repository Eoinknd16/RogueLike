using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>A heavy gun's rotor and its heat. GunSim asks it each tick how many rounds leave.</summary>
    public sealed class SpinSim
    {
        // However slow the frame, no more than this at once.
        const int MostAtOnce = 4;

        float next = 1f, sinceRound = float.PositiveInfinity;

        /// <summary>0: still. 1: full speed.</summary>
        public float Speed { get; private set; }
        /// <summary>0 to 1. Stays while it isn't firing, and goes slowly.</summary>
        public float Heat { get; private set; }
        /// <summary>Too hot: locked until it has cooled.</summary>
        public bool Overheated { get; private set; }

        public event Action Started, Overheat, Ready;

        /// <summary>Another gun, cold and still.</summary>
        public void Reset()
        {
            Speed = Heat = 0f;
            Overheated = false;
            next = 1f;
            sinceRound = float.PositiveInfinity;
        }

        /// <summary>How many rounds leave this tick.</summary>
        public int Tick(float dt, SpinConfig cfg, bool held, float rate)
        {
            bool turning = held && !Overheated;
            if (turning && Speed <= 0f) Started?.Invoke();
            Speed = Mathf.MoveTowards(Speed, turning ? 1f : 0f, dt / (turning ? cfg.spinUp : cfg.spinDown));
            sinceRound += dt;

            int rounds = 0;
            if (turning && Speed >= cfg.firesFrom)
            {
                next += dt * rate * Mathf.Lerp(cfg.rounds.x, cfg.rounds.y, Mathf.InverseLerp(cfg.firesFrom, 1f, Speed));
                while (next >= 1f && rounds < MostAtOnce)
                {
                    next -= 1f;
                    rounds++;
                    sinceRound = 0f;
                    Heat += cfg.heatEach;
                    if (Heat < 1f) continue;
                    Heat = 1f;
                    Overheated = true;
                    Overheat?.Invoke();
                    break;
                }
                next = Mathf.Min(next, 1f);
            }
            else next = 1f;   // the first round leaves the moment it's fast enough

            if (sinceRound > cfg.coolsAfter) Heat = Mathf.Max(0f, Heat - dt * (Overheated ? cfg.venting : cfg.cooling));
            if (Overheated && Heat <= cfg.readyAt)
            {
                Overheated = false;
                Ready?.Invoke();
            }
            return rounds;
        }
    }
}
