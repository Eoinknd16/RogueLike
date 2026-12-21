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
        /// <summary>True when the run was main mode on a map (territories), false for the flat arena.</summary>
        public bool mainMode;
        /// <summary>Seconds survived. Equal to the run length if the bot never died.</summary>
        public float survived;
        public bool died;
        public int kills;
        public int peakAlive;
        public int dashes;
        public float damageTaken;
        /// <summary>Main mode: dens the bot reached and elders it killed.</summary>
        public int densVisited, eldersSlain;
        /// <summary>Seconds into the run of the first elder kill, or -1.</summary>
        public float firstElder = -1f;
        /// <summary>[mutation][level - 1] = time reached in seconds, or -1 if never reached.</summary>
        public float[][] levelTimes;
        public int[] eaten;
        /// <summary>One sample per minute: alive enemies, health, total mutation levels.</summary>
        public readonly List<(int minute, int alive, float health, int levels)> minutes = new();
    }

    /// <summary>A map for main-mode bot runs: its walkable ground and where the player starts.</summary>
    public sealed class PacingMap
    {
        public string name;
        public GroundMap ground;
        public Vector3 spawn;
    }

    /// <summary>Plays whole runs headless with a bot and summarises them, to check pacing without a playtest.</summary>
    public static class PacingRun
    {
        /// <param name="map">Null plays the flat arena where everything hunts the player. Set, it plays
        /// main mode on that map: territories, dens, elders and out-of-view hunters.</param>
        public static RunRecord Play(GameConfig config, BotConfig bot, BotStyle style, int seed, PacingMap map = null)
        {
            bool main = map != null;
            var sim = new RunSim(config, seed: seed, ground: map?.ground, territories: main);
            // The bot can't aim, so the gun aims and fires itself, as with both upgrades.
            sim.Gun.AutoAim = sim.Gun.AutoFire = true;
            float half = main ? map.ground.MaxExtent : config.arena.size * 0.5f;
            var player = new BotPlayer(style, bot, config.player, sim.Horde, half, seed) { Morsels = sim.Morsels, Territory = sim.Territory };
            if (main) player.Place(map.spawn);
            var rec = new RunRecord
            {
                style = style,
                seed = seed,
                mainMode = main,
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
            sim.Horde.Killed += (f, at, byPlayer) =>
            {
                if (!byPlayer) return;
                rec.kills++;
                if (sim.Horde.KillElder >= 0 && rec.firstElder < 0f) rec.firstElder = sim.Time;
            };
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
            rec.densVisited = player.DensVisited;
            rec.eldersSlain = sim.EldersSlain;
            for (int f = 0; f < rec.eaten.Length; f++) rec.eaten[f] = sim.Eating.Count(f);
            return rec;
        }

        // Which styles play where. Idle and Casual only make sense as arena baselines; on a map the
        // bot either explores the dens or stays near the start and kites the hunters.
        static readonly BotStyle[] ArenaStyles = { BotStyle.Idle, BotStyle.Casual, BotStyle.Kite };
        static readonly BotStyle[] MainStyles = { BotStyle.Kite, BotStyle.Explore };

        /// <summary>Plays every style for the configured number of seeds and returns a Markdown report.</summary>
        /// <param name="map">Also plays main mode on this map when set.</param>
        public static string Report(GameConfig config, BotConfig bot, out List<RunRecord> records, PacingMap map = null)
        {
            records = new List<RunRecord>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var style in ArenaStyles)
                for (int i = 0; i < bot.runsPerStyle; i++)
                    records.Add(Play(config, bot, style, bot.firstSeed + i));
            if (map != null && config.territory != null)
                foreach (var style in MainStyles)
                    for (int i = 0; i < bot.runsPerStyle; i++)
                        records.Add(Play(config, bot, style, bot.firstSeed + i, map));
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
            sb.AppendLine("No bot aims: the gun aims and fires itself (the auto-aim and auto-fire upgrades), so every bot is stronger than a player aiming by hand.");
            sb.AppendLine("Times are medians across runs, as m:ss. \"never\" means fewer than half the runs got there.");
            sb.AppendLine();

            sb.AppendLine("# Arena (everything hunts the player)");
            sb.AppendLine();
            sb.AppendLine("Styles: **Idle** stands still in the middle (worst case). **Casual** wanders, only notices enemies within a few metres, reacts slowly and dashes late, roughly a new player. **Kite** runs from every nearby enemy, circles and dashes, roughly a careful player.");
            sb.AppendLine();
            foreach (var style in ArenaStyles)
                AppendStyle(sb, config, bot, names, maxLevels, records.FindAll(r => !r.mainMode && r.style == style), style.ToString());

            if (records.Exists(r => r.mainMode))
            {
                sb.AppendLine($"# Main mode on {map.name}");
                sb.AppendLine();
                sb.AppendLine("Territories, dens and elders, plus hunters from out of view. The bot starts at the map's start. " +
                              "**Kite** stays near the start and only fights what comes to it. **Explore** heads for the nearest den it hasn't seen, " +
                              "kiting away whenever creatures get close, then moves on: roughly a player hunting for food.");
                sb.AppendLine();
                foreach (var style in MainStyles)
                    AppendStyle(sb, config, bot, names, maxLevels, records.FindAll(r => r.mainMode && r.style == style), style.ToString());
            }
            return sb.ToString();
        }

        static void AppendStyle(StringBuilder sb, GameConfig config, BotConfig bot, string[] names, int[] maxLevels, List<RunRecord> runs, string title)
        {
            if (runs.Count == 0) return;
            int deaths = runs.FindAll(r => r.died).Count;
            sb.AppendLine($"## {title}");
            sb.AppendLine();
            sb.AppendLine($"- Survived: median **{Clock(Median(runs.ConvertAll(r => r.survived)))}** " +
                          $"(min {Clock(Min(runs.ConvertAll(r => r.survived)))}, max {Clock(Max(runs.ConvertAll(r => r.survived)))}); " +
                          $"died in {deaths} of {runs.Count} runs.");
            sb.AppendLine($"- Kills: median {Median(runs.ConvertAll(r => (float)r.kills)):0}, " +
                          $"peak enemies alive: median {Median(runs.ConvertAll(r => (float)r.peakAlive)):0}, " +
                          $"damage taken: median {Median(runs.ConvertAll(r => r.damageTaken)):0}.");
            if (runs[0].mainMode)
            {
                var elderTimes = new List<float>();
                foreach (var r in runs) if (r.firstElder >= 0f) elderTimes.Add(r.firstElder);
                sb.AppendLine($"- Dens reached: median {Median(runs.ConvertAll(r => (float)r.densVisited)):0}. " +
                              $"Elders slain: median {Median(runs.ConvertAll(r => (float)r.eldersSlain)):0}, " +
                              $"first elder {(elderTimes.Count * 2 < runs.Count ? "never" : Clock(Median(elderTimes)))}.");
            }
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
                return;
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
