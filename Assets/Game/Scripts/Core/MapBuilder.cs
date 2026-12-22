using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace Roguelike
{
    /// <summary>A built map: its scene objects, where the player starts, and the ground enemies walk on.</summary>
    public sealed class MapInstance
    {
        public MapConfig Config;
        public GameObject Root;
        public Vector3 Spawn;
        public float SpawnYaw;
        /// <summary>The face marker (what the spawn looks toward), if the map has one.</summary>
        public Vector3 Face;
        public bool HasFace;
        /// <summary>Every empty in the map's models, for placing things: name, position and yaw.</summary>
        public readonly List<(string name, Vector3 position, float yaw)> Markers = new();
        public bool TryMarker(string markerName, out Vector3 position)
        {
            position = default;
            if (string.IsNullOrEmpty(markerName)) return false;
            foreach (var m in Markers) if (m.name == markerName) { position = m.position; return true; }
            return false;
        }
        public GroundMap Ground;
        /// <summary>Height of the lowest solid thing in the map.</summary>
        public float Bottom;
        /// <summary>Seconds spent building, split into spawning and ground sampling, for the debug overlay and tuning.</summary>
        public float SpawnSeconds, GroundSeconds;
    }

    /// <summary>
    /// Spawns a MapConfig's models, gives the solid parts mesh colliders, hides the collision-only
    /// proxies, swaps materials to the toon look and samples the ground grid enemies walk on.
    /// Building is slow on a big map (cooking colliders, a few hundred thousand rays), so the
    /// result is meant to be kept and reused across restarts.
    /// </summary>
    public static class MapBuilder
    {
        public static MapInstance Build(MapConfig cfg, MaterialFactory mats)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var map = new MapInstance { Config = cfg, Root = new GameObject("Map: " + cfg.name) };

            Transform marker = null, face = null;
            foreach (var model in cfg.models)
            {
                if (model == null) continue;
                var go = UnityEngine.Object.Instantiate(model, map.Root.transform, false);
                go.name = model.name;
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.isStatic = true;
                    if (marker == null && t.name == cfg.spawnMarker) marker = t;
                    if (face == null && !string.IsNullOrEmpty(cfg.faceMarker) && t.name == cfg.faceMarker) face = t;
                    var filter = t.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null)
                    {
                        map.Markers.Add((t.name, t.position, t.eulerAngles.y));
                        continue;
                    }

                    string name = t.name;
                    if (HasPrefix(name, cfg.colliderPrefixes))
                        t.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                    var renderer = t.GetComponent<MeshRenderer>();
                    if (renderer == null) continue;
                    if (HasPrefix(name, cfg.hiddenPrefixes)) { renderer.enabled = false; continue; }
                    mats.Convert(t.gameObject, scenery: true, nearFade: HasPrefix(name, cfg.nearFadePrefixes));
                }
            }

            if (marker != null)
            {
                map.Spawn = marker.position;
                map.SpawnYaw = marker.eulerAngles.y;
                if (face != null)
                {
                    map.Face = face.position;
                    map.HasFace = true;
                    Vector3 to = face.position - marker.position;
                    if (new Vector2(to.x, to.z).sqrMagnitude > 1e-4f) map.SpawnYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                }
            }
            else Debug.LogWarning($"Map {cfg.name} has no marker named '{cfg.spawnMarker}'. Starting at the origin.");
            map.SpawnSeconds = (float)clock.Elapsed.TotalSeconds;

            clock.Restart();
            Physics.SyncTransforms();
            map.Ground = SampleGround(cfg, map.Root, map.Spawn, Rooms(map), out map.Bottom);
            map.GroundSeconds = (float)clock.Elapsed.TotalSeconds;

            // Stand the player on the ground under the marker, not floating at the marker's height.
            if (Physics.Raycast(map.Spawn + Vector3.up * 3f, Vector3.down, out var hit, 50f, ~0, QueryTriggerInteraction.Ignore))
                map.Spawn = hit.point;
            return map;
        }

        static List<Vector3> Rooms(MapInstance map)
        {
            var found = new List<Vector3>();
            foreach (var name in map.Config.roomMarkers)
                if (map.TryMarker(name, out var at)) found.Add(at);
            return found;
        }

        static bool HasPrefix(string name, List<string> prefixes)
        {
            foreach (var p in prefixes)
                if (!string.IsNullOrEmpty(p) && name.StartsWith(p, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// Casts a ray down through every grid cell and keeps the lowest surface that is flat enough
        /// and has room to stand, so ground under arches and bridges counts and the tops of props don't.
        /// </summary>
        static GroundMap SampleGround(MapConfig cfg, GameObject root, Vector3 seed, List<Vector3> rooms, out float bottom)
        {
            var bounds = new Bounds();
            bool first = true;
            foreach (var c in root.GetComponentsInChildren<Collider>())
            {
                if (first) { bounds = c.bounds; first = false; }
                else bounds.Encapsulate(c.bounds);
            }

            bottom = bounds.min.y;
            float cell = cfg.cellSize;
            int width = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / cell));
            int depth = Mathf.Max(1, Mathf.CeilToInt(bounds.size.z / cell));
            float ox = bounds.min.x, oz = bounds.min.z;
            int n = width * depth;
            float top = bounds.max.y + 1f;
            float reach = top - bounds.min.y + 2f;

            // In strips of rows, so a map a couple of kilometres across doesn't need gigabytes for its hits.
            int MaxHits = cfg.floorsUnderRoofs ? 16 : 6;
            const int SampleBatch = 65536;   // rays per strip; memory only, not tuning
            int strip = Mathf.Min(depth, Mathf.Max(1, SampleBatch / width));
            var commands = new NativeArray<RaycastCommand>(width * strip, Allocator.TempJob);
            var results = new NativeArray<RaycastHit>(width * strip * MaxHits, Allocator.TempJob);
            var heights = new float[n];
            var walkable = new bool[n];
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;   // for InsideSolid
            try
            {
                // Every face or one per collider: a room can be a single model, with its floor under its own arches.
                var query = new QueryParameters(~0, cfg.floorsUnderRoofs, QueryTriggerInteraction.Ignore, false);
                float minNormalY = Mathf.Cos(cfg.maxSlope * Mathf.Deg2Rad);
                float r = cfg.clearanceRadius;
                // Lift the capsule just enough that it clears the ground itself on the steepest allowed slope.
                float lift = r / Mathf.Max(minNormalY, 0.05f) - r + 0.05f;
                float capBottom = r + lift;
                float capTop = Mathf.Max(cfg.clearanceHeight - r, capBottom);
                for (int z0 = 0; z0 < depth; z0 += strip)
                {
                    int rows = Mathf.Min(strip, depth - z0), firstCell = z0 * width, count = rows * width;
                    for (int z = 0; z < rows; z++)
                    for (int x = 0; x < width; x++)
                        commands[z * width + x] = new RaycastCommand(
                            new Vector3(ox + (x + 0.5f) * cell, top, oz + (z0 + z + 0.5f) * cell), Vector3.down, query, reach);
                    RaycastCommand.ScheduleBatch(commands.GetSubArray(0, count), results.GetSubArray(0, count * MaxHits), 256, MaxHits).Complete();
                    for (int i = firstCell; i < firstCell + count; i++)
                    {
                        float highest = float.NegativeInfinity, best = float.PositiveInfinity;
                        for (int h = 0; h < MaxHits; h++)
                        {
                            var hit = results[(i - firstCell) * MaxHits + h];
                            if (hit.collider == null) break;
                            float y = hit.point.y;
                            highest = Mathf.Max(highest, y);
                            if (y >= best || hit.normal.y < minNormalY) continue;
                            Vector3 p = hit.point;
                            if (Physics.CheckCapsule(p + Vector3.up * capBottom, p + Vector3.up * capTop, r, ~0, QueryTriggerInteraction.Ignore))
                                continue;
                            if (InsideSolid(p, reach)) continue;
                            best = y;
                        }
                        walkable[i] = !float.IsPositiveInfinity(best);
                        heights[i] = walkable[i] ? best : float.IsNegativeInfinity(highest) ? bounds.min.y : highest;
                    }
                }
            }
            finally
            {
                Physics.queriesHitBackfaces = backfaces;
                commands.Dispose();
                results.Dispose();
            }

            return new GroundMap(ox, oz, cell, width, depth, heights, walkable, cfg.maxStep, seed, rooms);
        }

        /// <summary>
        /// True if <paramref name="p"/> is inside a rock or prop. A capsule wholly inside a mesh collider
        /// touches none of its faces, so the overlap test misses it; looking straight up does not: from
        /// inside, the first face above is seen from behind (it faces up, away from us).
        /// Needs Physics.queriesHitBackfaces on.
        /// </summary>
        static bool InsideSolid(Vector3 p, float reach) =>
            Physics.Raycast(p + Vector3.up * 0.05f, Vector3.up, out var above, reach, ~0, QueryTriggerInteraction.Ignore)
            && above.normal.y > 0f;
    }
}
