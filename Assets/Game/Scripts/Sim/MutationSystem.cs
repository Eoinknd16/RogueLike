using System;
using System.Collections.Generic;

namespace Roguelike
{
    /// <summary>
    /// Turns eaten counts into mutation levels. Each mutation is fed by one family; crossing a
    /// threshold raises its level. Levels never go down during a run.
    /// </summary>
    public sealed class MutationSystem
    {
        readonly MutationConfig[] mutations;
        readonly int[] familyOf;
        readonly int[] levels;

        /// <summary>Eating grows mutations (survival). Off in the campaign, where the surgery table sets them.</summary>
        public bool GrowsFromEating { get; set; } = true;

        /// <summary>mutation index, new level</summary>
        public event Action<int, int> LevelChanged;

        public MutationSystem(IReadOnlyList<MutationConfig> mutationConfigs, IList<EnemyFamilyConfig> families, EatingTracker eating)
        {
            mutations = new MutationConfig[mutationConfigs.Count];
            familyOf = new int[mutations.Length];
            levels = new int[mutations.Length];
            for (int m = 0; m < mutations.Length; m++)
            {
                mutations[m] = mutationConfigs[m];
                familyOf[m] = mutations[m] != null ? families.IndexOf(mutations[m].family) : -1;
                if (familyOf[m] < 0)
                    UnityEngine.Debug.LogError($"Mutation {m} has no family, or its family isn't in GameConfig.families.");
            }
            if (eating != null) eating.Eaten += OnEaten;
        }

        public int Count => mutations.Length;
        public MutationConfig Config(int m) => mutations[m];
        public int Level(int m) => levels[m];

        public int TotalLevels
        {
            get
            {
                int total = 0;
                foreach (int l in levels) total += l;
                return total;
            }
        }

        public int IndexOf(MutationConfig config) => Array.IndexOf(mutations, config);
        public int Level(MutationConfig config)
        {
            int m = IndexOf(config);
            return m >= 0 ? levels[m] : 0;
        }

        /// <summary>Mutation fed by a family, or -1.</summary>
        public int MutationForFamily(int family) => Array.IndexOf(familyOf, family);

        /// <summary>Eaten count needed for the next level, or -1 at max level.</summary>
        public int NextThreshold(int m)
        {
            var t = mutations[m].thresholds;
            return levels[m] < t.Length ? t[levels[m]] : -1;
        }

        /// <summary>The level an eaten count earns: how many thresholds it has reached, in order.</summary>
        public static int LevelFor(int eaten, int[] thresholds)
        {
            if (thresholds == null) return 0;
            int level = 0;
            while (level < thresholds.Length && eaten >= thresholds[level]) level++;
            return level;
        }

        /// <summary>Sets a level directly (debug keys). Clamped to the mutation's range.</summary>
        public void SetLevel(int m, int level)
        {
            level = Math.Clamp(level, 0, mutations[m].MaxLevel);
            if (level == levels[m]) return;
            levels[m] = level;
            LevelChanged?.Invoke(m, level);
        }

        void OnEaten(int family, int count)
        {
            if (!GrowsFromEating) return;
            for (int m = 0; m < mutations.Length; m++)
            {
                if (familyOf[m] != family) continue;
                int earned = LevelFor(count, mutations[m].thresholds);
                if (earned > levels[m]) SetLevel(m, earned);
            }
        }
    }
}

