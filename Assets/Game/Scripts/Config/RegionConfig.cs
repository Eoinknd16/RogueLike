using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What it takes to get about somewhere.</summary>
    public enum TravelRule
    {
        None,
        [Tooltip("The ground dries them out. Shade, water and anything Pip eats make up for it.")] Dry,
        [Tooltip("Things see less and hear more, and there are flowers that listen for shots.")] Hush,
    }

    /// <summary>Somewhere creatures live, put there by hand.</summary>
    [Serializable]
    public struct DenPlace
    {
        public EnemyFamilyConfig family;
        [Tooltip("In the map's metres (x and z). Height comes from the ground.")]
        public Vector2 at;
        [Min(1)] public float radius;
        [Min(1)] public int residents;
    }

    /// <summary>One of the things that makes a region easier to cross, once it's been seen to: a sail to put up, or a flower to pick.</summary>
    [Serializable]
    public struct HelpPlace
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        public Vector2 at;
        public float yaw;
    }

    /// <summary>One thing to do in a region's story, in order. The boss is last.</summary>
    [Serializable]
    public class StoryStep
    {
        [Tooltip("The road event it is (its ID in Roads), or the boss's.")]
        public string id;
        public string title, line;
        [Tooltip("Over the marker to it.")]
        public string label;
    }

    /// <summary>A part of the map with creatures, a story and a way of getting about that's its own.</summary>
    [Serializable]
    public class RegionDef
    {
        [Tooltip("Stable save ID. Never change it once saves exist.")]
        public string id;
        public string displayName;
        [Tooltip("Said each time they come in. {0} is the levels it's meant for.")]
        public string line;
        [Tooltip("The levels it's meant for.")]
        public Vector2Int levels;
        [Tooltip("Its corners, in order, in the map's metres (x and z).")]
        public List<Vector2> edge = new();
        public TravelRule rule;
        public Color color = Color.white;
        [Tooltip("Where its name goes on the map.")]
        public Vector2 nameAt;
        public List<DenPlace> dens = new();
        [Tooltip("Sails, in a dry one. Flowers that listen, in a hushed one.")]
        public List<HelpPlace> helps = new();
        [Tooltip("Water, and anywhere else that's always cool: x, z and how wide, metres.")]
        public List<Vector3> pools = new();
        [Tooltip("What the list beside the map calls them all. {0} is how many are done, {1} how many there are.")]
        public string helpsTitle, helpsLine, helpsDone;
        [Tooltip("What to do there, in order. The boss is last.")]
        public List<StoryStep> story = new();

        /// <summary>Whether somewhere's inside it.</summary>
        public bool Holds(Vector3 p)
        {
            bool inside = false;
            for (int i = 0, j = edge.Count - 1; i < edge.Count; j = i++)
            {
                Vector2 a = edge[i], b = edge[j];
                if (a.y > p.z != b.y > p.z && p.x < (b.x - a.x) * (p.z - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }
    }

    /// <summary>The land outside the Basin: what's in each region, and every number in the ways of crossing them.</summary>
    [CreateAssetMenu(menuName = "Roguelike/Regions")]
    public class RegionConfig : ScriptableObject
    {
        public List<RegionDef> regions = new();
        [Tooltip("Seconds outside before coming back in is worth saying again.")]
        [Min(0)] public float saysAgainAfter = 90f;

        [Header("Drying out")]
        [Tooltip("Seconds from fresh to parched out in the open, at noon and at night, and seconds to get over it in the shade.")]
        [Min(1)] public float driesByDay = 34f;
        [Min(1)] public float driesByNight = 52f;
        [Min(0.1f)] public float freshens = 3.5f;
        [Tooltip("Share of it that comes off with each thing Pip eats, and with a swig from the flask.")]
        [Range(0, 1)] public float mealFreshens = 0.3f, swigFreshens = 0.6f;
        [Tooltip("From here on they get their breath back slower: this share of how fast they would.")]
        [Range(0, 1)] public float thirstyFrom = 0.6f, thirstyBreath = 0.4f;
        [Tooltip("Parched, it hurts this much, this often. Seconds.")]
        [Min(0)] public float parchedHurts = 6f, parchedEvery = 1.2f;
        [Tooltip("How near a surgery table there's shade, metres.")]
        [Min(0)] public float tableShade = 14f;
        public string dryLabel = "Drying out", parchedLabel = "Get in the shade!";

        [Header("Sails")]
        public PrefabModel sailPosts;
        public PrefabModel sailCloth;
        [Tooltip("How wide its shade is and how high the cloth goes, metres, and how long it takes to go up, seconds.")]
        [Min(0.5f)] public float sailShade = 6.5f;
        [Min(0.5f)] public float sailHigh = 4f, sailSeconds = 1.3f, sailReach = 3.2f;
        [Min(0)] public int sailXp = 10;
        public string sailPrompt = "Put the sail up", sailTitle, sailLine;
        public SoundSet sailUp = new();

        [Header("Hush")]
        [Tooltip("How far things see there, and how far a shot carries, as shares of the usual.")]
        [Range(0, 1)] public float hushSight = 0.55f;
        [Min(0)] public float hushNoise = 1.9f;
        [Tooltip("A flower hears shots from this far, metres, and screams when it's heard this many. It forgets one in so many seconds.")]
        [Min(0)] public float flowerHears = 24f;
        [Min(1)] public int flowerMinds = 7;
        [Min(0.1f)] public float flowerForgets = 1.4f;
        [Tooltip("Everything this near it comes running, metres. Then it's got nothing left for so many seconds.")]
        [Min(0)] public float flowerCalls = 46f, flowerRests = 16f;
        [Tooltip("A shot this near it sets it off at once, metres.")]
        [Min(0)] public float flowerTouch = 1.2f;
        public PrefabModel flowerStalk, flowerHorn, flowerStump;
        [Tooltip("How high the horn is, metres.")]
        [Min(0)] public float flowerHigh = 1.5f;
        [Min(0.5f)] public float flowerReach = 2.2f;
        [Min(0)] public int flowerXp = 10;
        public string flowerPrompt = "Pick it before it hears you", flowerTitle, flowerLine, screamTitle, screamLine;
        public Color flowerCalm = new(0.55f, 1f, 0.75f), flowerAngry = new(1f, 0.35f, 0.4f);
        public SoundSet flowerTurns = new(), flowerScreams = new(), flowerPicked = new();
        public string hushLabel = "They're listening";

        public RegionDef Find(string id) => regions.Find(r => r.id == id);

        /// <summary>The region somewhere's in. Null: none of them.</summary>
        public RegionDef At(Vector3 p)
        {
            foreach (var r in regions) if (r.Holds(p)) return r;
            return null;
        }
    }
}
