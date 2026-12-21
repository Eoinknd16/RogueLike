using UnityEngine;

namespace Roguelike
{
    /// <summary>How the pacing bot plays. It only exists for testing pacing; players never see it.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Bot Config", fileName = "BotConfig")]
    public class BotConfig : ScriptableObject
    {
        [Header("Runs")]
        [Tooltip("Seconds of game time per run. Runs end early if the bot dies.")]
        [Min(1)] public float runSeconds = 600f;
        [Tooltip("Simulation step, seconds. 1/30 matches a slow frame rate.")]
        [Min(0.005f)] public float step = 1f / 30f;
        [Tooltip("Runs per bot style. Each uses a different random seed.")]
        [Min(1)] public int runsPerStyle = 5;
        [Tooltip("Seed of the first run; later runs count up from it.")]
        public int firstSeed = 1;

        [Header("Kiting")]
        [Tooltip("Enemies closer than this push the bot away, metres.")]
        [Min(0)] public float dangerRadius = 9f;
        [Tooltip("Arena edge zone where the bot steers back toward the middle, metres.")]
        [Min(0)] public float wallMargin = 10f;
        [Tooltip("How hard the walls push compared with enemies.")]
        [Min(0)] public float wallWeight = 3f;
        [Tooltip("Sideways share of the escape direction, so the bot circles instead of backing into a corner.")]
        [Range(0, 1)] public float circleBias = 0.35f;
        [Tooltip("Dash when an enemy gets this close, metres.")]
        [Min(0)] public float dashTriggerDistance = 1.8f;
        [Tooltip("Seconds of reaction delay between re-planning the escape direction.")]
        [Min(0)] public float reactionTime = 0.15f;

        [Header("Casual (a less careful player)")]
        [Tooltip("Casual only notices enemies this close, metres.")]
        [Min(0)] public float casualDangerRadius = 4f;
        [Min(0)] public float casualReactionTime = 0.45f;
        [Min(0)] public float casualDashTriggerDistance = 0.9f;
        [Tooltip("Casual wanders the arena between threats instead of standing still. m/s as a share of run speed.")]
        [Range(0, 1)] public float casualWander = 0.5f;
    }
}
