using System.IO;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>Menu item that plays headless bot runs and writes docs/PACING_REPORT.md.</summary>
    public static class PacingBotMenu
    {
        const string GameConfigPath = "Assets/Game/Data/GameConfig.asset";
        const string BotConfigPath = "Assets/Game/Data/BotConfig.asset";
        const string ReportPath = "docs/PACING_REPORT.md";

        [MenuItem("Roguelike/Run Pacing Bot")]
        public static void RunFromMenu()
        {
            string report = Run();
            if (report == null) return;
            Debug.Log($"Pacing report written to {ReportPath}");
            EditorUtility.RevealInFinder(ReportPath);
        }

        /// <summary>Plays the runs, writes the report and returns it. Null if a config is missing.</summary>
        public static string Run()
        {
            var game = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var bot = AssetDatabase.LoadAssetAtPath<BotConfig>(BotConfigPath);
            if (game == null || bot == null)
            {
                Debug.LogError($"Pacing bot needs {GameConfigPath} and {BotConfigPath}.");
                return null;
            }
            EditorUtility.DisplayProgressBar("Pacing bot", "Playing headless runs...", 0.5f);
            try
            {
                string report = PacingRun.Report(game, bot, out _);
                File.WriteAllText(ReportPath, report);
                return report;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }
    }
}
