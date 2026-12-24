using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    public enum GameMode { Survival, Campaign, Party }

    /// <summary>The party game being played, and who this player is in it.</summary>
    public sealed class PartyState
    {
        public PartyGame game;
        public bool hosting;
        /// <summary>There's somebody to wait for.</summary>
        public bool friends;
        public string hero = "", name = "";
        /// <summary>What they have on now, and whether they've a gun that works. The arena sets these as it goes.</summary>
        public BuildRecord build = new();
        public bool armed;
    }

    /// <summary>A build being tried in the practice range, and where to put the player back afterwards.</summary>
    public sealed class PracticeState
    {
        public BuildRecord draft;
        /// <summary>The fitted build's revision when the draft was started.</summary>
        public int revision;
        public Vector3 position;
        public float yaw;
        public float health;
    }

    /// <summary>Which mode is being played, and the campaign save in use. Survives world rebuilds.</summary>
    public static class GameSession
    {
        public static GameMode Mode { get; set; } = GameMode.Survival;
        /// <summary>The loaded campaign, once the campaign has been entered this session.</summary>
        public static CampaignSession Campaign { get; set; }
        /// <summary>The campaign in use is a test character's, in a folder of its own. The real save isn't open.</summary>
        public static bool Testing { get; set; }
        /// <summary>Set while in the practice range.</summary>
        public static PracticeState Practice { get; set; }
        /// <summary>Set for one world build after the range: where the player was.</summary>
        public static PracticeState Resume { get; set; }
        public static bool InPractice => Mode == GameMode.Campaign && Practice != null;
        /// <summary>Set while in a party game.</summary>
        public static PartyState Party { get; set; }
        /// <summary>Set for one world build on joining a friend: where they are.</summary>
        public static (Vector3 at, float yaw)? Arrive { get; set; }

        /// <param name="resume">Put the player back at the table. Off: a clean start (back to the main menu).</param>
        public static void EndPractice(bool resume)
        {
            Resume = resume ? Practice : null;
            Practice = null;
        }

        // Statics survive play mode in the editor when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Mode = GameMode.Survival;
            Campaign = null;
            Testing = false;
            Practice = null;
            Resume = null;
            Arrive = null;
            Party = null;
        }
    }
}
