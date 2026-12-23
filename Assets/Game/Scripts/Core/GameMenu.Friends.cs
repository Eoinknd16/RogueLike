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
                if (c.Knocking) Button("Give up", () => { c.Leave(); Show(Screen.Friends); });
                else Button("Join", JoinTyped);
            }
            else if (c.Hosting)
            {
                if (c.Door?.Code is { } code) Button("Copy the code", () => { GUIUtility.systemCopyBuffer = code; copiedAt = Time.unscaledTime; });
                Button(c.WithRobot ? "Send the robot home" : "Close it to everybody", () => { c.Leave(); Show(Screen.Friends); });
            }
            else if (c.Visiting) Button("Go home", GoToMainMenu);
            else Button("Open to friends", () => { c.Open(); Show(Screen.Friends); });
            Button("Back", LeaveFriends);
        }

        void LeaveFriends()
        {
            if (Coop.Current is { Knocking: true } c) c.Leave();
            Show(friendsReturn);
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
            return true;
        }

        void Typed(char c)
        {
            c = char.ToUpperInvariant(c);
            if ((c is >= '0' and <= '9' or >= 'A' and <= 'Z' or '.' or ':' or '-') && typedAddress.Length < 24) typedAddress += c;
        }

        // From OnGUI, which hears characters whatever the keyboard's layout is.
        void HearTyping()
        {
            var e = Event.current;
            if (JoiningSomebody && e.type == EventType.KeyDown && e.character != 0 && !Coop.Current.Knocking) Typed(e.character);
        }

        float DrawFriends(float x, float y, float w)
        {
            friendLine ??= new GUIStyle(smallStyle) { fontSize = 27, wordWrap = true };
            friendBig ??= new GUIStyle(smallStyle) { fontSize = 46, wordWrap = false };
            HearTyping();
            var c = Coop.Current;
            float wide = Mathf.Min(820f, w * 0.72f - x - 40f);
            void Line(string text, Color colour)
            {
                float h = friendLine.CalcHeight(new GUIContent(text), wide);
                Shadowed(new Rect(x, y, wide, h), text, friendLine, colour);
                y += h + 14f;
            }

            if (JoiningSomebody)
            {
                Line("Type or paste (Ctrl+V) the code your friend's game shows them." + (friendsReturn == Screen.Party ? "" : " You bring your own character, and keep whatever you learn. The world's theirs."), cfg.text);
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
                Line("Your world's open. Friends join from Campaign > Join a friend, with this code:", cfg.text);
                var door = c.Door;
                Shadowed(new Rect(x, y, wide, 60f), door?.Code ?? "Asking the router...", friendBig, cfg.gold);
                y += 66f;
                if (Time.unscaledTime - copiedAt < 3f) Line("Copied. Paste it to your friends, and nobody else: it says where your house is on the internet.", cfg.gold);
                else if (door != null && door.State != FrontDoor.How.Asking) Line(door.State switch
                {
                    FrontDoor.How.Open => "Your router's letting them in, so it works from anywhere.",
                    FrontDoor.How.Unsure => $"It works in this house. From anywhere else, only if you've set your router to send port {c.Config.port} (UDP) to this PC, {c.Addresses[0].address}.",
                    _ => "There's no internet, so it only works in this house.",
                }, cfg.text);
                for (int i = 1; i < Mathf.Min(3, c.Addresses.Count); i++) Line($"Or on {c.Addresses[i].network}: {c.Addresses[i].address}", cfg.dimText);
            }
            else
            {
                Line("Up to " + c.Config.mostPlayers + " of you, each with your own character, in this world. Nothing stops while you're in a menu.", cfg.text);
                if (c.News != null && Time.unscaledTime - c.NewsAt < 12f) Line(c.News, cfg.gold);
            }
            foreach (var f in c.Friends)
                if (f != null) Line($"{Colour(f.Who.Look.name, f.Colour)}   level {f.Who.Look.level}", cfg.cream);
            return y + 14f;
        }
    }
}
