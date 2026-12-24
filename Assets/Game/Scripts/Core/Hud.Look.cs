using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What the HUD is drawn with: the menu's fonts and colours, bars with pointed ends, diamonds and soft shade.</summary>
    public partial class Hud
    {
        MenuConfig look;
        Texture2D capTex, diamondTex, shadeTex;
        GUIStyle kicker, row, small, number, keyCap;
        float shownHealth = 1f, listHeight;

        void MakeLook()
        {
            if (row != null) return;
            look = run.Config.menu != null ? run.Config.menu : ScriptableObject.CreateInstance<MenuConfig>();
            GUIStyle Style(Font font, int size, TextAnchor anchor) => new(GUI.skin.label) { font = font, fontSize = size, alignment = anchor, richText = true, wordWrap = false, padding = new RectOffset() };
            kicker = Style(look.titleFont, 25, TextAnchor.MiddleLeft);
            row = Style(look.bodyFont, 22, TextAnchor.MiddleLeft);
            small = Style(look.bodyFont, 18, TextAnchor.MiddleLeft);
            number = Style(look.bodyFont, 21, TextAnchor.MiddleCenter);
            keyCap = Style(look.bodyFont, 24, TextAnchor.MiddleCenter);
            label = Style(look.bodyFont, 22, TextAnchor.UpperLeft);
            big = Style(look.titleFont, 60, TextAnchor.MiddleCenter);
            banner = Style(look.titleFont, 68, TextAnchor.MiddleCenter);
            bannerSubStyle = Style(look.bodyFont, 28, TextAnchor.MiddleCenter);
            bossName = Style(look.titleFont, 32, TextAnchor.MiddleCenter);
            promptStyle = Style(look.bodyFont, 28, TextAnchor.MiddleLeft);
            markerStyle = Style(look.bodyFont, 21, TextAnchor.MiddleCenter);

            // The left end of a bar: a point. The right end is the same one flipped.
            const int n = 32;
            Texture2D New(int w, int h) => new(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            capTex = New(n, n * 2);
            diamondTex = New(n * 2, n * 2);
            shadeTex = New(n * 2, 24);
            for (int y = 0; y < n * 2; y++)
            {
                float off = Mathf.Abs(y - (n - 0.5f));   // from the middle row
                for (int x = 0; x < n; x++) capTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(x + 1f - off)));
                for (int x = 0; x < n * 2; x++) diamondTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(n - 0.5f - off - Mathf.Abs(x - (n - 0.5f)))));
            }
            // Fades out to the right, and softly at its top and bottom.
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < n * 2; x++)
                {
                    float t = x / (n * 2 - 1f), v = Mathf.Clamp01(Mathf.Min(y, 23 - y) / 3f);
                    shadeTex.SetPixel(x, y, new Color(1f, 1f, 1f, (1f - t * t * (3f - 2f * t)) * v * v * (3f - 2f * v)));
                }
            capTex.Apply(); diamondTex.Apply(); shadeTex.Apply();
        }

        void DropLook()
        {
            foreach (var t in new[] { capTex, diamondTex, shadeTex }) if (t != null) Destroy(t);
            if (look != null && run != null && run.Config.menu == null) Destroy(look);
        }

        static Color Faded(Color c, float a) { c.a *= a; return c; }

        static void Fill(Rect r, Color c, Texture tex = null)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, tex != null ? tex : Texture2D.whiteTexture);
            GUI.color = old;
        }

        void Write(Rect r, string text, GUIStyle style, Color color, float shadow = 1.5f)
        {
            var old = GUI.color;
            GUI.color = Color.white;
            style.normal.textColor = new Color(0.06f, 0.02f, 0.06f, 0.75f * color.a);
            GUI.Label(new Rect(r.x + shadow, r.y + shadow * 1.3f, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            GUI.color = old;
        }

        // For words out in the world with nothing behind them: dark all the way round, so they read on snow and white paper too.
        void WriteOutlined(Rect r, string text, GUIStyle style, Color color)
        {
            var old = GUI.color;
            GUI.color = Color.white;
            style.normal.textColor = new Color(0.06f, 0.02f, 0.06f, 0.8f * color.a);
            for (int i = 0; i < 4; i++) GUI.Label(new Rect(r.x + (i % 2 * 4 - 2) * 0.8f, r.y + (i / 2 * 4 - 2) * 0.8f, r.width, r.height), text, style);
            GUI.color = old;
            Write(r, text, style, color);
        }

        // A flat shape with a point at each end, like the menu's buttons.
        void Pointed(Rect r, Color c)
        {
            float cap = r.height * 0.5f;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y, cap, r.height), capTex);
            GUI.DrawTexture(new Rect(r.x + cap, r.y, r.width - cap * 2f, r.height), Texture2D.whiteTexture);
            GUI.DrawTextureWithTexCoords(new Rect(r.xMax - cap, r.y, cap, r.height), capTex, new Rect(1f, 0f, -1f, 1f));
            GUI.color = old;
        }

        static Rect Grown(Rect r, float by) => new(r.x - by * 1.4f, r.y - by, r.width + by * 2.8f, r.height + by * 2f);

        // A bar: gold rim, dark middle, and this much of it filled. Ghost is a paler length behind the fill.
        void Bar(Rect r, float full, Color color, float alpha = 1f, float ghost = 0f)
        {
            Pointed(Grown(r, 3f), Faded(look.goldDark, alpha));
            Pointed(r, Faded(look.panelBottom, alpha));
            void Part(float share, Color c, bool lit)
            {
                if (share <= 0.002f) return;
                GUI.BeginClip(new Rect(r.x, r.y, r.width * Mathf.Clamp01(share), r.height));
                var whole = new Rect(0f, 0f, r.width, r.height);
                Pointed(whole, c);
                if (lit) { GUI.BeginClip(new Rect(0f, 0f, r.width, r.height * 0.42f)); Pointed(whole, new Color(1f, 1f, 1f, 0.22f * alpha)); GUI.EndClip(); }
                GUI.EndClip();
            }
            if (ghost > full) Part(ghost, Faded(look.cream, 0.7f * alpha), false);
            Part(full, Faded(color, alpha), true);
        }

        void Diamond(float x, float y, float size, Color c) => Fill(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), c, diamondTex);

        // Small diamonds in a row, this many of them lit.
        void Pips(float x, float y, int lit, int of)
        {
            for (int i = 0; i < of; i++)
            {
                Diamond(x + i * 17f, y, 15f, Faded(look.panelBottom, 0.9f));
                Diamond(x + i * 17f, y, 11f, i < lit ? look.gold : Faded(look.cream, 0.22f));
            }
        }

        // ---------- top left: how you are ----------

        void DrawVitals(ref float y)
        {
            const float x = 44f;
            float full = Mathf.Clamp01(health.Current / Mathf.Max(1f, health.Max));
            // What a hit just took stays pale for a moment before it drains.
            if (Event.current.type == EventType.Repaint) shownHealth = full > shownHealth ? full : Mathf.MoveTowards(shownHealth, full, Time.deltaTime * 0.45f);
            var red = Color.Lerp(new Color(0.95f, 0.2f, 0.16f), new Color(0.86f, 0.27f, 0.24f), full);
            if (full < 0.3f && full > 0f) red = Color.Lerp(red, new Color(1f, 0.55f, 0.4f), 0.5f + 0.5f * Mathf.Sin(Time.time * 7f));
            var bar = new Rect(x, y, 340f, 28f);
            Bar(bar, full, red, 1f, shownHealth);
            Write(bar, $"{Mathf.CeilToInt(health.Current)}{(health.Invincible ? "  (invincible)" : "")}", number, look.cream);

            // The dodge (or dash): a diamond at the bar's end that fills back up.
            float ready = 1f - Mathf.Clamp01(player.DashCooldown01), dx = bar.xMax + 34f, dy = y + 20f;
            Diamond(dx, dy, 46f, look.goldDark);
            Diamond(dx, dy, 38f, look.panelBottom);
            if (ready >= 1f) Diamond(dx, dy, 28f, look.gold);
            else
            {
                GUI.BeginClip(new Rect(dx - 14f, dy + 14f - 28f * ready, 28f, 28f * ready));
                Diamond(14f, 28f * ready - 14f, 28f, Faded(look.gold, 0.55f));
                GUI.EndClip();
            }
            // The flask: a drop for each swig.
            if (run.Flask is { Most: > 0 } flask)
            {
                float fx = dx + 46f;
                for (int i = 0; i < flask.Most; i++, fx += 27f)
                {
                    Diamond(fx, dy, 32f, look.goldDark);
                    Diamond(fx, dy, 25f, look.panelBottom);
                    if (i < flask.Left) Diamond(fx, dy, 19f, new Color(0.4f, 0.95f, 0.45f));
                }
                if (flask.Left > 0 && full < 0.6f) WriteOutlined(new Rect(fx - 8f, dy - 16f, 40f, 32f), "F", small, look.cream);
            }
            y += 42f;

            var motor = player.Motor;
            if (motor != null && motor.UsesStamina)
            {
                // Quiet while it's full.
                float a = motor.Stamina01 >= 0.999f ? 0.45f : 1f;
                Bar(new Rect(x + 12f, y, 250f, 10f), motor.Stamina01, motor.Exhausted ? new Color(0.9f, 0.35f, 0.3f) : look.gold, a);
                y += 26f;
            }
        }

        // ---------- the list under it ----------

        void Kicker(ref float y, string text)
        {
            Write(new Rect(44f, y, 420f, 32f), text.ToUpperInvariant(), kicker, look.gold);
            y += 33f;
        }

        void Row(ref float y, string text, Color color)
        {
            Write(new Rect(44f, y, 460f, 28f), text, row, color);
            y += 29f;
        }

        void SpeciesRow(ref float y, Color color, string text, string count)
        {
            Diamond(52f, y + 14f, 16f, color);
            bool longName = row.CalcSize(new GUIContent(text)).x > 188f;   // the pips start there
            Write(new Rect(70f, y, 240f, 28f), text, longName ? small : row, look.cream);
            Write(new Rect(330f, y, 120f, 28f), count, small, Faded(look.cream, 0.7f));
            y += 29f;
        }

        /// <summary>How wide the box round a button's name is, and what's between it and the words after it.</summary>
        float KeyWide(string key) => Mathf.Max(36f, keyCap.CalcSize(new GUIContent(key)).x + 20f);
        const float KeyGap = 14f;

        // The menu's hint for a key: a letter in a box. Returns where the text after it starts.
        float Key(float x, float y, string key, float alpha, float wide = 0f)
        {
            if (wide <= 0f) wide = KeyWide(key);
            var box = new Rect(x, y, wide, 36f);
            Fill(box, Faded(look.panelBottom, 0.85f * alpha));
            Fill(new Rect(box.x, box.y, box.width, 2f), Faded(look.gold, alpha));
            Fill(new Rect(box.x, box.yMax - 2f, box.width, 2f), Faded(look.gold, alpha));
            Fill(new Rect(box.x, box.y, 2f, box.height), Faded(look.gold, alpha));
            Fill(new Rect(box.xMax - 2f, box.y, 2f, box.height), Faded(look.gold, alpha));
            Write(box, key, keyCap, Faded(look.cream, alpha), 0f);
            return box.xMax + KeyGap;
        }
    }
}
