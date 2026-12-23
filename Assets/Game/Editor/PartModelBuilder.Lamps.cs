using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>A jar of fireflies on a bent post, and where along the roads they stand.</summary>
    static partial class PartModelBuilder
    {
        [MenuItem("Roguelike/Build Lamp Model")]
        static void BuildLamp()
        {
            string old = outFolder;
            outFolder = RoadOut;
            try
            {
                Save("Road_Lamp", FireflyLamp(), Paint("Road_wood", "A4632F"), Paint("Road_woodDark", "6E3A22"), Paint("Road_cloth", "E8DCC2"), Paint("Road_jarGlow", "FFB648"), Paint("Road_iron", "5C6277"));
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        // Somebody cut a branch, bent it over, and hung up a jar with something living in it.
        static Mesh FireflyLamp()
        {
            const int wood = 0, dark = 1, cloth = 2, glow = 3, iron = 4;
            var shape = new Shape(5);
            Pipe(shape, wood, new[] { new Vector3(0f, -0.5f, 0f), new(0.02f, 0.3f, 0.01f), new(-0.06f, 1f, 0.03f), new(-0.03f, 1.7f, -0.02f), new(0.1f, 2.25f, 0f), new(0.42f, 2.6f, 0.01f), new(0.78f, 2.62f, 0f), new(0.98f, 2.5f, 0f) },
                new[] { 0.1f, 0.085f, 0.072f, 0.064f, 0.056f, 0.046f, 0.036f, 0.022f }, 7);
            // Where a twig was, and cloth wound round where it's bent.
            Pipe(shape, dark, new[] { new Vector3(-0.05f, 1.32f, 0.02f), new(-0.2f, 1.5f, 0.06f), new(-0.24f, 1.6f, 0.05f) }, new[] { 0.034f, 0.024f, 0.012f }, 5);
            for (int i = 0; i < 3; i++)
            {
                float y = 2.02f + i * 0.055f, x = 0.02f + i * 0.02f;
                Pipe(shape, cloth, new[] { new Vector3(x, y, 0f), new Vector3(x + 0.012f, y + 0.045f, 0f) }, new[] { 0.078f, 0.076f }, 8);
            }
            // String, a lid with a rim, and the jar.
            Pipe(shape, cloth, new[] { new Vector3(0.92f, 2.53f, 0f), new(0.92f, 2.24f, 0f) }, new[] { 0.012f, 0.012f }, 5);
            Pipe(shape, iron, new[] { new Vector3(0.92f, 2.26f, 0f), new(0.92f, 2.25f, 0f), new(0.92f, 2.19f, 0f), new(0.92f, 2.175f, 0f) }, new[] { 0.02f, 0.125f, 0.13f, 0.11f }, 12);
            Pipe(shape, glow, new[] { new Vector3(0.92f, 2.18f, 0f), new(0.92f, 2.14f, 0f), new(0.92f, 2.08f, 0f), new(0.92f, 1.9f, 0f), new(0.92f, 1.82f, 0f), new(0.92f, 1.79f, 0f) },
                new[] { 0.1f, 0.11f, 0.165f, 0.175f, 0.15f, 0.06f }, 12);
            Pipe(shape, cloth, new[] { new Vector3(0.92f, 2.165f, 0f), new(0.92f, 2.135f, 0f) }, new[] { 0.122f, 0.122f }, 12);
            // Stones holding the foot.
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.7f + 0.4f, r = 0.17f + 0.03f * (i % 2), s = 0.12f + 0.03f * (i % 3);
                Blob(shape, i % 2 == 0 ? iron : dark, new Vector3(Mathf.Cos(a) * r, 0.02f, Mathf.Sin(a) * r), n => new Vector3(n.x * s, n.y * s * 0.7f, n.z * s * 0.9f), 4, 6);
            }
            return shape.Build();
        }

        [MenuItem("Roguelike/Place Road Lamps")]
        static void PlaceLamps()
        {
            var run = Object.FindAnyObjectByType<RunController>();
            var cfg = run != null && run.Config.campaign != null ? run.Config.campaign.lamps : null;
            if (cfg == null || run.Map == null) { Debug.LogError("Play the campaign first: the lamps go where the ground says."); return; }
            Debug.Log($"{Place(cfg, run.Map)} lamps placed.");
        }

        static int Place(LampConfig cfg, MapInstance map)
        {
            var ground = map.Ground;
            cfg.spots.Clear();
            var clear = new List<(Vector3 at, float far)>();
            foreach (var c in cfg.clear)
            {
                var bits = c.Split(':');
                if (bits.Length != 2 || !float.TryParse(bits[1], out float far)) continue;
                var xz = bits[0].Split(',');
                if (xz.Length == 2 && float.TryParse(xz[0], out float x) && float.TryParse(xz[1], out float z)) clear.Add((new Vector3(x, 0f, z), far));
                else if (map.TryMarker(bits[0].Trim(), out var at)) clear.Add((at, far));
            }
            foreach (var road in cfg.roads)
            {
                var ends = road.Split('>');
                if (ends.Length != 2 || !map.TryMarker(ends[0].Trim(), out var from) || !map.TryMarker(ends[1].Trim(), out var to)) { Debug.LogWarning($"No such road: {road}"); continue; }
                var way = new FlowField(ground, 2000f);
                if (!way.Build(to)) continue;
                Vector3 p = from;
                if (!ground.Walkable(p) && ground.TryNearestWalkable(p, 40, out var near)) p = near;
                float walked = cfg.every * 0.5f;
                int side = 1;
                for (int step = 0; step < 6000 && (p - to).sqrMagnitude > 64f; step++)
                {
                    Vector3 dir = way.Direction(p);
                    if (dir == Vector3.zero) break;
                    p = ground.Move(p, p + dir * 0.4f);
                    if ((walked += 0.4f) < cfg.every || !Post(cfg, ground, clear, p, dir, side)) continue;
                    (walked, side) = (0f, -side);
                }
            }
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssetIfDirty(cfg);
            return cfg.spots.Count;
        }

        // One beside the road here, on this side or else the other, if there's room and it's level enough.
        static bool Post(LampConfig cfg, GroundMap ground, List<(Vector3 at, float far)> clear, Vector3 road, Vector3 dir, int side)
        {
            foreach (int s in new[] { side, -side })
                foreach (float off in new[] { cfg.beside, cfg.beside * 0.75f, cfg.beside * 1.3f })
                {
                    Vector3 out01 = Vector3.Cross(Vector3.up, dir).normalized * s, at = road + out01 * off;
                    if (clear.Exists(c => new Vector2(c.at.x - at.x, c.at.z - at.z).magnitude < c.far)) continue;
                    if (!ground.Walkable(at)) continue;
                    at.y = ground.Height(at);
                    if (Mathf.Abs(at.y - ground.Height(road)) > 1.6f) continue;
                    bool level = true;
                    for (int i = 0; i < 6 && level; i++)
                    {
                        Vector3 q = at + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 0.7f;
                        level = ground.Walkable(q) && Mathf.Abs(ground.Height(q) - at.y) < 0.55f;
                    }
                    if (!level || cfg.spots.Exists(o => (o.at - at).sqrMagnitude < cfg.apart * cfg.apart)) continue;
                    // The jar hangs over the road: the arm's along the model's right.
                    cfg.spots.Add(new LampConfig.Spot { at = at, yaw = Quaternion.LookRotation(Vector3.Cross(-out01, Vector3.up)).eulerAngles.y });
                    return true;
                }
            return false;
        }
    }
}
