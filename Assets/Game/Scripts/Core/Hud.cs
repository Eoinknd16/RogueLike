using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Bare-bones stage 1 HUD drawn with IMGUI: health, dash, run time, eaten counts with
    /// progress to the next mutation level, and a banner when a mutation grows.
    /// Replaced by real UI in a later stage.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        // Layout is authored at 1080p and scaled to the screen.
        const float ReferenceHeight = 1080f;
        const float BannerSeconds = 2.5f;

        PlayerHealth health;
        PlayerController player;
        RunController run;
        GUIStyle label, big, banner;
        string bannerText;
        float bannerUntil;
        float hurtUntil;

        public void Init(PlayerHealth playerHealth, PlayerController controller, RunController runController)
        {
            health = playerHealth;
            player = controller;
            run = runController;
            run.Mutations.LevelChanged += OnLevelChanged;
            health.Damaged += OnDamaged;
        }

        void OnDamaged(float taken)
        {
            if (run.Config.feel != null) hurtUntil = Time.time + run.Config.feel.hurtFlashDuration;
        }

        void OnLevelChanged(int mutation, int level)
        {
            if (level <= 0) return;
            var c = run.Mutations.Config(mutation);
            bannerText = level == 1 ? $"{c.displayName}!" : $"{c.displayName} level {level}!";
            bannerUntil = Time.time + BannerSeconds;
        }

        void OnDestroy()
        {
            if (run != null && run.Mutations != null) run.Mutations.LevelChanged -= OnLevelChanged;
            if (health != null) health.Damaged -= OnDamaged;
        }

        void OnGUI()
        {
            if (health == null) return;
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 22, richText = true };
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 48, alignment = TextAnchor.MiddleCenter };
            banner ??= new GUIStyle(GUI.skin.label) { fontSize = 56, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };

            DrawHurtFlash();

            float s = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s;

            // Dark backing panel so the text reads on any floor colour.
            int lines = 4 + run.Eating.FamilyCount + (run.TongueBombComboActive ? 1 : 0);
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(12, 12, 430, lines * 30 + 26), Texture2D.whiteTexture);
            GUI.color = prev;

            float y = 20;
            Line($"HP {Mathf.CeilToInt(health.Current)} / {Mathf.CeilToInt(health.Max)}{(health.Invincible ? "  (invincible)" : "")}");
            string dash = player.DashCooldown01 <= 0f ? "ready" : $"{Mathf.RoundToInt((1f - player.DashCooldown01) * 100f)}%";
            Line($"Dash {dash}");

            int t = Mathf.FloorToInt(run.Spawner.Elapsed);
            Line($"Time {t / 60}:{t % 60:00}");

            y += 12;
            Line("<b>Eaten</b>");
            for (int f = 0; f < run.Eating.FamilyCount; f++)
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

            if (Time.time < bannerUntil && !string.IsNullOrEmpty(bannerText))
                GUI.Label(new Rect(0, ReferenceHeight * 0.22f, w, 90), $"<color=#FFD24A>{bannerText}</color>", banner);

            if (health.IsDead)
                GUI.Label(new Rect(0, ReferenceHeight * 0.4f, w, 80), "You died. Press R or Start to restart.", big);

            if (Cursor.lockState != CursorLockMode.Locked)
                GUI.Label(new Rect(24, ReferenceHeight - 52, 900, 32), "Click the game view to capture the mouse.", label);

            void Line(string text)
            {
                GUI.Label(new Rect(24, y, 900, 32), text, label);
                y += 30;
            }
        }

        void DrawHurtFlash()
        {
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
