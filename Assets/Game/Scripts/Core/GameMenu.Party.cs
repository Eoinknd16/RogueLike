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
                Button(partyCfg.About(game).title, () => { partyPick = game; Show(Screen.PartyHost); }, partyCfg.About(game).pitch);
            }
            Button("Join a friend", () => OpenFriends(Screen.Party), "Type or paste the code they send you. It works for party games and for their campaign.");
            items.Add(new Item { label = $"<  {PartyHero?.displayName}  >", press = () => NextHero(1), cycle = NextHero, about = "Who you play as. Looks only: everybody plays the same." });
            nameRow = items.Count;
            items.Add(new Item { label = "Name: " + PartyNameShown, about = Buttons.Pad ? "You need a keyboard to change it." : "Type a name. The others see it over your head." });
            Button("Back", LeaveParty);
        }

        void BuildPartyHostItems()
        {
            Button("With friends", () => StartParty(friends: true), $"Up to {campaignCfg.coop?.mostPlayers ?? 4} of you. You get a code to send them, and robots can fill the gaps.");
            Button("With robots", () => StartParty(friends: false), $"You and {partyCfg.practiseWith} robots.");
            Button("Back", () => Return(Screen.Party));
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
            previewHero?.Invoke("");   // the menu's own character comes back
            shownHero = null;
            Return(Screen.Main);
        }

        /// <summary>Sets one up and goes in: the arena's there, and nothing counts until it's started.</summary>
        /// <param name="everywhere">False only lets in this machine, for testing.</param>
        public void StartParty(bool friends, bool everywhere = true, PartyGame? game = null)
        {
            previewHero?.Invoke(null);
            Coop.Current.Leave();
            GameSession.EndPractice(resume: false);
            GameSession.Campaign?.Save();
            GameSession.Party = new PartyState { game = game ?? partyPick, hosting = true, friends = friends, hero = PartyHero?.id ?? "", name = Net.PlayerLook.Clean(PartyNameShown) };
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
            Button("Resume", () => Show(Screen.Playing));
            if (site != null && site.Hosting)
            {
                if (site.Sim.Phase is PartyPhase.Lobby or PartyPhase.Over or PartyPhase.Picking) Button("Start the match", () => { site.Begin(); Show(Screen.Playing); });
                else Button("Stop this match", () => Ask("Stop this match?", "Nobody wins it. You can pick another game afterwards.", ("Stop it", () => { site.Choose(site.Sim.Game); Return(Screen.Paused); })));
                void Step(int by)
                {
                    // It's started since this page was opened.
                    if (site.Sim.Phase is not (PartyPhase.Lobby or PartyPhase.Over or PartyPhase.Picking)) { Refresh(); return; }
                    site.Choose((PartyGame)(((int)site.Sim.Game + by + 3) % 3));
                    Refresh();
                }
                // Not while they're playing: it would end the match for everybody.
                if (site.Sim.Phase is PartyPhase.Lobby or PartyPhase.Over or PartyPhase.Picking) items.Add(new Item { label = "Game", value = () => partyCfg.About(site.Sim.Game).title, cycle = Step, press = () => Step(1), gap = true });
                items.Add(new Item
                {
                    label = "Robots", value = () => coop.Bots.ToString(), cycle = s => { if (s > 0) coop.AddBot(); else coop.DropBot(); },
                    press = () => { if (coop.RoomForBot) coop.AddBot(); else while (coop.Bots > 0) coop.DropBot(); },
                });
                if (coop.Door != null) Button(coop.Door.Code == null ? "Getting your code..." : Time.unscaledTime - copiedAt < 3f ? "Copied" : "Copy the code", coop.Door.Code == null ? null : () => { if (coop.Door?.Code is { } code) { GUIUtility.systemCopyBuffer = code; copiedAt = Time.unscaledTime; Refresh(); } });
            }
            Button("Settings", () => OpenSettings(Screen.Paused), gap: true);
            Button("Quit", AskToQuit);
        }


    }
}
