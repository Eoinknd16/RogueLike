using System;
using Roguelike.Campaign;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Roguelike
{
    /// <summary>Multiplayer on the main menu: which party game, who with, and who as. In a game, the pause menu runs it.</summary>
    public partial class GameMenu
    {
        PartyConfig partyCfg;
        PartyGame partyPick;
        int nameRow = -1;

        public void SetParty(PartyConfig config) => partyCfg = config;
        bool HasParty => partyCfg != null && campaignCfg != null && Coop.Current != null;
        static bool InParty => GameSession.Mode == GameMode.Party;
        bool OnPartyMenu => screen is Screen.Party or Screen.PartyHost;

        void OpenParty()
        {
            shownHero = null;
            Show(Screen.Party);
        }

        void BuildPartyItems()
        {
            foreach (PartyGame g in Enum.GetValues(typeof(PartyGame)))
            {
                var game = g;
                Button(partyCfg.About(game).title, () => { partyPick = game; Show(Screen.PartyHost); });
            }
            Button("Join a friend", () => OpenFriends(Screen.Party));
            items.Add(new Item { label = $"Play as: {PartyHero?.displayName}", press = () => NextHero(1), cycle = NextHero });
            nameRow = items.Count;
            Button("Name: " + PartyNameShown, () => { });
            Button("Back", LeaveParty);
        }

        void BuildPartyHostItems()
        {
            Button("With friends", () => StartParty(friends: true));
            Button("With robots", () => StartParty(friends: false));
            Button("Back", () => Show(Screen.Party));
        }

        HeroDef PartyHero => campaignCfg.Hero(GameSettings.PartyHero);
        string PartyNameShown => GameSettings.PartyName.Trim().Length > 0 ? GameSettings.PartyName : PartyHero?.displayName ?? "";

        void NextHero(int step)
        {
            int n = campaignCfg.heroes.Count, at = campaignCfg.heroes.IndexOf(PartyHero);
            if (n == 0) return;
            GameSettings.PartyHero = campaignCfg.heroes[((at + step) % n + n) % n].id;
            Refresh();
        }

        bool OnNameRow => screen == Screen.Party && selected == nameRow;

        // The name is typed straight onto its row. True when backspace was for that, not for the menu.
        bool TypeName()
        {
            if (!OnNameRow || Keyboard.current is not { } keys || !keys.backspaceKey.wasPressedThisFrame) return false;
            string name = GameSettings.PartyName;
            if (name.Length > 0) SetPartyName(name.Substring(0, name.Length - 1));
            return true;
        }

        // Letters are letters while the name's being typed, and the arrows still work.
        bool TypingName => OnNameRow && Keyboard.current is { } k && (k.wKey.isPressed || k.aKey.isPressed || k.sKey.isPressed || k.dKey.isPressed || k.spaceKey.isPressed);

        // From OnGUI, which hears characters whatever the keyboard's layout is.
        void HearName()
        {
            var e = Event.current;
            if (!OnNameRow || e.type != EventType.KeyDown || e.character == 0 || char.IsControl(e.character) || e.character is '<' or '>') return;
            if (GameSettings.PartyName.Length < 14) SetPartyName(GameSettings.PartyName + e.character);
        }

        void SetPartyName(string name)
        {
            GameSettings.PartyName = name;
            Refresh();
        }

        void PreviewPartyHero()
        {
            string id = PartyHero?.id;
            if (id == null || id == shownHero) return;
            shownHero = id;
            previewHero?.Invoke(id);
        }

        void LeaveParty()
        {
            previewHero?.Invoke(null);
            screen = Screen.Main;
            restart();   // the menu's own character comes back
        }

        /// <summary>Sets one up and goes in: the arena's there, and nothing counts until it's started.</summary>
        /// <param name="everywhere">False only lets in this machine, for testing.</param>
        public void StartParty(bool friends, bool everywhere = true, PartyGame? game = null)
        {
            previewHero?.Invoke(null);
            Coop.Current.Leave();
            GameSession.EndPractice(resume: false);
            GameSession.Campaign?.Save();
            GameSession.Party = new PartyState { game = game ?? partyPick, hosting = true, hero = PartyHero?.id ?? "", name = Net.PlayerLook.Clean(PartyNameShown) };
            GameSession.Mode = GameMode.Party;
            EnterParty();
            if (!Coop.Current.HostParty(friends, everywhere))
            {
                // The port's taken. It says so on the way back.
                (GameSession.Mode, GameSession.Party) = (GameMode.Survival, null);
                friendsReturn = Screen.Party;
                shownHero = null;
                screen = Screen.Friends;
                restart();
                return;
            }
            if (!friends) for (int i = 0; i < partyCfg.practiseWith; i++) Coop.Current.AddBot();
        }

        void EnterParty()
        {
            Cue?.Invoke(GameAudio.UiCue.RunStart);
            screen = Screen.Playing;
            restart();
        }

        void BuildPartyPauseItems()
        {
            var site = PartySite.Current;
            var coop = Coop.Current;
            Button("Back to the game", () => Show(Screen.Playing));
            if (site != null && site.Hosting)
            {
                if (site.Sim.Phase is PartyPhase.Lobby or PartyPhase.Over) Button("Start the match", () => { site.Begin(); Show(Screen.Playing); });
                else Button("Stop this match", () => { site.Choose(site.Sim.Game); Refresh(); });
                void Step(int by) { site.Choose((PartyGame)(((int)site.Sim.Game + by + 3) % 3)); Refresh(); }
                items.Add(new Item { label = "Game", value = () => partyCfg.About(site.Sim.Game).title, cycle = Step, press = () => Step(1) });
                items.Add(new Item
                {
                    label = "Robots", value = () => coop.Bots.ToString(), cycle = s => { if (s > 0) coop.AddBot(); else coop.DropBot(); },
                    press = () => { if (coop.RoomForBot) coop.AddBot(); else while (coop.Bots > 0) coop.DropBot(); },
                });
                if (coop.Door != null) Button(Time.unscaledTime - copiedAt < 3f ? "Copied" : "Copy the code", () => { if (coop.Door?.Code is { } code) { GUIUtility.systemCopyBuffer = code; copiedAt = Time.unscaledTime; Refresh(); } });
            }
            Button("Controls", () => OpenControls(Screen.Paused));
            Button("Settings", () => OpenSettings(Screen.Paused));
            Button("Leave", GoToMainMenu);
        }

        // What the highlighted row's about, under the buttons.
        void DrawPartyPitch(float cx, float y, float wide, float appear)
        {
            string text = null;
            if (screen == Screen.PartyHost)
                text = selected == 0 ? "Up to four of you. You'll get a code to send them, and robots can fill the gaps." : selected == 1 ? "Just you and some robots. They're not very bright." : null;
            else if (selected >= 0 && selected < 3) text = partyCfg.About((PartyGame)selected).pitch;
            else if (selected == nameRow - 1) text = "Left and right to change. They all play the same.";
            else if (selected == nameRow) text = "Type what the others should call you.";
            if (text == null) return;
            var style = new GUIStyle(smallStyle) { alignment = TextAnchor.UpperCenter, wordWrap = true, fontSize = 24 };
            Plain(new Rect(cx - wide * 0.5f, y, wide, 120f), text, style, WithAlpha(cfg.cream, 0.85f * appear));
        }
    }
}
