using System;

namespace Roguelike
{
    /// <summary>How many of each enemy family the gun has eaten this run.</summary>
    public sealed class EatingTracker
    {
        readonly int[] counts;

        /// <summary>family index, new count</summary>
        public event Action<int, int> Eaten;

        public EatingTracker(int familyCount)
        {
            counts = new int[familyCount];
        }

        public int FamilyCount => counts.Length;
        public int Count(int family) => counts[family];

        /// <param name="amount">How many it counts as (an elder's morsel is worth many).</param>
        public void Eat(int family, int amount = 1)
        {
            if (family < 0 || family >= counts.Length) return;
            if (amount <= 0) return;
            counts[family] += amount;
            Eaten?.Invoke(family, counts[family]);
        }
    }
}
