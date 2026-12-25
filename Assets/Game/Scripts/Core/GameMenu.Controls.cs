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
            ("Dodge", "Right mouse or Alt", "B or RB"),
            ("Slide", "Ctrl or C", "X"),
            ("Swap shoulder", "Q", "Click right stick"),
            ("Interact", "E", "Y"),
            ("Drink from your flask", "F", "D-pad down"),
            ("Grapple to a ring", "G", "LB"),
            ("Use a warden's prize", "V", "Left trigger"),
            ("Swap to the next one", "T", "View"),
            ("Map", "M", "D-pad left"),
            ("Character", "Tab", "D-pad up"),
            ("Notebook", "J", "D-pad right"),
        };

        static readonly (string what, string keys, string pad)[] PartyControls =
        {
            ("Tackle (with no gun)", "Left mouse", "Right trigger"),
            ("Sprint", "Shift", "Click left stick"),
            ("Dodge", "Right mouse or Alt", "B or RB"),
            ("Slide", "Ctrl or C", "X"),
            ("Swap shoulder", "Q", "Click right stick"),
            ("Grab Pip, rip a part off, help up", "E", "Y"),
            ("Vote, or pick a card", "1, 2, 3", "D-pad left, up, right"),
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
            ("Change art style", "F2, Shift + F2", ""),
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
            // From the main menu, the campaign's: it's what most people are about to play.
            foreach (var group in new[] { Controls, StageUp && hasCampaign ? CampaignControls : GameSession.Mode switch { GameMode.Campaign => CampaignControls, GameMode.Party => PartyControls, _ => SurvivalControls }, LastControls })
                foreach (var (what, keys, pad) in group)
                {
                    Shadowed(new Rect(x + 4f, y, 395f, 36f), what, key, WithAlpha(cfg.cream, appear));
                    Shadowed(new Rect(x + 400f, y, 285f, 36f), keys, key, WithAlpha(Buttons.Pad ? cfg.dimText : cfg.text, appear));
                    Shadowed(new Rect(x + 690f, y, 240f, 36f), Buttons.Theirs(pad), key, WithAlpha(Buttons.Pad ? cfg.text : cfg.dimText, appear));
                    y += 37f;
                }
            DrawItems(x, y + 18f, appear);
        }
    }
}
