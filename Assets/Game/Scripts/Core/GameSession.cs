using Roguelike.Campaign;

namespace Roguelike
{
    public enum GameMode { Survival, Campaign }

    /// <summary>Which mode is being played, and the campaign save in use. Survives world rebuilds.</summary>
    public static class GameSession
    {
        public static GameMode Mode { get; set; } = GameMode.Survival;
        /// <summary>The loaded campaign, once the campaign has been entered this session.</summary>
        public static CampaignSession Campaign { get; set; }

        // Statics survive play mode in the editor when domain reload is off.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Mode = GameMode.Survival;
            Campaign = null;
        }
    }
}
