using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// Makes the gun parts nobody has modelled: a snail's shell and a sandworm's jaws built from scratch, and a
    /// razorbird's wing and a mimic's rock cut from the creatures. All in the creatures' own materials.
    /// Run Roguelike > Build Gun Part Models again after changing a shape here.
    /// </summary>
    static partial class PartModelBuilder
    {
        const string Out = "Assets/Game/Art/LivingArsenal/Mutations/", Creatures = "Assets/Game/Art/LivingArsenal/Enemies/";
        static string outFolder = Out;   // where Save puts things

        [MenuItem("Roguelike/Build Gun Part Models")]
        static void BuildAll()
        {
            Save("Snail_Shell", SnailShell(), Mat("Armoured_Snail", "coralDark"), Mat("Armoured_Snail", "wrapLight"), Mat("Armoured_Snail", "brass"));
            Save("Worm_Jaws", WormJaws(), Mat("Sandworm", "orangeD"), Mat("Sandworm", "rustDark"), Mat("Sandworm", "tooth2"));
            Cut("Razor_Wing", "Razorbird", "Wing_L", Quaternion.identity, new Vector3(0.24f, 1.14f, -0.04f));
            Cut("Stone_Plate", "Stone_Mimic", "Forearm_L", Quaternion.Euler(0f, 90f, 0f), null, new Vector3(0.38f, 0.85f, 1f));
            Cut("Stone_Slab", "Stone_Mimic", "UpperArm_L", Quaternion.identity, null, new Vector3(0.85f, 0.32f, 1f));
            Save("Banner", Banner(), Mat("Armoured_Snail", "coralDark"), Mat("Razorbird", "amber"), Mat("Razorbird", "leatherDark"));
            // Sewn onto the hero.
            Cut("Frog_Foot", "Frog_Enemy", "LegLower_L0", Quaternion.identity, null);
            Cut("Frog_Haunch", "Frog_Enemy", "LegUpper_L0", Quaternion.identity, null);
            Join("Little_Bomb", "Walking_Bomb", "Body", "Fuse", "Spark");
            Cut("Cactus_Pad", "Cactus_Hopper", "UpperArm_L", Quaternion.identity, null);
            Cut("Cactus_Flower", "Cactus_Hopper", "Flower", Quaternion.identity, null);
            Join("Crab_Claw", "Armoured_Crab", "ClawFore_L", "PincerInner_L", "PincerOuter_L");
            Cut("Crab_Plate", "Armoured_Crab", "ClawArm_L", Quaternion.identity, null);
            Cut("Jelly_Bell", "Shock_Jellyfish", "Bell", Quaternion.identity, null);
            Cut("Jelly_Tentacle", "Shock_Jellyfish", "Tentacle_0", Quaternion.identity, new Vector3(-0.33f, 1.06f, -0.02f));
            Cut("Bird_Eye", "Razorbird", "Eye_L", Quaternion.identity, null);
            Cut("Worm_Segment", "Sandworm", "WormSegment_2", Quaternion.identity, null);
            Save("Quill_Patch", QuillPatch(), Mat("Pufferbeast", "orangeFish"), Mat("Pufferbeast", "tooth2"), Mat("Pufferbeast", "orangeD"));
            Save("Beetle_Stomach", Stomach(), Mat("Frog_Enemy", "limeFrog"), Mat("Acid_Beetle", "coral"));
            Save("Mushroom_Heart", Heart(), Mat("Acid_Beetle", "red"), Mat("Acid_Beetle", "coralLight"), Mat("Mushroom_Crawler", "mush"), Mat("Mushroom_Crawler", "stem"), Mat("Mushroom_Crawler", "mushspot"));
            AssetDatabase.SaveAssets();
        }

        static Material Mat(string creature, string color)
        {
            string file = $"{creature}_Mat_{color}.mat";
            string path = AssetDatabase.FindAssets($"{creature}_Mat_{color} t:Material").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileName(p) == file);
            if (path == null) Debug.LogError("No material " + file);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        static void Save(string name, Mesh mesh, params Material[] materials)
        {
            mesh.name = name;
            string meshPath = outFolder + name + "_Mesh.asset", prefabPath = outFolder + name + ".prefab";
            var kept = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (kept != null)
            {
                // Refilled in place, so everything that uses it keeps its link and shows the new shape at once.
                kept.Clear();
                kept.subMeshCount = mesh.subMeshCount;
                kept.SetVertices(mesh.vertices);
                kept.SetNormals(mesh.normals);
                for (int i = 0; i < mesh.subMeshCount; i++) kept.SetTriangles(mesh.GetTriangles(i), i);
                kept.RecalculateBounds();
                EditorUtility.SetDirty(kept);
                mesh = kept;
            }
            else AssetDatabase.CreateAsset(mesh, meshPath);
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
        }

        // One rigid piece of a creature, moved to a pivot of its own and made one metre at its widest.
        static void Cut(string name, string creature, string bone, Quaternion turn, Vector3? pivot, Vector3? squash = null)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(Creatures + creature + "_Rig.asset");
            var source = assets.OfType<Mesh>().First(m => m.name == creature + "_" + bone);
            var part = assets.OfType<CreatureRig>().First().parts.First(p => p.bone == bone);
            var mesh = Object.Instantiate(source);
            Vector3 at = pivot ?? source.bounds.center;
            Vector3 flat = squash ?? Vector3.one;
            float size = 1f / (2f * Mathf.Max(source.bounds.extents.x, source.bounds.extents.y, source.bounds.extents.z));
            mesh.vertices = source.vertices.Select(v => Vector3.Scale(turn * (v - at) * size, flat)).ToArray();
            mesh.normals = source.normals.Select(n => { n = turn * n; return new Vector3(n.x / flat.x, n.y / flat.y, n.z / flat.z).normalized; }).ToArray();
            mesh.RecalculateBounds();
            Save(name, mesh, part.materials);
        }

        // Several pieces of a creature as one, laid out as they are on it.
        static void Join(string name, string creature, params string[] bones)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(Creatures + creature + "_Rig.asset");
            var rig = assets.OfType<CreatureRig>().First();
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new Dictionary<Material, List<int>>();
            foreach (var bone in bones)
            {
                var source = assets.OfType<Mesh>().First(m => m.name == creature + "_" + bone);
                var materials = rig.parts.First(p => p.bone == bone).materials;
                int first = verts.Count;
                verts.AddRange(source.vertices);
                normals.AddRange(source.normals);
                for (int i = 0; i < source.subMeshCount; i++)
                {
                    if (!tris.TryGetValue(materials[i], out var list)) tris[materials[i]] = list = new List<int>();
                    foreach (int t in source.GetTriangles(i)) list.Add(first + t);
                }
            }
            var bounds = new Bounds(verts[0], Vector3.zero);
            foreach (var v in verts) bounds.Encapsulate(v);
            float size = 1f / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            var mesh = new Mesh { subMeshCount = tris.Count };
            mesh.SetVertices(verts.Select(v => (v - bounds.center) * size).ToList());
            mesh.SetNormals(normals);
            int sub = 0;
            foreach (var list in tris.Values) mesh.SetTriangles(list, sub++);
            mesh.RecalculateBounds();
            Save(name, mesh, tris.Keys.ToArray());
        }

        // Flat-shaded triangles in a few materials.
        sealed class Shape
        {
            readonly List<Vector3> verts = new(), normals = new();
            readonly List<int>[] tris;
            public Shape(int materials) { tris = new List<int>[materials]; for (int i = 0; i < materials; i++) tris[i] = new List<int>(); }

            public void Tri(int m, Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                float size = Mathf.Sqrt((float)((double)n.x * n.x + (double)n.y * n.y + (double)n.z * n.z));
                if (size < 1e-10f) return;
                n /= size;   // not Normalize: it gives up on anything this thin and leaves a zero, which draws as a white-hot dot
                int k = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                normals.Add(n); normals.Add(n); normals.Add(n);
                tris[m].Add(k); tris[m].Add(k + 1); tris[m].Add(k + 2);
            }

            public void Quad(int m, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(m, a, b, c); Tri(m, a, c, d); }

            /// <summary>A tooth: a cone from a base to a point.</summary>
            public void Cone(int m, Vector3 at, Vector3 tip, float radius, int sides = 5)
            {
                Vector3 n = (tip - at).normalized, u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(n, u);
                Vector3 On(int s) { float a = s * Mathf.PI * 2f / sides; return at + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius; }
                for (int s = 0; s < sides; s++) Tri(m, On(s), On(s + 1), tip);
            }

            /// <summary>A tube through rings of points, closed at both ends.</summary>
            public void Tube(List<Vector3[]> rings, System.Func<int, int> material)
            {
                Vector3 Middle(Vector3[] r) { Vector3 sum = Vector3.zero; foreach (var p in r) sum += p; return sum / r.Length; }
                int n = rings[0].Length;
                for (int i = 0; i + 1 < rings.Count; i++)
                    for (int s = 0; s < n; s++)
                        Quad(material(i), rings[i][s], rings[i][(s + 1) % n], rings[i + 1][(s + 1) % n], rings[i + 1][s]);
                Vector3 first = Middle(rings[0]), last = Middle(rings[^1]);
                for (int s = 0; s < n; s++)
                {
                    Tri(material(0), rings[0][(s + 1) % n], rings[0][s], first);
                    Tri(material(rings.Count - 1), rings[^1][s], rings[^1][(s + 1) % n], last);
                }
            }

            public Mesh Build()
            {
                var mesh = new Mesh { subMeshCount = tris.Length };
                mesh.SetVertices(verts);
                mesh.SetNormals(normals);
                for (int i = 0; i < tris.Length; i++) mesh.SetTriangles(tris[i], i);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // A coiled shell one metre across, standing up in YZ with its middle bulging towards +X. X = 0 is where it's stuck on.
        static Mesh SnailShell()
        {
            const int steps = 60, sides = 9;
            const float turns = 2.6f;
            var shape = new Shape(3);
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps, a = -0.6f + t * turns * Mathf.PI * 2f;
                float big = 0.35f * Mathf.Pow(0.5f, t * turns), thick = big * 0.42f;
                if (i < 2) thick *= 1.22f;                      // the lip
                else if (i % 5 == 0) thick *= 1.07f;            // growth ridges
                Vector3 dir = new(0f, Mathf.Sin(a), Mathf.Cos(a));
                Vector3 middle = dir * big + Vector3.right * (0.1f + (0.35f - big) * 0.55f);
                var ring = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float b = s * Mathf.PI * 2f / sides;
                    ring[s] = middle + dir * (Mathf.Cos(b) * thick) + Vector3.right * (Mathf.Sin(b) * thick);
                }
                rings.Add(ring);
            }
            shape.Tube(rings, i => i < 2 ? 1 : i % 5 == 0 ? 2 : 0);
            shape.Cone(0, new Vector3(0.16f, 0f, 0f), new Vector3(0.33f, 0f, 0f), 0.085f, sides);   // no hole through the middle
            return shape.Build();
        }

        // A cloth banner two metres wide and four tall round its middle, facing +Z: swallow-tailed, trimmed in gold,
        // with the eye from the title on it, on a pole held off the wall behind by two arms.
        static Mesh Banner()
        {
            const int cloth = 0, gold = 1, wood = 2, down = 18;
            const float top = 1.86f, half = 0.92f;
            var shape = new Shape(3);
            float Hang(float x, float y) => 0.09f * Mathf.Sin(y * 2.3f + x * 1.4f) * Mathf.Clamp01((top - y) / 1.2f) + 0.04f * Mathf.Sin(x * 5f) * Mathf.Clamp01((top - y) / 3f);
            float Foot(float x) => -1.95f + 0.55f * (1f - Mathf.Abs(x) / half);
            Vector3 On(float x, float down01, float off) { float y = Mathf.Lerp(top, Foot(x), down01); return new Vector3(x, y, Hang(x, y) + off); }
            float[] xs = { -half, -half + 0.09f, -0.6f, -0.3f, 0f, 0.3f, 0.6f, half - 0.09f, half };
            for (int i = 0; i < down; i++)
                for (int c = 0; c + 1 < xs.Length; c++)
                {
                    float a = i / (float)down, b = (i + 1f) / down;
                    int m = c == 0 || c == xs.Length - 2 || i == down - 1 ? gold : cloth;
                    shape.Quad(m, On(xs[c + 1], a, 0.012f), On(xs[c], a, 0.012f), On(xs[c], b, 0.012f), On(xs[c + 1], b, 0.012f));
                    shape.Quad(m, On(xs[c], a, -0.012f), On(xs[c + 1], a, -0.012f), On(xs[c + 1], b, -0.012f), On(xs[c], b, -0.012f));
                }

            // The eye: an almond ring, the iris in it, and rays over the top.
            Vector3 Flat(float x, float y) => new(x, y + 0.35f, Hang(x, y + 0.35f) + 0.03f);
            void Patch(Vector2 a, Vector2 b, Vector2 c, Vector2 d) => shape.Quad(gold, Flat(a.x, a.y), Flat(b.x, b.y), Flat(c.x, c.y), Flat(d.x, d.y));
            const int around = 28;
            Vector2 Almond(float t, float size) { float a = t * Mathf.PI * 2f, x = Mathf.Cos(a); return new Vector2(x * 0.56f * size, Mathf.Sign(Mathf.Sin(a)) * 0.27f * size * (1f - x * x) * 1.05f); }
            for (int i = 0; i < around; i++)
            {
                float a = i / (float)around, b = (i + 1f) / around;
                Patch(Almond(a, 1f), Almond(b, 1f), Almond(b, 0.8f), Almond(a, 0.8f));
                Vector2 Ring(float t, float r) => new(Mathf.Cos(t * Mathf.PI * 2f) * r, Mathf.Sin(t * Mathf.PI * 2f) * r);
                Patch(Ring(a, 0.17f), Ring(b, 0.17f), Ring(b, 0.075f), Ring(a, 0.075f));
            }
            for (int i = -2; i <= 2; i++)
            {
                float a = i * 24f * Mathf.Deg2Rad, far = i % 2 == 0 ? 0.74f : 0.62f;
                Vector2 dir = new(Mathf.Sin(a), Mathf.Cos(a)), side = new(dir.y, -dir.x);
                Patch(dir * 0.38f - side * 0.035f, dir * 0.38f + side * 0.035f, dir * far + side * 0.01f, dir * far - side * 0.01f);
            }

            void Rod(int m, Vector3 from, Vector3 to, float radius)
            {
                Vector3 n = (to - from).normalized, u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(n, u);
                var rings = new List<Vector3[]>();
                foreach (var at in new[] { from, to })
                {
                    var ring = new Vector3[7];
                    for (int s = 0; s < 7; s++) { float a = s * Mathf.PI * 2f / 7f; ring[s] = at + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius; }
                    rings.Add(ring);
                }
                shape.Tube(rings, _ => m);
            }
            Rod(wood, new Vector3(-1.12f, top + 0.03f, 0f), new Vector3(1.12f, top + 0.03f, 0f), 0.06f);
            foreach (float x in new[] { -1f, 1f })
            {
                Rod(gold, new Vector3(x * 1.1f, top + 0.03f, 0f), new Vector3(x * 1.24f, top + 0.03f, 0f), 0.09f);
                Rod(wood, new Vector3(x * 0.55f, top + 0.05f, 0f), new Vector3(x * 0.55f, top + 0.05f, -1f), 0.045f);
            }
            return shape.Build();
        }

        // A lump: a ball pushed about by a function of the direction, flat-shaded.
        static void Blob(Shape shape, int material, Vector3 at, System.Func<Vector3, Vector3> form, int rings = 9, int sides = 12)
        {
            Vector3 On(int r, int s)
            {
                float a = Mathf.PI * r / rings, b = Mathf.PI * 2f * s / sides;
                return at + form(new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)));
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                    shape.Quad(material, On(r, s), On(r, s + 1), On(r + 1, s + 1), On(r + 1, s));
        }

        // A pipe through points, this thick at each.
        static void Pipe(Shape shape, int material, Vector3[] through, float[] thick, int sides = 8)
        {
            var rings = new List<Vector3[]>();
            Vector3 side = Vector3.zero;
            for (int i = 0; i < through.Length; i++)
            {
                Vector3 along = (through[Mathf.Min(i + 1, through.Length - 1)] - through[Mathf.Max(i - 1, 0)]).normalized;
                side = side == Vector3.zero ? Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized : Vector3.ProjectOnPlane(side, along).normalized;
                Vector3 other = Vector3.Cross(along, side);
                var ring = new Vector3[sides];
                for (int s = 0; s < sides; s++) { float a = s * Mathf.PI * 2f / sides; ring[s] = through[i] + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * thick[i]; }
                rings.Add(ring);
            }
            shape.Tube(rings, _ => material);
        }

        // Puffer skin a metre across lying in XZ, with quills standing out of it along +Y.
        static Mesh QuillPatch()
        {
            var shape = new Shape(3);
            Blob(shape, 0, Vector3.zero, n => new Vector3(n.x * 0.5f, n.y * 0.13f, n.z * 0.5f));
            for (int i = 0; i < 17; i++)
            {
                float r = Mathf.Sqrt((i + 0.4f) / 17f) * 0.42f, a = i * 2.39996f;
                var at = new Vector3(Mathf.Cos(a) * r, 0.08f * (1f - r), Mathf.Sin(a) * r);
                Vector3 way = new Vector3(at.x * 1.5f, 1f, at.z * 1.5f).normalized;
                float length = 0.62f - r * 0.5f + 0.1f * Mathf.Sin(i * 5.3f);
                shape.Cone(2, at, at + way * (length * 0.45f), 0.075f, 6);
                shape.Cone(1, at + way * (length * 0.12f), at + way * length, 0.05f, 6);
            }
            return shape.Build();
        }

        // A stomach a metre tall facing +Z: a gullet coming down into a fat glowing bag that hooks round to the gut.
        static Mesh Stomach()
        {
            var shape = new Shape(2);
            Pipe(shape, 0, new[] { new Vector3(-0.16f, 0.3f, 0f), new(-0.17f, 0.2f, 0.02f), new(-0.15f, 0.06f, 0.05f), new(-0.08f, -0.1f, 0.07f), new(0.04f, -0.24f, 0.07f), new(0.18f, -0.28f, 0.05f), new(0.29f, -0.22f, 0.02f), new(0.34f, -0.13f, 0f) },
                new[] { 0.1f, 0.19f, 0.25f, 0.27f, 0.25f, 0.18f, 0.11f, 0.08f }, 10);
            Pipe(shape, 1, new[] { new Vector3(-0.12f, 0.52f, -0.1f), new(-0.15f, 0.42f, -0.02f), new(-0.16f, 0.26f, 0f) }, new[] { 0.07f, 0.075f, 0.11f });
            Pipe(shape, 1, new[] { new Vector3(0.33f, -0.17f, 0f), new(0.36f, -0.04f, 0f), new(0.3f, 0.08f, -0.03f), new(0.2f, 0.1f, -0.1f) }, new[] { 0.1f, 0.07f, 0.065f, 0.06f });
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.1f;
                var wart = new Vector3(-0.1f + 0.17f * Mathf.Sin(a * 1.7f), -0.02f - 0.055f * i, 0.27f - 0.012f * i);
                Blob(shape, 1, wart, n => n * 0.035f, 4, 6);
            }
            return shape.Build();
        }

        // A heart about a metre tall facing +Z, with cut vessels at the top and mushrooms growing out of it.
        static Mesh Heart()
        {
            var shape = new Shape(5);
            Blob(shape, 0, Vector3.zero, n =>
            {
                float wide = Mathf.Lerp(0.12f, 0.38f, Mathf.Pow(Mathf.Clamp01(n.y * 0.5f + 0.5f), 0.75f));
                return new Vector3(n.x * wide * 1.1f, n.y * 0.36f + 0.12f * Mathf.Abs(n.x) * Mathf.Max(0f, n.y) - 0.04f, n.z * wide * 0.85f);
            }, 11, 14);
            Pipe(shape, 1, new[] { new Vector3(-0.05f, 0.2f, 0f), new(-0.08f, 0.38f, 0f), new(0.02f, 0.5f, 0f), new(0.14f, 0.45f, 0f) }, new[] { 0.1f, 0.085f, 0.08f, 0.075f });
            Pipe(shape, 1, new[] { new Vector3(-0.18f, 0.18f, 0f), new(-0.26f, 0.34f, 0.02f), new(-0.3f, 0.44f, 0.02f) }, new[] { 0.08f, 0.06f, 0.055f });
            void Mushroom(Vector3 at, Vector3 way, float size)
            {
                way.Normalize();
                Vector3 top = at + way * (size * 0.9f);
                Pipe(shape, 3, new[] { at - way * 0.05f, at + way * (size * 0.5f), top }, new[] { size * 0.17f, size * 0.13f, size * 0.12f }, 7);
                var turn = Quaternion.FromToRotation(Vector3.up, way);
                Blob(shape, 2, top, n => turn * new Vector3(n.x * size * 0.5f, (n.y > 0f ? n.y * 0.42f : n.y * 0.08f) * size, n.z * size * 0.5f), 8, 11);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 1.7f;
                    Vector3 n = new Vector3(Mathf.Cos(a) * 0.55f, 0.75f, Mathf.Sin(a) * 0.55f).normalized;
                    Blob(shape, 4, top + turn * new Vector3(n.x * size * 0.5f, n.y * 0.42f * size, n.z * size * 0.5f), q => q * (size * 0.07f), 4, 6);
                }
            }
            Mushroom(new Vector3(0.22f, 0.2f, 0.1f), new Vector3(0.6f, 1f, 0.35f), 0.42f);
            Mushroom(new Vector3(0.24f, 0.02f, 0.16f), new Vector3(1f, 0.45f, 0.6f), 0.28f);
            Mushroom(new Vector3(-0.2f, 0.02f, 0.2f), new Vector3(-0.8f, 0.5f, 0.9f), 0.3f);
            return shape.Build();
        }

        // Jaws for a gun one metre in half-width at the root: a band round the sides and underneath, open at the
        // top for the eye, with five hooked petals reaching forward (+Z), toothed along their edges.
        static Mesh WormJaws()
        {
            const int skin = 0, inside = 1, tooth = 2;
            const float from = -205f, to = 25f;
            var shape = new Shape(3);

            Vector3 Out(float degrees) { float a = degrees * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); }

            var band = new List<Vector3[]>();
            const int arc = 22;
            for (int i = 0; i <= arc; i++)
            {
                float t = i / (float)arc, end = Mathf.Min(t, 1f - t) * arc;
                float thick = 0.17f * Mathf.Clamp01(0.35f + end * 0.4f) * (i % 2 == 0 ? 1f : 0.88f);
                Vector3 dir = Out(Mathf.Lerp(from, to, t));
                var ring = new Vector3[7];
                for (int s = 0; s < 7; s++)
                {
                    float b = s * Mathf.PI * 2f / 7f;
                    ring[s] = dir * (1.06f + Mathf.Cos(b) * thick) + Vector3.forward * (Mathf.Sin(b) * thick * 1.5f);
                }
                band.Add(ring);
            }
            shape.Tube(band, _ => inside);

            const int petals = 5, along = 7;
            for (int p = 0; p < petals; p++)
            {
                float mid = Mathf.Lerp(from + 14f, to - 14f, p / (petals - 1f));
                // Five points across at each step: edges, shoulders and a ridge down the back.
                Vector3 At(int i, float w, bool inner)
                {
                    float s = i / (float)along;
                    float half = 0.43f * Mathf.Pow(1f - s, 0.6f) * (0.8f + 0.5f * Mathf.Sin(s * Mathf.PI)) + 0.015f;
                    float reach = 1.08f + 0.42f * Mathf.Sin(s * 2.45f) - 0.1f * s;
                    float thick = 0.13f * (1f - s * 0.7f) * (1f - w * w * 0.85f);
                    return Out(mid + w * half / reach * Mathf.Rad2Deg) * (reach + (inner ? -thick * 0.5f : thick)) + Vector3.forward * (1.3f * s);
                }
                float[] across = { -1f, -0.5f, 0f, 0.5f, 1f };
                for (int i = 0; i < along; i++)
                    for (int w = 0; w < 4; w++)
                    {
                        float a = across[w], b = across[w + 1];
                        shape.Quad(skin, At(i, a, false), At(i, b, false), At(i + 1, b, false), At(i + 1, a, false));
                        shape.Quad(inside, At(i, b, true), At(i, a, true), At(i + 1, a, true), At(i + 1, b, true));
                    }
                for (int i = 0; i < along; i++)
                {
                    shape.Quad(skin, At(i, -1f, true), At(i, -1f, false), At(i + 1, -1f, false), At(i + 1, -1f, true));
                    shape.Quad(skin, At(i, 1f, false), At(i, 1f, true), At(i + 1, 1f, true), At(i + 1, 1f, false));
                }
                for (int i = 2; i <= 6; i += 2)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 root = At(i, side * 0.8f, true), inward = -new Vector3(root.x, root.y, 0f).normalized;
                        float size = 0.24f - 0.02f * i;
                        shape.Cone(tooth, root - inward * 0.03f, root + (inward + Vector3.forward * 0.45f).normalized * size, size * 0.32f);
                    }
                Vector3 claw = At(along, 0f, true), hook = -new Vector3(claw.x, claw.y, 0f).normalized;
                shape.Cone(tooth, claw - Vector3.forward * 0.1f, claw + hook * 0.2f + Vector3.forward * 0.22f, 0.085f);
            }
            return shape.Build();
        }
    }
}
