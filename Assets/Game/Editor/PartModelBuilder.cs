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
    static class PartModelBuilder
    {
        const string Out = "Assets/Game/Art/LivingArsenal/Mutations/", Creatures = "Assets/Game/Art/LivingArsenal/Enemies/";

        [MenuItem("Roguelike/Build Gun Part Models")]
        static void BuildAll()
        {
            Save("Snail_Shell", SnailShell(), Mat("Armoured_Snail", "coralDark"), Mat("Armoured_Snail", "wrapLight"), Mat("Armoured_Snail", "brass"));
            Save("Worm_Jaws", WormJaws(), Mat("Sandworm", "orangeD"), Mat("Sandworm", "rustDark"), Mat("Sandworm", "tooth2"));
            Cut("Razor_Wing", "Razorbird", "Wing_L", Quaternion.identity, new Vector3(0.24f, 1.14f, -0.04f));
            Cut("Stone_Plate", "Stone_Mimic", "Forearm_L", Quaternion.Euler(0f, 90f, 0f), null, new Vector3(0.38f, 0.85f, 1f));
            Cut("Stone_Slab", "Stone_Mimic", "UpperArm_L", Quaternion.identity, null, new Vector3(0.85f, 0.32f, 1f));
            Save("Banner", Banner(), Mat("Armoured_Snail", "coralDark"), Mat("Razorbird", "amber"), Mat("Razorbird", "leatherDark"));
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
            string meshPath = Out + name + "_Mesh.asset", prefabPath = Out + name + ".prefab";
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

        // Flat-shaded triangles in a few materials.
        sealed class Shape
        {
            readonly List<Vector3> verts = new(), normals = new();
            readonly List<int>[] tris;
            public Shape(int materials) { tris = new List<int>[materials]; for (int i = 0; i < materials; i++) tris[i] = new List<int>(); }

            public void Tri(int m, Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f) return;
                n.Normalize();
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
