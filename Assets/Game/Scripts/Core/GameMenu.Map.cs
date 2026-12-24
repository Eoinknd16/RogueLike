using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Roguelike
{
    /// <summary>
    /// The map (campaign): the world from above with fog where the player hasn't been, what they've found drawn on it,
    /// and a list of leads beside it. Choosing a lead points the way to it in the world.
    /// </summary>
    public partial class GameMenu
    {
        readonly List<MapMark> mapMarks = new();
        readonly List<Lead> mapLeads = new();
        Vector2 mapMiddle, mapWanted;   // x and z
        float mapWide = 760f;           // metres across the view
        bool mapDragging;
        Texture2D mapFog, arrowTex;
        CampaignSite mapSite;
        GUIStyle mapLabel, leadTitle, leadLine;

        const float MapNearest = 260f, MapFurthest = 1920f;

        /// <summary>The world's own things, for the map. Set with every new world.</summary>
        public CampaignSite Site
        {
            set
            {
                mapSite = value;
                if (mapSite != null) mapSite.ChapterEnded += OpenChapter;
            }
        }

        bool HasMap => GameSession.Mode == GameMode.Campaign && !GameSession.InPractice && mapSite != null && campaignCfg != null && campaignCfg.mapPicture != null;

        void OpenMap()
        {
            Vector3 at = player.position;
            // Indoors, a kilometre off the edge: show the door they came in by.
            mapMiddle = mapWanted = campaignCfg.mapArea.Contains(new Vector2(at.x, at.z)) ? new Vector2(at.x, at.z) : Vector2.zero;
            mapDragging = false;
            Show(Screen.Map);
        }

        void BuildMapItems()
        {
            mapSite.Leads(mapLeads);
            // What's finished goes to the end, in the order it was.
            var over = mapLeads.FindAll(l => l.done);
            mapLeads.RemoveAll(l => l.done);
            mapLeads.AddRange(over);
            leadsDown = leadsWanted = 0f;
            mapSite.Marks(mapMarks);
            for (int i = 0; i < mapLeads.Count; i++)
            {
                int n = i;
                Button(mapLeads[i].title, () => ChooseLead(n));
            }
            Button("Back", () => Show(Screen.Playing));
            if (mapFog != null) Destroy(mapFog);
            mapFog = Session.ExploredPicture();
        }

        void ChooseLead(int i)
        {
            if (mapLeads[i].at is not { } at || mapLeads[i].done) return;
            mapSite.Follow(mapLeads[i]);
            mapWanted = new Vector2(at.x, at.z);
            mapSite.Marks(mapMarks);
        }

        void UpdateMap()
        {
            float dt = Time.unscaledDeltaTime;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (overLeads && Mathf.Abs(wheel) > 0.01f) leadsWanted -= Mathf.Sign(wheel) * 120f;
                else if (Mathf.Abs(wheel) > 0.01f) mapWide = Mathf.Clamp(mapWide * (wheel > 0f ? 0.86f : 1.16f), MapNearest, MapFurthest);
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.rightStick.ReadValue();
                // West is +X, so right on the screen is the other way.
                if (stick.sqrMagnitude > 0.04f) mapWanted += new Vector2(-stick.x, -stick.y) * (mapWide * 0.9f * dt);
                mapWide = Mathf.Clamp(mapWide * (1f + (pad.leftTrigger.ReadValue() - pad.rightTrigger.ReadValue()) * 1.4f * dt), MapNearest, MapFurthest);
            }
            var area = campaignCfg.mapArea;
            mapWanted = new Vector2(Mathf.Clamp(mapWanted.x, area.xMin, area.xMax), Mathf.Clamp(mapWanted.y, area.yMin, area.yMax));
            mapMiddle = Vector2.Lerp(mapMiddle, mapWanted, 1f - Mathf.Exp(-14f * dt));
        }

        void DrawMap(float w, float appear)
        {
            if (mapLabel == null)
            {
                mapLabel = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 21, wordWrap = false };
                leadTitle = new GUIStyle(smallStyle) { fontSize = 25, wordWrap = false };
                leadLine = new GUIStyle(smallStyle) { fontSize = 19, wordWrap = true };
            }
            Fill(new Rect(0, 0, w, ReferenceHeight), WithAlpha(cfg.panelBottom, 0.97f * appear));
            const float side = 520f;
            var view = new Rect(56f, 56f, w - side - 112f, ReferenceHeight - 150f);
            Fill(new Rect(view.x - 5f, view.y - 5f, view.width + 10f, view.height + 10f), WithAlpha(cfg.gold, appear));
            Fill(view, new Color(0.12f, 0.07f, 0.13f, 1f));

            var e = Event.current;
            float perMetre = view.width / mapWide;
            if (e.type == EventType.MouseDown && e.button == 0 && view.Contains(e.mousePosition)) { mapDragging = true; e.Use(); }
            else if (e.type == EventType.MouseDrag && mapDragging)
            {
                mapWanted += new Vector2(e.delta.x, -e.delta.y) / perMetre;
                mapMiddle = mapWanted;
                e.Use();
            }
            else if (e.type == EventType.MouseUp) mapDragging = false;

            GUI.BeginClip(view);
            var area = campaignCfg.mapArea;
            // North, -Z, is up, and west, +X, is on the left.
            Vector2 On(Vector3 p) => new(view.width * 0.5f - (p.x - mapMiddle.x) * perMetre, view.height * 0.5f + (p.z - mapMiddle.y) * perMetre);
            Vector2 corner = On(new Vector3(area.xMax, 0f, area.yMin));
            var whole = new Rect(corner.x, corner.y, area.width * perMetre, area.height * perMetre);
            var old = GUI.color;
            GUI.color = new Color(0.93f, 0.9f, 0.88f, appear);
            GUI.DrawTexture(whole, campaignCfg.mapPicture);
            GUI.color = new Color(1f, 1f, 1f, appear);
            if (mapFog != null) GUI.DrawTexture(whole, mapFog);
            GUI.color = old;

            foreach (var m in mapMarks) DrawMark(m, On(m.at), view, appear);
            // Somebody, pointing the way they're facing.
            void Somebody(Transform who, Color colour, float size)
            {
                Vector3 p = who.position;
                if (!area.Contains(new Vector2(p.x, p.z))) return;
                Vector2 at = On(p);
                var matrix = GUI.matrix;
                // Facing +Z is down the screen, and +X is to its left.
                Turn(who.eulerAngles.y - 180f, at + view.position);
                Tinted(new Rect(at.x - size * 0.5f - 3f, at.y - size * 0.62f - 3f, size + 6f, size * 1.24f + 6f), ArrowTexture(), new Color(0.12f, 0.05f, 0.1f, appear));
                Tinted(new Rect(at.x - size * 0.5f, at.y - size * 0.62f, size, size * 1.24f), ArrowTexture(), WithAlpha(colour, appear));
                GUI.matrix = matrix;
            }
            if (Coop.Current != null)
                foreach (var f in Coop.Current.Friends)
                {
                    if (f == null || !f.Here) continue;
                    Somebody(f.transform, f.Colour, 30f);
                    Vector2 at = On(f.transform.position);
                    Shadowed(new Rect(at.x - 100f, at.y + 18f, 200f, 28f), f.Who.Look.name, mapLabel, WithAlpha(f.Colour, appear));
                }
            Somebody(player, new Color(0.2f, 0.95f, 0.95f), 34f + 3f * Mathf.Sin(Time.unscaledTime * 5f));
            GUI.EndClip();

            if (mapSite.SkyWords is { } words) Shadowed(new Rect(view.x + 18f, view.y + 12f, 700f, 40f), words, leadTitle, WithAlpha(cfg.cream, appear));
            // North, in the corner.
            Shadowed(new Rect(view.xMax - 74f, view.y + 12f, 60f, 40f), "N", new GUIStyle(leadTitle) { alignment = TextAnchor.MiddleCenter }, WithAlpha(cfg.cream, appear));
            Tinted(new Rect(view.xMax - 54f, view.y + 50f, 20f, 18f), TriangleTexture(), WithAlpha(cfg.gold, appear));

            DrawLeads(w - side + 4f, side - 60f, appear);
            float hy = ReferenceHeight - 62f, hx = view.x;
            foreach (var (key, what) in Buttons.Pad ? new[] { (Buttons.Name(Act.Back), "Close"), ("Right stick", "Move"), ("Triggers", "Zoom"), (Buttons.Name(Act.Submit), "Show me the way") }
                : new[] { ("M", "Close"), ("Drag", "Move"), ("Wheel", "Zoom"), ("Enter", "Show me the way") })
            {
                hx = KeyHint(hx, hy, key, appear);
                hx = HintText(hx + 2f, hy, what, appear) + 26f;
            }
        }

        float leadsDown, leadsWanted;   // how far the list's been pushed up, and is going
        int leadShown = -1;
        bool overLeads;

        float LeadTall(int i, float wide) => 44f + leadLine.CalcHeight(new GUIContent(LeadLine(mapLeads[i])), wide - 48f);
        bool Marked(in Lead l) => mapSite.Waypoint is { } w && w.title == l.title;
        string LeadLine(in Lead l) => Marked(l) ? "Marked. " + l.line : l.line;

        void DrawLeads(float x, float wide, float appear)
        {
            var size = panelTitle.CalcSize(new GUIContent("Leads"));
            Plain(new Rect(x + 3f, 46f, wide, size.y), "Leads", panelTitle, WithAlpha(new Color(0.05f, 0.02f, 0.05f), 0.6f * appear));
            Plain(new Rect(x, 42f, wide, size.y), "Leads", panelTitle, WithAlpha(cfg.cream, appear));
            float y = 52f + size.y;
            Fill(new Rect(x, y, 200f, 2f), WithAlpha(cfg.gold, 0.8f * appear));
            y += 22f;
            var e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool moved = MouseMoved(mouse);
            // The list moves under a fixed Back, and keeps the chosen one in sight.
            var list = new Rect(x - 20f, y, wide + 32f, ReferenceHeight - y - 92f);
            overLeads = list.Contains(mouse);
            float all = 0f;
            for (int i = 0; i < mapLeads.Count; i++)
            {
                float t = LeadTall(i, wide);
                if (i == selected && leadShown != selected)
                {
                    leadsWanted = Mathf.Clamp(leadsWanted, all + t + 30f - list.height, Mathf.Max(0f, all - 30f));
                    leadShown = selected;
                }
                all += t + 6f;
            }
            if (selected >= mapLeads.Count) leadShown = selected;
            leadsWanted = Mathf.Clamp(leadsWanted, 0f, Mathf.Max(0f, all - list.height));
            if (e.type == EventType.Repaint) leadsDown = Mathf.Lerp(leadsDown, leadsWanted, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            void More(float at, bool up, float a)
            {
                if (a <= 0f) return;
                var old = GUI.matrix;
                if (up) Turn(180f, new Vector2(x + wide * 0.5f, at));
                Tinted(new Rect(x + wide * 0.5f - 9f, at - 6f, 18f, 12f), TriangleTexture(), WithAlpha(cfg.gold, a * appear));
                GUI.matrix = old;
            }
            // The triangle points up by itself.
            More(list.y - 9f, false, Mathf.Clamp01(leadsDown / 20f));
            More(list.yMax + 9f, true, Mathf.Clamp01((all - list.height - leadsDown) / 20f));
            GUI.BeginClip(list, -list.position, Vector2.zero, false);
            y -= leadsDown;
            for (int i = 0; i < items.Count; i++)
            {
                bool lead = i < mapLeads.Count;
                float tall = lead ? LeadTall(i, wide) : 48f;
                if (i == mapLeads.Count) { GUI.EndClip(); y = ReferenceHeight - 72f; }
                var row = new Rect(x - 14f, y, wide + 20f, tall);
                y += tall + 6f;
                bool over = row.Contains(mouse) && (!lead || overLeads);
                if (over && moved && !mapDragging && e.type == EventType.Repaint) selected = i;
                float sl = i < slide.Count ? slide[i] : (i == selected ? 1f : 0f);
                if (sl > 0f)
                {
                    Tinted(row, FadeTexture(false), new Color(cfg.gold.r, cfg.gold.g, cfg.gold.b, 0.3f * sl * appear));
                    Fill(new Rect(row.x, row.y, 5f, row.height), WithAlpha(cfg.gold, sl * appear));
                }
                if (lead)
                {
                    var l = mapLeads[i];
                    bool chosen = Marked(l);
                    float dim = l.done ? 0.5f : 1f;
                    Tinted(new Rect(row.x + 14f, row.y + 11f, 14f, 22f), diamondFill, WithAlpha(l.color, appear * dim));
                    Shadowed(new Rect(row.x + 42f, row.y + 3f, wide - 40f, 36f), l.title, leadTitle, WithAlpha(chosen ? cfg.gold : cfg.cream, appear * dim));
                    Plain(new Rect(row.x + 42f, row.y + 35f, wide - 48f, tall), LeadLine(l), leadLine, WithAlpha(cfg.dimText, appear * dim));
                }
                else Shadowed(new Rect(row.x + 42f, row.y + 4f, wide, tall), items[i].label, leadTitle, WithAlpha(cfg.cream, appear));
                if (e.type == EventType.MouseDown && e.button == 0 && over) { selected = i; pendingPress = i; e.Use(); }
            }
        }

        GUIStyle panelTitle => titleSmall ??= new GUIStyle(GUI.skin.label) { fontSize = 58, font = cfg.titleFont };
        GUIStyle titleSmall;
        Texture2D diamondFill => whiteDiamond != null ? whiteDiamond : whiteDiamond = Diamonds();
        Texture2D whiteDiamond;

        static Texture2D Diamonds()
        {
            const int n = 32;
            var tex = NewTex(n, n);
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    tex.SetPixel(i, j, new Color(1f, 1f, 1f, 1f - Smooth(0.86f, 0.98f, (Mathf.Abs(i - 15.5f) + Mathf.Abs(j - 15.5f)) / 16f)));
            tex.Apply();
            return tex;
        }

        void DrawMark(in MapMark m, Vector2 at, Rect view, float appear)
        {
            // Where you're going, and what's hunting you, stay at the edge when they're off it.
            bool kept = m.kind is MapMarkKind.Waypoint or MapMarkKind.Husk;
            if (kept) at = new Vector2(Mathf.Clamp(at.x, 22f, view.width - 22f), Mathf.Clamp(at.y, 26f, view.height - 40f));
            else if (at.x < -60f || at.y < -60f || at.x > view.width + 60f || at.y > view.height + 60f) return;
            var dark = new Color(0.12f, 0.05f, 0.1f, appear);
            void Gem(float size, Color c)
            {
                Tinted(new Rect(at.x - size * 0.5f - 4f, at.y - size * 0.5f - 4f, size + 8f, size + 8f), diamondFill, dark);
                Tinted(new Rect(at.x - size * 0.5f, at.y - size * 0.5f, size, size), diamondFill, WithAlpha(c, appear));
            }
            void Say(string text, Color c, float down)
            {
                if (string.IsNullOrEmpty(text)) return;
                var r = new Rect(at.x - 150f, at.y + down, 300f, 28f);
                for (int i = 0; i < 4; i++) Plain(new Rect(r.x + (i % 2 * 2 - 1) * 1.6f, r.y + (i / 2 * 2 - 1) * 1.6f, r.width, r.height), text, mapLabel, WithAlpha(dark, 0.85f));
                Plain(r, text, mapLabel, WithAlpha(c, appear));
            }
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            switch (m.kind)
            {
                case MapMarkKind.Place:
                {
                    // Over the top of whoever lives there.
                    float down = -14f;
                    foreach (var other in mapMarks) if (other.kind == MapMarkKind.Boss && (other.at - m.at).sqrMagnitude < 40f * 40f) down = -50f;
                    Say(m.label, cfg.cream, down);
                    break;
                }
                case MapMarkKind.Unknown: Say("?", cfg.gold, -14f); break;
                case MapMarkKind.Table:
                    // A red cross on cream.
                    Gem(26f, cfg.cream);
                    Fill(new Rect(at.x - 6.5f, at.y - 2f, 13f, 4f), new Color(0.85f, 0.12f, 0.16f, appear));
                    Fill(new Rect(at.x - 2f, at.y - 6.5f, 4f, 13f), new Color(0.85f, 0.12f, 0.16f, appear));
                    break;
                case MapMarkKind.Door:
                    Fill(new Rect(at.x - 9f, at.y - 11f, 18f, 22f), dark);
                    Fill(new Rect(at.x - 6f, at.y - 8f, 12f, 16f), WithAlpha(m.done ? cfg.goldDark : new Color(1f, 0.55f, 0.75f), appear));
                    if (mapWide < 900f) Say(m.label, new Color(1f, 0.8f, 0.9f), 12f);
                    break;
                case MapMarkKind.Boss:
                    Gem(30f + 4f * beat, new Color(0.92f, 0.16f, 0.24f));
                    Say(m.label, new Color(1f, 0.75f, 0.72f), 18f);
                    break;
                case MapMarkKind.Husk:
                    Gem(26f + 5f * beat, campaignCfg.husk.shot);
                    Say(m.label, new Color(1f, 0.8f, 0.9f), 16f);
                    break;
                case MapMarkKind.Waypoint:
                    Gem(20f + 6f * beat, cfg.gold);
                    break;
                case MapMarkKind.Den:
                    // Two or three of them, sat together.
                    foreach (var off in new[] { new Vector2(-7f, 3f), new Vector2(7f, 4f), new Vector2(0f, -6f) })
                    {
                        Tinted(new Rect(at.x + off.x - 8f, at.y + off.y - 8f, 16f, 16f), diamondFill, dark);
                        Tinted(new Rect(at.x + off.x - 5.5f, at.y + off.y - 5.5f, 11f, 11f), diamondFill, WithAlpha(m.color, appear));
                    }
                    break;
                case MapMarkKind.Flag:
                    Fill(new Rect(at.x - 2.5f, at.y - 17f, 5f, 20f), dark);
                    Fill(new Rect(at.x + 1f, at.y - 17f, 15f, 11f), dark);
                    Fill(new Rect(at.x - 1f, at.y - 15.5f, 2f, 17f), WithAlpha(cfg.cream, appear));
                    Fill(new Rect(at.x + 1f, at.y - 15.5f, 13f, 8f), WithAlpha(m.done ? new Color(0.98f, 0.4f, 0.3f) : cfg.dimText, appear));
                    break;
            }
        }

        /// <summary>
        /// Turns whatever's drawn next about a point, in this screen's own units and out of any clip. (Unity's own,
        /// RotateAroundPivot, takes real pixels, so it's only right when the screen is as tall as the layout.)
        /// </summary>
        public static void Turn(float degrees, Vector2 about) =>
            GUI.matrix *= Matrix4x4.TRS(about, Quaternion.Euler(0f, 0f, degrees), Vector3.one) * Matrix4x4.Translate(-about);

        static void Tinted(Rect r, Texture2D tex, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, tex);
            GUI.color = old;
        }

        // A dart pointing up the screen.
        Texture2D ArrowTexture()
        {
            if (arrowTex != null) return arrowTex;
            const int n = 64;
            arrowTex = NewTex(n, n);
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = Mathf.Abs(i - 31.5f) / 32f, y = j / 63f;       // y up from the tail
                    float half = (1f - y) * 0.92f, notch = 0.36f * (1f - x / 0.92f);
                    float a = Smooth(-0.03f, 0.03f, half - x) * Smooth(-0.03f, 0.03f, y - notch);
                    arrowTex.SetPixel(i, j, new Color(1f, 1f, 1f, a));
                }
            arrowTex.Apply();
            return arrowTex;
        }

        void DropMap()
        {
            foreach (var t in new[] { mapFog, arrowTex, whiteDiamond }) if (t != null) Destroy(t);
        }
    }
}
