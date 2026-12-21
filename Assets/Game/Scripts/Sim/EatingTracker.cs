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

        public void Eat(int family)
        {
            if (family < 0 || family >= counts.Length) return;
            counts[family]++;
            Eaten?.Invoke(family, counts[family]);
        }
    }
}
