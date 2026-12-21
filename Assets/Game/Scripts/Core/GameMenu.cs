using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Main menu, pause menu, settings and run-over screen, drawn with IMGUI like the HUD.
    /// Works with mouse, keyboard and gamepad: up/down picks a row, left/right moves a slider,
    /// submit presses, back (or Esc / Start) leaves. Lives on the Bootstrap object, so it outlives
    /// the world it sits over. Replaced by real UI in a later stage.
    /// </summary>
    public class GameMenu : MonoBehaviour
    {
        public enum Screen { Main, Playing, Paused, Settings, RunOver }

        /// <summary>True while a menu freezes the run (main menu, pause, settings over either).</summary>
        public static bool Frozen { get; private set; }
        /// <summary>True while any menu is up, so the HUD stays out of its way.</summary>
        public static bool HideHud { get; private set; }

        const float ReferenceHeight = 1080f;

        MenuConfig cfg;
        GameInput input;
        Action restart;
        RunController run;
        PlayerHealth health;
        ThirdPersonCamera follow;
        Transform player;
        Camera cam;

        Screen screen = Screen.Main;
        Screen settingsReturn;
        int selected;
        int unblockFrame = -1;
        float deadFor;
        float orbitYaw;
        // Stats frozen at the moment of death, so the creatures eating the body don't change them.
        float runTime;
        int kills, eaten, elders;
        bool newBest;
        readonly List<string> mutationLines = new();

        // Held-direction repeat for keyboard and stick navigation.
        int heldDir;
        float heldFor, repeatIn;

        Vector2 lastMouse;
        int pendingPress = -1;   // a click, run in Update rather than mid-draw, since it can rebuild the world
        bool draggingSlider;

        GUIStyle titleStyle, subStyle, itemStyle, smallStyle, statStyle;
        Texture2D white;

        struct Item
        {
            public string label;
            public Action press;
            // Sliders: value getter/setter and range. Toggles: a getter and setter on 0/1.
            public Func<float> get;
            public Action<float> set;
            public float min, max, step;
            public bool toggle;
            public bool IsSlider => get != null && !toggle;
        }

        readonly List<Item> items = new();

        public void Init(MenuConfig config, GameInput gameInput, Action restartWorld)
        {
            cfg = config;
            input = gameInput;
            restart = restartWorld;
            white = Texture2D.whiteTexture;
        }

        /// <summary>Points the menu at a freshly built world. Called after every build or restart.</summary>
        public void Bind(RunController runController, PlayerHealth playerHealth, ThirdPersonCamera camera, Transform playerTransform)
        {
            run = runController;
            health = playerHealth;
            follow = camera;
            player = playerTransform;
            cam = camera != null ? camera.GetComponent<Camera>() : Camera.main;
            orbitYaw = playerTransform != null ? playerTransform.eulerAngles.y + cfg.orbitStartAngle : 0f;
            deadFor = 0f;
            Show(screen == Screen.Playing ? Screen.Playing : screen);
        }

        public void ShowMainMenu() => Show(Screen.Main);

        void Show(Screen s)
        {
            screen = s;
            selected = 0;
            pendingPress = -1;
            draggingSlider = false;
            bool menuUp = s != Screen.Playing;
            bool frozen = s == Screen.Main || s == Screen.Paused || (s == Screen.Settings && settingsReturn != Screen.RunOver);
            Frozen = frozen;
            HideHud = menuUp;
            Time.timeScale = frozen ? 0f : 1f;
            if (follow != null) follow.enabled = !(s == Screen.Main || (s == Screen.Settings && settingsReturn == Screen.Main));
            if (menuUp) input.Blocked = true;
            else unblockFrame = Time.frameCount + 1;   // the press that closed the menu mustn't also jump or fire
            SetCursor(!menuUp);
            BuildItems();
        }

        static void SetCursor(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        void BuildItems()
        {
            items.Clear();
            switch (screen)
            {
                case Screen.Main:
                    Button("Play", () => Show(Screen.Playing));
                    Button("Settings", () => OpenSettings(Screen.Main));
                    Button("Quit", Quit);
                    break;
                case Screen.Paused:
                    Button("Resume", () => Show(Screen.Playing));
                    Button("Restart run", () => { screen = Screen.Playing; restart(); });
                    Button("Settings", () => OpenSettings(Screen.Paused));
                    Button("Main menu", () => { screen = Screen.Main; restart(); });
                    Button("Quit to desktop", Quit);
                    break;
                case Screen.RunOver:
                    Button("Try again", () => { screen = Screen.Playing; restart(); });
                    Button("Main menu", () => { screen = Screen.Main; restart(); });
                    Button("Quit to desktop", Quit);
                    break;
                case Screen.Settings:
                    Slider("Mouse sensitivity", () => GameSettings.MouseSensitivity, v => GameSettings.MouseSensitivity = v);
                    Slider("Controller sensitivity", () => GameSettings.StickSensitivity, v => GameSettings.StickSensitivity = v);
                    Toggle("Invert look Y", () => GameSettings.InvertY, v => GameSettings.InvertY = v);
                    Toggle("Fullscreen", () => GameSettings.Fullscreen, v => GameSettings.Fullscreen = v);
                    Button("Back", () => Show(settingsReturn));
                    break;
            }
        }

        void Button(string label, Action press) => items.Add(new Item { label = label, press = press });

        void Slider(string label, Func<float> get, Action<float> set) =>
            items.Add(new Item { label = label, get = get, set = set, min = cfg.sensitivityMin, max = cfg.sensitivityMax, step = cfg.sensitivityStep });

        void Toggle(string label, Func<bool> get, Action<bool> set) =>
            items.Add(new Item { label = label, toggle = true, get = () => get() ? 1f : 0f, set = v => set(v > 0.5f), press = () => set(!get()) });

        void OpenSettings(Screen from)
        {
            settingsReturn = from;
            Show(Screen.Settings);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Update()
        {
            if (input == null) return;
            if (unblockFrame >= 0 && Time.frameCount >= unblockFrame && screen == Screen.Playing)
            {
                input.Blocked = false;
                unblockFrame = -1;
            }

            if (pendingPress >= 0)
            {
                int p = pendingPress;
                pendingPress = -1;
                if (screen != Screen.Playing) { Press(p); return; }
            }

            switch (screen)
            {
                case Screen.Playing:
                    if (input.PausePressed && (health == null || !health.IsDead)) { Show(Screen.Paused); return; }
                    // Clicking back into the window after alt-tab recaptures the mouse.
                    if (input.ClickPressed && Cursor.lockState != CursorLockMode.Locked) SetCursor(true);
                    if (health != null && health.IsDead)
                    {
                        input.Blocked = true;
                        deadFor += Time.unscaledDeltaTime;
                        if (deadFor >= cfg.deathScreenDelay) EnterRunOver();
                    }
                    return;
                case Screen.RunOver:
                    if (input.RestartPressed) { screen = Screen.Playing; restart(); return; }
                    break;
            }

            if (input.PausePressed || input.BackPressed)
            {
                if (screen == Screen.Paused) { Show(Screen.Playing); return; }
                if (screen == Screen.Settings) { Show(settingsReturn); return; }
            }
            Navigate();
        }

        void EnterRunOver()
        {
            runTime = run.Sim.Time;
            kills = run.Sim.Kills;
            elders = run.Sim.EldersSlain;
            eaten = 0;
            var families = run.Config.families;
            for (int f = 0; f < families.Count; f++) eaten += run.Sim.Eating.Count(f);
            mutationLines.Clear();
            var ms = run.Mutations;
            for (int m = 0; m < ms.Count; m++)
                if (ms.Level(m) > 0) mutationLines.Add($"{ms.Config(m).displayName} {ms.Level(m)}");
            newBest = runTime > GameSettings.BestTime;
            if (newBest) GameSettings.BestTime = runTime;
            Show(Screen.RunOver);
        }

        void Navigate()
        {
            if (items.Count == 0) return;
            Vector2 nav = input.Navigate;
            int dir = 0;
            if (Mathf.Abs(nav.y) >= cfg.stickThreshold && Mathf.Abs(nav.y) >= Mathf.Abs(nav.x)) dir = nav.y > 0 ? 1 : 2;
            else if (Mathf.Abs(nav.x) >= cfg.stickThreshold) dir = nav.x > 0 ? 4 : 3;

            bool fire = false;
            if (dir != heldDir) { heldDir = dir; heldFor = 0f; repeatIn = cfg.repeatDelay; fire = dir != 0; }
            else if (dir != 0)
            {
                heldFor += Time.unscaledDeltaTime;
                repeatIn -= Time.unscaledDeltaTime;
                if (repeatIn <= 0f) { fire = true; repeatIn = cfg.repeatInterval; }
            }

            if (fire)
            {
                if (dir == 1) selected = (selected + items.Count - 1) % items.Count;
                else if (dir == 2) selected = (selected + 1) % items.Count;
                else Adjust(dir == 4 ? 1 : -1);
            }

            if (input.SubmitPressed) Press(selected);
        }

        void Adjust(int sign)
        {
            var it = items[selected];
            if (it.toggle) it.press();
            else if (it.IsSlider) it.set(Mathf.Clamp(Snap(it.get() + sign * it.step, it), it.min, it.max));
        }

        static float Snap(float v, in Item it) => Mathf.Round(v / it.step) * it.step;

        void Press(int i)
        {
            if (i < 0 || i >= items.Count) return;
            items[i].press?.Invoke();
        }

        void LateUpdate()
        {
            // The main menu's camera slowly circles the scavenger standing on the map.
            bool orbit = screen == Screen.Main || (screen == Screen.Settings && settingsReturn == Screen.Main);
            if (!orbit || cam == null || player == null) return;
            orbitYaw += cfg.orbitSpeed * Time.unscaledDeltaTime;
            var rot = Quaternion.Euler(0f, orbitYaw, 0f);
            Vector3 pos = player.position + rot * new Vector3(0f, cfg.orbitHeight, -cfg.orbitRadius);
            Vector3 look = player.position + Vector3.up * cfg.orbitLookHeight + rot * Vector3.right * cfg.orbitLookSide;
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
        }

        // ---------- drawing ----------

        void OnGUI()
        {
            if (cfg == null || screen == Screen.Playing) return;
            float s = UnityEngine.Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = UnityEngine.Screen.width / s;
            MakeStyles();

            if (screen == Screen.Main || (screen == Screen.Settings && settingsReturn == Screen.Main))
            {
                // A shaded panel on the left that fades out to the right.
                float panel = w * 0.36f, fade = w * 0.14f;
                Fill(new Rect(0, 0, panel, ReferenceHeight), cfg.mainMenuShade);
                var old = GUI.color;
                GUI.color = cfg.mainMenuShade;
                GUI.DrawTexture(new Rect(panel, 0, fade, ReferenceHeight), FadeTexture());
                GUI.color = old;
            }
            else
                Fill(new Rect(0, 0, w, ReferenceHeight), cfg.backdrop);

            float x = Mathf.Max(80f, w * 0.07f);
            float y = ReferenceHeight * 0.2f;
            switch (screen)
            {
                case Screen.Main:
                    GUI.Label(new Rect(x, y, w, 140), Colour(cfg.title, cfg.accent), titleStyle);
                    GUI.Label(new Rect(x + 6, y + 128, w, 40), Colour(cfg.subtitle, cfg.dimText), subStyle);
                    y += 230;
                    break;
                case Screen.Paused:
                    GUI.Label(new Rect(x, y, w, 140), Colour("Paused", cfg.accent), titleStyle);
                    y += 180;
                    break;
                case Screen.Settings:
                    GUI.Label(new Rect(x, y, w, 140), Colour("Settings", cfg.accent), titleStyle);
                    y += 180;
                    break;
                case Screen.RunOver:
                    y = DrawRunOver(x, y, w);
                    break;
            }

            DrawItems(x, y, w);

            string version = $"v{Application.version}";
            GUI.Label(new Rect(x, ReferenceHeight - 60, 600, 36), Colour(version, cfg.dimText), smallStyle);
            string hint = screen == Screen.Settings ? "Left / right to change.   Back: Esc / B" : "Select: Enter / A";
            GUI.Label(new Rect(w - 760, ReferenceHeight - 60, 700, 36), Colour(hint, cfg.dimText), new GUIStyle(smallStyle) { alignment = TextAnchor.UpperRight });
        }

        float DrawRunOver(float x, float y, float w)
        {
            GUI.Label(new Rect(x, y - 40, w, 140), Colour("You died", cfg.accent), titleStyle);
            y += 110;
            string best = newBest ? Colour("  New best!", cfg.accent) : Colour($"  Best {Clock(GameSettings.BestTime)}", cfg.dimText);
            GUI.Label(new Rect(x + 4, y, w, 48), Colour($"Survived {Clock(runTime)}", cfg.text) + best, statStyle);
            y += 56;
            GUI.Label(new Rect(x + 4, y, w, 40), Colour($"{kills} killed     {eaten} eaten     {elders} elder{(elders == 1 ? "" : "s")} slain", cfg.dimText), subStyle);
            y += 44;
            string grown = mutationLines.Count == 0 ? "The gun grew nothing." : "The gun grew: " + string.Join(", ", mutationLines);
            GUI.Label(new Rect(x + 4, y, w - x - 40, 40), Colour(grown, cfg.dimText), subStyle);
            return y + 80;
        }

        void DrawItems(float x, float y, float w)
        {
            var e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool mouseMoved = (mouse - lastMouse).sqrMagnitude > 0.5f;
            lastMouse = mouse;
            float rowW = 760f;

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var row = new Rect(x - 20, y + i * cfg.rowHeight, rowW, cfg.rowHeight - 6);
                bool over = row.Contains(mouse);
                if (over && mouseMoved && e.type == EventType.Repaint) selected = i;
                bool sel = i == selected;

                if (sel) Fill(row, new Color(cfg.accent.r, cfg.accent.g, cfg.accent.b, 0.22f));
                if (sel) Fill(new Rect(row.x, row.y, 6, row.height), cfg.accent);
                GUI.Label(new Rect(row.x + 28, row.y + 6, 420, row.height), Colour(it.label, sel ? cfg.text : cfg.dimText), itemStyle);

                Rect bar = new(row.x + 440, row.y + row.height * 0.5f - 7, 220, 14);
                if (it.toggle)
                {
                    bool on = it.get() > 0.5f;
                    GUI.Label(new Rect(row.x + 440, row.y + 6, 300, row.height), Colour(on ? "On" : "Off", on ? cfg.accent : cfg.dimText), itemStyle);
                }
                else if (it.IsSlider)
                {
                    float t = Mathf.InverseLerp(it.min, it.max, it.get());
                    Fill(bar, new Color(1f, 1f, 1f, 0.15f));
                    Fill(new Rect(bar.x, bar.y, bar.width * t, bar.height), sel ? cfg.accent : cfg.dimText);
                    GUI.Label(new Rect(bar.xMax + 16, row.y + 6, 120, row.height), Colour($"{it.get():0.00}x", cfg.dimText), itemStyle);
                }

                if (e.type == EventType.MouseDown && e.button == 0 && over)
                {
                    selected = i;
                    if (it.IsSlider) draggingSlider = true;
                    else { pendingPress = i; e.Use(); }
                }
                if (draggingSlider && sel && it.IsSlider && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
                {
                    float t = Mathf.Clamp01((mouse.x - bar.x) / bar.width);
                    it.set(Snap(Mathf.Lerp(it.min, it.max, t), it));
                    e.Use();
                }
            }
            if (e.type == EventType.MouseUp) draggingSlider = false;
        }

        static string Clock(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            return $"{total / 60}:{total % 60:00}";
        }

        static string Colour(string text, Color c) => $"<color=#{ColorUtility.ToHtmlStringRGBA(c)}>{text}</color>";

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        Texture2D fadeTex;

        // White fading from opaque to clear, left to right, tinted when drawn.
        Texture2D FadeTexture()
        {
            if (fadeTex != null) return fadeTex;
            const int width = 64;
            fadeTex = new Texture2D(width, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < width; i++) fadeTex.SetPixel(i, 0, new Color(1f, 1f, 1f, 1f - i / (width - 1f)));
            fadeTex.Apply();
            return fadeTex;
        }

        void MakeStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = cfg.titleSize, fontStyle = FontStyle.Bold, richText = true };
            subStyle = new GUIStyle(GUI.skin.label) { fontSize = cfg.smallSize + 4, richText = true, wordWrap = true };
            itemStyle = new GUIStyle(GUI.skin.label) { fontSize = cfg.itemSize, richText = true };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = cfg.smallSize, richText = true };
            statStyle = new GUIStyle(GUI.skin.label) { fontSize = cfg.itemSize + 4, fontStyle = FontStyle.Bold, richText = true };
        }

        void OnDestroy()
        {
            if (fadeTex != null) Destroy(fadeTex);
            Frozen = false;
            HideHud = false;
            Time.timeScale = 1f;
        }
    }
}
