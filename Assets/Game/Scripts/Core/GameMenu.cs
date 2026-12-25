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
        public enum Screen { Intro, Main, Playing, Paused, Settings, RunOver, Surgery, Campaign, Heroes, Character, Map, Controls, Chapter, Notes, Friends, Party, PartyHost, Ask }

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
        bool untilLetGo, deaf;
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
        int pendingStep = 1;
        int draggedRow = -1;   // the slider being dragged, and no other
        /// <summary>The row they were on, for each page they've left, so going back doesn't lose their place.</summary>
        readonly Dictionary<Screen, int> lastRow = new();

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
            /// <summary>What it's about, under the list while it's picked, and whether it starts a new group.</summary>
            public string about;
            public bool gap;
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
            shownHero = null;
            cam = camera != null ? camera.GetComponent<Camera>() : Camera.main;
            baseFov = cam != null ? cam.fieldOfView : 60f;
            orbitYaw = playerTransform != null ? playerTransform.eulerAngles.y + cfg.orbitStartAngle : 0f;
            deadFor = 0f;
            Show(screen == Screen.Playing ? Screen.Playing : screen);
        }

        public void ShowMainMenu() => Show(Screen.Main);

        bool OnMainMenu => screen == Screen.Main || screen == Screen.Campaign || screen == Screen.Heroes || OnPartyMenu || (screen == Screen.Settings && settingsReturn == Screen.Main) || (screen == Screen.Friends && JoiningSomebody)
            || (screen == Screen.Controls && controlsReturn == Screen.Settings && settingsReturn == Screen.Main) || AskingOnMain;
        bool StageUp => (screen == Screen.Intro && afterCutscene == null) || OnMainMenu;
        /// <summary>Set while the cutscene plays in the middle of a game: what happens when it ends.</summary>
        Action afterCutscene;

        // Back to a page, with the row that was picked still picked.
        void Return(Screen s)
        {
            Show(s);
            if (s == Screen.Playing || !lastRow.TryGetValue(s, out int row)) return;
            selected = cueSelected = Mathf.Clamp(row, 0, Mathf.Max(0, items.Count - 1));
            for (int i = 0; i < slide.Count; i++) slide[i] = i == selected ? 1f : 0f;
        }

        float PageTime => StageUp ? cfg.appearTime * 0.5f : screen == Screen.RunOver || screen == Screen.Chapter ? cfg.appearTime : cfg.pageAppearTime;

        void Show(Screen s)
        {
            if (s != screen) shownFor = turned ? 10f : 0f;
            if (s != screen) lastRow[screen] = selected;
            // Whatever's held as a page opens (they were running) does nothing in it until it's let go.
            if (screen == Screen.Playing && s != Screen.Playing) untilLetGo = true;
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
            draggedRow = -1;
            pendingAct = null;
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
        bool StopsTime => screen != Screen.Playing && screen != Screen.RunOver && !(screen == Screen.Settings && settingsReturn == Screen.RunOver) && (StageUp || !Coop.Together);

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
                    if (hasCampaign)
                    {
                        savedCharacter = FindSaved();
                        if (savedCharacter != null) Button("Continue", () => CarryOn(savedCharacter), About(savedCharacter));
                        Button("Campaign", OpenCampaign, savedCharacter != null ? "Your other characters, or a new one." : "Find a gun, find a friend, and do something terrible to him.");
                    }
                    if (HasParty) Button("Multiplayer", OpenParty, "Three party games, for one to four of you. Friends or robots.");
                    Button(hasCampaign ? "Survival" : "New Run", () => StartMode(GameMode.Survival), $"No story and no saves. Last as long as you can.{(GameSettings.BestTime > 0f ? $"\nYour best: {Clock(GameSettings.BestTime)}" : "")}");
                    Button("Settings", () => OpenSettings(Screen.Main));
                    if (intro != null && !string.IsNullOrEmpty(cfg.watchIntroLabel)) Button(cfg.watchIntroLabel, () => Show(Screen.Intro));
                    Button("Quit", Quit);
                    break;
                case Screen.Campaign:
                    BuildSavedItems();
                    break;
                case Screen.Heroes:
                    foreach (var h in campaignCfg.heroes)
                    {
                        string id = h.id;
                        Button(h.displayName, () => StartNewCampaign(id), "Looks only. Everybody plays the same.");
                    }
                    Button("Back", LeaveHeroes);
                    break;
                case Screen.Ask: BuildAskItems(); break;
                case Screen.Party: BuildPartyItems(); break;
                case Screen.PartyHost: BuildPartyHostItems(); break;
                case Screen.Paused when InParty: BuildPartyPauseItems(); break;
                case Screen.Paused:
                    Button("Resume", () => Show(Screen.Playing));
                    bool first = true;
                    foreach (var t in Tabs)
                    {
                        if (!HasTab(t)) continue;
                        var tab = t;
                        Button(t == Screen.Character ? CharacterLabel() : TabName(t), () => OpenBook(tab, Screen.Paused), gap: first);
                        first = false;
                    }
                    bool together = CanPlayTogether && GameSession.Mode == GameMode.Campaign && !GameSession.InPractice;
                    if (together) Button(FriendsLabel(), () => OpenFriends(Screen.Paused), gap: true);
                    Button("Settings", () => OpenSettings(Screen.Paused), gap: !together);
                    if (GameSession.Mode == GameMode.Campaign)
                        Button("Go back to the last table", () => Ask("Go back to the last table?", "You keep everything you've got. The creatures come back.", ("Go back", RestartNow)), gap: true);
                    else Button("Restart run", () => Ask("Start again?", $"This run ends here, at {Clock(run.Sim.Time)}.", ("Start again", RestartNow)), gap: true);
                    Button("Quit", AskToQuit);
                    break;
                case Screen.RunOver:
                    Button(GameSession.Mode == GameMode.Campaign ? "Wake up" : "Try again", RestartNow);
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
                    Button("Back", () => Return(controlsReturn));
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
                    Toggle("Controller aim assist", () => GameSettings.AimHelp, v => GameSettings.AimHelp = v);
                    Toggle("Invert up and down", () => GameSettings.InvertY, v => GameSettings.InvertY = v);
                    Volume("Volume", () => GameSettings.SoundVolume, v => GameSettings.SoundVolume = v);
                    NewGroup();
                    Volume("Background volume", () => GameSettings.AmbienceVolume, v => GameSettings.AmbienceVolume = v);
                    Toggle("Fullscreen", () => GameDisplay.Fullscreen, v => GameDisplay.Fullscreen = v);
                    NewGroup();
                    if (LookSwitcher.Current != null)
                        items.Add(new Item { label = "Art style", value = () => LookSwitcher.Current.StyleName, cycle = s => LookSwitcher.Current.Step(s), press = () => LookSwitcher.Current.Step(1) });
                    Toggle("Blood and gore", () => GameSettings.Gore, v => GameSettings.Gore = v);
                    Button("Controls", () => OpenControls(Screen.Settings), gap: true);
                    Button("Back", () => Return(settingsReturn));
                    break;
            }
            slide.Clear();
            for (int i = 0; i < items.Count; i++) slide.Add(0f);
        }

        /// <summary>Starts playing a mode, rebuilding the world if it was built for the other one.</summary>
        void StartMode(GameMode mode)
        {
            // Always a fresh world: whoever was being looked at on the menu isn't who plays.
            previewHero?.Invoke(null);
            shownHero = null;
            GameSession.Mode = mode;
            Cue?.Invoke(GameAudio.UiCue.RunStart);
            screen = Screen.Playing;
            restart();
        }

        void Button(string label, Action press, string about = null, bool gap = false) => items.Add(new Item { label = label, press = press, about = about, gap = gap });

        // The last one added starts a group.
        void NewGroup()
        {
            var it = items[^1];
            it.gap = true;
            items[^1] = it;
        }

        void RestartNow()
        {
            screen = Screen.Playing;
            restart();
        }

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
                if (screen != Screen.Playing)
                {
                    // Clicking the left arrow of a choice goes back a step.
                    if (p < items.Count && items[p].cycle != null && pendingStep < 0) { items[p].cycle(-1); Cue?.Invoke(GameAudio.UiCue.Navigate); }
                    else Press(p);
                    pendingStep = 1;
                    return;
                }
            }
            if (pendingAct != null)
            {
                var act = pendingAct;
                pendingAct = null;
                act();
                return;
            }

            switch (screen)
            {
                case Screen.Playing:
                    if (input.PausePressed && (health == null || !health.IsDead || health.Down || InParty)) { Show(Screen.Paused); return; }
                    if (health == null || !health.IsDead)
                    {
                        if (input.MapPressed && HasMap) { OpenBook(Screen.Map, Screen.Playing); return; }
                        if (input.NotesPressed && HasNotes) { OpenBook(Screen.Notes, Screen.Playing); return; }
                        if (input.CharacterPressed && HasCharacterScreen) { OpenBook(Screen.Character, Screen.Playing); return; }
                    }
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
                    if (input.RestartPressed) { RestartNow(); return; }
                    break;
            }

            if (screen != Screen.Playing && Frozen != StopsTime) Freeze(StopsTime);   // somebody came, or the last one went
            if (screen == Screen.Friends)
            {
                deaf &= Keyboard.current is { anyKey: { isPressed: true } };
                // Friends come and go, and knocking ends, while this is up.
                if (friendsShown != FriendsNow) { friendsShown = FriendsNow; Refresh(); }
                if (TypeAddress()) return;
                if (input.PausePressed || input.BackPressed) { Cue?.Invoke(GameAudio.UiCue.Back); LeaveFriends(); return; }
            }
            if (TypeName()) return;
            if (InBook && UpdateBook()) return;
            if (input.PausePressed || input.BackPressed)
            {
                Action back = screen switch
                {
                    Screen.Surgery => CancelSurgery,
                    Screen.Controls => () => Return(controlsReturn),
                    Screen.Chapter or Screen.Paused => () => Show(Screen.Playing),
                    Screen.Settings => () => Return(settingsReturn),
                    Screen.Ask => () => Return(askFrom),
                    Screen.Campaign => LeaveSaved,
                    Screen.Heroes => LeaveHeroes,
                    Screen.Party => LeaveParty,
                    Screen.PartyHost => () => Return(Screen.Party),
                    _ => null,
                };
                if (back != null) { Cue?.Invoke(GameAudio.UiCue.Back); back(); return; }
            }
            if (screen == Screen.Surgery) { UpdateSurgery(); return; }
            if (!TypingLetters && !TypingName) Navigate();
            if (screen is Screen.Heroes or Screen.Campaign or Screen.Main) PreviewSelectedHero();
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

        // 1 up, 2 down, 3 left, 4 right. 0: nothing.
        int Pushed()
        {
            Vector2 nav = input.Navigate;
            int dir = Mathf.Abs(nav.y) >= cfg.stickThreshold && Mathf.Abs(nav.y) >= Mathf.Abs(nav.x) ? nav.y > 0 ? 1 : 2
                : Mathf.Abs(nav.x) >= cfg.stickThreshold ? nav.x > 0 ? 4 : 3 : 0;
            // All of it: letting go of one key of two isn't pressing the other.
            untilLetGo &= dir != 0;
            return untilLetGo ? 0 : dir;
        }

        void Navigate()
        {
            if (items.Count == 0) return;
            int dir = Pushed();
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
            if (i < 0 || i >= items.Count || items[i].press == null && !items[i].IsSlider) return;   // nothing to do, so nothing to hear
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
            float appear = Ease(Mathf.Clamp01(shownFor / PageTime));

            if (screen == Screen.Main || screen == Screen.Campaign || screen == Screen.Heroes || OnPartyMenu || AskingOnMain)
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
            if (InBook)
            {
                MakePanelArt();
                DrawBookHeader(w, turned ? 1f : appear);
                float bx = Mathf.Max(56f, w * 0.045f);
                if (screen == Screen.Map) DrawMap(w, appear);
                else if (screen == Screen.Character) DrawCharacter(bx, w, appear);
                else DrawNotes(bx, w, appear);
                DrawFade(w);
                return;
            }
            // What's left of them is worth seeing.
            if (!StageUp) Fill(new Rect(0, 0, w, ReferenceHeight), screen == Screen.RunOver ? WithAlpha(cfg.backdrop, cfg.backdrop.a * cfg.deathShade * appear) : cfg.backdrop);

            float x = Mathf.Max(80f, w * 0.07f);
            float y = ReferenceHeight * 0.13f;
            MakePanelArt();
            if (StageUp)
            {
                // Over the main menu, on the same side as it: only wider.
                float wide = Mathf.Min(1130f, w * 0.76f), from = w - wide * appear;
                GUI.DrawTexture(new Rect(from, 0f, wide, ReferenceHeight), panelTex);
                GUI.DrawTexture(new Rect(from - 14f, ReferenceHeight * 0.5f - 28f, 34f, 56f), diamondTex);
                x = from + wide * cfg.panelCurve + 40f;
            }
            else
            {
                // The main menu's panel, coming in from the other side.
                float side = Mathf.Min(x + 960f, w * 0.72f);
                GUI.DrawTextureWithTexCoords(new Rect((appear - 1f) * side, 0f, side, ReferenceHeight), panelTex, new Rect(1f, 0f, -1f, 1f));
                GUI.DrawTexture(new Rect(side * appear - 20f, ReferenceHeight * 0.5f - 28f, 34f, 56f), diamondTex);
                x += (appear - 1f) * 120f;
            }
            switch (screen)
            {
                case Screen.Paused:
                    y = Heading(x, y, w, Coop.Together ? "Menu" : "Paused", appear);
                    if (Coop.Together) { Shadowed(new Rect(x + 4f, y - 22f, 860f, 40f), "The game keeps going while you're in here.", smallStyle, WithAlpha(cfg.dimText, appear)); y += 30f; }
                    break;
                case Screen.Settings:
                    y = Heading(x, ReferenceHeight * 0.06f, w, "Settings", appear);
                    break;
                case Screen.Friends:
                    y = Heading(x, ReferenceHeight * 0.1f, w, JoiningSomebody ? "Join a friend" : "Play with friends", appear);
                    y = DrawFriends(x, y, w);
                    break;
                case Screen.RunOver:
                    y = DrawRunOver(x, ReferenceHeight * 0.2f, w);
                    break;
                case Screen.Ask:
                    y = Heading(x, ReferenceHeight * 0.28f, w, askTitle, appear);
                    float tall = subStyle.CalcHeight(new GUIContent(askMore), 800f);
                    Shadowed(new Rect(x + 4f, y - 10f, 800f, tall), askMore, subStyle, WithAlpha(cfg.text, appear));
                    y += tall + 24f;
                    break;
                case Screen.Controls:
                    y = Heading(x, ReferenceHeight * 0.05f, w, "Controls", appear);
                    DrawControls(x, y, appear);
                    DrawFade(w);
                    return;
                case Screen.Chapter:
                    DrawChapter(x, w, appear);
                    DrawFade(w);
                    return;
            }

            DrawItems(x, y, appear);
            // What can be pressed, along the bottom: the main thing, then the way back.
            var hints = new List<(string, string)>();
            bool changes = selected >= 0 && selected < items.Count && (items[selected].IsSlider || items[selected].cycle != null || items[selected].toggle);
            if (changes) { hints.Add((Buttons.Pad ? "Stick" : "\u2190", Buttons.Pad ? "Change" : null)); if (!Buttons.Pad) hints.Add(("\u2192", "Change")); }
            else hints.Add((Buttons.Name(Act.Submit), "Select"));
            if (screen != Screen.RunOver) hints.Add((Buttons.Name(Act.Back), screen == Screen.Paused ? "Resume" : "Back"));
            Hints(x + 4f, ReferenceHeight - 60f, appear, hints);
            DrawFade(w);
        }

        // A row of keys and what each does. No words after a key: the next one's part of the same thing.
        float Hints(float x, float y, float alpha, List<(string key, string what)> hints)
        {
            foreach (var (key, what) in hints)
            {
                x = KeyHint(x, y, key, alpha);
                x = what == null ? x - 6f : HintText(x + 2f, y, what, alpha) + 26f;
            }
            return x;
        }

        // A screen's name in the title's lettering, with a gold rule under it.
        float Heading(float x, float y, float w, string text, float appear)
        {
            var size = pageStyle.CalcSize(new GUIContent(text));
            Plain(new Rect(x + 3f, y + 5f, w, size.y), text, pageStyle, WithAlpha(new Color(0.05f, 0.02f, 0.05f), 0.55f * appear));
            Plain(new Rect(x, y, w, size.y), text, pageStyle, WithAlpha(cfg.cream, appear));
            y += size.y + 6f;
            Fill(new Rect(x + 4f, y, 330f, 2f), WithAlpha(cfg.gold, 0.8f * appear));
            return y + 28f;
        }

        // Rows come in one after another, and every one of them has arrived by the end, however many there are.
        public static float RowIn(int i, int of, float appear, float gap) => Ease(Mathf.Clamp01(appear * (1f + gap * Mathf.Max(0, of - 1)) - i * gap));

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
            float y = screen == Screen.Main ? DrawLogo(cx, appear) : DrawPageName(cx, pw, appear);

            // Buttons, centred; the selected one sits on a gold banner. A long list moves under it.
            var e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool mouseMoved = MouseMoved(mouse);
            int shown = Mathf.Min(items.Count, cfg.panelRows), from = Mathf.Clamp(panelFrom, Mathf.Max(0, selected - shown + 1), Mathf.Min(selected, items.Count - shown));
            if (e.type == EventType.Repaint) panelFrom = from;
            void More(float at, bool down)
            {
                var was = GUI.color;
                GUI.color = WithAlpha(cfg.gold, appear);
                GUI.DrawTextureWithTexCoords(new Rect(cx - 9f, at, 18f, 12f), TriangleTexture(), down ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1));
                GUI.color = was;
            }
            if (from > 0) More(y - 20f, false);
            for (int row = 0; row < shown; row++)
            {
                int i = from + row;
                float rowIn = RowIn(row, shown, appear, 0.1f), sl = i < slide.Count ? slide[i] : (i == selected ? 1f : 0f);
                var box = new Rect(cx - cfg.bannerSize.x * 0.5f, y + row * cfg.panelRowHeight + (1f - rowIn) * 30f, cfg.bannerSize.x, cfg.bannerSize.y);
                bool over = box.Contains(mouse);
                if (over && mouseMoved && e.type == EventType.Repaint) selected = i;
                if (sl > 0f)
                {
                    // The banner grows out from the middle as a row is selected.
                    float bwNow = Mathf.Lerp(cfg.bannerSize.x * 0.6f, cfg.bannerSize.x, sl);
                    GUI.color = new Color(1f, 1f, 1f, sl * rowIn);
                    GUI.DrawTexture(new Rect(cx - bwNow * 0.5f, box.y, bwNow, box.height), bannerTex);
                }
                var c = Color.Lerp(items[i].press == null && items[i].cycle == null ? cfg.dimText : cfg.cream, new Color(0.18f, 0.09f, 0.12f), sl);
                Plain(box, items[i].label, panelItemStyle, WithAlpha(c, rowIn));
                if (e.type == EventType.MouseDown && e.button == 0 && over)
                {
                    selected = i;
                    pendingPress = i;
                    e.Use();
                }
            }
            GUI.color = old;
            float under = y + shown * cfg.panelRowHeight;
            if (from + shown < items.Count) More(under + 2f, true);
            // What the picked one's about.
            if (selected >= 0 && selected < items.Count && !string.IsNullOrEmpty(items[selected].about))
            {
                aboutStyle ??= new GUIStyle(smallStyle) { alignment = TextAnchor.UpperCenter, wordWrap = true, fontSize = 23 };
                float wide = pw * 0.76f;
                Fill(new Rect(cx - 60f, under + 20f, 120f, 1.5f), WithAlpha(cfg.gold, 0.5f * appear));
                Plain(new Rect(cx - wide * 0.5f, under + 34f, wide, ReferenceHeight - under - 110f), Buttons.Fill(items[selected].about), aboutStyle, WithAlpha(cfg.cream, 0.85f * appear));
            }

            // Key hints along the bottom of the panel.
            float hy = ReferenceHeight - 64f, hx = cx - (screen == Screen.Main ? 130f : 200f);
            var keys = new List<(string, string)>();
            if (Buttons.Pad) keys.Add(("Stick", "Choose"));
            else { keys.Add(("\u2191", null)); keys.Add(("\u2193", "Choose")); }
            keys.Add((Buttons.Name(Act.Submit), "Select"));
            if (screen != Screen.Main) keys.Add((Buttons.Name(Act.Back), "Back"));
            Hints(hx, hy, appear, keys);
            Plain(new Rect(x0 + pw - 130f, 18f, 110f, 30f), $"v{Application.version}", new GUIStyle(keyStyle) { alignment = TextAnchor.UpperRight }, WithAlpha(cfg.dimText, 0.7f * appear));
        }

        int panelFrom;   // the first row shown, for a list too long for the panel
        GUIStyle aboutStyle, pageStyle;

        // Any page but the first: what it is, where the logo was.
        float DrawPageName(float cx, float pw, float appear)
        {
            string name = screen switch
            {
                Screen.Campaign => retiring ? "Delete which one?" : "Your characters",
                Screen.Heroes => "Choose a character",
                Screen.Party => "Multiplayer",
                Screen.PartyHost => partyCfg.About(partyPick).title,
                Screen.Ask => askTitle,
                _ => "",
            };
            var style = new GUIStyle(pageStyle) { alignment = TextAnchor.UpperCenter, fontSize = 62 };
            float y = ReferenceHeight * 0.13f, tall = style.CalcSize(new GUIContent(name)).y;
            Plain(new Rect(cx - pw * 0.5f + 3f, y + 5f, pw, tall), name, style, WithAlpha(new Color(0.05f, 0.02f, 0.05f), 0.55f * appear));
            Plain(new Rect(cx - pw * 0.5f, y, pw, tall), name, style, WithAlpha(cfg.cream, appear));
            y += tall + 8f;
            Fill(new Rect(cx - 120f, y, 240f, 2f), WithAlpha(cfg.gold, 0.8f * appear));
            y += 30f;
            string more = screen == Screen.Ask ? askMore : screen == Screen.PartyHost ? Buttons.Fill(partyCfg.About(partyPick).rules) : null;
            if (string.IsNullOrEmpty(more)) return y;
            var body = new GUIStyle(smallStyle) { alignment = TextAnchor.UpperCenter, wordWrap = true, fontSize = 23 };
            float wide = pw * 0.78f, h = body.CalcHeight(new GUIContent(more), wide);
            Plain(new Rect(cx - wide * 0.5f, y, wide, h), more, body, WithAlpha(cfg.cream, 0.85f * appear));
            return y + h + 28f;
        }

        float DrawLogo(float cx, float appear)
        {
            float y = ReferenceHeight * 0.12f, bob = Mathf.Sin(Time.unscaledTime * cfg.titleBobSpeed * Mathf.PI * 2f) * cfg.titleBob;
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
            return y + tSize.y + 32f;
        }

        float KeyHint(float x, float y, string key, float alpha)
        {
            // No font here has arrow glyphs, so the arrow keys get a drawn triangle.
            bool arrow = key is "\u2191" or "\u2193" or "\u2190" or "\u2192";
            var size = arrow ? Vector2.zero : keyStyle.CalcSize(new GUIContent(key));
            float tall = cfg.keySize + 9f, bw = Mathf.Max(tall, size.x + 14f);
            var box = new Rect(x, y, bw, tall);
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
                // The texture points up; flipping its v coordinates points it down, and the other two are turned.
                var matrix = GUI.matrix;
                if (key is "\u2190" or "\u2192") Turn(key == "\u2192" ? 90f : -90f, box.center);
                GUI.DrawTextureWithTexCoords(tri, TriangleTexture(), key == "\u2193" ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1));
                GUI.matrix = matrix;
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
            Plain(new Rect(x, y, size.x + 4f, cfg.keySize + 9f), text, st, WithAlpha(cfg.cream, 0.75f * alpha));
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
            keyStyle = OneLine(cfg.bodyFont, cfg.keySize, TextAnchor.MiddleCenter);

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

        /// <summary>One colour, whether or not the mouse is over it. Left alone, Unity turns words under the mouse grey, shadow and all.</summary>
        public static void Ink(GUIStyle style, Color colour) =>
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = style.onNormal.textColor = style.onHover.textColor = colour;

        static void Plain(Rect r, string text, GUIStyle style, Color colour)
        {
            var old = GUI.color;
            GUI.color = Color.white;
            Ink(style, colour);
            GUI.Label(r, text, style);
            GUI.color = old;
        }

        float DrawRunOver(float x, float y, float w)
        {
            y = Heading(x, y - 40f, w, "You died", 1f);
            float runOverWide = Mathf.Min(760f, w - x - 40f);
            if (GameSession.Mode == GameMode.Campaign && Session != null)
            {
                // What became of the body matters more than the score.
                var lost = Session.Character.husk;
                string what = !lost.active ? "You had no parts fitted, so you lost nothing."
                    : lost.losses == 0 ? "Pip walked off in your body, wearing every part you'd fitted. Beat him to get them back."
                    : Session.CanCallHusk ? "Pip still has your body and your parts. You can call him back now, from any surgery table."
                    : "Pip still has your body and your parts.";
                string next = lost.active ? "You wake at the last table you used, with a bare gun. Your body's marked on the map." : "You wake at the last table you used.";
                float wide = runOverWide, tall = statStyle.CalcHeight(new GUIContent(what), wide);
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
                float rowIn = RowIn(i, items.Count, appear, 0.08f);
                if (it.gap) y += cfg.groupGap;
                var row = new Rect(x - 20 - (1f - rowIn) * 80f, y + i * cfg.rowHeight, rowW, cfg.rowHeight - 6);
                bool over = row.Contains(mouse);
                if (over && mouseMoved && draggedRow < 0 && e.type == EventType.Repaint) selected = i;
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
                Shadowed(new Rect(row.x + 28 + sl * cfg.selectSlide, row.y + 4, it.IsSlider || it.toggle || it.cycle != null ? 480 : 800, row.height), it.label, itemStyle, labelColour);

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
                    // A slider moves when it's taken hold of. Clicking its name only picks it.
                    if (it.IsSlider) { if (mouse.x > bar.x - 14f && mouse.x < bar.xMax + 14f) draggedRow = i; }
                    else if (it.cycle != null)
                    {
                        // The arrow on the left goes back, and anywhere else on it goes on.
                        if (mouse.x > bar.x - 12f) { (pendingPress, pendingStep) = (i, mouse.x < bar.x + 40f ? -1 : 1); e.Use(); }
                    }
                    else { pendingPress = i; e.Use(); }
                }
                if (draggedRow == i && it.IsSlider && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
                {
                    float t = Mathf.Clamp01((mouse.x - bar.x) / bar.width);
                    it.set(Snap(Mathf.Lerp(it.min, it.max, t), it));
                    e.Use();
                }
            }
            if (e.rawType == EventType.MouseUp) draggedRow = -1;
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
            pageStyle = new GUIStyle(titleStyle) { fontSize = cfg.pageTitleSize, wordWrap = false, clipping = TextClipping.Overflow };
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
