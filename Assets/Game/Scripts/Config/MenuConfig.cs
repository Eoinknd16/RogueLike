using UnityEngine;

namespace Roguelike
{
    /// <summary>The main menu, pause menu, settings and run-over screen.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Menu Config", fileName = "MenuConfig")]
    public class MenuConfig : ScriptableObject
    {
        [Header("Title")]
        public string title = "RogueLike";
        public string subtitle = "Feed the gun.";

        [Header("Look")]
        public Color accent = new(0.91f, 0.53f, 0.23f);
        public Color text = new(0.96f, 0.93f, 0.88f);
        public Color dimText = new(0.75f, 0.70f, 0.64f);
        [Tooltip("Darkens the game behind the pause, settings and run-over screens.")]
        public Color backdrop = new(0.08f, 0.04f, 0.03f, 0.72f);
        [Tooltip("Darkens the left side of the main menu so the title reads over the map.")]
        public Color mainMenuShade = new(0.08f, 0.04f, 0.03f, 0.55f);
        [Min(8)] public int titleSize = 110;
        [Min(8)] public int itemSize = 40;
        [Min(8)] public int smallSize = 26;
        [Tooltip("Height of one menu row, at 1080p.")]
        [Min(10)] public float rowHeight = 62f;

        [Header("Main menu camera")]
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
        [Min(0)] public float deathScreenDelay = 1.6f;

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
