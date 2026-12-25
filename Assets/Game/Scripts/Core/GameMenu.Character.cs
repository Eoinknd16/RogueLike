using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The character screen (campaign): the level, and what to put its points into. Each point is saved as it's spent.</summary>
    public partial class GameMenu
    {
        string characterNote;

        LevelConfig LevelCfg => campaignCfg != null ? campaignCfg.levels : null;
        bool HasCharacterScreen => GameSession.Mode == GameMode.Campaign && Session != null && LevelCfg != null;

        void OpenCharacter()
        {
            characterNote = null;
            Show(Screen.Character);
        }

        string CharacterLabel()
        {
            int free = Levels.PointsFree(Session.Character, LevelCfg);
            return free > 0 ? $"Character   {Colour(free == 1 ? "1 point" : free + " points", cfg.gold)}" : "Character";
        }

        void BuildCharacterItems()
        {
            foreach (var a in LevelCfg.attributes)
            {
                var attribute = a;
                items.Add(new Item { label = a.displayName, attribute = a, press = () => SpendOn(attribute) });
            }
            // The ones with enough points offer something else as well.
            foreach (var a in LevelCfg.attributes)
            {
                if (a.choices.Count == 0 || Session.Character.Points(a.id) < LevelCfg.choiceAt) continue;
                var attribute = a;
                var made = Levels.Choice(Session.Character, a, LevelCfg);
                items.Add(new Item
                {
                    label = $"{a.displayName}: {made?.displayName ?? "choose one"}",
                    value = () => made != null ? made.line : string.Join(", or ", attribute.choices.ConvertAll(c => c.displayName)),
                    press = () => ChooseNext(attribute, 1), cycle = s => ChooseNext(attribute, s),
                });
            }
            if (Session.CanRespec) Button("Reset all points", () => Ask("Reset all points?", "You get every point back, to spend again.", ("Reset them", () => { Return(Screen.Character); TakePointsBack(); })), $"Free until level {LevelCfg.freeRespecBelow}. After that your choices are permanent.");
        }

        void SpendOn(AttributeDef attribute)
        {
            characterNote = null;
            if (Session.SpendPoint(attribute.id)) { RefreshCharacter(); return; }
            characterNote = Session.Character.Points(attribute.id) >= LevelCfg.mostPoints ? $"{attribute.displayName} is as high as it goes" : $"No points left. You get {LevelCfg.pointsPerLevel} every level. Bosses, new places and new creatures give the most XP";
        }

        void ChooseNext(AttributeDef a, int step)
        {
            characterNote = null;
            var made = Levels.Choice(Session.Character, a, LevelCfg);
            int at = made == null ? (step > 0 ? -1 : 0) : a.choices.IndexOf(made), n = a.choices.Count;
            Session.Choose(a.id, a.choices[((at + step) % n + n) % n].id);
            RefreshCharacter();
        }

        // What an attribute's for, and what it'll offer later.
        string AboutAttribute(AttributeDef a)
        {
            int left = LevelCfg.choiceAt - Session.Character.Points(a.id);
            if (a.choices.Count == 0 || left <= 0) return a.summary;
            return $"{a.summary} {(left == LevelCfg.choiceAt ? $"At {left} points" : left == 1 ? "One more point" : $"In {left} more points")}, pick a perk: {string.Join(" or ", a.choices.ConvertAll(c => c.displayName))}.";
        }

        void TakePointsBack()
        {
            var result = Session.Respec();
            characterNote = result switch
            {
                SurgeryResult.OverBiomass => "Pip needs those points to carry his parts. Take a part off him first",
                SurgeryResult.OverStability => "Your body needs those points to hold its parts. Take a part out first",
                _ => null,
            };
            RefreshCharacter();
        }

        // The rows change when the last point goes or comes back. Stay on the same one.
        void RefreshCharacter()
        {
            int at = selected;
            BuildItems();
            selected = Mathf.Min(at, items.Count - 1);
        }

        void DrawCharacter(float x, float w, float appear)
        {
            var c = Session.Character;
            var l = LevelCfg;
            float y = Heading(x, BookTop, w, $"Level {c.level}", appear) + 6f;
            int free = Levels.PointsFree(c, l);

            // How far to the next level.
            var bar = new Rect(x + 4f, y - 16f, 420f, 8f);
            Fill(bar, new Color(1f, 1f, 1f, 0.15f * appear));
            Fill(new Rect(bar.x, bar.y, bar.width * Levels.Progress01(c.xp, l), bar.height), WithAlpha(cfg.gold, appear));
            string xp = c.level >= l.maxLevel ? $"{c.xp} XP" : $"{c.xp - Levels.XpAt(c.level, l)} / {Levels.XpAt(c.level + 1, l) - Levels.XpAt(c.level, l)} XP";
            Shadowed(new Rect(bar.xMax + 18f, bar.y - 13f, 300f, 36f), xp, smallStyle, WithAlpha(cfg.dimText, appear));
            Shadowed(new Rect(x + 4f, y + 6f, 860f, 44f), free == 0 ? "No points to spend" : free == 1 ? "1 point to spend" : $"{free} points to spend", subStyle, WithAlpha(free > 0 ? cfg.gold : cfg.dimText, appear));
            y += 58f;

            // Beside the panel: what the attributes with enough points offer, then what they've picked up along the way.
            const float rowH = 68f;
            float kx = x + 1010f, ky = BookTop + 16f;
            // One column of them where there isn't the width for two.
            float asideWide = Mathf.Min(850f, w - kx - 40f);
            bool two = asideWide > 640f;
            float column = two ? (asideWide - 30f) * 0.5f : asideWide;
            var wrapped = new GUIStyle(smallStyle) { wordWrap = true };
            void Aside(string title) { Shadowed(new Rect(kx, ky, asideWide, 50f), title, itemStyle, WithAlpha(cfg.gold, appear)); ky += 54f; }
            bool anyChoice = false;
            var e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool mouseMoved = MouseMoved(mouse);
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                float rowIn = RowIn(i, items.Count, appear, 0.06f);
                bool aside = it.value != null;
                if (it.attribute == null && !aside && i > 0 && items[i - 1].attribute == null != (items[i - 1].value == null)) y += 10f;
                float h = it.attribute != null ? rowH : 52f;
                var row = new Rect(x - 20f - (1f - rowIn) * 80f, y, 940f, h - 6f);
                if (aside)
                {
                    if (!anyChoice) { Aside("Perks"); anyChoice = true; }
                    h = 38f + wrapped.CalcHeight(new GUIContent(it.value()), asideWide) + 12f;
                    row = new Rect(kx - 18f, ky, asideWide + 36f, h - 6f);
                    ky += h;
                }
                else y += h;
                bool over = row.Contains(mouse);
                if (over && mouseMoved && e.type == EventType.Repaint) selected = i;
                float sl = i < slide.Count ? slide[i] : (i == selected ? 1f : 0f);
                if (sl > 0f)
                {
                    var old = GUI.color;
                    GUI.color = new Color(cfg.gold.r, cfg.gold.g, cfg.gold.b, 0.32f * sl * rowIn);
                    GUI.DrawTexture(row, FadeTexture(false));
                    GUI.color = old;
                    Fill(new Rect(row.x, row.y, 6f, row.height), WithAlpha(cfg.gold, sl * rowIn));
                }
                var ink = WithAlpha(Color.Lerp(WithAlpha(cfg.cream, 0.8f), cfg.cream, sl), rowIn);
                if (aside)
                {
                    Shadowed(new Rect(kx + sl * 8f, row.y + 1f, asideWide, 38f), it.label, subStyle, ink);
                    Shadowed(new Rect(kx + sl * 8f, row.y + 36f, asideWide, h - 44f), it.value(), wrapped, WithAlpha(cfg.dimText, appear));
                }
                float text = row.x + 28f + sl * cfg.selectSlide;
                if (!aside) Shadowed(new Rect(text, row.y + (it.attribute != null ? 9f : 2f), it.attribute != null ? 260f : 700f, h), it.label, itemStyle, ink);

                if (it.attribute != null)
                {
                    int points = c.Points(it.attribute.id);
                    Shadowed(new Rect(row.x + 268f, row.y + 9f, 70f, h), points.ToString(), new GUIStyle(itemStyle) { alignment = TextAnchor.UpperRight }, WithAlpha(points > 0 ? cfg.gold : cfg.dimText, rowIn));
                    // What it gives now, and with one more point under the cursor.
                    bool more = free > 0 && i == selected && points < l.mostPoints;
                    float gy = row.y + (it.attribute.gains.Count > 1 ? -2f : 15f);
                    foreach (var g in it.attribute.gains)
                    {
                        string now = points > 0 ? Levels.Describe(g, points, l) : Levels.DescribeOne(g) + " a point", next = Levels.Describe(g, points + 1, l);
                        var at = new Rect(row.x + 372f, gy, 560f, 44f);   // room for the tails of the letters
                        Shadowed(at, now, smallStyle, WithAlpha(points > 0 ? cfg.cream : cfg.dimText, rowIn * (points > 0 ? 1f : 0.8f)));
                        if (more && points > 0 && next != now)
                        {
                            at.x += smallStyle.CalcSize(new GUIContent(now)).x + 16f;
                            Shadowed(at, "then " + next, smallStyle, WithAlpha(cfg.gold, rowIn));
                        }
                        gy += 31f;
                    }
                }
                if (e.type == EventType.MouseDown && e.button == 0 && over)
                {
                    selected = i;
                    pendingPress = i;
                    e.Use();
                }
            }
            if (anyChoice) ky += 22f;
            bool any = false, right = false;
            // What each is about goes when there's no room for all of them.
            float tallest = 0f, tall = 54f;
            foreach (var k in l.keepsakes)
            {
                if (!Session.HasKeepsake(k.id)) continue;
                tallest = Mathf.Max(tallest, 40f + wrapped.CalcHeight(new GUIContent(Buttons.Fill(k.line)), column));
                if (right || !two) { tall += tallest; tallest = 0f; }
                right = two && !right;
            }
            bool brief = ky + tall + tallest > ReferenceHeight - 60f;
            (right, tallest) = (false, 0f);
            foreach (var k in l.keepsakes)
            {
                if (!Session.HasKeepsake(k.id)) continue;
                if (!any) { Aside("Keepsakes"); any = true; }
                // Two to a row.
                float lines = brief ? 6f : wrapped.CalcHeight(new GUIContent(Buttons.Fill(k.line)), column), at = kx + (right ? column + 30f : 0f);
                Shadowed(new Rect(at, ky, column, 46f), char.ToUpperInvariant(k.displayName[0]) + k.displayName[1..], subStyle, WithAlpha(cfg.cream, appear));
                if (!brief) Shadowed(new Rect(at, ky + 32f, column, lines + 4f), Buttons.Fill(k.line), wrapped, WithAlpha(cfg.dimText, appear));
                tallest = Mathf.Max(tallest, 40f + lines);
                if (right || !two) { ky += tallest; tallest = 0f; }
                right = two && !right;
            }
            bool any2 = selected >= 0 && selected < items.Count;
            string about = characterNote ?? (!any2 ? "" : items[selected].attribute != null ? AboutAttribute(items[selected].attribute) : items[selected].about);
            Shadowed(new Rect(x + 4f, y + 12f, 900f, 90f), about, subStyle, WithAlpha(characterNote != null ? BadColour : cfg.text, appear));
            var hints = new List<(string, string)> { (Buttons.Name(Act.Submit), any2 && items[selected].attribute != null ? "Spend a point" : "Select") };
            hints.Add((Buttons.Name(Act.Back), "Close"));
            Hints(x, ReferenceHeight - 48f, appear, hints);
        }
    }
}
