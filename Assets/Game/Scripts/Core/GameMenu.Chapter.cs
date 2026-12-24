using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The last page of a chapter: what it came to, what's still out there, and where the next road goes.</summary>
    public partial class GameMenu
    {
        List<TallyLine> tally = new();

        void OpenChapter()
        {
            tally = mapSite.Tally();
            Show(Screen.Chapter);
        }

        void BuildChapterItems()
        {
            Button("Keep playing", () => Show(Screen.Playing));
            if (HasMap) Button("See what's left", () => OpenBook(Screen.Map, Screen.Playing));
        }

        void DrawChapter(float x, float w, float appear)
        {
            var c = campaignCfg.chapter;
            float y = ReferenceHeight * 0.07f;
            Shadowed(new Rect(x + 4f, y - 8f, 800f, 44f), c.kicker, subStyle, WithAlpha(cfg.gold, appear));
            y = Heading(x, y + 34f, w, c.title, appear);
            var wrapped = new GUIStyle(subStyle) { wordWrap = true };
            float tall = wrapped.CalcHeight(new GUIContent(c.line), 860f);
            Shadowed(new Rect(x + 4f, y - 10f, 860f, tall), c.line, wrapped, WithAlpha(cfg.text, appear));
            y += tall + 14f;

            // One after another, like a bill being added up.
            var amount = new GUIStyle(subStyle) { alignment = TextAnchor.UpperRight };
            const float column = 415f, gap = 50f, tallRow = 44f;
            int rows = (tally.Count + 1) / 2;
            float top = y;
            for (int i = 0; i < tally.Count; i++)
            {
                float cx = x + 4f + (i / rows) * (column + gap);
                y = top + (i % rows) * tallRow;
                float a = Ease(Mathf.Clamp01(shownFor * 5f - i * 0.45f)) * appear;
                var t = tally[i];
                float slip = (1f - a) * 26f;
                Fill(new Rect(cx, y + 40f, column * a, 1f), new Color(1f, 1f, 1f, 0.12f * a));
                Shadowed(new Rect(cx - slip, y, column, 40f), t.what, subStyle, WithAlpha(cfg.cream, a));
                Shadowed(new Rect(cx + slip, y, column, 40f), t.amount, amount, WithAlpha(t.all ? cfg.gold : cfg.text, a));
            }
            y = top + rows * tallRow + 26f;
            float next = wrapped.CalcHeight(new GUIContent(c.next), 860f);
            Shadowed(new Rect(x + 4f, y, 860f, next), c.next, wrapped, WithAlpha(cfg.gold, appear * Mathf.Clamp01(shownFor * 5f - tally.Count * 0.45f)));
            DrawItems(x, y + next + 14f, appear);
        }
    }
}
