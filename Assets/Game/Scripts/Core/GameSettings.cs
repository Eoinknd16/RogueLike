using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The player's own settings, kept between sessions in PlayerPrefs and cached in memory, since
    /// the camera reads them every frame. Sensitivities multiply the camera config's values, so the
    /// tuned feel is the 1x point.
    /// </summary>
    public static class GameSettings
    {
        const string MouseKey = "settings.mouseSensitivity";
        const string StickKey = "settings.stickSensitivity";
        const string InvertKey = "settings.invertY";
        const string BestKey = "stats.bestTime";

        static bool loaded;
        static float mouse = 1f, stick = 1f;
        static bool invert;

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            mouse = PlayerPrefs.GetFloat(MouseKey, 1f);
            stick = PlayerPrefs.GetFloat(StickKey, 1f);
            invert = PlayerPrefs.GetInt(InvertKey, 0) != 0;
        }

        public static float MouseSensitivity
        {
            get { Load(); return mouse; }
            set { Load(); mouse = value; PlayerPrefs.SetFloat(MouseKey, value); PlayerPrefs.Save(); }
        }

        public static float StickSensitivity
        {
            get { Load(); return stick; }
            set { Load(); stick = value; PlayerPrefs.SetFloat(StickKey, value); PlayerPrefs.Save(); }
        }

        /// <summary>Flips the camera config's Invert Y.</summary>
        public static bool InvertY
        {
            get { Load(); return invert; }
            set { Load(); invert = value; PlayerPrefs.SetInt(InvertKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool Fullscreen
        {
            get => Screen.fullScreen;
            set => Screen.fullScreen = value;
        }

        /// <summary>Longest run survived, in seconds.</summary>
        public static float BestTime
        {
            get => PlayerPrefs.GetFloat(BestKey, 0f);
            set { PlayerPrefs.SetFloat(BestKey, value); PlayerPrefs.Save(); }
        }
    }
}
