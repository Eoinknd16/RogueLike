using Roguelike.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Roguelike
{
    /// <summary>Playing together: opening your world from the pause menu, and going to somebody else's from the main one.</summary>
    public partial class GameMenu
    {
        Screen friendsReturn = Screen.Paused;
        string typedAddress = "";
        GUIStyle friendLine, friendBig;
        int friendsShown;

        // Changes whenever what's on offer here might.
        int FriendsNow => Coop.Current == null ? 0 : Coop.Current.Players + (Coop.Current.Hosting ? 100 : 0) + (Coop.Current.Knocking ? 200 : 0) + (Coop.Current.Visiting ? 400 : 0) + (Coop.Current.Door?.Code != null ? 800 : 0);

        void Refresh()
        {
            int at = selected;
            BuildItems();
            selected = Mathf.Clamp(at, 0, items.Count - 1);
        }

        bool CanPlayTogether => Coop.Current != null;

        void OpenFriends(Screen from)
        {
            friendsReturn = from;
            if (typedAddress.Length == 0) typedAddress = GameSettings.LastAddress;
            Show(Screen.Friends);
        }

        string FriendsLabel()
        {
            var c = Coop.Current;
            return c.Visiting || c.Hosting ? $"Friends   {Colour($"{c.Players} here", cfg.gold)}" : "Play with friends";
        }

        // They've come from a main menu, to go to somebody else's.
        bool JoiningSomebody => friendsReturn is Screen.Campaign or Screen.Party;

        void BuildFriendItems()
        {
            var c = Coop.Current;
            if (JoiningSomebody)
            {
                if (c.Knocking) Button("Cancel", () => { c.Leave(); Show(Screen.Friends); });
                else
                {
                    if (typedAddress.Length == 0) Button("Paste the code", PasteCode);
                    Button("Join", typedAddress.Length == 0 ? null : JoinTyped);
                    if (typedAddress.Length > 0) Button("Paste another code", PasteCode);
                }
            }
            else if (c.Hosting)
            {
                if (c.Door?.Code is { } code) Button("Copy the code", () => { GUIUtility.systemCopyBuffer = code; copiedAt = Time.unscaledTime; });
                Button(c.WithRobot ? "Send the robot home" : "Close the game to friends", () =>
                {
                    void Shut() { c.Leave(); screen = Screen.Paused; OpenFriends(friendsReturn); }
                    if (c.WithRobot || c.Players < 2) Shut();
                    else Ask(c.Players == 2 ? "Send your friend home?" : $"Send {c.Players - 1} friends home?", "They keep everything they've got.", ("Close it", Shut));
                });
            }
            else if (c.Visiting) Button("Leave their world", GoToMainMenu);
            else Button("Let friends join", () => { c.Open(); Show(Screen.Friends); });
            Button("Back", LeaveFriends);
        }

        void LeaveFriends()
        {
            if (Coop.Current is { Knocking: true } c) c.Leave();
            // They were in a friend's world, and may never have seen the list of their own.
            if (friendsReturn == Screen.Campaign) OpenCampaign();
            else Return(friendsReturn);
        }

        void PasteCode()
        {
            typedAddress = "";
            foreach (char c in GUIUtility.systemCopyBuffer ?? "") Typed(c);
            Refresh();
        }

        void JoinTyped()
        {
            GameSettings.LastAddress = typedAddress;
            Coop.Current.Join(typedAddress, party: friendsReturn == Screen.Party);
            Show(Screen.Friends);
        }

        /// <summary>The campaign's world again, with whoever's in it: for going into a friend's.</summary>
        public void EnterFriends()
        {
            if (!InParty) { EnterCampaign(); return; }
            previewHero?.Invoke(null);
            EnterParty();
        }

        /// <summary>The host's gone. Back to the menu, with the reason.</summary>
        public void ThrownOut(string why)
        {
            friendsReturn = InParty ? Screen.Party : Screen.Campaign;
            shownHero = null;   // the world's built again, with its own
            if (InParty) (GameSession.Mode, GameSession.Party) = (GameMode.Survival, null);
            screen = Screen.Friends;
            untilLetGo = deaf = true;   // they were in the middle of something, and it isn't a code
            restart();
        }

        void GoToMainMenu()
        {
            Coop.Current?.Leave();
            if (InParty) (GameSession.Mode, GameSession.Party) = (GameMode.Survival, null);
            GameSession.EndPractice(resume: false);
            screen = Screen.Main;
            restart();
        }

        float copiedAt = -100f;

        // W and S are letters while there's a code to type. The arrows still work.
        bool TypingLetters => screen == Screen.Friends && JoiningSomebody && Keyboard.current is { } k
            && (k.wKey.isPressed || k.aKey.isPressed || k.sKey.isPressed || k.dKey.isPressed);

        // True when backspace was for the code, not for the menu.
        bool TypeAddress()
        {
            if (!JoiningSomebody || Coop.Current.Knocking) return false;
            var keys = Keyboard.current;
            if (keys == null) return false;
            if (keys.ctrlKey.isPressed && keys.vKey.wasPressedThisFrame) foreach (char c in GUIUtility.systemCopyBuffer ?? "") Typed(c);
            if (!keys.backspaceKey.wasPressedThisFrame || typedAddress.Length == 0) return false;
            typedAddress = typedAddress.Substring(0, typedAddress.Length - 1);
            if (typedAddress.Length == 0) Refresh();
            return true;
        }

        void Typed(char c)
        {
            c = char.ToUpperInvariant(c);
            if ((c is >= '0' and <= '9' or >= 'A' and <= 'Z' or '.' or ':' or '-') && typedAddress.Length < 24) typedAddress += c;
        }

        int typedThen;   // there's something to join with now, or there isn't any more

        // From OnGUI, which hears characters whatever the keyboard's layout is.
        void HearTyping()
        {
            var e = Event.current;
            if (JoiningSomebody && !deaf && e.type == EventType.KeyDown && e.character != 0 && !Coop.Current.Knocking) Typed(e.character);
        }

        float DrawFriends(float x, float y, float w)
        {
            friendLine ??= new GUIStyle(smallStyle) { fontSize = 27, wordWrap = true };
            friendBig ??= new GUIStyle(smallStyle) { fontSize = 46, wordWrap = false };
            HearTyping();
            if (typedThen == 0 != (typedAddress.Length == 0) && Event.current.type == EventType.Repaint) { typedThen = typedAddress.Length; pendingAct = Refresh; }
            var c = Coop.Current;
            float wide = Mathf.Min(820f, StageUp ? w - x - 40f : w * 0.72f - x - 40f);
            void Line(string text, Color colour)
            {
                float h = friendLine.CalcHeight(new GUIContent(text), wide);
                Shadowed(new Rect(x, y, wide, h), text, friendLine, colour);
                y += h + 14f;
            }

            if (JoiningSomebody)
            {
                Line("Type or paste (Ctrl+V) the code from your friend's screen. If it's their campaign, you bring your own character and keep whatever you earn.", cfg.text);
                var box = new Rect(x, y, 620f, 72f);
                Fill(box, WithAlpha(cfg.panelBottom, 0.9f));
                Fill(new Rect(box.x, box.yMax - 3f, box.width, 3f), cfg.gold);
                bool caret = !c.Knocking && Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f;
                Shadowed(new Rect(box.x + 18f, box.y + 6f, box.width - 30f, 60f), typedAddress + (caret ? "|" : ""), friendBig, cfg.cream);
                y += 92f;
                if (c.News != null) Line(c.News, c.Knocking ? cfg.gold : cfg.text);
                return y + 14f;
            }

            if (c.Visiting) Line("You're in a friend's world. Whatever you learn and find is yours to keep.", cfg.text);
            else if (c.WithRobot) Line("A robot's here, for testing.", cfg.text);
            else if (c.Hosting)
            {
                Line("Friends can join now. They pick Multiplayer, then Join a friend, and enter this code:", cfg.text);
                var door = c.Door;
                Shadowed(new Rect(x, y, wide, 60f), door?.Code ?? "Getting your code...", friendBig, cfg.gold);
                y += 66f;
                if (Time.unscaledTime - copiedAt < 3f) Line("Copied. Only send it to friends: it has your internet address in it.", cfg.gold);
                else if (door != null && door.State != FrontDoor.How.Asking) Line(door.State switch
                {
                    FrontDoor.How.Open => "Friends can join from anywhere.",
                    FrontDoor.How.Unsure => $"This works on your home network. For friends anywhere else, forward UDP port {c.Config.port} to {c.Addresses[0].address} in your router.",
                    _ => "No internet, so it only works on your home network.",
                }, cfg.text);
                for (int i = 1; i < Mathf.Min(3, c.Addresses.Count); i++) Line($"Or on {c.Addresses[i].network}: {c.Addresses[i].address}", cfg.dimText);
            }
            else
            {
                Line($"Up to {c.Config.mostPlayers} of you in this world, each with your own character. The game doesn't pause while friends are here.", cfg.text);
                if (c.News != null && Time.unscaledTime - c.NewsAt < 12f) Line(c.News, cfg.gold);
            }
            foreach (var f in c.Friends)
                if (f != null) Line($"{Colour(f.Who.Look.name, f.Colour)}   level {f.Who.Look.level}", cfg.cream);
            return y + 14f;
        }
    }
}
