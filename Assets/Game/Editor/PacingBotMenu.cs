using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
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
        /// <param name="mainMode">Also play main mode on the config's map (builds the map's ground first).</param>
        public static string Run(bool mainMode = true)
        {
            var game = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var bot = AssetDatabase.LoadAssetAtPath<BotConfig>(BotConfigPath);
            if (game == null || bot == null)
            {
                Debug.LogError($"Pacing bot needs {GameConfigPath} and {BotConfigPath}.");
                return null;
            }
            try
            {
                PacingMap map = null;
                if (mainMode && game.map != null && game.territory != null)
                {
                    EditorUtility.DisplayProgressBar("Pacing bot", $"Sampling the ground of {game.map.name}...", 0.1f);
                    map = LoadMap(game.map);
                }
                EditorUtility.DisplayProgressBar("Pacing bot", "Playing headless runs...", 0.5f);
                string report = PacingRun.Report(game, bot, out _, map);
                File.WriteAllText(ReportPath, report);
                return report;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>
        /// The map's walkable ground and start. In play mode it reuses the map the game built; otherwise
        /// it builds the map in a throwaway scene, samples the ground and closes the scene again.
        /// </summary>
        static PacingMap LoadMap(MapConfig cfg)
        {
            if (Application.isPlaying)
            {
                var boot = Object.FindAnyObjectByType<Bootstrap>();
                var field = typeof(Bootstrap).GetField("map", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (boot != null && field?.GetValue(boot) is MapInstance live && live.Ground != null)
                    return new PacingMap { name = cfg.name, ground = live.Ground, spawn = live.Spawn };
                Debug.LogWarning("Pacing bot: no map in the running game. Stop play mode to have the bot build one.");
                return null;
            }

            var active = EditorSceneManager.GetActiveScene();
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var materials = new MaterialFactory(0.5f);
            try
            {
                EditorSceneManager.SetActiveScene(scratch);
                var built = MapBuilder.Build(cfg, materials);
                return new PacingMap { name = cfg.name, ground = built.Ground, spawn = built.Spawn };
            }
            finally
            {
                if (active.IsValid()) EditorSceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(scratch, true);
                materials.Dispose();
            }
        }
    }
}
