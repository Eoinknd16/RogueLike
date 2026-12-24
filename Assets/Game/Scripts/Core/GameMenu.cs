using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Roguelike
{
    /// <summary>
    /// Intro cutscene, main menu, pause menu, settings and run-over screen, drawn with IMGUI like the HUD.
    /// Works with mouse, keyboard and gamepad: up/down picks a row, left/right moves a slider,
    /// submit presses, back (or Esc / Start) leaves. Lives on the Bootstrap object, so it outlives
    /// the world it sits over.
    /// </summary>
    public partial class GameMenu : MonoBehaviour
    {
        public enum Screen { Intro, Main, Playing, Paused, Settings, RunOver, Surgery, Campaign, Heroes, Character, Map, Controls, Chapter, Notes, Friends, Party, PartyHost }

        /// <summary>True while a menu freezes the run (intro, main menu, pause, settings over either).</summary>
        public static bool Frozen { get; private set; }
        /// <summary>True while any menu is up, so the HUD stays out of its way.</summary>
        public static bool HideHud { get; private set; }
        /// <summary>The screen showing now.</summary>
        public static Screen Current { get; private set; }
        /// <summary>True while the menu scene is up (intro or main menu), not the run.</summary>
        public static bool InMenuScene { get; private set; }
        /// <summary>Menu sounds: GameAudio listens.</summary>
        public static event Action<GameAudio.UiCue> Cue;
        int cueSelected;

        const float ReferenceHeight = 1080f;

        MenuConfig cfg;
        GameInput input;
        Action restart;
        bool hasCampaign;
        RunController run;
        PlayerHealth health;
        ThirdPersonCamera follow;
        Transform player;
        Camera cam;
        MenuStage stage;
        IntroVideo intro;
        float baseFov;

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

        // A screen is drawn in two passes a frame, and rows are only picked in the second. The first mustn't use the movement up.
        bool MouseMoved(Vector2 mouse) => Moved(Event.current.type, mouse, ref lastMouse);
        public static bool Moved(EventType pass, Vector2 mouse, ref Vector2 last)
        {
            if (pass != EventType.Repaint || (mouse - last).sqrMagnitude <= 0.5f) return false;
            last = mouse;
            return true;
        }

        int pendingPress = -1;   // a click, run in Update rather than mid-draw, since it can rebuild the world
        bool draggingSlider;

        // Look: fade from black after the intro, slide-in on appearing, the selected row's slide.
        float fadeLeft;
        float shownFor;
        float skipPromptLeft;
        readonly List<float> slide = new();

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
            public bool percent;
            // Surgery rows: the part shown, stepping through the choices, and the mount.
            public Func<string> value;
            public Action<int> cycle;
            public GraftMount mount;
            public GraftConfig graft;
            // Character rows.
            public AttributeDef attribute;
            public bool IsSlider => get != null && !toggle;
        }

        readonly List<Item> items = new();

        public void Init(MenuConfig config, GameInput gameInput, Action restartWorld, bool campaignAvailable = false)
        {
            cfg = config;
            input = gameInput;
            restart = restartWorld;
            hasCampaign = campaignAvailable;
            white = Texture2D.whiteTexture;
            if (cfg.introVideo != null)
            {
                intro = IntroVideo.Create(transform);
                if (cfg.introAtLaunch) screen = Screen.Intro;
            }
        }

        /// <summary>Points the menu at a freshly built world. Called after every build or restart.</summary>
        public void Bind(RunController runController, PlayerHealth playerHealth, ThirdPersonCamera camera, Transform playerTransform, MenuStage menuStage)
        {
            run = runController;
            health = playerHealth;
            follow = camera;
            player = playerTransform;
            stage = menuStage;
            surgery = null;   // it went with the old world
            cam = camera != null ? camera.GetComponent<Camera>() : Camera.main;
            baseFov = cam != null ? cam.fieldOfView : 60f;
            orbitYaw = playerTransform != null ? playerTransform.eulerAngles.y + cfg.orbitStartAngle : 0f;
            deadFor = 0f;
            Show(screen == Screen.Playing ? Screen.Playing : screen);
        }

        public void ShowMainMenu() => Show(Screen.Main);

        bool OnMainMenu => screen == Screen.Main || screen == Screen.Campaign || screen == Screen.Heroes || OnPartyMenu || (screen == Screen.Settings && settingsReturn == Screen.Main) || (screen == Screen.Friends && JoiningSomebody);
        bool StageUp => (screen == Screen.Intro && afterCutscene == null) || OnMainMenu;
        /// <summary>Set while the cutscene plays in the middle of a game: what happens when it ends.</summary>
        Action afterCutscene;

        void Show(Screen s)
        {
            if (s != screen) shownFor = 0f;
            if (screen == Screen.Surgery && s != Screen.Surgery) CloseSurgery();
            if (s == Screen.Paused && screen == Screen.Playing) Cue?.Invoke(GameAudio.UiCue.Pause);
            else if (s == Screen.Playing && OnMainMenu) Cue?.Invoke(GameAudio.UiCue.RunStart);
            else if (s == Screen.RunOver && screen != Screen.RunOver) Cue?.Invoke(GameAudio.UiCue.RunEnd);
            Current = s;
            cueSelected = 0;
            screen = s;
            selected = 0;
            InMenuScene = StageUp;
            pendingPress = -1;
            draggingSlider = false;
            bool menuUp = s != Screen.Playing;
            Freeze(StopsTime);
            HideHud = menuUp;
            if (follow != null) follow.enabled = !StageUp && s != Screen.Surgery;

            if (stage != null)
            {
                stage.Show(StageUp, player);
                if (StageUp) stage.Pose(picking: s == Screen.Heroes || OnPartyMenu);
                if (s == Screen.Heroes || OnPartyMenu) run.Gun.AimAhead();   // the hips follow the gun, and nothing turns it while frozen
                if (!StageUp && cam != null) cam.fieldOfView = baseFov;
            }
            // The world isn't seen behind the cutscene, so don't draw it.
            if (cam != null) cam.enabled = s != Screen.Intro;
            if (s == Screen.Intro)
            {
                skipPromptLeft = 0f;
                if (intro == null || cfg.introVideo == null) { IntroDone(); return; }
                if (!intro.Playing) intro.Play(cfg.introVideo, IntroDone);
            }

            if (menuUp) input.Blocked = true;
            else unblockFrame = Time.frameCount + 1;   // the press that closed the menu mustn't also jump or fire
            SetCursor(!menuUp);
            if (s == Screen.Intro) Cursor.visible = false;
            BuildItems();
        }

        // Not with friends about: it's their time too.
        bool StopsTime => (screen == Screen.Intro || screen == Screen.Main || screen == Screen.Campaign || screen == Screen.Heroes || screen == Screen.Paused || screen == Screen.Surgery
            || screen == Screen.Character || screen == Screen.Map || screen == Screen.Controls || screen == Screen.Chapter || screen == Screen.Notes || screen == Screen.Friends || OnPartyMenu
            || (screen == Screen.Settings && settingsReturn != Screen.RunOver)) && (StageUp || !Coop.Together);

        void Freeze(bool on)
        {
            Frozen = on;
            Time.timeScale = on ? 0f : 1f;
        }

        void IntroDone()
        {
            fadeLeft = cfg.fadeIn;
            if (afterCutscene != null)
            {
                var next = afterCutscene;
                afterCutscene = null;
                next();
                return;
            }
            Show(Screen.Main);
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
                    if (hasCampaign) Button("Campaign", OpenCampaign);
                    if (HasParty) Button("Multiplayer", OpenParty);
                    Button(hasCampaign ? "Survival" : "New Run", () => StartMode(GameMode.Survival));
                    Button("Settings", () => OpenSettings(Screen.Main));
                    if (intro != null && !string.IsNullOrEmpty(cfg.watchIntroLabel)) Button(cfg.watchIntroLabel, () => Show(Screen.Intro));
                    Button("Quit Game", Quit);
                    break;
                case Screen.Campaign:
                    Button("Continue", EnterCampaign);
                    if (CanPlayTogether) Button("Join a friend", () => OpenFriends(Screen.Campaign));
                    Button("New campaign", () => Show(Screen.Heroes));
                    Button("Back", LeaveHeroes);
                    break;
                case Screen.Heroes:
                    foreach (var h in campaignCfg.heroes)
                    {
                        string id = h.id;
                        Button(h.displayName, () => StartNewCampaign(id));
                    }
                    Button("Back", LeaveHeroes);
                    break;
                case Screen.Party: BuildPartyItems(); break;
                case Screen.PartyHost: BuildPartyHostItems(); break;
                case Screen.Paused when InParty: BuildPartyPauseItems(); break;
                case Screen.Paused:
                    Button("Resume", () => Show(Screen.Playing));
                    if (HasMap) Button("Map", OpenMap);
                    if (HasCharacterScreen) Button(CharacterLabel(), () => OpenCharacter(Screen.Paused));
                    if (HasNotes) Button(Fond ? "My friends" : "Field notes", () => OpenNotes(Screen.Paused));
                    if (CanPlayTogether && GameSession.Mode == GameMode.Campaign && !GameSession.InPractice) Button(FriendsLabel(), () => OpenFriends(Screen.Paused));
                    Button(GameSession.Mode == GameMode.Campaign ? "Back to the last table" : "Restart run", () => { screen = Screen.Playing; restart(); });
                    Button("Controls", () => OpenControls(Screen.Paused));
                    Button("Settings", () => OpenSettings(Screen.Paused));
                    Button("Main menu", GoToMainMenu);
                    Button("Quit to desktop", Quit);
                    break;
                case Screen.RunOver:
                    Button(GameSession.Mode == GameMode.Campaign ? "Wake up" : "Try again", () => { screen = Screen.Playing; restart(); });
                    Button("Main menu", GoToMainMenu);
                    Button("Quit to desktop", Quit);
                    break;
                case Screen.Surgery:
                    BuildSurgeryItems();
                    break;
                case Screen.Character:
                    BuildCharacterItems();
                    break;
                case Screen.Map:
                    BuildMapItems();
                    break;
                case Screen.Controls:
                    Button("Back", () => Show(controlsReturn));
                    break;
                case Screen.Chapter:
                    BuildChapterItems();
                    break;
                case Screen.Notes:
                    BuildNoteItems();
                    break;
                case Screen.Friends:
                    BuildFriendItems();
                    break;
                case Screen.Settings:
                    Slider("Mouse sensitivity", () => GameSettings.MouseSensitivity, v => GameSettings.MouseSensitivity = v);
                    Slider("Controller sensitivity", () => GameSettings.StickSensitivity, v => GameSettings.StickSensitivity = v);
                    Toggle("Controller aim help", () => GameSettings.AimHelp, v => GameSettings.AimHelp = v);
                    Toggle("Invert look Y", () => GameSettings.InvertY, v => GameSettings.InvertY = v);
                    Volume("Sound volume", () => GameSettings.SoundVolume, v => GameSettings.SoundVolume = v);
                    Volume("Ambience volume", () => GameSettings.AmbienceVolume, v => GameSettings.AmbienceVolume = v);
                    Toggle("Blood and gore", () => GameSettings.Gore, v => GameSettings.Gore = v);
                    if (LookSwitcher.Current != null)
                        items.Add(new Item { label = "Look", value = () => LookSwitcher.Current.StyleName, cycle = s => LookSwitcher.Current.Step(s), press = () => LookSwitcher.Current.Step(1) });
                    Toggle("Fullscreen", () => GameDisplay.Fullscreen, v => GameDisplay.Fullscreen = v);
                    Button("Back", () => Show(settingsReturn));
                    break;
            }
            slide.Clear();
            for (int i = 0; i < items.Count; i++) slide.Add(0f);
        }

        /// <summary>Starts playing a mode, rebuilding the world if it was built for the other one.</summary>
        void StartMode(GameMode mode)
        {
            if (GameSession.Mode == mode) { Show(Screen.Playing); return; }
            GameSession.Mode = mode;
            Cue?.Invoke(GameAudio.UiCue.RunStart);
            screen = Screen.Playing;
            restart();
        }

        void Button(string label, Action press) => items.Add(new Item { label = label, press = press });

        void Slider(string label, Func<float> get, Action<float> set) =>
            items.Add(new Item { label = label, get = get, set = set, min = cfg.sensitivityMin, max = cfg.sensitivityMax, step = cfg.sensitivityStep });

        void Volume(string label, Func<float> get, Action<float> set) =>
            items.Add(new Item { label = label, get = get, set = set, min = 0f, max = 1f, step = 0.05f, percent = true });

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
            float dt = Time.unscaledDeltaTime;
            shownFor += dt;
            fadeLeft = Mathf.Max(0f, fadeLeft - dt);

            if (screen == Screen.Intro)
            {
                // First press shows the prompt, a second press soon after skips. Stops an accidental skip.
                skipPromptLeft = Mathf.Max(0f, skipPromptLeft - dt);
                if (AnyPressed())
                {
                    if (skipPromptLeft > 0f) intro.Skip();
                    else skipPromptLeft = cfg.skipWindow;
                }
                return;
            }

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
                    if (input.PausePressed && (health == null || !health.IsDead || health.Down || InParty)) { Show(Screen.Paused); return; }
                    if (input.MapPressed && HasMap && (health == null || !health.IsDead)) { Cue?.Invoke(GameAudio.UiCue.Pause); OpenMap(); return; }
                    if (input.NotesPressed && HasNotes && (health == null || !health.IsDead)) { Cue?.Invoke(GameAudio.UiCue.Pause); OpenNotes(Screen.Playing); return; }
                    if (input.CharacterPressed && HasCharacterScreen && (health == null || !health.IsDead)) { Cue?.Invoke(GameAudio.UiCue.Pause); OpenCharacter(Screen.Playing); return; }
                    // Clicking back into the window after alt-tab recaptures the mouse.
                    if (input.ClickPressed && Cursor.lockState != CursorLockMode.Locked) SetCursor(true);
                    if (health is { IsDead: true, Down: false } && !InParty)   // a party game puts them back itself
                    {
                        input.Blocked = true;
                        deadFor += Time.unscaledDeltaTime;
                        if (deadFor >= cfg.deathScreenDelay + (mapSite != null && mapSite.GettingUp ? cfg.deathScreenLonger : 0f) || deadFor > 1f && input.SkipPressed) EnterRunOver();
                    }
                    return;
                case Screen.RunOver:
                    if (input.RestartPressed) { screen = Screen.Playing; restart(); return; }
                    break;
            }

            if (screen != Screen.Playing && Frozen != StopsTime) Freeze(StopsTime);   // somebody came, or the last one went
            if (screen == Screen.Friends)
            {
                // Friends come and go, and knocking ends, while this is up.
                if (friendsShown != FriendsNow) { friendsShown = FriendsNow; Refresh(); }
                if (TypeAddress()) return;
                if (input.PausePressed || input.BackPressed) { Cue?.Invoke(GameAudio.UiCue.Back); LeaveFriends(); return; }
            }
            if (TypeName()) return;
            if (screen == Screen.Map)
            {
                if (input.MapKeyPressed || input.PausePressed || input.BackPressed) { Cue?.Invoke(GameAudio.UiCue.Back); Show(Screen.Playing); return; }
                UpdateMap();
            }
            if (screen == Screen.Character && input.CharacterKeyPressed) { Cue?.Invoke(GameAudio.UiCue.Back); LeaveCharacter(); return; }
            if (screen == Screen.Notes)
            {
                if (input.NotesKeyPressed || input.PausePressed || input.BackPressed) { Cue?.Invoke(GameAudio.UiCue.Back); Show(notesReturn); return; }
                DrawAPicture();
            }
            if (input.PausePressed || input.BackPressed)
            {
                if (screen == Screen.Character) { Cue?.Invoke(GameAudio.UiCue.Back); LeaveCharacter(); return; }
                if (screen == Screen.Paused || screen == Screen.Settings || screen == Screen.Surgery) Cue?.Invoke(GameAudio.UiCue.Back);
                if (screen == Screen.Surgery) { CancelSurgery(); return; }
                if (screen == Screen.Controls) { Cue?.Invoke(GameAudio.UiCue.Back); Show(controlsReturn); return; }
                if (screen == Screen.Chapter) { Cue?.Invoke(GameAudio.UiCue.Back); Show(Screen.Playing); return; }
                if (screen == Screen.Paused) { Show(Screen.Playing); return; }
                if (screen == Screen.Settings) { Show(settingsReturn); return; }
                if (screen == Screen.Campaign) { Cue?.Invoke(GameAudio.UiCue.Back); LeaveHeroes(); return; }
                if (screen == Screen.Heroes) { Cue?.Invoke(GameAudio.UiCue.Back); LeaveHeroes(); return; }
                if (screen == Screen.Party) { Cue?.Invoke(GameAudio.UiCue.Back); LeaveParty(); return; }
                if (screen == Screen.PartyHost) { Cue?.Invoke(GameAudio.UiCue.Back); Show(Screen.Party); return; }
            }
            if (screen == Screen.Surgery) { UpdateSurgery(); return; }
            if (!TypingLetters && !TypingName) Navigate();
            if (screen == Screen.Heroes || screen == Screen.Campaign) PreviewSelectedHero();
            if (OnPartyMenu) PreviewPartyHero();
            if (selected != cueSelected)
            {
                cueSelected = selected;
                Cue?.Invoke(GameAudio.UiCue.Navigate);
            }

            for (int i = 0; i < slide.Count; i++)
                slide[i] = Mathf.MoveTowards(slide[i], i == selected ? 1f : 0f, cfg.selectSpeed * dt);
        }

        static bool AnyPressed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
            var m = Mouse.current;
            if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
            var g = Gamepad.current;
            return g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonNorth.wasPressedThisFrame
                                 || g.buttonWest.wasPressedThisFrame || g.startButton.wasPressedThisFrame || g.selectButton.wasPressedThisFrame);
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
            newBest = GameSession.Mode == GameMode.Survival && runTime > GameSettings.BestTime;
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

            // Somebody who's just died was pressing everything.
            if (input.SubmitPressed && (screen != Screen.RunOver || shownFor > 0.6f)) Press(selected);
        }

        void Adjust(int sign)
        {
            var it = items[selected];
            if (it.cycle != null) it.cycle(sign);
            else if (it.toggle) it.press();
            else if (it.IsSlider) it.set(Mathf.Clamp(Snap(it.get() + sign * it.step, it), it.min, it.max));
            Cue?.Invoke(GameAudio.UiCue.Navigate);
        }

        static float Snap(float v, in Item it) => Mathf.Round(v / it.step) * it.step;

        void Press(int i)
        {
            if (i < 0 || i >= items.Count) return;
            if (!items[i].IsSlider) Cue?.Invoke(items[i].label == "Back" ? GameAudio.UiCue.Back : GameAudio.UiCue.Confirm);
            items[i].press?.Invoke();
        }

        void LateUpdate()
        {
            if (screen == Screen.Surgery) { if (surgery != null && cam != null) surgery.Draw(cam); return; }
            if (!StageUp || cam == null || screen == Screen.Intro) return;
            if (stage != null) { stage.PlaceCamera(cam); return; }

            // No stage: the camera slowly circles the scavenger standing on the map.
            if (player == null) return;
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

            if (screen == Screen.Intro)
            {
                var frame = intro != null ? intro.Frame : null;
                if (frame != null && intro.Started)
                    GUI.DrawTexture(new Rect(0, 0, w, ReferenceHeight), frame, ScaleMode.ScaleToFit, false);
                if (skipPromptLeft > 0f && intro != null && intro.Started)
                {
                    var c = cfg.text;
                    c.a = Mathf.Clamp01(skipPromptLeft / 0.4f);
                    var style = new GUIStyle(smallStyle) { alignment = TextAnchor.LowerRight };
                    Shadowed(new Rect(w - 760, ReferenceHeight - 90, 700, 50), cfg.skipPrompt, style, c);
                }
                return;
            }

            // How far the screen has come in: drives the title and buttons sliding in.
            float appear = Ease(Mathf.Clamp01(shownFor / cfg.appearTime));

            if (screen == Screen.Main || screen == Screen.Campaign || screen == Screen.Heroes || OnPartyMenu)
            {
                HearName();
                DrawMainPanel(w, appear);
                DrawFade(w);
                return;
            }
            if (screen == Screen.Surgery)
            {
                DrawSurgery(w, appear);
                DrawFade(w);
                return;
            }
            if (screen == Screen.Map)
            {
                MakePanelArt();
                DrawMap(w, appear);
                DrawFade(w);
                return;
            }
            // What's left of them is worth seeing.
            Fill(new Rect(0, 0, w, ReferenceHeight), screen == Screen.RunOver ? WithAlpha(cfg.backdrop, cfg.backdrop.a * cfg.deathShade * appear) : cfg.backdrop);

            float x = Mathf.Max(80f, w * 0.07f);
            float y = ReferenceHeight * 0.2f;
            // The main menu's panel, coming in from the other side.
            MakePanelArt();
            float side = Mathf.Min(x + 960f, w * 0.72f);
            GUI.DrawTextureWithTexCoords(new Rect((appear - 1f) * side, 0f, side, ReferenceHeight), panelTex, new Rect(1f, 0f, -1f, 1f));
            GUI.DrawTexture(new Rect(side * appear - 20f, ReferenceHeight * 0.5f - 28f, 34f, 56f), diamondTex);
            x += (appear - 1f) * 120f;
            if (screen == Screen.Character)
            {
                DrawCharacter(x, w, appear);
                Shadowed(new Rect(w - 760, ReferenceHeight - 64, 700, 40), $"Spend a point: {Buttons.Name(Act.Submit)}.   Back: {(Buttons.Pad ? Buttons.Name(Act.Back) : "Tab")}", new GUIStyle(smallStyle) { alignment = TextAnchor.UpperRight }, cfg.dimText);
                DrawFade(w);
                return;
            }
            switch (screen)
            {
                case Screen.Paused:
                    if (items.Count > 9) y = ReferenceHeight * 0.13f;
                    y = Heading(x, y, w, "Paused", appear);
                    break;
                case Screen.Settings:
                    y = Heading(x, ReferenceHeight * 0.1f, w, "Settings", appear);
                    break;
                case Screen.Friends:
                    y = Heading(x, ReferenceHeight * 0.12f, w, JoiningSomebody ? "Join a friend" : "Play together", appear);
                    y = DrawFriends(x, y, w);
                    break;
                case Screen.RunOver:
                    y = DrawRunOver(x, y, w);
                    break;
                case Screen.Controls:
                    y = Heading(x, ReferenceHeight * 0.07f, w, "Controls", appear);
                    DrawControls(x, y, appear);
                    DrawFade(w);
                    return;
                case Screen.Chapter:
                    DrawChapter(x, w, appear);
                    DrawFade(w);
                    return;
                case Screen.Notes:
                    DrawNotes(x, w, appear);
                    DrawFade(w);
                    return;
            }

            DrawItems(x, y, appear);

            string version = $"v{Application.version}";
            Shadowed(new Rect(x, ReferenceHeight - 64, 600, 40), version, smallStyle, cfg.dimText);
            string hint = screen == Screen.Settings ? $"Left / right to change.   Back: {Buttons.Name(Act.Back)}" : $"Select: {Buttons.Name(Act.Submit)}";
            Shadowed(new Rect(w - 760, ReferenceHeight - 64, 700, 40), hint, new GUIStyle(smallStyle) { alignment = TextAnchor.UpperRight }, cfg.dimText);
            DrawFade(w);
        }

        // A screen's name in the title's lettering, with a gold rule under it.
        float Heading(float x, float y, float w, string text, float appear)
        {
            var size = titleStyle.CalcSize(new GUIContent(text));
            Plain(new Rect(x + 4f, y + 6f, w, size.y), text, titleStyle, WithAlpha(new Color(0.05f, 0.02f, 0.05f), 0.55f * appear));
            Plain(new Rect(x, y, w, size.y), text, titleStyle, WithAlpha(cfg.cream, appear));
            y += size.y + 6f;
            Fill(new Rect(x + 4f, y, 330f, 2f), WithAlpha(cfg.gold, 0.8f * appear));
            return y + 34f;
        }

        void DrawFade(float w)
        {
            if (fadeLeft > 0f && cfg.fadeIn > 0f)
                Fill(new Rect(0, 0, w, ReferenceHeight), new Color(0f, 0f, 0f, Ease(fadeLeft / cfg.fadeIn)));
        }

        // ---------- main menu panel ----------

        Texture2D panelTex, bannerTex, badgeTex, diamondTex;
        GUIStyle kickerStyle, panelTitleStyle, panelItemStyle, keyStyle;

        /// <summary>The main menu: a curved panel on the right with the logo, centred buttons and key hints.</summary>
        void DrawMainPanel(float w, float appear)
        {
            MakePanelArt();
            float pw = w * cfg.panelWidth;
            float x0 = w - pw * appear;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, appear);
            GUI.DrawTexture(new Rect(x0, 0, pw, ReferenceHeight), panelTex);

            // The diamond sits on the edge where it bows out furthest.
            float dw = 34f, dh = 56f;
            GUI.DrawTexture(new Rect(x0 - dw * 0.5f + 3f, ReferenceHeight * 0.5f - dh * 0.5f, dw, dh), diamondTex);

            float cx = x0 + pw * (0.5f + cfg.panelCurve * 0.5f);
            float y = ReferenceHeight * 0.14f;
            float bob = Mathf.Sin(Time.unscaledTime * cfg.titleBobSpeed * Mathf.PI * 2f) * cfg.titleBob;

            float bw = cfg.badgeWidth, bh = bw * badgeTex.height / badgeTex.width;
            GUI.DrawTexture(new Rect(cx - bw * 0.5f, y + bob, bw, bh), badgeTex);
            y += bh + 12f;

            // "— L I V I N G —"
            string kicker = string.Join(" ", cfg.titleKicker.ToCharArray());
            var kSize = kickerStyle.CalcSize(new GUIContent(kicker));
            Plain(new Rect(cx - kSize.x * 0.5f, y + bob, kSize.x, kSize.y), kicker, kickerStyle, WithAlpha(cfg.gold, appear));
            float lineY = y + bob + kSize.y * 0.5f;
            Fill(new Rect(cx - kSize.x * 0.5f - 70f, lineY, 56f, 2f), WithAlpha(cfg.gold, 0.8f * appear));
            Fill(new Rect(cx + kSize.x * 0.5f + 14f, lineY, 56f, 2f), WithAlpha(cfg.gold, 0.8f * appear));
            y += kSize.y - 14f;

            var tSize = panelTitleStyle.CalcSize(new GUIContent(cfg.title));
            var tRect = new Rect(cx - tSize.x * 0.5f, y + bob, tSize.x, tSize.y);
            Plain(new Rect(tRect.x + 4f, tRect.y + 6f, tRect.width, tRect.height), cfg.title, panelTitleStyle, WithAlpha(new Color(0.05f, 0.02f, 0.05f), 0.55f * appear));
            Plain(tRect, cfg.title, panelTitleStyle, WithAlpha(cfg.cream, appear));
            y += tSize.y + 40f;

            // Buttons, centred; the selected one sits on a gold banner.
            var e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool mouseMoved = MouseMoved(mouse);
            for (int i = 0; i < items.Count; i++)
            {
                float rowIn = Ease(Mathf.Clamp01(appear * 1.6f - i * 0.15f));
                float sl = i < slide.Count ? slide[i] : (i == selected ? 1f : 0f);
                var row = new Rect(cx - cfg.bannerSize.x * 0.5f, y + i * cfg.panelRowHeight + (1f - rowIn) * 30f, cfg.bannerSize.x, cfg.bannerSize.y);
                bool over = row.Contains(mouse);
                if (over && mouseMoved && e.type == EventType.Repaint) selected = i;

                if (sl > 0f)
                {
                    // The banner grows out from the middle as a row is selected.
                    float bwNow = Mathf.Lerp(cfg.bannerSize.x * 0.6f, cfg.bannerSize.x, sl);
                    GUI.color = new Color(1f, 1f, 1f, sl * rowIn);
                    GUI.DrawTexture(new Rect(cx - bwNow * 0.5f, row.y, bwNow, row.height), bannerTex);
                }
                var c = Color.Lerp(cfg.cream, new Color(0.18f, 0.09f, 0.12f), sl);
                Plain(row, items[i].label, panelItemStyle, WithAlpha(c, rowIn));

                if (e.type == EventType.MouseDown && e.button == 0 && over)
                {
                    selected = i;
                    pendingPress = i;
                    e.Use();
                }
            }
            GUI.color = old;
            if (OnPartyMenu) DrawPartyPitch(cx, y + items.Count * cfg.panelRowHeight + 8f, pw * 0.78f, appear);

            // Key hints along the bottom of the panel.
            float hy = ReferenceHeight - 64f;
            float hx = cx - 150f;
            hx = KeyHint(hx, hy, "\u2191", appear);
            hx = KeyHint(hx - 6f, hy, "\u2193", appear);
            hx = HintText(hx + 4f, hy, "Navigate", appear);
            hx = KeyHint(hx + 26f, hy, Buttons.Name(Act.Submit), appear);
            HintText(hx + 4f, hy, "Select", appear);
            Plain(new Rect(x0 + pw - 130f, 18f, 110f, 30f), $"v{Application.version}", new GUIStyle(keyStyle) { alignment = TextAnchor.UpperRight }, WithAlpha(cfg.dimText, 0.7f * appear));
        }

        float KeyHint(float x, float y, string key, float alpha)
        {
            // No font here has arrow glyphs, so the arrow keys get a drawn triangle.
            bool arrow = key == "\u2191" || key == "\u2193";
            var size = arrow ? Vector2.zero : keyStyle.CalcSize(new GUIContent(key));
            float bw = Mathf.Max(26f, size.x + 14f);
            var box = new Rect(x, y, bw, 26f);
            var line = WithAlpha(cfg.cream, 0.55f * alpha);
            Fill(new Rect(box.x, box.y, box.width, 1.5f), line);
            Fill(new Rect(box.x, box.yMax - 1.5f, box.width, 1.5f), line);
            Fill(new Rect(box.x, box.y, 1.5f, box.height), line);
            Fill(new Rect(box.xMax - 1.5f, box.y, 1.5f, box.height), line);
            if (arrow)
            {
                var oldC = GUI.color;
                GUI.color = WithAlpha(cfg.cream, 0.9f * alpha);
                var tri = new Rect(box.center.x - 6f, box.center.y - 5f, 12f, 10f);
                // The texture points up; flipping its v coordinates points it down.
                GUI.DrawTextureWithTexCoords(tri, TriangleTexture(), key == "\u2191" ? new Rect(0, 0, 1, 1) : new Rect(0, 1, 1, -1));
                GUI.color = oldC;
            }
            else
                Plain(box, key, keyStyle, WithAlpha(cfg.cream, 0.9f * alpha));
            return box.xMax + 8f;
        }

        float HintText(float x, float y, string text, float alpha)
        {
            var st = new GUIStyle(keyStyle) { alignment = TextAnchor.MiddleLeft };
            var size = st.CalcSize(new GUIContent(text));
            Plain(new Rect(x, y, size.x + 4f, 26f), text, st, WithAlpha(cfg.cream, 0.75f * alpha));
            return x + size.x + 4f;
        }

        static Color WithAlpha(Color c, float a) { c.a *= a; return c; }

        Texture2D triTex;

        // A white triangle pointing up, tinted when drawn.
        Texture2D TriangleTexture()
        {
            if (triTex != null) return triTex;
            const int n = 32;
            triTex = NewTex(n, n);
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float half = (n - 1 - j) * 0.5f;   // wide at the bottom row, a point at the top
                float a = Smooth(-0.8f, 0.8f, half - Mathf.Abs(i - (n - 1) * 0.5f));
                triTex.SetPixel(i, j, new Color(1f, 1f, 1f, a));
            }
            triTex.Apply();
            return triTex;
        }

        static float Smooth(float edge0, float edge1, float x) { float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0)); return t * t * (3f - 2f * t); }

        static Texture2D NewTex(int w, int h) =>
            new(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        // The panel art is drawn into textures once, from the config's colours.
        void MakePanelArt()
        {
            if (panelTex != null) return;
            // One line each, whatever size they measure: letters are a hair wider at some resolutions, and the last would wrap out of sight.
            GUIStyle OneLine(Font font, int size, TextAnchor anchor) => new(GUI.skin.label) { fontSize = size, font = font, alignment = anchor, wordWrap = false, clipping = TextClipping.Overflow };
            kickerStyle = OneLine(cfg.titleFont, cfg.kickerSize, TextAnchor.UpperCenter);
            panelTitleStyle = OneLine(cfg.titleFont, cfg.panelTitleSize, TextAnchor.UpperCenter);
            panelItemStyle = OneLine(cfg.bodyFont, cfg.panelItemSize, TextAnchor.MiddleCenter);
            keyStyle = OneLine(cfg.bodyFont, 17, TextAnchor.MiddleCenter);

            // Panel: a vertical gradient whose left edge bows out at the middle, trimmed with a gold line
            // and a thinner one just inside it.
            const int pw = 512, ph = 1024;
            panelTex = NewTex(pw, ph);
            var px = new Color[pw * ph];
            float curve = cfg.panelCurve * pw;
            for (int j = 0; j < ph; j++)
            {
                float v = j / (ph - 1f);
                float d = 2f * v - 1f;
                float edge = 4f + curve * d * d;   // x of the edge on this row
                var fill = Color.Lerp(cfg.panelBottom, cfg.panelTop, v);
                for (int i = 0; i < pw; i++)
                {
                    float x = i - edge;
                    float inside = Smooth(-0.8f, 0.8f, x);
                    var c = fill;
                    c.a *= inside;
                    float trim = 1f - Smooth(2.5f, 4f, Mathf.Abs(x - 2.5f));
                    float inner = 1f - Smooth(0.6f, 1.6f, Mathf.Abs(x - 16f));
                    c = Color.Lerp(c, cfg.gold, trim);
                    c = Color.Lerp(c, WithAlpha(cfg.gold, 0.45f), inner * 0.6f);
                    if (trim > 0f) c.a = Mathf.Max(c.a, trim);
                    px[j * pw + i] = c;
                }
            }
            panelTex.SetPixels(px);
            panelTex.Apply();

            // Banner: gold with pointed ends, a darker rim and a small dark diamond near each end.
            const int bw = 512, bh = 80;
            bannerTex = NewTex(bw, bh);
            px = new Color[bw * bh];
            float point = bh * 0.5f;
            for (int j = 0; j < bh; j++)
            {
                float dv = Mathf.Abs(j - (bh - 1) * 0.5f);
                float half = bw * 0.5f - dv;   // 45-degree points
                for (int i = 0; i < bw; i++)
                {
                    float dx = Mathf.Abs(i - (bw - 1) * 0.5f);
                    float dist = half - dx;   // distance in from the pointed edge
                    float topDist = bh * 0.5f - dv;
                    float a = Smooth(-0.8f, 0.8f, Mathf.Min(dist, topDist));
                    var c = Color.Lerp(cfg.goldDark, cfg.gold, Mathf.Lerp(0.55f, 1f, j / (bh - 1f)));
                    float rim = 1f - Smooth(3f, 5f, Mathf.Min(dist, topDist));
                    c = Color.Lerp(c, cfg.goldDark, rim * 0.8f);
                    float ddx = Mathf.Abs(dx - (bw * 0.5f - point - 26f));
                    float dia = 1f - Smooth(8f, 9.5f, ddx + dv);
                    c = Color.Lerp(c, cfg.goldDark, dia);
                    c.a = a;
                    px[j * bw + i] = c;
                }
            }
            bannerTex.SetPixels(px);
            bannerTex.Apply();

            // Eye badge: an almond outline, a round iris with a dark pupil, and sun rays fanned over the top.
            const int ew = 256, eh = 176;
            badgeTex = NewTex(ew, eh);
            px = new Color[ew * eh];
            Vector2 centre = new(ew * 0.5f, 62f);
            const float ea = 86f, eb = 36f;
            float r = (ea * ea + eb * eb) / (2f * eb), off = r - eb;
            for (int j = 0; j < eh; j++)
            for (int i = 0; i < ew; i++)
            {
                var p = new Vector2(i, j);
                // Almond = the overlap of two circles; signed distance is the larger of the two.
                float d1 = (p - (centre + Vector2.up * off)).magnitude - r;
                float d2 = (p - (centre - Vector2.up * off)).magnitude - r;
                float almond = Mathf.Max(d1, d2);
                float ring = 1f - Smooth(4f, 5.5f, Mathf.Abs(almond + 5f));
                float rc = (p - centre).magnitude;
                float iris = 1f - Smooth(25f, 26.5f, rc);
                float pupil = 1f - Smooth(11f, 12.5f, new Vector2((p.x - centre.x) * 1.6f, p.y - centre.y).magnitude);
                // Rays: wedges on angles spread over the top, between two radii.
                float ang = Mathf.Atan2(p.y - centre.y, p.x - centre.x) * Mathf.Rad2Deg;   // up is +90
                float ray = 0f;
                if (ang > 15f && ang < 165f)
                {
                    float step = 25f;
                    float k = Mathf.Abs(Mathf.Repeat(ang - 90f + step * 0.5f, step) - step * 0.5f);   // degrees from the nearest ray
                    float len = Mathf.Abs(Mathf.Repeat((ang - 90f) / step + 0.5f, 2f) - 1f) < 0.5f ? 1f : 0.7f;
                    float r0 = 62f, r1 = 62f + 46f * len;
                    float width = Mathf.Lerp(6f, 1f, Mathf.Clamp01((rc - r0) / (r1 - r0)));
                    float across = Mathf.Sin(k * Mathf.Deg2Rad) * rc;
                    ray = (1f - Smooth(width - 1f, width + 0.5f, across)) * Smooth(r0 - 1f, r0 + 1f, rc) * (1f - Smooth(r1 - 1f, r1 + 1f, rc));
                }
                float gold = Mathf.Max(ring, Mathf.Max(iris * (1f - pupil), ray));
                var c = cfg.gold;
                c.a = Mathf.Max(gold, pupil * iris);
                if (pupil * iris > gold) c = new Color(0.16f, 0.08f, 0.12f, pupil * iris);
                px[j * ew + i] = c;
            }
            badgeTex.SetPixels(px);
            badgeTex.Apply();

            // Diamond: gold outline, dark middle, small gold centre.
            const int dw = 64, dh = 104;
            diamondTex = NewTex(dw, dh);
            px = new Color[dw * dh];
            for (int j = 0; j < dh; j++)
            for (int i = 0; i < dw; i++)
            {
                float m = Mathf.Abs(i - (dw - 1) * 0.5f) / (dw * 0.5f) + Mathf.Abs(j - (dh - 1) * 0.5f) / (dh * 0.5f);
                float outer = 1f - Smooth(0.94f, 0.98f, m);
                float inner = 1f - Smooth(0.78f, 0.82f, m);
                float core = 1f - Smooth(0.36f, 0.40f, m);
                var c = Color.Lerp(cfg.gold, cfg.panelBottom, inner);
                c = Color.Lerp(c, cfg.gold, core);
                c.a = outer;
                px[j * dw + i] = c;
            }
            diamondTex.SetPixels(px);
            diamondTex.Apply();
        }

        static float Ease(float t) => 1f - (1f - t) * (1f - t) * (1f - t);

        // Big text with a thick outline and a drop shadow.
        void Title(Rect r, string text, Color colour, float alpha)
        {
            var style = titleStyle;
            var shadow = cfg.titleShadow;
            shadow.a *= alpha;
            Plain(new Rect(r.x + cfg.titleShadowOffset.x, r.y + cfg.titleShadowOffset.y, r.width, r.height), text, style, shadow);
            var outline = cfg.titleOutline;
            outline.a *= alpha;
            float o = cfg.titleOutlineWidth;
            const int steps = 12;
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps;
                Plain(new Rect(r.x + Mathf.Cos(a) * o, r.y + Mathf.Sin(a) * o, r.width, r.height), text, style, outline);
            }
            colour.a *= alpha;
            Plain(r, text, style, colour);
        }

        // Text with a small dark shadow, for reading over the scene.
        void Shadowed(Rect r, string text, GUIStyle style, Color colour)
        {
            var shadow = cfg.titleShadow;
            shadow.a *= colour.a;
            // A coloured word mustn't cast a coloured shadow.
            string flat = text != null && text.Contains("<color") ? System.Text.RegularExpressions.Regex.Replace(text, "</?color[^>]*>", "") : text;
            Plain(new Rect(r.x + 2, r.y + 3, r.width, r.height), flat, style, shadow);
            Plain(r, text, style, colour);
        }

        static void Plain(Rect r, string text, GUIStyle style, Color colour)
        {
            var old = GUI.color;
            GUI.color = Color.white;
            style.normal.textColor = colour;
            GUI.Label(r, text, style);
            GUI.color = old;
        }

        float DrawRunOver(float x, float y, float w)
        {
            y = Heading(x, y - 40f, w, "You died", 1f);
            if (GameSession.Mode == GameMode.Campaign && Session != null)
            {
                // What became of the body matters more than the score.
                var lost = Session.Character.husk;
                string what = !lost.active ? "You had nothing on you worth taking."
                    : lost.losses == 0 ? "Your body got up without you. Pip is wearing it, and everything you'd fitted."
                    : Session.CanCallHusk ? "He's still out there in your body. He might come home if you call him from a surgery table."
                    : "He's still out there in your body.";
                string next = lost.active ? "You'll wake at the last table you used, with a bare gun. A marker shows where he is." : "You'll wake at the last table you used.";
                float wide = Mathf.Min(760f, w - x - 40f), tall = statStyle.CalcHeight(new GUIContent(what), wide);
                Plain(new Rect(x + 4, y, wide, tall), what, statStyle, cfg.text);
                y += tall + 10f;
                tall = subStyle.CalcHeight(new GUIContent(next), wide);
                Plain(new Rect(x + 4, y, wide, tall), next, subStyle, cfg.dimText);
                return y + tall + 34f;
            }
            string best = newBest ? Colour("  New best!", cfg.gold) : Colour($"  Best {Clock(GameSettings.BestTime)}", cfg.dimText);
            Plain(new Rect(x + 4, y, w, 48), Colour($"Survived {Clock(runTime)}", cfg.text) + best, statStyle, cfg.text);
            y += 56;
            Plain(new Rect(x + 4, y, w, 40), $"{kills} killed     {eaten} eaten     {elders} elder{(elders == 1 ? "" : "s")} slain", subStyle, cfg.dimText);
            y += 44;
            string grown = mutationLines.Count == 0 ? "The gun grew nothing." : "The gun grew: " + string.Join(", ", mutationLines);
            Plain(new Rect(x + 4, y, w - x - 40, 40), grown, subStyle, cfg.dimText);
            return y + 80;
        }

        void DrawItems(float x, float y, float appear)
        {
            var e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool mouseMoved = MouseMoved(mouse);
            float rowW = 860f;

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                // Rows slide in one after another as the screen appears.
                float rowIn = Ease(Mathf.Clamp01(appear * 1.6f - i * 0.15f));
                var row = new Rect(x - 20 - (1f - rowIn) * 80f, y + i * cfg.rowHeight, rowW, cfg.rowHeight - 6);
                bool over = row.Contains(mouse);
                if (over && mouseMoved && e.type == EventType.Repaint) selected = i;
                bool sel = i == selected;
                float sl = i < slide.Count ? slide[i] : (sel ? 1f : 0f);

                if (sl > 0f)
                {
                    var old = GUI.color;
                    GUI.color = new Color(cfg.gold.r, cfg.gold.g, cfg.gold.b, 0.32f * sl * rowIn);
                    GUI.DrawTexture(row, FadeTexture(false));
                    GUI.color = old;
                    Fill(new Rect(row.x, row.y, 6, row.height), new Color(cfg.gold.r, cfg.gold.g, cfg.gold.b, sl * rowIn));
                }
                var labelColour = Color.Lerp(WithAlpha(cfg.cream, 0.8f), cfg.cream, sl);
                labelColour.a = rowIn;
                Shadowed(new Rect(row.x + 28 + sl * cfg.selectSlide, row.y + 4, 480, row.height), it.label, itemStyle, labelColour);

                Rect bar = new(row.x + 520, row.y + row.height * 0.5f - 7, 220, 14);
                if (it.cycle != null && it.value != null)
                    Shadowed(new Rect(row.x + 520, row.y + 4, 460, row.height), $"<  {it.value()}  >", valueStyle ??= new GUIStyle(itemStyle) { wordWrap = false, clipping = TextClipping.Overflow }, sel ? cfg.gold : cfg.dimText);
                else if (it.toggle)
                {
                    bool on = it.get() > 0.5f;
                    Shadowed(new Rect(row.x + 520, row.y + 4, 300, row.height), on ? "On" : "Off", itemStyle, on ? cfg.gold : cfg.dimText);
                }
                else if (it.IsSlider)
                {
                    float t = Mathf.InverseLerp(it.min, it.max, it.get());
                    Fill(bar, new Color(1f, 1f, 1f, 0.15f));
                    Fill(new Rect(bar.x, bar.y, bar.width * t, bar.height), sel ? cfg.gold : WithAlpha(cfg.cream, 0.65f));
                    Shadowed(new Rect(bar.xMax + 16, row.y + 4, 120, row.height), it.percent ? $"{Mathf.RoundToInt(it.get() * 100f)}%" : $"{it.get():0.00}x", itemStyle, cfg.dimText);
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

        Texture2D fadeH, fadeV;

        // White fading smoothly to clear, tinted when drawn. Horizontal: opaque on the left.
        // Vertical: opaque at the bottom.
        Texture2D FadeTexture(bool vertical)
        {
            ref Texture2D tex = ref vertical ? ref fadeV : ref fadeH;
            if (tex != null) return tex;
            const int n = 128;
            tex = new Texture2D(vertical ? 1 : n, vertical ? n : 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float a = 1f - t * t * (3f - 2f * t);
                // Texture rows count up from the bottom, so row 0 is the opaque bottom edge.
                if (vertical) tex.SetPixel(0, i, new Color(1f, 1f, 1f, a));
                else tex.SetPixel(i, 0, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return tex;
        }

        GUIStyle valueStyle;   // a setting's, all on one line

        void MakeStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = cfg.titleSize, font = cfg.titleFont, fontStyle = cfg.titleFont != null ? FontStyle.Normal : FontStyle.Bold };
            subStyle = new GUIStyle(GUI.skin.label) { fontSize = cfg.smallSize + 4, richText = true, wordWrap = true, font = cfg.bodyFont };
            itemStyle = new GUIStyle(GUI.skin.label) { fontSize = cfg.itemSize, richText = true, font = cfg.bodyFont };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = cfg.smallSize, richText = true, font = cfg.bodyFont };
            statStyle = new GUIStyle(GUI.skin.label) { fontSize = cfg.itemSize + 4, richText = true, wordWrap = true, font = cfg.bodyFont, fontStyle = cfg.bodyFont != null ? FontStyle.Normal : FontStyle.Bold };
        }

        void OnDestroy()
        {
            foreach (var t in new[] { fadeH, fadeV, panelTex, bannerTex, badgeTex, diamondTex, triTex })
                if (t != null) Destroy(t);
            DropMap();
            Frozen = false;
            HideHud = false;
            Time.timeScale = 1f;
        }
    }
}
