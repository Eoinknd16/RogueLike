using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Tracks Pip's hunger from what's eaten and the mutation levels, and which stage it's in. Plain C#.</summary>
    public sealed class HungerSim
    {
        readonly HungerConfig cfg;
        float eaten;
        int levels;

        public float Value { get; private set; }
        public float Fraction => Value / cfg.max;
        public int StageIndex { get; private set; }
        public HungerStage Stage => cfg.stages[StageIndex];
        public HungerConfig Config => cfg;

        /// <summary>Raised with the new stage's index whenever the stage changes.</summary>
        public event Action<int> StageChanged;

        /// <param name="config">Needs at least one stage.</param>
        public HungerSim(HungerConfig config)
        {
            cfg = config;
            Recompute();
        }

        public void Eat(int worth) { eaten += worth; Recompute(); }

        public void SetLevels(int totalLevels) { levels = totalLevels; Recompute(); }

        /// <summary>Debug: jumps straight to the start of a stage.</summary>
        public void ForceStage(int stage)
        {
            stage = Mathf.Clamp(stage, 0, cfg.stages.Count - 1);
            levels = 0;
            float need = cfg.stages[stage].start + 0.01f;
            eaten = cfg.perEaten > 0f ? need / cfg.perEaten : 0f;
            Recompute();
        }

        void Recompute()
        {
            Value = Mathf.Min(cfg.max, eaten * cfg.perEaten + levels * cfg.perLevel);
            int s = 0;
            for (int i = 0; i < cfg.stages.Count; i++)
                if (Value >= cfg.stages[i].start) s = i;
            if (s == StageIndex) return;
            StageIndex = s;
            StageChanged?.Invoke(s);
        }
    }
}
