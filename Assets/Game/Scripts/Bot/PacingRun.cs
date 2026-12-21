using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What happened in one headless bot run.</summary>
    public sealed class RunRecord
    {
        public BotStyle style;
        public int seed;
        /// <summary>Seconds survived. Equal to the run length if the bot never died.</summary>
        public float survived;
        public bool died;
        public int kills;
        public int peakAlive;
        public int dashes;
        public float damageTaken;
        /// <summary>[mutation][level - 1] = time reached in seconds, or -1 if never reached.</summary>
        public float[][] levelTimes;
        public int[] eaten;
        /// <summary>One sample per minute: alive enemies, health, total mutation levels.</summary>
        public readonly List<(int minute, int alive, float health, int levels)> minutes = new();
    }

    /// <summary>Plays whole runs headless with a bot and summarises them, to check pacing without a playtest.</summary>
    public static class PacingRun
    {
        public static RunRecord Play(GameConfig config, BotConfig bot, BotStyle style, int seed)
        {
            // The bot plays the flat arena, so it uses the old mode where everything hunts the player.
            var sim = new RunSim(config, seed: seed, territories: false);
            // The bot can't aim, so the gun aims and fires itself, as with both upgrades.
            sim.Gun.AutoAim = sim.Gun.AutoFire = true;
            var player = new BotPlayer(style, bot, config.player, sim.Horde, config.arena.size * 0.5f, seed) { Morsels = sim.Morsels };
            var rec = new RunRecord
            {
                style = style,
                seed = seed,
                levelTimes = new float[sim.Mutations.Count][],
                eaten = new int[config.families.Count],
            };
            for (int m = 0; m < sim.Mutations.Count; m++)
            {
                rec.levelTimes[m] = new float[sim.Mutations.Config(m).MaxLevel];
                for (int l = 0; l < rec.levelTimes[m].Length; l++) rec.levelTimes[m][l] = -1f;
            }

            sim.Mutations.LevelChanged += (m, level) =>
            {
                for (int l = 0; l < level; l++)
                    if (rec.levelTimes[m][l] < 0f) rec.levelTimes[m][l] = sim.Time;
            };
            sim.Horde.Killed += (f, at, byPlayer) => { if (byPlayer) rec.kills++; };
            sim.Health.Damaged += taken => rec.damageTaken += taken;

            int nextMinute = 1;
            while (sim.Time < bot.runSeconds)
            {
                player.Tick(bot.step, !sim.Health.IsDead);
                sim.Tick(bot.step, player.Position, player.Muzzle(config.gun), null);
                rec.peakAlive = Mathf.Max(rec.peakAlive, sim.Horde.Count);

                if (sim.Time >= nextMinute * 60f)
                {
                    rec.minutes.Add((nextMinute, sim.Horde.Count, sim.Health.Current, sim.Mutations.TotalLevels));
                    nextMinute++;
                }
                if (sim.Health.IsDead)
                {
                    rec.died = true;
                    break;
                }
            }

            rec.survived = sim.Time;
            rec.dashes = player.Dashes;
            for (int f = 0; f < rec.eaten.Length; f++) rec.eaten[f] = sim.Eating.Count(f);
            return rec;
        }

        /// <summary>Plays every style for the configured number of seeds and returns a Markdown report.</summary>
        public static string Report(GameConfig config, BotConfig bot, out List<RunRecord> records)
        {
            records = new List<RunRecord>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (BotStyle style in System.Enum.GetValues(typeof(BotStyle)))
                for (int i = 0; i < bot.runsPerStyle && style != BotStyle.Explore; i++)   // Explore needs a map; the pacing bot plays the arena
                    records.Add(Play(config, bot, style, bot.firstSeed + i));
            watch.Stop();

            // Mutation names in the same order RunSim builds them.
            var probe = new RunSim(config);
            var names = new string[probe.Mutations.Count];
            var maxLevels = new int[names.Length];
            for (int m = 0; m < names.Length; m++)
            {
                names[m] = probe.Mutations.Config(m).displayName;
                maxLevels[m] = probe.Mutations.Config(m).MaxLevel;
            }

            var sb = new StringBuilder();
            sb.AppendLine("# Pacing report");
            sb.AppendLine();
            sb.AppendLine($"Generated {System.DateTime.Now:yyyy-MM-dd HH:mm} by the pacing bot (Roguelike > Run Pacing Bot). " +
                          $"{records.Count} runs of up to {bot.runSeconds / 60f:0.#} min at {1f / bot.step:0} steps/s, " +
                          $"simulated in {watch.Elapsed.TotalSeconds:0.0} s.");
            sb.AppendLine();
            sb.AppendLine("Styles: **Idle** stands still in the middle (worst case). **Casual** wanders, only notices enemies within a few metres, reacts slowly and dashes late, roughly a new player. **Kite** runs from every nearby enemy, circles and dashes, roughly a careful player. No style aims, since the gun aims itself.");
            sb.AppendLine("Times are medians across runs, as m:ss. \"never\" means fewer than half the runs got there.");
            sb.AppendLine();

            foreach (BotStyle style in System.Enum.GetValues(typeof(BotStyle)))
            {
                var runs = records.FindAll(r => r.style == style);
                if (runs.Count == 0) continue;
                int deaths = runs.FindAll(r => r.died).Count;
                sb.AppendLine($"## {style}");
                sb.AppendLine();
                sb.AppendLine($"- Survived: median **{Clock(Median(runs.ConvertAll(r => r.survived)))}** " +
                              $"(min {Clock(Min(runs.ConvertAll(r => r.survived)))}, max {Clock(Max(runs.ConvertAll(r => r.survived)))}); " +
                              $"died in {deaths} of {runs.Count} runs.");
                sb.AppendLine($"- Kills: median {Median(runs.ConvertAll(r => (float)r.kills)):0}, " +
                              $"peak enemies alive: median {Median(runs.ConvertAll(r => (float)r.peakAlive)):0}, " +
                              $"damage taken: median {Median(runs.ConvertAll(r => r.damageTaken)):0}.");
                sb.AppendLine();

                sb.Append("| Mutation |");
                for (int l = 1; l <= 3; l++) sb.Append($" Lv {l} |");
                sb.AppendLine();
                sb.AppendLine("|---|---|---|---|");
                for (int m = 0; m < names.Length; m++)
                {
                    sb.Append($"| {names[m]} |");
                    for (int l = 0; l < 3; l++)
                    {
                        if (l >= maxLevels[m]) { sb.Append(" - |"); continue; }
                        var times = new List<float>();
                        foreach (var r in runs) if (r.levelTimes[m][l] >= 0f) times.Add(r.levelTimes[m][l]);
                        sb.Append(times.Count * 2 < runs.Count ? " never |" : $" {Clock(Median(times))} |");
                    }
                    sb.AppendLine();
                }
                sb.AppendLine();

                sb.Append("Eaten at the end (median):");
                for (int f = 0; f < config.families.Count; f++)
                {
                    int fi = f;
                    sb.Append($" {config.families[f].displayName} {Median(runs.ConvertAll(r => (float)r.eaten[fi])):0}{(f < config.families.Count - 1 ? "," : ".")}");
                }
                sb.AppendLine();
                sb.AppendLine();

                if (Median(runs.ConvertAll(r => r.survived)) < 60f)
                {
                    sb.AppendLine("Most runs ended before the first minute.");
                    sb.AppendLine();
                    continue;
                }
                sb.AppendLine("| Minute | Enemies alive | Health | Mutation levels |");
                sb.AppendLine("|---|---|---|---|");
                for (int minute = 1; minute <= Mathf.FloorToInt(bot.runSeconds / 60f); minute++)
                {
                    var at = new List<(int alive, float health, int levels)>();
                    foreach (var r in runs)
                        foreach (var s in r.minutes)
                            if (s.minute == minute) at.Add((s.alive, s.health, s.levels));
                    if (at.Count * 2 < runs.Count) break;
                    sb.AppendLine($"| {minute} | {Median(at.ConvertAll(s => (float)s.alive)):0} | {Median(at.ConvertAll(s => s.health)):0} | {Median(at.ConvertAll(s => (float)s.levels)):0} |");
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        static string Clock(float seconds)
        {
            int s = Mathf.FloorToInt(seconds);
            return $"{s / 60}:{s % 60:00}";
        }

        static float Median(List<float> v)
        {
            if (v.Count == 0) return 0f;
            v.Sort();
            return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) * 0.5f;
        }

        static float Min(List<float> v) { float m = float.MaxValue; foreach (var x in v) m = Mathf.Min(m, x); return m; }
        static float Max(List<float> v) { float m = float.MinValue; foreach (var x in v) m = Mathf.Max(m, x); return m; }
    }
}
