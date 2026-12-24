using UnityEngine;
using UnityEngine.Video;

namespace Roguelike
{
    /// <summary>The main menu, pause menu, settings and run-over screen.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Menu Config", fileName = "MenuConfig")]
    public class MenuConfig : ScriptableObject
    {
        [Tooltip("How many species the screen lists while playing: the ones hunted last.")]
        [Range(1, 12)] public int hudSpecies = 3;
        [Header("Title")]
        public string title = "RogueLike";
        public string subtitle = "Feed the gun.";

        [Header("Intro")]
        [Tooltip("Cutscene played full screen when the game launches. Empty: straight to the menu.")]
        public VideoClip introVideo;
        [Tooltip("Play it when the game starts. Off: only at the campaign's first surgery, where Pip goes into the gun.")]
        public bool introAtLaunch;
        [Tooltip("Shown after the first press during the intro. A second press within Skip Window skips it.")]
        public string skipPrompt = "Press again to skip";
        [Min(0)] public float skipWindow = 2.5f;
        [Tooltip("Real seconds the main menu takes to fade in from black after the intro.")]
        [Min(0)] public float fadeIn = 1.4f;
        [Tooltip("Main menu button that replays the intro. Empty: no button.")]
        public string watchIntroLabel = "Watch intro";

        [Header("Fonts")]
        [Tooltip("Empty: Unity's default font.")]
        public Font titleFont;
        public Font bodyFont;

        [Header("Title look")]
        public Color titleOutline = new(0.22f, 0.08f, 0.05f, 1f);
        [Min(0)] public float titleOutlineWidth = 5f;
        public Color titleShadow = new(0.08f, 0.03f, 0.02f, 0.6f);
        public Vector2 titleShadowOffset = new(6f, 9f);
        [Tooltip("Gentle float of the title, in pixels at 1080p, and cycles per second.")]
        [Min(0)] public float titleBob = 6f;
        [Min(0)] public float titleBobSpeed = 0.25f;
        [Tooltip("Real seconds the title and buttons take to slide in when the main menu appears.")]
        [Min(0.01f)] public float appearTime = 0.8f;

        [Header("Main menu panel")]
        [Tooltip("Small spaced word above the title.")]
        public string titleKicker = "LIVING";
        [Tooltip("Share of the screen width the right-hand panel covers.")]
        [Range(0.2f, 0.6f)] public float panelWidth = 0.34f;
        [Tooltip("How far the panel's left edge bows out at the middle, as a share of its width.")]
        [Range(0f, 0.4f)] public float panelCurve = 0.1f;
        public Color panelTop = new(0.22f, 0.13f, 0.24f, 0.97f);
        public Color panelBottom = new(0.12f, 0.07f, 0.14f, 0.98f);
        public Color gold = new(0.97f, 0.74f, 0.33f);
        public Color goldDark = new(0.62f, 0.37f, 0.14f);
        public Color cream = new(0.99f, 0.94f, 0.85f);
        [Min(8)] public int panelTitleSize = 132;
        [Min(8)] public int kickerSize = 30;
        [Min(8)] public int panelItemSize = 30;
        [Tooltip("The selected button's banner, at 1080p.")]
        public Vector2 bannerSize = new(330f, 54f);
        [Min(10)] public float panelRowHeight = 58f;
        [Tooltip("Width of the eye badge over the title, at 1080p.")]
        [Min(10)] public float badgeWidth = 120f;

        [Header("Look")]
        public Color accent = new(0.91f, 0.53f, 0.23f);
        public Color text = new(0.96f, 0.93f, 0.88f);
        public Color dimText = new(0.75f, 0.70f, 0.64f);
        [Tooltip("Darkens the game behind the pause, settings and run-over screens.")]
        public Color backdrop = new(0.08f, 0.04f, 0.03f, 0.72f);
        [Tooltip("Darkens the left side of the main menu so the title reads over the map.")]
        public Color mainMenuShade = new(0.08f, 0.04f, 0.03f, 0.55f);
        [Tooltip("Share of the screen width the main menu's left shade covers before it fades out.")]
        [Range(0.1f, 1f)] public float mainMenuShadeWidth = 0.6f;
        [Tooltip("Height of the dark fade along the bottom of the main menu, at 1080p.")]
        [Min(0)] public float bottomShadeHeight = 260f;
        [Tooltip("How far the selected row's label slides right, at 1080p.")]
        [Min(0)] public float selectSlide = 22f;
        [Min(0.1f)] public float selectSpeed = 10f;
        [Min(8)] public int titleSize = 110;
        [Min(8)] public int itemSize = 40;
        [Min(8)] public int smallSize = 26;
        [Tooltip("Height of one menu row, at 1080p.")]
        [Min(10)] public float rowHeight = 62f;
        [Tooltip("The gap between groups of rows, and the names of pages, tabs, keys and what's in the lists, at 1080p.")]
        [Min(0)] public float groupGap = 22f;
        [Min(8)] public int pageTitleSize = 72, tabSize = 32, keySize = 21, leadTitleSize = 27, leadLineSize = 22, mapLabelSize = 24, cardNameSize = 19;
        [Tooltip("Real seconds a page takes to slide in once they're playing. The main menu takes Appear Time.")]
        [Min(0.01f)] public float pageAppearTime = 0.22f;
        [Tooltip("Most rows on the main menu's panel before it starts to scroll.")]
        [Range(5, 14)] public int panelRows = 10;

        [Header("Main menu camera (used only without a menu stage)")]
        [Tooltip("The camera circles the player while the main menu is up. Degrees per second.")]
        public float orbitSpeed = 6f;
        [Tooltip("Where the circle starts, degrees from straight behind the player. 180 = in front of them.")]
        public float orbitStartAngle = 200f;
        [Min(0)] public float orbitRadius = 7f;
        public float orbitHeight = 2.6f;
        [Tooltip("Height above the player's feet the camera looks at.")]
        public float orbitLookHeight = 1.2f;
        [Tooltip("Shifts the look point to the camera's right, so the player sits right of the title.")]
        public float orbitLookSide = -1.6f;

        [Header("Run over")]
        [Tooltip("Real seconds between dying and the run-over screen, so the death lands first.")]
        [Min(0)] public float deathScreenDelay = 1.9f;
        [Tooltip("More than that when Pip's walking off in the body: it's worth watching.")]
        [Min(0)] public float deathScreenLonger = 2.2f;
        [Tooltip("How dark the world goes behind it, as a share of the usual.")]
        [Range(0, 1)] public float deathShade = 0.25f;

        [Header("Settings")]
        [Tooltip("Range of the sensitivity sliders, as multiples of the camera config's values.")]
        [Min(0.01f)] public float sensitivityMin = 0.25f;
        [Min(0.01f)] public float sensitivityMax = 3f;
        [Min(0.001f)] public float sensitivityStep = 0.05f;

        [Header("Controller navigation")]
        [Tooltip("Stick tilt that counts as a press.")]
        [Range(0.1f, 0.95f)] public float stickThreshold = 0.5f;
        [Tooltip("Hold a direction this long before it starts repeating, then repeat this often (real seconds).")]
        [Min(0.05f)] public float repeatDelay = 0.4f;
        [Min(0.02f)] public float repeatInterval = 0.09f;
    }
}
