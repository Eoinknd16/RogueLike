using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Bare-bones stage 1 HUD drawn with IMGUI: health, dash, run time, eaten counts with
    /// progress to the next mutation level, and a banner when a mutation grows.
    /// Replaced by real UI in a later stage.
    /// </summary>
    public partial class Hud : MonoBehaviour
    {
        // Layout is authored at 1080p and scaled to the screen.
        const float ReferenceHeight = 1080f;
        const float BannerSeconds = 2.5f;

        PlayerHealth health;
        PlayerController player;
        RunController run;
        GUIStyle label, big, banner, bossName;
        string bannerText, bannerSub;
        Color bannerColor;
        HungerSim hunger;
        GUIStyle bannerSubStyle;
        float bannerUntil;
        float hurtUntil;

        public void Init(PlayerHealth playerHealth, PlayerController controller, RunController runController, CampaignSite campaignSite = null, CampaignConfig campaignConfig = null)
        {
            health = playerHealth;
            player = controller;
            run = runController;
            run.Mutations.LevelChanged += OnLevelChanged;
            hunger = run.Sim.Hunger;
            if (hunger != null) hunger.StageChanged += OnHungerStage;
            health.Damaged += OnDamaged;
            run.Bled += OnBled;
            InitCampaign(campaignSite, campaignConfig);
        }

        void OnDamaged(float taken)
        {
            if (run.Config.feel != null) hurtUntil = Time.time + run.Config.feel.hurtFlashDuration;
        }

        void OnLevelChanged(int mutation, int level)
        {
            if (level <= 0 || run.Quiet) return;
            var c = run.Mutations.Config(mutation);
            bannerText = level == 1 ? $"{c.displayName}!" : $"{c.displayName} level {level}!";
            bannerSub = null;
            bannerColor = new Color(1f, 0.82f, 0.29f);
            bannerUntil = Time.time + BannerSeconds;
        }

        void OnHungerStage(int stage)
        {
            var st = hunger.Stage;
            bannerText = $"{hunger.Config.gunName} is {st.name}";
            bannerSub = st.description;
            bannerColor = st.color;
            bannerUntil = Time.time + BannerSeconds * 1.4f;
        }

        void OnDestroy()
        {
            if (hunger != null) hunger.StageChanged -= OnHungerStage;
            if (run != null && run.Mutations != null) run.Mutations.LevelChanged -= OnLevelChanged;
            if (health != null) health.Damaged -= OnDamaged;
            EndCampaign();
        }

        void OnGUI()
        {
            if (health == null || GameMenu.HideHud) return;
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 22, richText = true };
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 48, alignment = TextAnchor.MiddleCenter };
            banner ??= new GUIStyle(GUI.skin.label) { fontSize = 56, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };

            DrawHurtFlash();

            float s = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s;

            // Dark backing panel so the text reads on any floor colour.
            int lines = 4 + (hunger != null ? 2 : 0) + (site != null ? CampaignLines : run.Eating.FamilyCount) + (run.TongueBombComboActive ? 1 : 0);
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(12, 12, 430, lines * 30 + 26), Texture2D.whiteTexture);
            GUI.color = prev;

            float y = 20;
            Line($"HP {Mathf.CeilToInt(health.Current)} / {Mathf.CeilToInt(health.Max)}{(health.Invincible ? "  (invincible)" : "")}");
            string dash = player.DashCooldown01 <= 0f ? "ready" : $"{Mathf.RoundToInt((1f - player.DashCooldown01) * 100f)}%";
            var motor = player.Motor;
            if (motor != null && motor.UsesStamina)
            {
                // Campaign: a stamina bar, and the dodge in place of the dash.
                int filled = Mathf.RoundToInt(motor.Stamina01 * 20f);
                string colour = motor.Exhausted ? "#ff7060" : motor.Sprinting ? "#ffd84a" : "#ffffff";
                string bar = $"<color={colour}>{new string('|', filled)}</color><color=#ffffff40>{new string('|', 20 - filled)}</color>";
                Line($"Stamina {bar}{(motor.Sprinting ? "  sprint" : "")}");
                Line($"Dodge {dash}");
            }
            else Line($"Dash {dash}");

            int t = Mathf.FloorToInt(run.Spawner.Elapsed);
            Line($"Time {t / 60}:{t % 60:00}");

            y += 12;
            if (site != null) DrawCampaignLines(Line);
            else Line("<b>Eaten</b>");
            for (int f = 0; site == null && f < run.Eating.FamilyCount; f++)
            {
                var fam = run.Config.families[f];
                string text = $"<color=#{ColorUtility.ToHtmlStringRGB(fam.uiColor)}>{fam.displayName}</color>  {run.Eating.Count(f)}";
                int m = run.Mutations.MutationForFamily(f);
                if (m >= 0)
                {
                    var c = run.Mutations.Config(m);
                    int level = run.Mutations.Level(m);
                    int next = run.Mutations.NextThreshold(m);
                    text += next < 0
                        ? $"   {c.displayName} MAX"
                        : $" / {next}   {c.displayName} {(level > 0 ? $"Lv {level}" : "locked")}";
                }
                Line(text);
            }
            if (run.TongueBombComboActive)
                Line($"<color=#FFB347>Combo: {run.Config.tongueBombCombo.displayName}</color>");

            if (hunger != null) DrawHunger(ref y);

            if (site != null) DrawCampaignWorld(w, s);
            if (run.BossBarElder >= 0) DrawBossBar(w, run.BossBarElder);

            if (Time.time < bannerUntil && !string.IsNullOrEmpty(bannerText))
            {
                ShadowLabel(new Rect(0, ReferenceHeight * 0.22f, w, 90), bannerText, bannerColor, banner, 3f);
                if (!string.IsNullOrEmpty(bannerSub))
                {
                    bannerSubStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter, richText = true };
                    ShadowLabel(new Rect(0, ReferenceHeight * 0.22f + 80, w, 44), bannerSub, new Color(1f, 0.95f, 0.86f), bannerSubStyle, 2f);
                }
            }

            // With a menu, the run-over screen takes over after the death.
            if (health.IsDead && run.Config.menu == null)
                GUI.Label(new Rect(0, ReferenceHeight * 0.4f, w, 80), "You died. Press R to restart.", big);

            if (Cursor.lockState != CursorLockMode.Locked && !health.IsDead && !GameMenu.Frozen)
                GUI.Label(new Rect(24, ReferenceHeight - 52, 900, 32), "Click the game view to capture the mouse.", label);

            if (run.ShowCrosshair)
            {
                DrawCrosshair(w * 0.5f, ReferenceHeight * 0.5f, run.GunInput.aimEnemy >= 0);
                DrawHitMarker(w * 0.5f, ReferenceHeight * 0.5f);
                DrawPressure(w * 0.5f, ReferenceHeight * 0.5f);
                DrawBreath(w * 0.5f, ReferenceHeight * 0.5f);
                DrawBurst(w * 0.5f, ReferenceHeight * 0.5f);
                DrawHeat(w * 0.5f, ReferenceHeight * 0.5f);
                DrawReload(w * 0.5f, ReferenceHeight * 0.5f);
            }

            void Line(string text)
            {
                GUI.Label(new Rect(24, y, 900, 32), text, label);
                y += 30;
            }
        }

        // Text with a dark shadow under it, so it reads on bright sand and red rock alike.
        static void ShadowLabel(Rect r, string text, Color color, GUIStyle style, float offset)
        {
            string shadow = $"<color=#000000B0>{text}</color>";
            for (int i = 0; i < 4; i++)
            {
                float dx = (i % 2 == 0 ? -1f : 1f) * offset * 0.6f, dy = (i < 2 ? -1f : 1f) * offset * 0.6f;
                GUI.Label(new Rect(r.x + dx, r.y + dy + offset * 0.5f, r.width, r.height), shadow, style);
            }
            GUI.Label(r, $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>", style);
        }

        // Pip's hunger: the stage name in its colour, and a meter with a tick where each stage starts.
        void DrawHunger(ref float y)
        {
            var st = hunger.Stage;
            y += 8;
            GUI.Label(new Rect(24, y, 900, 32), $"<b>{hunger.Config.gunName}</b>  <color=#{ColorUtility.ToHtmlStringRGB(st.color)}>{st.name}</color>", label);
            y += 32;
            float bw = 380f, bh = 12f;
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(24, y, bw, bh), Texture2D.whiteTexture);
            GUI.color = st.color;
            GUI.DrawTexture(new Rect(24, y, bw * Mathf.Clamp01(hunger.Fraction), bh), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, 0.6f);
            foreach (var s in hunger.Config.stages)
                if (s.start > 0f) GUI.DrawTexture(new Rect(24 + bw * s.start / hunger.Config.max - 1f, y - 2f, 2f, bh + 4f), Texture2D.whiteTexture);
            GUI.color = prev;
            y += bh + 4;
        }

        // Top-centre boss bar for the nearest awake elder: its name and a health bar in its family's colour.
        void DrawBossBar(float w, int id)
        {
            var h = run.Horde;
            var def = run.Config.territory.elders[h.Elder[id]];
            float frac = Mathf.Clamp01(h.Health[id] / Mathf.Max(1f, h.MaxHealth(id)));
            float bw = 620f, bh = 22f, x = (w - bw) * 0.5f, y = 40f;
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(new Rect(x - 4, y - 4, bw + 8, bh + 8), Texture2D.whiteTexture);
            GUI.color = def.family != null ? def.family.uiColor : Color.red;
            GUI.DrawTexture(new Rect(x, y, bw * frac, bh), Texture2D.whiteTexture);
            GUI.color = prev;
            bossName ??= new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            GUI.Label(new Rect(0, y + bh + 4, w, 36), $"<color=#FFE6C8>{def.displayName}</color>", bossName);
        }

        // A living feed's pressure: a curved-in bar beside the crosshair, with a notch where there's enough for a cloud.
        void DrawPressure(float cx, float cy)
        {
            var feed = run.GunInUse != null ? run.GunInUse.spores : null;
            if (feed == null) return;
            float p = run.Sim.SporeFeed.Pressure, tall = 80f, wide = 7f, x = cx + 42f, foot = cy + tall * 0.5f;
            bool ready = p >= feed.cloudNeeds;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(x - 2f, foot - tall - 2f, wide + 4f, tall + 4f), Texture2D.whiteTexture);
            var c = feed.sporeColor;
            float flash = p >= 1f ? 0.75f + 0.25f * Mathf.Sin(Time.time * 14f) : 1f;
            GUI.color = ready ? new Color(c.r, c.g, c.b, flash) : new Color(0.65f, 0.65f, 0.6f, 0.9f);
            GUI.DrawTexture(new Rect(x, foot - tall * p, wide, tall * p), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x - 3f, foot - tall * feed.cloudNeeds - 1f, wide + 6f, 2f), Texture2D.whiteTexture);
            GUI.color = old;
        }

        // A slow gun's next shot: a thin bar under the crosshair that fills, and goes when it's ready.
        void DrawReload(float cx, float cy)
        {
            var gun = run.GunInUse;
            if (gun == null || (gun.payload == null && gun.jet == null)) return;
            float ready = run.Sim.Gun.Ready01;
            if (ready >= 1f) return;
            const float wide = 54f, tall = 5f;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(cx - wide * 0.5f - 1.5f, cy + 32.5f, wide + 3f, tall + 3f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, 0.9f);
            GUI.DrawTexture(new Rect(cx - wide * 0.5f, cy + 34f, wide * ready, tall), Texture2D.whiteTexture);
            GUI.color = old;
        }

        // A heavy gun's heat: a bar beside the crosshair that goes from white to red, and flashes while it's
        // locked, with a notch where it works again. The thin line along it is how fast the rotor's turning.
        void DrawHeat(float cx, float cy)
        {
            var cfg = run.GunInUse != null ? run.GunInUse.spin : null;
            if (cfg == null) return;
            var spin = run.Sim.Gun.Spin;
            if (spin.Heat <= 0f && spin.Speed <= 0f) return;
            const float tall = 80f, wide = 7f;
            float x = cx + 58f, foot = cy + tall * 0.5f;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(x - 2f, foot - tall - 2f, wide + 9f, tall + 4f), Texture2D.whiteTexture);
            Color c = Color.Lerp(new Color(1f, 0.95f, 0.8f), new Color(1f, 0.25f, 0.1f), spin.Heat);
            if (spin.Overheated) c = Color.Lerp(c, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.time * 18f));
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, foot - tall * spin.Heat, wide, tall * spin.Heat), Texture2D.whiteTexture);
            GUI.color = spin.Speed >= cfg.firesFrom ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            GUI.DrawTexture(new Rect(x + wide + 2f, foot - tall * spin.Speed, 3f, tall * spin.Speed), Texture2D.whiteTexture);
            if (spin.Overheated) GUI.DrawTexture(new Rect(x - 3f, foot - tall * cfg.readyAt - 1f, wide + 6f, 2f), Texture2D.whiteTexture);
            GUI.color = old;
        }

        // A burst: a pip under the crosshair for each round. They go out as rounds leave, the last one flashes
        // while it's time to let go, and they all light up when it was.
        void DrawBurst(float cx, float cy)
        {
            var cfg = run.GunInUse != null ? run.GunInUse.burst : null;
            if (cfg == null) return;
            var burst = run.Sim.Gun.Burst;
            const float wide = 13f, tall = 6f, gap = 5f;
            float x = cx - (cfg.rounds * (wide + gap) - gap) * 0.5f, y = cy + 34f;
            var prev = GUI.color;
            for (int i = 0; i < cfg.rounds; i++, x += wide + gap)
            {
                bool gone = i < burst.Fired, last = i == cfg.rounds - 1;
                Color c = burst.Clean ? cfg.cleanColor : gone && last && burst.InTime ? Color.white : gone ? new Color(0.5f, 0.5f, 0.5f, 0.45f) : new Color(1f, 1f, 1f, 0.9f);
                float grow = burst.Clean || (last && burst.InTime) ? 2f : 0f;
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(new Rect(x - 1.5f - grow, y - 1.5f - grow, wide + 3f + grow * 2f, tall + 3f + grow * 2f), Texture2D.whiteTexture);
                GUI.color = c;
                GUI.DrawTexture(new Rect(x - grow, y - grow, wide + grow * 2f, tall + grow * 2f), Texture2D.whiteTexture);
            }
            GUI.color = prev;
        }

        // A breath being drawn: two brackets close in on the crosshair. Shut and gold is the moment to let go;
        // then they shake back open.
        void DrawBreath(float cx, float cy)
        {
            var cfg = run.GunInUse != null ? run.GunInUse.breath : null;
            var breath = run.Sim.Gun.Breath;
            if (cfg == null || !breath.Drawing) return;
            bool slipping = breath.Slipping;
            float gap = Mathf.Lerp(78f, 30f, breath.Air), tall = 44f, tick = 12f, thick = breath.Held ? 5f : 3f;
            if (slipping) gap += Mathf.Sin(Time.time * 60f) * 2.5f;
            var prev = GUI.color;
            for (int pass = 0; pass < 2; pass++)
            {
                float o = pass == 0 ? 1.5f : 0f;
                GUI.color = pass == 0 ? new Color(0f, 0f, 0f, 0.6f) : breath.Held ? cfg.heldColor : slipping ? new Color(1f, 0.45f, 0.35f) : new Color(1f, 1f, 1f, 0.45f + 0.5f * breath.Air);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = cx + side * gap - thick * 0.5f, in01 = side < 0 ? x : x + thick - tick;
                    GUI.DrawTexture(new Rect(x - o, cy - tall * 0.5f - o, thick + o * 2f, tall + o * 2f), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(in01 - o, cy - tall * 0.5f - o, tick + o * 2f, thick + o * 2f), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(in01 - o, cy + tall * 0.5f - thick - o, tick + o * 2f, thick + o * 2f), Texture2D.whiteTexture);
                }
            }
            GUI.color = prev;
        }

        // The edges of the view darken as it narrows. Drawn over the whole screen, in pixels.
        void DrawVignette()
        {
            float k = run.Zoomed;
            if (k <= 0.01f) return;
            if (vignette == null)
            {
                const int n = 128;
                vignette = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2((x + 0.5f) / n - 0.5f, (y + 0.5f) / n - 0.5f).magnitude * 2f;
                    vignette.SetPixel(x, y, new Color(0.03f, 0.01f, 0.05f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, d))));
                }
                vignette.Apply();
            }
            var prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, k * run.GunInUse.breath.vignette);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), vignette);
            GUI.color = prev;
        }
        static Texture2D vignette;

        // A diagonal X around the crosshair when a shot lands; bigger, longer and red on a kill.
        void DrawHitMarker(float cx, float cy)
        {
            var feel = run.Config.feel;
            if (feel == null) return;
            float sinceKill = Time.time - run.LastKillTime, sinceHit = Time.time - run.LastHitTime;
            bool kill = sinceKill < feel.killMarkerDuration;
            if (!kill && sinceHit >= feel.hitMarkerDuration) return;
            float k = kill ? 1f - sinceKill / Mathf.Max(0.01f, feel.killMarkerDuration) : 1f - sinceHit / Mathf.Max(0.01f, feel.hitMarkerDuration);
            Color c = kill ? feel.killMarkerColor : feel.hitMarkerColor;
            float gap = kill ? 10f : 8f, len = kill ? 12f : 9f, thick = kill ? 4f : 3f;

            var prevMatrix = GUI.matrix;
            var prevColor = GUI.color;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));
            for (int pass = 0; pass < 2; pass++)
            {
                float o = pass == 0 ? 1.5f : 0f;
                GUI.color = pass == 0 ? new Color(0f, 0f, 0f, 0.6f * k) : new Color(c.r, c.g, c.b, c.a * k);
                Bar(cx - gap - len - o, cy - thick * 0.5f - o, len + o * 2f, thick + o * 2f);
                Bar(cx + gap - o, cy - thick * 0.5f - o, len + o * 2f, thick + o * 2f);
                Bar(cx - thick * 0.5f - o, cy - gap - len - o, thick + o * 2f, len + o * 2f);
                Bar(cx - thick * 0.5f - o, cy + gap - o, thick + o * 2f, len + o * 2f);
            }
            GUI.matrix = prevMatrix;
            GUI.color = prevColor;

            static void Bar(float x, float y, float w, float h) => GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        }

        // Placeholder crosshair: four ticks around a dot, dark-outlined so it reads on sand and sky.
        // Turns red with the ticks pulled in while an enemy is under it.
        void DrawCrosshair(float cx, float cy, bool onEnemy)
        {
            var prev = GUI.color;
            float gap = onEnemy ? 5f : 8f, len = 9f, thick = 3f;
            // A shotgun's ticks sit on the edge of its cone and close in as it's squeezed.
            float spread = run.Sim.Gun.Spread;
            if (spread > 0f && Camera.main is { } cam)
                gap = Mathf.Max(gap, Mathf.Tan(spread * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Screen.height * 0.5f);
            if (spread > 0f) len = 16f;
            for (int pass = 0; pass < 2; pass++)
            {
                float o = pass == 0 ? 1.5f : 0f;   // outline pass is a little bigger
                GUI.color = pass == 0 ? new Color(0f, 0f, 0f, 0.6f) : onEnemy ? new Color(1f, 0.25f, 0.2f) : Color.white;
                Bar(cx - gap - len - o, cy - thick * 0.5f - o, len + o * 2f, thick + o * 2f);
                Bar(cx + gap - o, cy - thick * 0.5f - o, len + o * 2f, thick + o * 2f);
                Bar(cx - thick * 0.5f - o, cy - gap - len - o, thick + o * 2f, len + o * 2f);
                Bar(cx - thick * 0.5f - o, cy + gap - o, thick + o * 2f, len + o * 2f);
                Bar(cx - 1.5f - o, cy - 1.5f - o, 3f + o * 2f, 3f + o * 2f);
            }
            GUI.color = prev;

            static void Bar(float x, float y, float w, float h) => GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        }

        // Blood on the screen: a few blots round the edge that slide down and thin out.
        struct Splash { public Vector2 at; public float size, born; public int shape; }
        readonly System.Collections.Generic.List<Splash> splashes = new();
        static Texture2D[] blots;

        void OnBled(float taken)
        {
            var g = run.Config.gore;
            int count = Mathf.Clamp(Mathf.CeilToInt(taken / 6f), 1, g.screenSplashes);
            for (int i = 0; i < count; i++)
            {
                // Never over the crosshair.
                float a = Random.value * Mathf.PI * 2f, r = Random.Range(0.36f, 0.52f);
                splashes.Add(new Splash { at = new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r), size = Random.Range(0.12f, 0.3f), born = Time.time, shape = Random.Range(0, 3) });
            }
        }

        void DrawSplashes()
        {
            if (splashes.Count == 0 || !GameSettings.Gore) return;
            var g = run.Config.gore;
            if (blots == null || blots[0] == null) blots = new[] { Blot(1), Blot(2), Blot(3) };
            var prev = GUI.color;
            for (int i = splashes.Count - 1; i >= 0; i--)
            {
                var s = splashes[i];
                float t = (Time.time - s.born) / g.screenSeconds;
                if (t >= 1f) { splashes.RemoveAt(i); continue; }
                float size = s.size * Screen.height, run01 = t * t;
                GUI.color = new Color(g.blood.r, g.blood.g, g.blood.b, 0.8f * (1f - run01));
                GUI.DrawTexture(new Rect(s.at.x * Screen.width - size * 0.5f, s.at.y * Screen.height - size * 0.5f + run01 * size * 0.35f, size, size * (1f + run01 * 0.5f)), blots[s.shape]);
            }
            GUI.color = prev;
        }

        // A white ragged blot, tinted when drawn.
        static Texture2D Blot(int seed)
        {
            const int n = 96;
            var rng = new System.Random(seed);
            var centres = new Vector3[14];
            centres[0] = new Vector3(0.5f, 0.5f, 0.2f);
            for (int i = 1; i < centres.Length; i++)
            {
                double a = rng.NextDouble() * System.Math.PI * 2.0, d = 0.14 + 0.28 * rng.NextDouble();
                centres[i] = new Vector3(0.5f + (float)(System.Math.Cos(a) * d), 0.5f + (float)(System.Math.Sin(a) * d), 0.02f + 0.07f * (float)rng.NextDouble());
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // Blobs that melt together where they're close.
                float field = 0f;
                foreach (var c in centres)
                    field += c.z * c.z / Mathf.Max(1e-5f, (new Vector2((x + 0.5f) / n, (y + 0.5f) / n) - (Vector2)c).sqrMagnitude);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((field - 1f) * 3f)));
            }
            tex.Apply();
            return tex;
        }

        void DrawHurtFlash()
        {
            DrawVignette();
            DrawSplashes();
            var feel = run.Config.feel;
            if (feel == null || Time.time >= hurtUntil) return;
            float k = (hurtUntil - Time.time) / feel.hurtFlashDuration;   // 1 at the hit, fading to 0
            var prev = GUI.color;
            var c = feel.hurtFlashColor;
            GUI.color = new Color(c.r, c.g, c.b, c.a * k);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}
