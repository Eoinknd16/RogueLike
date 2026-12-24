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
        const string SoundKey = "settings.soundVolume";
        const string AmbienceKey = "settings.ambienceVolume";

        const string GoreKey = "settings.gore";

        const string LookKey = "settings.look";

        static bool loaded;
        static bool gore = true;
        static float mouse = 1f, stick = 1f;
        static bool invert;
        static float sound = 1f, ambience = 1f;

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            mouse = PlayerPrefs.GetFloat(MouseKey, 1f);
            stick = PlayerPrefs.GetFloat(StickKey, 1f);
            invert = PlayerPrefs.GetInt(InvertKey, 0) != 0;
            aimHelp = PlayerPrefs.GetInt(AimHelpKey, 1) != 0;
            gore = PlayerPrefs.GetInt(GoreKey, 1) != 0;
            sound = PlayerPrefs.GetFloat(SoundKey, 1f);
            ambience = PlayerPrefs.GetFloat(AmbienceKey, 1f);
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

        /// <summary>A stick turns slower while the crosshair's on something. On unless the player turns it off.</summary>
        public static bool AimHelp
        {
            get { Load(); return aimHelp; }
            set { Load(); aimHelp = value; PlayerPrefs.SetInt(AimHelpKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        const string AimHelpKey = "settings.aimHelp";
        static bool aimHelp = true;

        /// <summary>Blood and chunks. On unless the player turns it off.</summary>
        public static bool Gore
        {
            get { Load(); return gore; }
            set { Load(); gore = value; PlayerPrefs.SetInt(GoreKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        const string NameKey = "party.name", HeroKey = "party.hero", NightKey = "party.bestNight.";

        /// <summary>What the others see over their head in a party game, and who they play. Empty: whoever's first, by their own name.</summary>
        public static string PartyName
        {
            get => PlayerPrefs.GetString(NameKey, "");
            set { PlayerPrefs.SetString(NameKey, value ?? ""); PlayerPrefs.Save(); }
        }
        public static string PartyHero
        {
            get => PlayerPrefs.GetString(HeroKey, "");
            set { PlayerPrefs.SetString(HeroKey, value ?? ""); PlayerPrefs.Save(); }
        }
        /// <summary>The most nights this many players have lasted.</summary>
        public static int BestNight(int players) => PlayerPrefs.GetInt(NightKey + players, 0);
        public static void SetBestNight(int players, int nights) { PlayerPrefs.SetInt(NightKey + players, nights); PlayerPrefs.Save(); }

        const string AddressKey = "coop.lastAddress";

        /// <summary>Whose game was joined last. Empty: nobody's.</summary>
        public static string LastAddress
        {
            get => PlayerPrefs.GetString(AddressKey, "");
            set { PlayerPrefs.SetString(AddressKey, value ?? ""); PlayerPrefs.Save(); }
        }

        /// <summary>The name of the chosen look, or null if the player has never picked one.</summary>
        public static string Look
        {
            get => PlayerPrefs.HasKey(LookKey) ? PlayerPrefs.GetString(LookKey) : null;
            set { PlayerPrefs.SetString(LookKey, value); PlayerPrefs.Save(); }
        }

        /// <summary>Master volume, 0 to 1.</summary>
        public static float SoundVolume
        {
            get { Load(); return sound; }
            set { Load(); sound = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SoundKey, sound); PlayerPrefs.Save(); GameAudio.ApplyVolume(); }
        }

        /// <summary>Ambience level on top of the master volume, 0 to 1.</summary>
        public static float AmbienceVolume
        {
            get { Load(); return ambience; }
            set { Load(); ambience = Mathf.Clamp01(value); PlayerPrefs.SetFloat(AmbienceKey, ambience); PlayerPrefs.Save(); }
        }


        /// <summary>Longest run survived, in seconds.</summary>
        public static float BestTime
        {
            get => PlayerPrefs.GetFloat(BestKey, 0f);
            set { PlayerPrefs.SetFloat(BestKey, value); PlayerPrefs.Save(); }
        }
    }
}
