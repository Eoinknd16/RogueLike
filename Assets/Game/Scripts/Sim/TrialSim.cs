using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Judges every kill against the trial its species has open, with no GameObjects. What counts so far is kept by
    /// whoever owns the character; streaks and things done all at once are only remembered here.
    /// </summary>
    public sealed class TrialSim
    {
        readonly HuntConfig cfg;
        readonly HordeSim horde;
        readonly Dictionary<int, SpeciesHunt> byFamily = new();
        readonly Dictionary<SpeciesHunt, List<float>> lately = new();
        float clock;
        Vector3 feet;

        /// <summary>Off the ground, and seconds since the last dodge. Set by whoever has the player.</summary>
        public bool Airborne { get; set; }
        public float SinceDodge { get; set; } = 99f;

        /// <summary>Is this one open to them?</summary>
        public Func<SpeciesHunt, bool> IsOpen = _ => true;
        /// <summary>How many count so far.</summary>
        public Func<SpeciesHunt, int> Have = _ => 0;
        /// <summary>It's this many now. The last one is a pass.</summary>
        public event Action<SpeciesHunt, int> Counted;

        public TrialSim(HuntConfig config, HordeSim hordeSim, IList<EnemyFamilyConfig> families)
        {
            cfg = config;
            horde = hordeSim;
            foreach (var h in cfg.species)
            {
                int family = families.IndexOf(h.species);
                if (family >= 0) byFamily[family] = h;
            }
            horde.Killed += OnKilled;
            horde.WentOff += OnWentOff;
        }

        public SpeciesHunt For(int family) => byFamily.TryGetValue(family, out var h) ? h : null;

        /// <summary>Done in one go, or in a row: a count of these isn't worth keeping.</summary>
        public static bool AtOnce(TrialRule rule) => rule is TrialRule.OneBang or TrialRule.Together or TrialRule.Untouched;

        public void Tick(float dt, Vector3 playerFeet)
        {
            clock += dt;
            feet = playerFeet;
            // A run of them close together goes cold.
            foreach (var (h, times) in lately)
                if (h.rule == TrialRule.Together && times.Count > 0 && clock - times[^1] > h.amount) { times.Clear(); Counted?.Invoke(h, 0); }
        }

        /// <summary>Something got them: anything that had to be done untouched starts again.</summary>
        public void Hurt()
        {
            foreach (var (h, times) in lately)
                if (h.rule == TrialRule.Untouched && times.Count > 0) { times.Clear(); Counted?.Invoke(h, 0); }
        }

        void OnKilled(int family, Vector3 at, bool byPlayer)
        {
            if (!byPlayer || horde.KillDriven || !byFamily.TryGetValue(family, out var h) || h.rule == TrialRule.OneBang || !IsOpen(h)) return;
            var d = horde.LastDeath;
            float far = Flat(at - feet);
            bool counts = h.rule switch
            {
                TrialRule.InTheAir => d.airborne,
                TrialRule.BothInTheAir => d.airborne && Airborne,
                TrialRule.RearingUp => d.rearing,
                TrialRule.Charging => d.charging,
                TrialRule.JustUp => d.upFor <= h.amount,
                TrialRule.Pretending => d.pretending,
                TrialRule.FarOff => far >= h.amount,
                TrialRule.UpClose => far <= h.amount,
                TrialRule.AfterADodge => SinceDodge <= h.amount,
                _ => true,
            };
            if (!counts) return;
            if (!AtOnce(h.rule)) { Counted?.Invoke(h, Mathf.Min(h.count, Have(h) + 1)); return; }
            if (!lately.TryGetValue(h, out var times)) lately[h] = times = new List<float>();
            times.Add(clock);
            if (h.rule == TrialRule.Together) times.RemoveAll(t => clock - t > h.amount);
            int now = Mathf.Min(h.count, times.Count);
            if (now >= h.count) times.Clear();
            Counted?.Invoke(h, now);
        }

        void OnWentOff(int family, int others)
        {
            if (!byFamily.TryGetValue(family, out var h) || h.rule != TrialRule.OneBang || others < h.count || !IsOpen(h)) return;
            Counted?.Invoke(h, h.count);
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
