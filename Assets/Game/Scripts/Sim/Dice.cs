using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Chance that two machines can share: all there is to it is one number, so a fight that's copied across carries on
    /// rolling the same as the one it was copied from.
    /// </summary>
    public sealed class Dice
    {
        uint state;

        public Dice(int seed) => state = unchecked((uint)seed * 2654435769u + 1013904223u);

        uint Roll()
        {
            unchecked
            {
                state += 0x9E3779B9u;
                uint z = state;
                z = (z ^ z >> 16) * 0x85EBCA6Bu;
                z = (z ^ z >> 13) * 0xC2B2AE35u;
                return z ^ z >> 16;
            }
        }

        /// <summary>0 up to, but never, 1.</summary>
        public double NextDouble() => Roll() / 4294967296.0;
        /// <summary>0 up to, but never, this.</summary>
        public int Next(int below) => below <= 1 ? 0 : (int)(NextDouble() * below);
    }
}
