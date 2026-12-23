using UnityEngine;

namespace Roguelike
{
    /// <summary>Playing the campaign with friends: how many, how often they hear from each other, and how a friend is shown.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Coop")]
    public class CoopConfig : ScriptableObject
    {
        [Header("The game")]
        [Tooltip("Players in one world, the host included.")]
        [Range(2, 8)] public int mostPlayers = 4;
        [Tooltip("The network port the host listens on, for joining by address.")]
        [Range(1024, 65535)] public int port = 7777;
        [Tooltip("Opening a game asks the router to let friends in, and closing it takes that back. If the game never gets to, the router forgets after this many hours.")]
        [Range(1, 48)] public int routerHours = 12;
        [Tooltip("Seconds to keep trying to get in, and seconds of silence before somebody's taken to have gone.")]
        [Min(1)] public float knockSeconds = 8f, silentSeconds = 10f;

        [Header("How often")]
        [Tooltip("Times a second everybody says where they are.")]
        [Range(5, 60)] public int posesPerSecond = 20;
        [Tooltip("Friends are shown this many seconds late, so there's always somewhere to move them to. Raise it if they stutter.")]
        [Range(0.02f, 0.5f)] public float lateBy = 0.11f;
        [Tooltip("With nothing new heard, they carry on the way they were going for this long.")]
        [Range(0f, 0.5f)] public float guessFor = 0.2f;
        [Tooltip("Further than this between two messages is a jump (a door, a table), not a very fast run. Metres.")]
        [Min(1)] public float jumpMetres = 9f;
        [Tooltip("Seconds between checks for whether you look any different to them.")]
        [Min(0.1f)] public float lookSeconds = 0.4f;
        [Tooltip("Seconds between the host telling everybody the time and the weather.")]
        [Min(0.5f)] public float skySeconds = 4f;

        [Header("Creatures (the host's)")]
        [Tooltip("Times a second everybody's told where the creatures near them are, and what they've done to them is passed on.")]
        [Range(4, 30)] public int herdsPerSecond = 12, claimsPerSecond = 25;
        [Tooltip("Told about creatures this close, every time within the second and one time in so many past it. Metres.")]
        [Min(10)] public float herdWithin = 115f, herdNear = 45f;
        [Min(1)] public int herdFarEvery = 3;
        [Tooltip("A creature on a friend's tongue is let go if they stop saying they have it for this long.")]
        [Min(0.1f)] public float heldSeconds = 0.4f;
        [Tooltip("The most damage a friend can say they did in one go.")]
        [Min(1)] public float mostDamage = 3000f;

        [Header("Fights you're in together")]
        [Tooltip("Times a second everybody near one is told how it's going, besides whenever anything's decided. Seconds between, when nothing's happening.")]
        [Range(1, 30)] public int fightsPerSecond = 5;
        [Min(0.2f)] public float quietSeconds = 3f;
        [Tooltip("How near. Metres.")]
        [Min(20)] public float fightWithin = 130f;
        [Tooltip("How much more health a boss has for each friend who's in the world when it wakes. 0.5: half as much again.")]
        [Range(0, 2)] public float bossPerFriend = 0.6f;
        [Tooltip("How often a boss goes for somebody who isn't the nearest.")]
        [Range(0, 1)] public float bossStrays = 0.3f;

        [Header("Getting each other up")]
        [Tooltip("Seconds there is to get to somebody who's gone down. Each time they go down again soon after it's this much less, but never less than the last.")]
        [Min(1)] public float downSeconds = 30f;
        [Min(0)] public float downShorter = 8f;
        [Min(1)] public float downLeast = 10f;
        [Tooltip("On their feet for this long, that's forgotten. Seconds.")]
        [Min(0)] public float downForgets = 90f;
        [Tooltip("Seconds of holding interact it takes, from this close, metres. Two of you are half as quick again.")]
        [Min(0.1f)] public float helpSeconds = 3f;
        [Min(0.5f)] public float helpReach = 2.6f;
        [Tooltip("Share of their health they get up with, and seconds nothing hurts them.")]
        [Range(0.05f, 1)] public float helpedHealth = 0.4f;
        [Min(0)] public float helpedSafe = 2f;
        [Tooltip("Seconds of holding interact to give up on being helped.")]
        [Min(0.1f)] public float giveUpSeconds = 1.2f;

        [Header("Friends")]
        [Tooltip("One each, in the order people join. Their name, their marker and their arrow on the map.")]
        public Color[] colours = { new(1f, 0.72f, 0.3f), new(0.35f, 0.9f, 0.95f), new(1f, 0.45f, 0.7f), new(0.65f, 0.95f, 0.4f) };
        [Tooltip("Their name shows from this close, and past it only a marker. Metres.")]
        [Min(1)] public float nameWithin = 70f;
        [Tooltip("Metres from the host that somebody joining turns up.")]
        [Min(0.5f)] public float arriveBeside = 2.2f;
        [Tooltip("How loud their shots are, and how far off they sound half that. Metres.")]
        [Range(0, 1)] public float shotVolume = 0.7f;
        [Min(1)] public float halfHeardAt = 14f;

        [Header("The robot friend (testing alone)")]
        [Tooltip("Seconds it follows behind you, and how far to one side, metres.")]
        [Min(0.2f)] public float robotBehind = 1.1f;
        public float robotBeside = 1.8f;
        [Tooltip("It shoots at creatures this close. Metres.")]
        [Min(0)] public float robotShoots = 22f;
        [Tooltip("The pretend connection: seconds each way, how much more it can be, and the share of messages lost.")]
        [Range(0, 0.5f)] public float robotLag = 0.05f, robotUneven = 0.02f;
        [Range(0, 0.5f)] public float robotLoss = 0.02f;
        [Tooltip("Share of its gun's damage it does, and share of its health it gets back a second.")]
        [Range(0, 1)] public float robotHurts = 0.5f, robotHeals = 0.06f;

        public Color Colour(int slot) => colours == null || colours.Length == 0 ? Color.white : colours[Mathf.Abs(slot) % colours.Length];
    }
}
