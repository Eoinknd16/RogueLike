using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The field notes (campaign): every species down the side, and a page on the one that's chosen.</summary>
    public partial class GameMenu
    {
        List<FieldNote> notes = new();
        Screen notesReturn = Screen.Playing;
        GUIStyle inkTitle, inkBody, inkSmall;

        bool HasNotes => GameSession.Mode == GameMode.Campaign && !GameSession.InPractice && mapSite != null && campaignCfg != null && campaignCfg.hunts != null && !mapSite.InOpening;

        void OpenNotes(Screen from)
        {
            notesReturn = from;
            notes = mapSite.Notes();
            Show(Screen.Notes);
            // Starts at whatever they learned most about last, as far as anybody can tell: the furthest on that isn't finished.
            int best = 0;
            for (int i = 1; i < notes.Count; i++) if (notes[i].trialOpen && notes[i].counted > (notes[best].trialOpen ? notes[best].counted : -1)) best = i;
            selected = best;
        }

        void BuildNoteItems()
        {
            foreach (var n in notes) Button(n.met ? n.species.displayName : "Not met yet", () => { });
            Button("Back", () => Show(notesReturn));
        }

        // One a frame, the one being looked at first.
        void DrawAPicture()
        {
            if (selected < notes.Count && mapSite.Picture(notes[selected].species, notes[selected].met, print: false) == null) { mapSite.Picture(notes[selected].species, notes[selected].met, print: true); return; }
            foreach (var n in notes) if (mapSite.Picture(n.species, n.met, print: false) == null) { mapSite.Picture(n.species, n.met, print: true); return; }
        }

        void DrawNotes(float x, float w, float appear)
        {
            float y = Heading(x, ReferenceHeight * 0.05f, w, "Field notes", appear);
            const float rowH = 60f;
            int ranks = campaignCfg.researchForRank.Length;
            var e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool mouseMoved = (mouse - lastMouse).sqrMagnitude > 0.5f;
            lastMouse = mouse;
            var count = new GUIStyle(smallStyle) { alignment = TextAnchor.UpperRight };
            for (int i = 0; i < items.Count; i++)
            {
                bool back = i >= notes.Count;
                float rowIn = Ease(Mathf.Clamp01(appear * 1.6f - i * 0.05f));
                if (back) y += 10f;
                var row = new Rect(x - 20f - (1f - rowIn) * 80f, y, 860f, rowH - 6f);
                y += rowH;
                bool over = row.Contains(mouse);
                if (over && mouseMoved && e.type == EventType.Repaint) selected = i;
                float sl = i < slide.Count ? slide[i] : (i == selected ? 1f : 0f);
                if (sl > 0f)
                {
                    Tinted(row, FadeTexture(false), new Color(cfg.gold.r, cfg.gold.g, cfg.gold.b, 0.32f * sl * rowIn));
                    Fill(new Rect(row.x, row.y, 6f, row.height), WithAlpha(cfg.gold, sl * rowIn));
                }
                var ink = WithAlpha(Color.Lerp(WithAlpha(cfg.cream, 0.8f), cfg.cream, sl), rowIn);
                float text = row.x + (back ? 28f : 92f) + sl * cfg.selectSlide;
                if (!back)
                {
                    var n = notes[i];
                    if (mapSite.Picture(n.species, n.met, print: false) is { } thumb) Tinted(new Rect(row.x + 26f, row.y + 3f, 48f, 48f), thumb, new Color(1f, 1f, 1f, rowIn * (n.met ? 1f : 0.45f)));
                    if (!n.met) ink = WithAlpha(cfg.dimText, rowIn * 0.6f);
                    else
                    {
                        for (int k = 0; k < ranks; k++) Tinted(new Rect(row.x + 500f + k * 24f, row.y + 17f, 20f, 20f), diamondFill, WithAlpha(k < n.rank ? cfg.gold : new Color(1f, 1f, 1f, 0.18f), rowIn * (k < n.rank ? 1f : 0.18f)));
                        Shadowed(new Rect(row.x + 590f, row.y + 11f, 110f, 34f), n.rank < ranks ? $"{n.research} / {campaignCfg.researchForRank[n.rank]}" : "full", count, WithAlpha(cfg.dimText, rowIn));
                        string trial = n.trialPassed ? "Passed" : n.trialOpen ? $"Trial {n.counted} / {n.of}" : "";
                        Shadowed(new Rect(row.x + 712f, row.y + 11f, 136f, 34f), trial, count, WithAlpha(n.trialPassed ? cfg.gold : cfg.text, rowIn));
                    }
                }
                Shadowed(new Rect(text, row.y + 4f, 420f, rowH), items[i].label, itemStyle, ink);
                if (e.type == EventType.MouseDown && e.button == 0 && over) { selected = i; if (back) pendingPress = i; e.Use(); }
            }
            if (selected < notes.Count) DrawPage(notes[selected], x + 990f, ReferenceHeight * 0.075f, Mathf.Min(760f, w - x - 1030f), appear, ranks);
        }

        // A page torn out of a notebook.
        void DrawPage(in FieldNote n, float x, float y, float wide, float appear, int ranks)
        {
            var hunts = campaignCfg.hunts;
            if (inkTitle == null)
            {
                inkTitle = new GUIStyle(GUI.skin.label) { font = cfg.titleFont, fontSize = 62, wordWrap = false, alignment = TextAnchor.UpperLeft };
                inkBody = new GUIStyle(GUI.skin.label) { font = cfg.bodyFont, fontSize = 27, wordWrap = true, alignment = TextAnchor.UpperLeft };
                inkSmall = new GUIStyle(inkBody) { fontSize = 23 };
            }
            // Smaller writing on a narrow page (a Steam Deck's).
            bool narrow = wide < 660f;
            (inkBody.fontSize, inkSmall.fontSize) = narrow ? (23, 20) : (27, 23);
            float tall = ReferenceHeight * 0.85f, pad = narrow ? 32f : 46f, inner = wide - pad * 2f;
            Fill(new Rect(x + 10f, y + 14f, wide, tall), new Color(0.05f, 0.02f, 0.05f, 0.45f * appear));
            Fill(new Rect(x, y, wide, tall), WithAlpha(hunts.paper * 0.94f, appear));
            Fill(new Rect(x + 12f, y + 12f, wide - 24f, 3f), WithAlpha(hunts.ink, 0.55f * appear));
            Fill(new Rect(x + 12f, y + tall - 15f, wide - 24f, 3f), WithAlpha(hunts.ink, 0.55f * appear));
            var ink = WithAlpha(hunts.ink, appear);
            var faint = WithAlpha(hunts.ink, 0.62f * appear);
            float py = y + 34f, size = Mathf.Min(340f, inner * (narrow ? 0.46f : 0.52f));
            if (mapSite.Picture(n.species, n.met, print: false) is { } picture) Tinted(new Rect(x + wide - pad - size, py, size, size), picture, new Color(1f, 1f, 1f, appear));
            float left = inner - size - 10f;
            Plain(new Rect(x + pad, py, inner, 80f), n.met ? n.species.displayName : "Not yet", inkTitle, ink);
            float cy = py + 88f;
            void Line(string text, GUIStyle style, Color color, float within, float after = 10f)
            {
                float h = style.CalcHeight(new GUIContent(text), within);
                Plain(new Rect(x + pad, cy, within, h), text, style, color);
                cy += h + after;
            }
            if (!n.met)
            {
                Line("Nobody's written anything down yet. Go and find one.", inkBody, faint, left);
                return;
            }
            if (!string.IsNullOrEmpty(n.note)) Line(n.note, inkBody, ink, left, 14f);
            if (n.where != null) Line("Mostly round " + n.where, inkSmall, faint, left);
            if (n.elder) Line("You've had the big one.", inkSmall, faint, left);
            cy = Mathf.Max(cy, py + size + 22f);

            void Head(string text) { Plain(new Rect(x + pad, cy, inner, 44f), text, new GUIStyle(inkTitle) { fontSize = 34 }, ink); cy += 54f; }
            Head(n.rank < ranks ? $"Research {n.research} / {campaignCfg.researchForRank[n.rank]}" : "Nothing left to learn");
            float share = n.rank < ranks ? n.research / (float)campaignCfg.researchForRank[n.rank] : 1f;
            Fill(new Rect(x + pad, cy, inner, 8f), WithAlpha(hunts.ink, 0.18f * appear));
            Fill(new Rect(x + pad, cy, inner * Mathf.Clamp01(share), 8f), ink);
            cy += 26f;
            foreach (var (part, rank) in n.parts) Line(rank > 0 ? $"{part}, up to rank {Roman(rank)}" : $"{part}, at {campaignCfg.researchForRank[0]} research", inkSmall, rank > 0 ? ink : faint, inner, 4f);
            cy += 20f;
            Head(n.trialPassed || n.trialOpen ? "Trial: " + n.trialTitle : "Its trial");
            Line(n.trialPassed ? "Passed" : n.trialOpen ? $"{n.trial}. {n.counted} of {n.of} so far, and worth {hunts.pays} research" : $"Once you know it better, at {hunts.opensAt} research", inkBody, n.trialPassed || n.trialOpen ? ink : faint, inner);
        }
    }
}
