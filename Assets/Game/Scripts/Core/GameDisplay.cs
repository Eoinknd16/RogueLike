using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The game's window. Fullscreen is always the monitor's own resolution, whatever Unity remembers from last time: any
    /// other is stretched to fit, and blurry. The first time, and until the player says otherwise, it's fullscreen.
    /// </summary>
    public static class GameDisplay
    {
        const string Key = "settings.fullscreen";
        // A window's share of the monitor, and the least it can be. And how long Windows is given to do what it's been asked, seconds.
        const float WindowShare = 0.75f, Patience = 1f;
        const int LeastWide = 1280, LeastTall = 720;
        // A monitor that never seems to match isn't argued with.
        const int MostTries = 3;
        static int tries;
        static Vector2Int triedFor;

        static bool? wanted;
        static float askedAt = -100f;

        // The editor's game view isn't a window, and there's none at all when it's run for its log.
        static bool HasWindow => !Application.isEditor && !Application.isBatchMode;

        public static bool Fullscreen
        {
            get => wanted ??= PlayerPrefs.GetInt(Key, 1) != 0;
            set
            {
                wanted = value;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
                if (HasWindow) Apply();
            }
        }

        /// <summary>The size to be: all of the monitor, or a window that fits comfortably on it.</summary>
        public static Vector2Int SizeOn(Vector2Int monitor, bool fullscreen)
        {
            if (fullscreen) return monitor;
            return new Vector2Int(
                Mathf.Min(monitor.x, Mathf.Max(LeastWide, Mathf.RoundToInt(monitor.x * WindowShare))),
                Mathf.Min(monitor.y, Mathf.Max(LeastTall, Mathf.RoundToInt(monitor.y * WindowShare))));
        }

        // The one the window's on, which needn't be the main one.
        static Vector2Int Monitor
        {
            get
            {
                var on = Screen.mainWindowDisplayInfo;
                return on.width > 0 && on.height > 0 ? new Vector2Int(on.width, on.height) : new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
            }
        }

        static void Apply()
        {
            askedAt = Time.realtimeSinceStartup;
            var size = SizeOn(Monitor, Fullscreen);
            Screen.SetResolution(size.x, size.y, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            wanted = null;
            askedAt = -100f;
            tries = 0;
            // A window's left the size it was, unless it was fullscreen.
            if (HasWindow && (Fullscreen || Screen.fullScreen)) Apply();
        }

        /// <summary>Call every frame: puts it right if it's been moved to another monitor, or somebody's pressed Alt and Enter.</summary>
        public static void Tick()
        {
            if (!HasWindow || Time.realtimeSinceStartup - askedAt < Patience) return;
            if (Screen.fullScreen != Fullscreen) { Fullscreen = Screen.fullScreen; return; }
            var monitor = Monitor;
            if (!Fullscreen || new Vector2Int(Screen.width, Screen.height) == monitor) { tries = 0; return; }
            if (monitor != triedFor) (triedFor, tries) = (monitor, 0);
            if (tries < MostTries) { tries++; Apply(); }
        }
    }
}
