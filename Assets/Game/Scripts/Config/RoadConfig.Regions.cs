using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>A way through the map, corner by corner (x and z, metres).</summary>
    [Serializable]
    public class RoadRoute
    {
        public List<Vector2> points = new();

        /// <summary>How long it is, metres.</summary>
        public float Length
        {
            get
            {
                float all = 0f;
                for (int i = 0; i + 1 < points.Count; i++) all += (points[i + 1] - points[i]).magnitude;
                return all;
            }
        }

        /// <summary>Somewhere this far along it, and which way it's going there.</summary>
        public Vector2 At(float far, out Vector2 way)
        {
            way = Vector2.up;
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vector2 step = points[i + 1] - points[i];
                float length = step.magnitude;
                if (length < 1e-4f) continue;
                way = step / length;
                if (far <= length || i + 2 == points.Count) return points[i] + way * Mathf.Clamp(far, 0f, length);
                far -= length;
            }
            return points.Count > 0 ? points[0] : default;
        }
    }

    /// <summary>One of several things that make up a sight.</summary>
    [Serializable]
    public class RoadSpot
    {
        public Vector2 at;
        public float yaw;
        [Tooltip("The mirrors: 0 is the lamp, 1 a mirror, 2 what has to be lit, 3 nothing, only somewhere the light can go.")]
        public int kind;
        [Tooltip("The mirrors: which of the others its light can be sent to, in the order it turns through them.")]
        public List<int> links = new();
    }

    // What there is on the roads outside the Basin.
    public partial class RoadConfig
    {
        [Header("The three caravans (Salt Flats)")]
        [Tooltip("What pulls it, how big, and what it's carrying.")]
        public EnemyFamilyConfig caravanBeast;
        [Min(0.1f)] public float caravanScale = 1.5f;
        public PrefabModel caravanLoad;
        [Tooltip("Metres a second, and how near to stop it.")]
        [Min(0)] public float caravanPace = 2.1f;
        [Min(0.5f)] public float caravanHail = 4.4f;
        [Tooltip("What's waiting round one that isn't there, and how many.")]
        public EnemyFamilyConfig caravanAmbush;
        [Range(0, 12)] public int caravanAmbushers = 5;
        public string caravanPrompt = "Stop the caravan", caravanFakeTitle, caravanFakeLine;
        public PrefabModel caravanTrack;
        public SoundSet caravanCreaks = new(), caravanPops = new();

        [Header("The lamp and the mirrors (Salt Flats)")]
        public PrefabModel beamTower;
        public PrefabModel beamMirror, beamGlass, beamStop;
        [Tooltip("How high the light runs, and how wide it is, metres.")]
        [Min(0.1f)] public float beamHigh = 1.5f, beamWide = 0.35f;
        [Tooltip("What it does to creatures each second, and to them each time (and how often, seconds).")]
        [Min(0)] public float beamBurns = 30f, beamHurts = 9f, beamEvery = 0.45f;
        [Tooltip("Seconds the light has to stay on what it's for.")]
        [Min(0)] public float beamHolds = 1.6f;
        [Min(0.5f)] public float beamReach = 2.4f;
        public Color beamColor = new(1f, 0.85f, 0.45f);
        public string beamPrompt = "Turn the mirror";
        public SoundSet beamTurns = new(), beamLights = new();

        [Header("Who's really singing (Hollowroot)")]
        public PrefabModel songFlower;
        public PrefabModel songPost;
        [Tooltip("Seconds each note takes, and between one singer and the next.")]
        [Min(0.05f)] public float songNote = 0.34f, songGap = 0.7f;
        [Min(0.5f)] public float songReach = 2.6f;
        [Tooltip("What the wrong one does to whoever put a hand in it, how near, and what comes.")]
        [Min(0)] public float songBites = 22f, songBiteReach = 3.4f;
        public EnemyFamilyConfig songAmbush;
        [Range(0, 12)] public int songAmbushers = 5;
        public string songCall = "Whistle", songPick = "Reach in", songWrongTitle, songWrongLine;

        public SoundSet songNotes = new(), songSnaps = new();

        [Header("The pollen beetle (Hollowroot)")]
        public EnemyFamilyConfig escortBeast;
        public CreatureRig escortRig;
        [Min(0.1f)] public float escortScale = 2.1f, escortPace = 2.7f;
        [Tooltip("It won't go on with anything this near, or without somebody this near, metres.")]
        [Min(1)] public float escortFears = 12f, escortNeeds = 15f;
        [Tooltip("Shares of the way where something jumps out, what, and how many.")]
        public List<float> escortWaves = new() { 0.2f, 0.5f, 0.8f };
        public EnemyFamilyConfig escortPredator;
        [Range(0, 12)] public int escortPredators = 5;
        public string escortWaits = "Kill whatever's near it", escortAlone = "It won't go without you";
        public SoundSet escortHums = new(), escortBlooms = new();

        [Header("The three horns (Hollowroot)")]
        public PrefabModel hornStand;
        public PrefabModel hornBell, hornPlug;
        [Min(0.5f)] public float hornReach = 2.6f;
        [Min(0)] public float hornHigh = 2.4f;
        [Tooltip("What each adds to the fight while it's open, by where it is in the list.")]
        public List<string> hornNames = new() { "Thorns", "Poison", "Decoys" };
        public List<Color> hornColors = new();
        [Tooltip("{0} is what it adds.")]
        public string hornShut = "Shut the horn of {0}", hornOpen = "Open the horn of {0}", hornLast = "The last one won't shut", hornBusy = "Not in the middle of this";
        public SoundSet hornTurns = new();
    }
}
