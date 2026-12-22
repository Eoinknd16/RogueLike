using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// A hand-built map that replaces the flat arena. The game spawns its models, gives the solid
    /// parts colliders, samples a ground grid that enemies walk on, and starts the player at a marker.
    /// </summary>
    [CreateAssetMenu(menuName = "Roguelike/Map Config", fileName = "MapConfig")]
    public class MapConfig : ScriptableObject
    {
        [Header("Models")]
        [Tooltip("Map models, spawned as they are (file units, scale 1).")]
        public List<GameObject> models = new();
        [Tooltip("Meshes whose names start with one of these get mesh colliders.")]
        public List<string> colliderPrefixes = new() { "Terrain_", "Cliffs_", "Monuments_", "Ruins_", "Paving_", "Solid_" };
        [Tooltip("Collision-only meshes: they get colliders but aren't drawn.")]
        public List<string> hiddenPrefixes = new() { "Solid_" };
        [Tooltip("Meshes that dither away when close to the camera (plants, small props), so they never block the view. " +
                 "Everything else stays solid, because the camera sweeps against it.")]
        public List<string> nearFadePrefixes = new() { "Garden_", "Wilds_" };
        [Tooltip("Empty in the map where the player starts.")]
        public string spawnMarker = "Trailhead";
        [Tooltip("Optional marker the player starts facing. Empty keeps the spawn marker's own facing.")]
        public string faceMarker = "Sun Gate";
        [Tooltip("Empties inside rooms that aren't joined to the rest of the map, so creatures can walk there too.")]
        public List<string> roomMarkers = new();
        [Tooltip("Look for ground under the roofs and arches of a single model, not just its top. Needed for rooms; slower to load.")]
        public bool floorsUnderRoofs;

        /// <summary>Something wrong with the map's own model: a piece to take out, and what to put there instead.</summary>
        [System.Serializable]
        public struct Swap
        {
            [Tooltip("Any piece of the model wholly inside this box goes: its middle and size, metres.")]
            public Vector3 at, size;
            [Tooltip("Stands there instead, turned to this yaw. Empty: nothing.")]
            public PrefabModel put;
            public float yaw;
        }
        [Tooltip("Repairs to the map's models, made as it loads.")]
        public List<Swap> swaps = new();

        [Header("Water")]
        [Tooltip("Materials (by the start of their name) that are the flat surface of water. Everyone wades in it, this deep, whatever the bottom does.")]
        public List<string> waterMaterials = new();
        [Min(0)] public float wadeDepth = 0.35f;
        [Tooltip("Sheets smaller than this are basins and fountains, and stay as they are, square metres.")]
        [Min(0)] public float smallestLake = 100f;

        [Header("Look")]
        [Tooltip("Optional. This map's own toon, sky and post-processing look, instead of GameConfig's.")]
        public VisualConfig look;

        [Header("Ground grid (where enemies can walk)")]
        [Tooltip("Grid spacing, metres. Smaller follows narrow trails better but takes longer to build.")]
        [Min(0.25f)] public float cellSize = 1.5f;
        [Tooltip("Steepest ground enemies walk on, degrees. Low-poly ground has steep little facets, so this is looser than it looks; maxStep is what stops cliffs.")]
        [Range(0, 89)] public float maxSlope = 45f;
        [Tooltip("Biggest height change between neighbouring cells enemies can step, metres. Stops them climbing walls and cliffs.")]
        [Min(0)] public float maxStep = 1f;
        [Tooltip("Free space an enemy needs above the ground: height and radius, metres.")]
        [Min(0)] public float clearanceHeight = 1.2f;
        [Min(0.05f)] public float clearanceRadius = 0.45f;
        [Tooltip("Ground sampling starts this high above the map, metres.")]
        public float sampleTop = 120f;

        [Header("Lighting overrides")]
        [Tooltip("Direction the sunlight travels. Zero keeps the arena's sun.")]
        public Vector3 sunDirection = new(1f, -0.56f, 0.48f);
        [Tooltip("Use the colours below instead of the look's sky, sun, ambient and fog colours.")]
        public bool overrideColours = true;
        public Color sunColor = new(1f, 0.88f, 0.72f);
        public Color skyTop = new(0.4f, 0.46f, 0.91f);
        public Color skyHorizon = new(0.99f, 0.62f, 0.62f);
        public Color skyBelowHorizon = new(1f, 0.64f, 0.48f);
        [Tooltip("Ambient fill from above, the sides and below.")]
        public Color ambientSky = new(0.57f, 0.65f, 0.91f);
        public Color ambientEquator = new(0.72f, 0.55f, 0.61f);
        public Color ambientGround = new(0.48f, 0.29f, 0.3f);
        public Color fogColor = new(1f, 0.71f, 0.64f);
        [Tooltip("Fog density for this map, or below zero to keep the look's.")]
        public float fogDensity = 0.0032f;
    }
}
