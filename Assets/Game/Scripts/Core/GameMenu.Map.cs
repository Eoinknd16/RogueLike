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
            // On what they're following, if they're following anything.
            int following = mapSite.Waypoint is { } w ? mapLeads.FindIndex(l => l.id == w.id) : -1;
            if (following >= 0) selected = cueSelected = following;
            leadShown = -1;
        }

        // By group, then what's still to do, then as they came. (Sort doesn't keep the order of equals by itself.)
        int Order(Lead l) => (int)l.kind * 2000 + (l.done ? 1000 : 0) + leadCame.IndexOf(l.id);
        readonly List<string> leadCame = new();

        void BuildMapItems()
        {
            mapSite.Leads(mapLeads);
            leadCame.Clear();
            foreach (var l in mapLeads) leadCame.Add(l.id);
            leadsDown = leadsWanted = 0f;
            mapSite.Marks(mapMarks);
            // In groups, in the order they were found, with what's finished at the end of each.
            mapLeads.Sort((a, b) => Order(a).CompareTo(Order(b)));
            for (int i = 0; i < mapLeads.Count; i++)
            {
                int n = i;
                Button(mapLeads[i].title, mapLeads[i].at == null || mapLeads[i].done ? null : () => ChooseLead(n));
            }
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
            if (Keyboard.current is { } keys)
            {
                if (keys.equalsKey.isPressed || keys.numpadPlusKey.isPressed) mapWide = Mathf.Clamp(mapWide * (1f - 1.4f * dt), MapNearest, MapFurthest);
                if (keys.minusKey.isPressed || keys.numpadMinusKey.isPressed) mapWide = Mathf.Clamp(mapWide * (1f + 1.4f * dt), MapNearest, MapFurthest);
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
                mapLabel = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter, fontSize = cfg.mapLabelSize, wordWrap = false };
                leadTitle = new GUIStyle(smallStyle) { fontSize = cfg.leadTitleSize, wordWrap = false, clipping = TextClipping.Clip };
                leadLine = new GUIStyle(smallStyle) { fontSize = cfg.leadLineSize, wordWrap = true };
            }
            const float side = 610f;
            var view = new Rect(56f, BookTop + 12f, w - side - 100f, ReferenceHeight - BookTop - 92f);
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
            bool on = selected >= 0 && selected < mapLeads.Count;
            string follow = on && Marked(mapLeads[selected]) ? "Stop following" : "Follow";
            Hints(view.x, ReferenceHeight - 52f, appear, Buttons.Pad
                ? new List<(string, string)> { (Buttons.Name(Act.Submit), follow), ("Right stick", "Move"), ("Triggers", "Zoom"), (Buttons.Name(Act.Back), "Close") }
                : new List<(string, string)> { ("Enter", follow), ("Drag", "Move"), ("Wheel", "Zoom"), ("Esc", "Close") });
        }

        float leadsDown, leadsWanted;   // how far the list's been pushed up, and is going
        int leadShown = -1;
        bool overLeads;

        float LeadTall(int i, float wide) => 46f + leadLine.CalcHeight(new GUIContent(LeadLine(mapLeads[i])), wide - 48f);
        // The first of its kind has the group's name over it.
        float HeadTall(int i) => i == 0 || mapLeads[i].kind != mapLeads[i - 1].kind ? i == 0 ? 40f : 54f : 0f;
        bool Marked(in Lead l) => mapSite.Waypoint is { } w && w.id == l.id;
        string LeadLine(in Lead l) => Marked(l) ? Colour("Following.  ", cfg.gold) + l.line : l.line;

        void DrawLeads(float x, float wide, float appear)
        {
            float y = BookTop + 14f;
            var e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool moved = MouseMoved(mouse);
            // The list moves, and keeps the chosen one in sight.
            var list = new Rect(x - 20f, y, wide + 32f, ReferenceHeight - y - 40f);
            overLeads = list.Contains(mouse);
            float all = 0f;
            for (int i = 0; i < mapLeads.Count; i++)
            {
                float t = LeadTall(i, wide) + HeadTall(i);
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
            for (int i = 0; i < Mathf.Min(items.Count, mapLeads.Count); i++)
            {
                float tall = LeadTall(i, wide), head = HeadTall(i);
                if (head > 0f)
                {
                    string group = mapLeads[i].kind switch { LeadKind.Boss => "Bosses and hunts", LeadKind.Story => "Outside the Basin", LeadKind.People => "People", _ => "Things to find" };
                    Shadowed(new Rect(x, y + head - 40f, wide, 36f), group, leadTitle, WithAlpha(cfg.gold, appear));
                    y += head;
                }
                var row = new Rect(x - 14f, y, wide + 20f, tall);
                y += tall + 6f;
                bool over = row.Contains(mouse) && overLeads;
                if (over && moved && !mapDragging && e.type == EventType.Repaint) selected = i;
                float sl = i < slide.Count ? slide[i] : (i == selected ? 1f : 0f);
                if (sl > 0f)
                {
                    Tinted(row, FadeTexture(false), new Color(cfg.gold.r, cfg.gold.g, cfg.gold.b, 0.3f * sl * appear));
                    Fill(new Rect(row.x, row.y, 5f, row.height), WithAlpha(cfg.gold, sl * appear));
                }
                var l = mapLeads[i];
                float dim = l.done ? 0.5f : 1f, far = 0f;
                Tinted(new Rect(row.x + 14f, row.y + 12f, 14f, 22f), diamondFill, WithAlpha(l.color, appear * dim));
                // How far it is, at the right.
                if (l.at is { } to && !l.done && player != null)
                {
                    string metres = $"{Mathf.RoundToInt(new Vector2(to.x - player.position.x, to.z - player.position.z).magnitude / 10f) * 10} m";
                    far = leadLine.CalcSize(new GUIContent(metres)).x + 14f;
                    Plain(new Rect(row.xMax - far - 6f, row.y + 7f, far, 32f), metres, leadLine, WithAlpha(cfg.dimText, appear));
                }
                Shadowed(new Rect(row.x + 42f, row.y + 3f, row.width - 48f - far, 38f), l.title, leadTitle, WithAlpha(Marked(l) ? cfg.gold : cfg.cream, appear * dim));
                Plain(new Rect(row.x + 42f, row.y + 38f, wide - 48f, tall), LeadLine(l), leadLine, WithAlpha(cfg.dimText, appear * dim));
                if (e.type == EventType.MouseDown && e.button == 0 && over) { selected = i; pendingPress = i; e.Use(); }
            }
            GUI.EndClip();
        }

        GUIStyle regionName;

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
                case MapMarkKind.Region:
                {
                    // Written across the land itself, fainter the nearer it's looked at.
                    float a = Mathf.Clamp01((mapWide - 260f) / 300f);
                    if (a <= 0f) break;
                    regionName ??= new GUIStyle(mapLabel) { fontSize = Mathf.RoundToInt(cfg.mapLabelSize * 1.5f) };
                    string[] two = m.label.Split('\n');
                    for (int i = 0; i < 4; i++) Plain(new Rect(at.x - 300f + (i % 2 * 2 - 1) * 2f, at.y - 30f + (i / 2 * 2 - 1) * 2f, 600f, 40f), two[0].ToUpperInvariant(), regionName, WithAlpha(dark, 0.7f * a));
                    Plain(new Rect(at.x - 300f, at.y - 30f, 600f, 40f), two[0].ToUpperInvariant(), regionName, WithAlpha(Color.Lerp(m.color, Color.white, 0.45f), appear * a));
                    if (two.Length > 1) Say(two[1], WithAlpha(cfg.cream, 0.9f * a), 8f);
                    break;
                }
                case MapMarkKind.Sail:
                case MapMarkKind.Flower:
                    Tinted(new Rect(at.x - 11f, at.y - 11f, 22f, 20f), m.kind == MapMarkKind.Sail ? TriangleTexture() : diamondFill, dark);
                    Tinted(new Rect(at.x - 7.5f, at.y - 7f, 15f, 13f), m.kind == MapMarkKind.Sail ? TriangleTexture() : diamondFill, WithAlpha(m.done ? new Color(0.45f, 0.95f, 0.95f) : cfg.dimText, appear));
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
