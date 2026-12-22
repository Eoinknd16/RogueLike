using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// F1 debug overlay: FPS, enemy count, eaten counts, mutation levels.
    /// The debug keys work whether or not the overlay is showing.
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        const float ReferenceHeight = 1080f;
        const float PanelWidth = 430f;
        // Debug-only burst size from the stage 1 spec.
        const int BurstSize = 100;

        GameInput input;
        RunController run;
        GUIStyle label, autopilotLabel;
        bool visible;
        float smoothedDelta;
        // Static so the autopilot stays on across restarts (R), for watching run after run.
        static BotStyle? autopilot;

        public void Init(GameInput gameInput, RunController runController)
        {
            input = gameInput;
            run = runController;
            ApplyAutopilot();
        }

        /// <summary>F11 cycles: off, Kite, Casual, Explore, off.</summary>
        void CycleAutopilot()
        {
            if (run.Config.bot == null)
            {
                Debug.LogWarning("Autopilot needs a Bot Config on the GameConfig.");
                return;
            }
            autopilot = autopilot switch
            {
                null => BotStyle.Kite,
                BotStyle.Kite => BotStyle.Casual,
                BotStyle.Casual => BotStyle.Explore,
                _ => null,
            };
            ApplyAutopilot();
        }

        void ApplyAutopilot()
        {
            var cfg = run.Config;
            run.Player.Autopilot = autopilot is BotStyle style && cfg.bot != null
                ? new BotPlayer(style, cfg.bot, cfg.player, run.Horde, cfg.arena.size * 0.5f, System.Environment.TickCount) { Territory = run.Sim.Territory, Morsels = run.Sim.Morsels }
                : null;
            // The bot can't aim, so while it drives the gun aims and fires itself.
            bool auto = run.Player.Autopilot != null;
            run.Sim.Gun.AutoAim = auto || cfg.gun.startAutoAim;
            run.Sim.Gun.AutoFire = auto || cfg.gun.startAutoFire;
        }

        void Update()
        {
            if (run == null) return;
            smoothedDelta = Mathf.Lerp(smoothedDelta <= 0f ? Time.unscaledDeltaTime : smoothedDelta, Time.unscaledDeltaTime, 0.05f);

            if (input.DebugTogglePressed) visible = !visible;
            if (input.DebugSpawnPressed) run.SpawnBurst(BurstSize);
            if (input.DebugTonguePressed) GrantLevel(run.Config.tongue);
            if (input.DebugBombSacsPressed) GrantLevel(run.Config.bombSacs);
            if (input.DebugCrabPlatesPressed) GrantLevel(run.Config.crabPlates);
            if (input.DebugInvinciblePressed) run.PlayerHealth.Invincible = !run.PlayerHealth.Invincible;
            if (input.DebugPufferPressed) GrantLevel(run.Config.pufferSpikes);
            if (input.DebugShockPressed) GrantLevel(run.Config.shockTentacle);
            if (input.DebugSporesPressed) GrantLevel(run.Config.sporeCap);
            if (input.DebugVenomPressed) GrantLevel(run.Config.venomSacs);
            if (input.DebugShellPressed) GrantLevel(run.Config.snailShell);
            if (input.DebugWingsPressed) GrantLevel(run.Config.razorWings);
            if (input.DebugThornsPressed) GrantLevel(run.Config.cactusThorns);
            if (input.DebugJawsPressed) GrantLevel(run.Config.sandwormJaws);
            if (input.DebugPlatesPressed) GrantLevel(run.Config.stonePlates);
            if (input.DebugLapsPressed && GameSession.Mode == GameMode.Campaign && !GameSession.InPractice && laps == null) laps = RouteLapper.Begin(run);
            if (input.DebugHungerPressed && run.Sim.Hunger != null) run.Sim.Hunger.ForceStage((run.Sim.Hunger.StageIndex + 1) % run.Sim.Hunger.Config.stages.Count);
            if (input.DebugAutopilotPressed) CycleAutopilot();
        }

        RouteLapper laps;

        void GrantLevel(MutationConfig mutation)
        {
            if (mutation == null) return;
            int m = run.Mutations.IndexOf(mutation);
            if (m < 0) return;
            int next = run.Mutations.Level(m) + 1;
            // Past max level, wrap back to 0 so every level can be tested.
            run.Mutations.SetLevel(m, next > mutation.MaxLevel ? 0 : next);
        }

        void OnGUI()
        {
            if (run == null || GameMenu.HideHud) return;
            float s = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));

            // Always shown, so nobody mistakes the bot's play for their own.
            if (autopilot is BotStyle style)
            {
                autopilotLabel ??= new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, richText = true };
                GUI.Label(new Rect(0, 14, Screen.width / s, 40), $"<color=#ffd84a>AUTOPILOT: {style}</color>  (F11)", autopilotLabel);
            }

            if (!visible) return;
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 20, richText = true };
            float x = Screen.width / s - PanelWidth - 20f;
            float y = 20f;

            int lines = 15 + run.Eating.FamilyCount + run.Mutations.Count + (run.TongueBombComboActive ? 1 : 0);
            GUI.Box(new Rect(x - 10, 10, PanelWidth + 20, lines * 26 + 40), GUIContent.none);

            float fps = smoothedDelta > 0f ? 1f / smoothedDelta : 0f;
            Line($"<b>DEBUG</b>  (F1 to hide)");
            Line($"FPS {fps:0}   ({smoothedDelta * 1000f:0.0} ms)");
            Line($"Enemies {run.Horde.Count} / {run.Horde.Capacity}");
            if (run.Sim.Territory != null)
            {
                int awake = 0;
                for (int k = 0; k < run.Horde.Count; k++) if (run.Horde.Awake[run.Horde.Live[k]]) awake++;
                Line($"Awake {awake}, dens {run.Sim.Territory.Dens.Count}");
            }
            Line($"Bullets {run.Bullets.Count}   Spawn ramp {run.Spawner.Ramp * 100f:0}%");
            Line($"Invincible {(run.PlayerHealth.Invincible ? "ON" : "off")}");
            var campaign = GameSession.Mode == GameMode.Campaign ? GameSession.Campaign : null;
            if (campaign != null)
            {
                int research = 0;
                foreach (var r in campaign.Character.research) research += r.points;
                Line($"Campaign  research {research} over {campaign.Character.research.Count} species, played {campaign.Character.playSeconds / 60.0:0.0} min");
            }
            else Line("Survival");
            if (laps != null) Line(laps.Done ? laps.Report().Split('\n')[0] : $"Route laps running: leg {laps.LegsDone + 1} of {laps.LegsWanted}, {laps.Snags.Count} snags, {laps.CameraJumps.Count} camera jumps");
            else if (GameSession.Mode == GameMode.Campaign) Line("L: run 10 route laps (Trailhead to Sun Gate)");

            y += 8;
            Line("<b>Eaten</b>");
            for (int f = 0; f < run.Eating.FamilyCount; f++)
                Line($"  {run.Config.families[f].displayName}: {run.Eating.Count(f)}");

            y += 8;
            Line("<b>Mutations</b>");
            for (int m = 0; m < run.Mutations.Count; m++)
            {
                var c = run.Mutations.Config(m);
                Line($"  {c.displayName}: Lv {run.Mutations.Level(m)} / {c.MaxLevel}");
            }
            if (run.TongueBombComboActive) Line($"  Combo: {run.Config.tongueBombCombo.displayName}");

            y += 8;
            Line("<b>Keys</b>");
            Line($"  F2 spawn {BurstSize}   F6 invincible");
            Line("  F3 tongue   F4 bomb sacs   F5 crab plates");
            Line("  F7 puffer   F8 shock   F9 spores   F10 venom");
            Line("  1 shell   2 wings   3 thorns   4 jaws   5 plates");
            Line("  F11 autopilot (off / Kite / Casual / Explore)   F12 next hunger stage");

            void Line(string text)
            {
                GUI.Label(new Rect(x, y, PanelWidth, 28), text, label);
                y += 26;
            }
        }
    }
}

