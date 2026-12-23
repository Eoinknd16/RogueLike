using UnityEngine;

namespace Roguelike
{
    /// <summary>What every button does, for the mode being played.</summary>
    public partial class GameMenu
    {
        Screen controlsReturn = Screen.Paused;

        static readonly (string what, string keys, string pad)[] Controls =
        {
            ("Move", "W A S D", "Left stick"),
            ("Look and aim", "Mouse", "Right stick"),
            ("Fire", "Left mouse", "Right trigger"),
            ("Jump", "Space", "A"),
        };

        static readonly (string what, string keys, string pad)[] CampaignControls =
        {
            ("Sprint", "Shift", "Click left stick"),
            ("Dodge (safe as it starts)", "Right mouse or Alt", "B or RB"),
            ("Slide", "Ctrl or C", "X"),
            ("Swap shoulder", "Q", "Click right stick"),
            ("Use, take, open, rip", "E", "Y"),
            ("Drink from the flask", "F", "D-pad down"),
            ("Take hold of a ring", "G", "LB"),
            ("Map and leads", "M", "D-pad left"),
            ("Character: spend points", "Tab", "D-pad up"),
            ("Field notes", "J", "D-pad right"),
        };

        static readonly (string what, string keys, string pad)[] PartyControls =
        {
            ("Dive at somebody (no gun)", "Left mouse", "Right trigger"),
            ("Sprint", "Shift", "Click left stick"),
            ("Dodge (safe as it starts)", "Right mouse or Alt", "B or RB"),
            ("Slide", "Ctrl or C", "X"),
            ("Swap shoulder", "Q", "Click right stick"),
            ("Grab Pip, rip a part off, help up", "E", "Y"),
            ("Take a card between nights", "1, 2, 3", "D-pad left, up, right"),
            ("Start the match (host)", "Enter", "D-pad down"),
        };

        static readonly (string what, string keys, string pad)[] SurvivalControls =
        {
            ("Dash", "Shift or right mouse", "B or RB"),
            ("Slide", "Ctrl or C", "X"),
            ("Try again, once you're dead", "R", "A"),
        };

        static readonly (string what, string keys, string pad)[] LastControls =
        {
            ("Next look, last look", "F2, Shift + F2", ""),
            ("Pause", "Esc", "Start"),
        };

        void OpenControls(Screen from)
        {
            controlsReturn = from;
            Show(Screen.Controls);
        }

        void DrawControls(float x, float y, float appear)
        {
            var key = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleLeft };
            void Head(string text, float at) => Shadowed(new Rect(at, y - 6f, 300f, 36f), text, key, WithAlpha(cfg.gold, appear));
            Head("Keys and mouse", x + 400f);
            Head("Controller", x + 690f);
            y += 36f;
            foreach (var group in new[] { Controls, GameSession.Mode switch { GameMode.Campaign => CampaignControls, GameMode.Party => PartyControls, _ => SurvivalControls }, LastControls })
                foreach (var (what, keys, pad) in group)
                {
                    Shadowed(new Rect(x + 4f, y, 395f, 36f), what, key, WithAlpha(cfg.cream, appear));
                    Shadowed(new Rect(x + 400f, y, 285f, 36f), keys, key, WithAlpha(cfg.text, appear));
                    Shadowed(new Rect(x + 690f, y, 240f, 36f), pad, key, WithAlpha(cfg.dimText, appear));
                    y += 37f;
                }
            DrawItems(x, y + 18f, appear);
        }
    }
}
