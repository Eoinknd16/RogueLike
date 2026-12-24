using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The book (campaign): the map, the character and the notebook, under one row of tabs. Each has a key that opens
    /// it, and turns to it from the others. Also the page that asks before anything that can't be taken back.
    /// </summary>
    public partial class GameMenu
    {
        static readonly Screen[] Tabs = { Screen.Map, Screen.Character, Screen.Notes };
        const float BookTop = 100f;
        Screen bookReturn = Screen.Playing;
        bool turned;   // the page before was another tab, so there's nothing to slide in

        bool InBook => screen is Screen.Map or Screen.Character or Screen.Notes;
        bool HasTab(Screen tab) => tab switch { Screen.Map => HasMap, Screen.Character => HasCharacterScreen, _ => HasNotes };
        static string TabName(Screen tab) => tab switch { Screen.Map => "Map", Screen.Character => "Character", _ => "Notebook" };

        void OpenBook(Screen tab, Screen from)
        {
            if (!HasTab(tab)) return;
            if (from != tab && from is not (Screen.Map or Screen.Character or Screen.Notes)) bookReturn = from;
            if (InBook) Cue?.Invoke(GameAudio.UiCue.Navigate);
            else if (from == Screen.Playing) Cue?.Invoke(GameAudio.UiCue.Pause);
            turned = InBook;
            switch (tab)
            {
                case Screen.Map: OpenMap(); break;
                case Screen.Character: OpenCharacter(); break;
                default: OpenNotes(); break;
            }
        }

        void TurnTab(int by)
        {
            int at = System.Array.IndexOf(Tabs, screen);
            for (int i = 0; i < Tabs.Length; i++)
            {
                at = (at + by + Tabs.Length) % Tabs.Length;
                if (HasTab(Tabs[at])) { if (Tabs[at] != screen) OpenBook(Tabs[at], screen); return; }
            }
        }

        void CloseBook()
        {
            Cue?.Invoke(GameAudio.UiCue.Back);
            turned = false;
            Return(bookReturn);
        }

        // True when a key did something to the book itself.
        bool UpdateBook()
        {
            if (input.TabStep is var step and not 0) { TurnTab(step); return true; }
            foreach (var (pressed, tab) in new[] { (input.MapKeyPressed, Screen.Map), (input.CharacterKeyPressed, Screen.Character), (input.NotesKeyPressed, Screen.Notes) })
            {
                if (!pressed) continue;
                if (screen == tab) CloseBook(); else OpenBook(tab, screen);
                return true;
            }
            if (input.PausePressed || input.BackPressed) { CloseBook(); return true; }
            if (screen == Screen.Map) UpdateMap();
            if (screen == Screen.Notes) DrawAPicture();
            return false;
        }

        GUIStyle tabStyle;

        /// <summary>A row of tabs along the top, with the keys that turn them at either end.</summary>
        void DrawTabs(IReadOnlyList<(string name, string extra, bool lit, System.Action press)> tabs, float x, float w, float appear)
        {
            tabStyle ??= new GUIStyle(GUI.skin.label) { font = cfg.bodyFont, fontSize = cfg.tabSize, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow, richText = true };
            const float wide = 250f, tall = 56f, y = 14f;
            float all = tabs.Count * wide, at = x + (w - all) * 0.5f;
            var e = Event.current;
            // The key on the left sits against the first tab, however wide its name is.
            string left = Buttons.Name(Act.TabLeft), right = Buttons.Name(Act.TabRight);
            float key = Mathf.Max(26f, keyStyle.CalcSize(new GUIContent(left)).x + 14f);
            KeyHint(at - key - 14f, y + 13f, left, appear);
            for (int i = 0; i < tabs.Count; i++, at += wide)
            {
                var (name, extra, lit, press) = tabs[i];
                var box = new Rect(at + 4f, y, wide - 8f, tall);
                bool over = box.Contains(e.mousePosition);
                if (lit)
                {
                    var old = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, appear);
                    GUI.DrawTexture(box, bannerTex);
                    GUI.color = old;
                }
                Plain(box, string.IsNullOrEmpty(extra) ? name : $"{name}  {(lit ? extra : Colour(extra, cfg.gold))}", tabStyle, WithAlpha(lit ? new Color(0.18f, 0.09f, 0.12f) : over ? cfg.cream : cfg.dimText, appear));
                if (e.type == EventType.MouseDown && e.button == 0 && over && !lit) { pendingAct = press; e.Use(); }
            }
            KeyHint(at + 14f, y + 13f, right, appear);
        }

        System.Action pendingAct;   // a click on a tab, run in Update rather than mid-draw

        void DrawBookHeader(float w, float appear)
        {
            Fill(new Rect(0f, 0f, w, ReferenceHeight), WithAlpha(cfg.panelBottom, 0.985f * appear));
            Fill(new Rect(0f, 0f, w, 84f), WithAlpha(cfg.panelTop, appear));
            Fill(new Rect(0f, 84f, w, 2f), WithAlpha(cfg.gold, appear));
            var tabs = new List<(string, string, bool, System.Action)>();
            foreach (var t in Tabs)
            {
                if (!HasTab(t)) continue;
                var tab = t;
                int free = t == Screen.Character ? Campaign.Levels.PointsFree(Session.Character, LevelCfg) : 0;
                tabs.Add((TabName(t), free > 0 ? free.ToString() : null, t == screen, () => OpenBook(tab, screen)));
            }
            DrawTabs(tabs, 0f, w, appear);
        }

        // ---------- are you sure ----------

        string askTitle, askMore;
        Screen askFrom = Screen.Main;
        readonly List<(string label, System.Action go)> askRows = new();

        /// <summary>Asks before doing something that can't be taken back. Cancel's first, and picked.</summary>
        void Ask(string question, string more, params (string label, System.Action go)[] rows)
        {
            (askTitle, askMore) = (question, more);
            askRows.Clear();
            askRows.AddRange(rows);
            askFrom = screen;
            Show(Screen.Ask);
        }

        void BuildAskItems()
        {
            Button("Cancel", () => Return(askFrom));
            foreach (var (label, go) in askRows) Button(label, go);
        }

        bool AskingOnMain => screen == Screen.Ask && askFrom is Screen.Main or Screen.Campaign;

        void AskToQuit()
        {
            var c = Coop.Current;
            int friends = c != null && c.Hosting ? c.Players - 1 - (InParty ? c.Bots : c.WithRobot ? 1 : 0) : 0;
            string more = friends > 0 ? $"This closes the game for {(friends == 1 ? "your friend" : friends + " friends")} as well."
                : GameSession.Mode == GameMode.Survival ? "This run will be lost." : InParty ? "The match ends here." : "Everything's saved. You'll be back at the last table you used.";
            Ask("Quit?", more, ("Go to the main menu", GoToMainMenu), ("Quit to desktop", Quit));
        }
    }
}
