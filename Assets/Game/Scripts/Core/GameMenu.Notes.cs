using System.Collections.Generic;
using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The field notes (campaign): every species down the side, and a page on the one that's chosen.</summary>
    public partial class GameMenu
    {
        List<FieldNote> notes = new();
        string noteShown;   // the species they were reading about, for next time
        int metThen = -1;
        GUIStyle inkTitle, inkBody, inkSmall;

        bool HasNotes => GameSession.Mode == GameMode.Campaign && !GameSession.InPractice && mapSite != null && campaignCfg != null && campaignCfg.hunts != null && (!mapSite.InOpening || campaignCfg.before != null);
        /// <summary>It's still a notebook about friends.</summary>
        bool Fond => mapSite != null && mapSite.InOpening;

        void OpenNotes()
        {
            notes = mapSite.Notes();
            Show(Screen.Notes);
            // Starts at whatever they learned most about last, as far as anybody can tell: the furthest on that isn't finished.
            int best = 0;
            for (int i = 1; i < notes.Count; i++) if (notes[i].trialOpen && notes[i].counted > (notes[best].trialOpen ? notes[best].counted : -1)) best = i;
            // Or where they left off, if they haven't met anybody new since.
            int met = notes.FindAll(n => n.met).Count, was = notes.FindIndex(n => n.Name == noteShown);
            if (was >= 0 && met == metThen) best = was;
            (metThen, selected, cueSelected) = (met, best, best);
        }

        void BuildNoteItems()
        {
            foreach (var n in notes)
            {
                var species = n.canTrack ? n.species : null;
                Button(n.met ? n.Name : "Not met yet", species == null ? null : () =>
                {
                    mapSite.Track(species);
                    // Only the pin's moved: the same page stays open.
                    notes = mapSite.Notes();
                });
            }
        }

        // One a frame, the one being looked at first.
        void DrawAPicture()
        {
            if (selected < notes.Count && mapSite.Picture(notes[selected].species, notes[selected].met, print: false) == null) { mapSite.Picture(notes[selected].species, notes[selected].met, print: true); return; }
            foreach (var n in notes) if (mapSite.Picture(n.species, n.met, print: false) == null) { mapSite.Picture(n.species, n.met, print: true); return; }
        }

        void DrawNotes(float x, float w, float appear)
        {
            float y = BookTop + 10f;
            // Pip makes thirteen of them, and they've all got to fit.
            float rowH = Mathf.Min(66f, (ReferenceHeight - 80f - y) / Mathf.Max(1, items.Count));
            if (selected < notes.Count) noteShown = notes[selected].Name;
            int ranks = campaignCfg.researchForRank.Length;
            var e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool mouseMoved = MouseMoved(mouse);
            var count = new GUIStyle(smallStyle) { alignment = TextAnchor.UpperRight };
            for (int i = 0; i < items.Count; i++)
            {
                bool back = i >= notes.Count;
                float rowIn = RowIn(i, items.Count, appear, 0.04f);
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
                    // The pin, stuck through the corner of the drawing.
                    if (n.tracked)
                    {
                        Tinted(new Rect(row.x + 57f, row.y - 6f, 26f, 26f), diamondFill, WithAlpha(cfg.panelBottom, rowIn));
                        Tinted(new Rect(row.x + 60f, row.y - 3f, 20f, 20f), diamondFill, WithAlpha(new Color(0.98f, 0.36f, 0.3f), rowIn));
                    }
                    if (!n.met) ink = WithAlpha(cfg.dimText, rowIn * 0.6f);
                    else if (Fond || n.pip || n.fond != null && !n.crossedOut) { }
                    else
                    {
                        for (int k = 0; k < ranks; k++) Tinted(new Rect(row.x + 500f + k * 24f, row.y + 17f, 20f, 20f), diamondFill, WithAlpha(k < n.rank ? cfg.gold : new Color(1f, 1f, 1f, 0.18f), rowIn * (k < n.rank ? 1f : 0.18f)));
                        Shadowed(new Rect(row.x + 590f, row.y + 11f, 110f, 34f), n.rank < ranks ? $"{n.research} / {campaignCfg.researchForRank[n.rank]}" : "max", count, WithAlpha(cfg.dimText, rowIn));
                        string trial = n.trialPassed ? "Passed" : n.trialOpen ? $"Trial {n.counted} / {n.of}" : "";
                        Shadowed(new Rect(row.x + 712f, row.y + 11f, 136f, 34f), trial, count, WithAlpha(n.trialPassed ? cfg.gold : cfg.text, rowIn));
                    }
                }
                Shadowed(new Rect(text, row.y + 4f, 420f, rowH), items[i].label, itemStyle, ink);
                if (e.type == EventType.MouseDown && e.button == 0 && over) { if (back || selected == i) pendingPress = i; selected = i; e.Use(); }
            }
            var hints = new List<(string, string)>();
            if (selected < notes.Count && notes[selected].canTrack && campaignCfg.people != null) hints.Add((Buttons.Name(Act.Submit), notes[selected].tracked ? campaignCfg.people.untrack : campaignCfg.people.track));
            hints.Add((Buttons.Name(Act.Back), "Close"));
            Hints(x, ReferenceHeight - 48f, appear, hints);
            if (selected < notes.Count) DrawPage(notes[selected], x + 990f, BookTop + 14f, Mathf.Min(780f, w - x - 1030f), appear, ranks);
        }

        // Before the gun: a big drawing, and something nice about it.
        void DrawFondPage(in FieldNote n, float x, float y, float wide, float tall, float pad, float appear)
        {
            var hunts = campaignCfg.hunts;
            var ink = WithAlpha(hunts.ink, appear);
            float inner = wide - pad * 2f, size = Mathf.Min(inner, tall * 0.56f), top = y + 36f;
            var name = new GUIStyle(inkTitle) { alignment = TextAnchor.UpperCenter };
            Plain(new Rect(x + pad, top, inner, 110f), n.met ? n.Name : "Somebody", name, ink);
            if (mapSite.Picture(n.species, n.met, print: false) is { } picture) Tinted(new Rect(x + (wide - size) * 0.5f, top + 100f, size, size), picture, new Color(1f, 1f, 1f, appear * (n.met ? 1f : 0.5f)));
            float cy = top + 116f + size;
            var body = new GUIStyle(inkBody) { alignment = TextAnchor.UpperCenter, fontSize = inkBody.fontSize + 5 };
            string text = n.met ? n.fond : "I haven't met this one yet.";
            Plain(new Rect(x + pad, cy, inner, body.CalcHeight(new GUIContent(text), inner)), text, body, n.met ? ink : WithAlpha(hunts.ink, 0.6f * appear));
        }

        // Words with a line through them. Returns how tall it came out.
        float Struck(string text, Rect at, GUIStyle style, Color ink, Color line)
        {
            var one = new GUIStyle(style) { wordWrap = false };
            var rows = new List<string>();
            string row = "";
            foreach (var word in text.Split(' '))
            {
                string longer = row.Length == 0 ? word : row + " " + word;
                if (row.Length > 0 && one.CalcSize(new GUIContent(longer)).x > at.width) { rows.Add(row); longer = word; }
                row = longer;
            }
            if (row.Length > 0) rows.Add(row);
            float each = one.CalcSize(new GUIContent("Ay")).y * 0.86f, y = at.y;
            for (int i = 0; i < rows.Count; i++, y += each)
            {
                float wide = one.CalcSize(new GUIContent(rows[i])).x;
                Plain(new Rect(at.x, y, wide + 20f, each * 1.3f), rows[i], one, ink);
                // By hand, and in a temper.
                var matrix = GUI.matrix;
                Turn(i % 2 == 0 ? -0.9f : 0.7f, new Vector2(at.x + wide * 0.5f, y + each * 0.62f));
                Fill(new Rect(at.x - 5f, y + each * 0.6f, wide + 12f, 3f), line);
                GUI.matrix = matrix;
            }
            return y - at.y;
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
            // It stays a page about a friend until they kill one.
            if (Fond || n.fond != null && !n.crossedOut) { DrawFondPage(n, x, y, wide, tall, pad, appear); return; }
            if (mapSite.Picture(n.species, n.met, print: false) is { } picture) Tinted(new Rect(x + wide - pad - size, py, size, size), picture, new Color(1f, 1f, 1f, appear));
            float left = inner - size - 10f;
            // As big as it can be beside the picture.
            string title = n.met ? n.Name : "Not met yet";
            var titled = new GUIStyle(inkTitle);
            titled.fontSize = Mathf.FloorToInt(inkTitle.fontSize * Mathf.Min(1f, left / Mathf.Max(1f, inkTitle.CalcSize(new GUIContent(title)).x)));
            Plain(new Rect(x + pad, py, inner, 110f), title, titled, ink);
            float cy = py + 88f;
            void Line(string text, GUIStyle style, Color color, float within, float after = 10f)
            {
                float h = style.CalcHeight(new GUIContent(text), within);
                Plain(new Rect(x + pad, cy, within, h), text, style, color);
                cy += h + after;
            }
            if (!n.met)
            {
                Line("Kill or eat one to start this page.", inkBody, faint, left);
                return;
            }
            if (!string.IsNullOrEmpty(n.fond)) cy += Struck(n.fond, new Rect(x + pad, cy, left, 0f), inkSmall, faint, WithAlpha(new Color(0.72f, 0.1f, 0.12f), 0.85f * appear)) + 12f;
            if (!string.IsNullOrEmpty(n.note)) Line(n.note, inkBody, ink, left, 14f);
            if (n.where != null) Line("Found near " + n.where, inkSmall, faint, left);
            if (n.pip) return;
            cy = Mathf.Max(cy, py + size + 22f);

            void Head(string text) { Plain(new Rect(x + pad, cy, inner, 44f), text, new GUIStyle(inkTitle) { fontSize = 34 }, ink); cy += 54f; }
            Head(n.rank < ranks ? $"Research {n.research} / {campaignCfg.researchForRank[n.rank]}" : "Research complete");
            float share = n.rank < ranks ? n.research / (float)campaignCfg.researchForRank[n.rank] : 1f;
            Fill(new Rect(x + pad, cy, inner, 8f), WithAlpha(hunts.ink, 0.18f * appear));
            Fill(new Rect(x + pad, cy, inner * Mathf.Clamp01(share), 8f), ink);
            cy += 26f;
            foreach (var (part, rank) in n.parts) Line(rank > 0 ? $"{part}: rank {Roman(rank)} unlocked" : $"{part}: unlocks at {campaignCfg.researchForRank[0]} research", inkSmall, rank > 0 ? ink : faint, inner, 4f);
            cy += 20f;
            Head(n.trialPassed || n.trialOpen ? "Trial: " + n.trialTitle : "Trial");
            Line(n.trialPassed ? "Passed" : n.trialOpen ? $"{n.trial}. {n.counted} of {n.of} done. Worth {hunts.pays} research" : $"Opens at {hunts.opensAt} research, and is worth {hunts.pays}", inkBody, n.trialPassed || n.trialOpen ? ink : faint, inner, 18f);
            if (hunts.elderPays <= 0) return;
            Head("Elder");
            Line(n.elder ? "Killed" : n.elderNear != null ? $"The biggest one lives near {n.elderNear}. Kill it for {hunts.elderPays} research" : $"Kill the biggest one for {hunts.elderPays} research", inkBody, n.elder || n.trialPassed ? ink : faint, inner);
        }
    }
}
