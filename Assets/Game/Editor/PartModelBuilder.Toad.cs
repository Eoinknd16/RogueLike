using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// The Mother Toad's things: her family's rig in her own colours, her crown and warts, the numbered eggs in their
    /// nests, and the bells. Run Roguelike > Build Mother Toad Models again after changing a shape here.
    /// </summary>
    static partial class PartModelBuilder
    {
        const string ToadOut = "Assets/Game/Art/LivingArsenal/Wardens/";

        [MenuItem("Roguelike/Build Mother Toad Models")]
        static void BuildToad()
        {
            Directory.CreateDirectory(ToadOut);
            AssetDatabase.Refresh();
            var hide = Paint("Toad_hide", "7A4FC0");
            var dark = Paint("Toad_dark", "4B2F88");
            var belly = Paint("Toad_belly", "FFC79B");
            var wart = Paint("Toad_wart", "B07BE8");
            var shell = Paint("Toad_shell", "BFF2DC");
            var speck = Paint("Toad_speck", "7CCBB4");
            var paint = Paint("Toad_number", "C42A2A");
            var straw = Paint("Toad_straw", "F2C14E");
            var strawDark = Paint("Toad_strawDark", "C98A2B");
            var gold = Paint("Toad_gold", "FFC23A");
            var goldDark = Paint("Toad_goldDark", "C77A1C");
            var ruby = Paint("Toad_ruby", "E8304E");
            var wood = Paint("Toad_wood", "6B3F2A");
            var bronze = Paint("Toad_bronze", "D98E3A");
            var bronzeDark = Paint("Toad_bronzeDark", "8A4F22");

            var rig = AssetDatabase.LoadAllAssetsAtPath(Creatures + "Frog_Enemy_Rig.asset").OfType<CreatureRig>().First();
            Repaint(rig, "Mother_Toad_Rig", m => m.name.EndsWith("limeFrog") ? hide : m.name.EndsWith("oliveFrog") ? dark : m.name.EndsWith("frogBelly") ? belly : m);

            string old = outFolder;
            outFolder = ToadOut;
            try
            {
                Save("Toad_Crown", Crown(), gold, goldDark, ruby);
                Save("Toad_Warts", Warts(rig.parts.First(p => p.bone == "Body").mesh), wart, dark, shell);
                for (int i = 1; i <= 8; i++) Save("Toad_Egg_" + i, NumberedEgg(i), shell, speck, paint);
                Save("Toad_Nest", Nest(), straw, strawDark);
                Save("Toad_Bell", Bell(), bronze, bronzeDark);
                Save("Toad_BellPost", BellPost(), wood, goldDark);
                Save("Gate_Socket", Socket(), Paint("Gate_stone", "E8A860"), Paint("Gate_stoneDark", "B9683F"), gold);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        static Material Paint(string name, string hex)
        {
            string path = ToadOut + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
                AssetDatabase.CreateAsset(mat, path);
            }
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            mat.SetColor("_BaseColor", c);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // The same bones and meshes with other materials.
        static void Repaint(CreatureRig from, string name, System.Func<Material, Material> swap)
        {
            string path = ToadOut + name + ".asset";
            var rig = AssetDatabase.LoadAssetAtPath<CreatureRig>(path);
            if (rig == null)
            {
                rig = ScriptableObject.CreateInstance<CreatureRig>();
                AssetDatabase.CreateAsset(rig, path);
            }
            rig.parts = from.parts.Select(p => new CreatureRig.Part
            {
                bone = p.bone, parent = p.parent, pivot = p.pivot, reach = p.reach, mesh = p.mesh, materials = p.materials.Select(swap).ToArray(),
            }).ToList();
            EditorUtility.SetDirty(rig);
        }

        // A dented crown a metre across, standing on XZ: a band, seven points with balls on, and a ruby in front of each.
        static Mesh Crown()
        {
            var shape = new Shape(3);
            const int points = 7, sides = points * 4;
            Vector3 On(float s, float y, float r) { float a = s / sides * Mathf.PI * 2f; return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r); }
            float Top(int s) => 0.26f + (s % 4) switch { 0 => 0.36f, 2 => 0f, _ => 0.13f } + (s / 4 == 2 && s % 4 == 0 ? -0.12f : 0f);   // one point is bent short
            for (int s = 0; s < sides; s++)
            {
                float flare0 = 0.47f + Top(s) * 0.1f, flare1 = 0.47f + Top(s + 1 == sides ? 0 : s + 1) * 0.1f;
                float t0 = Top(s), t1 = Top((s + 1) % sides);
                shape.Quad(0, On(s + 1, 0.1f, 0.47f), On(s + 1, t1, flare1), On(s, t0, flare0), On(s, 0.1f, 0.47f));
                shape.Quad(1, On(s, 0.02f, 0.41f), On(s, t0, flare0 - 0.05f), On(s + 1, t1, flare1 - 0.05f), On(s + 1, 0.02f, 0.41f));
                shape.Quad(0, On(s + 1, t1, flare1), On(s + 1, t1, flare1 - 0.05f), On(s, t0, flare0 - 0.05f), On(s, t0, flare0));
                // The band.
                shape.Quad(1, On(s + 1, 0f, 0.5f), On(s + 1, 0.12f, 0.5f), On(s, 0.12f, 0.5f), On(s, 0f, 0.5f));
                shape.Quad(1, On(s + 1, 0.12f, 0.5f), On(s + 1, 0.12f, 0.44f), On(s, 0.12f, 0.44f), On(s, 0.12f, 0.5f));
                shape.Quad(1, On(s, 0f, 0.5f), On(s, 0f, 0.4f), On(s + 1, 0f, 0.4f), On(s + 1, 0f, 0.5f));
            }
            for (int p = 0; p < points; p++)
            {
                Blob(shape, 0, On(p * 4, Top(p * 4) + 0.03f, 0.47f + Top(p * 4) * 0.1f - 0.02f), n => n * 0.062f, 5, 7);
                Blob(shape, 2, On(p * 4 + 2, 0.13f, 0.49f), n => new Vector3(n.x * 0.05f, n.y * 0.065f, n.z * 0.05f), 5, 7);
            }
            return shape.Build();
        }

        // Warts over her back and shoulders where the skin really is, and a few eggs that never made it to a nest.
        static Mesh Warts(Mesh body)
        {
            var shape = new Shape(3);
            var verts = body.vertices;
            var normals = body.normals;
            var rng = new System.Random(5);
            var placed = new List<(Vector3 at, float size)>();
            bool Free(Vector3 at, float size) => placed.All(p => (p.at - at).magnitude > (p.size + size) * 1.15f);
            void Try(int count, float least, float most, System.Func<Vector3, Vector3, bool> where, int material, bool egg)
            {
                for (int tries = 0, done = 0; tries < 4000 && done < count; tries++)
                {
                    int i = rng.Next(verts.Length);
                    Vector3 at = verts[i], n = normals[i].normalized;
                    float size = Mathf.Lerp(least, most, (float)rng.NextDouble());
                    if (!where(at, n) || !Free(at, size)) continue;
                    placed.Add((at, size));
                    done++;
                    var turn = Quaternion.FromToRotation(Vector3.up, n);
                    if (egg) Blob(shape, material, at + n * (size * 0.55f), d => turn * new Vector3(d.x * size * 0.8f, d.y * size * (d.y > 0f ? 1.25f : 1f), d.z * size * 0.8f), 7, 9);
                    else Blob(shape, material, at, d => turn * new Vector3(d.x * size, d.y * size * 0.62f, d.z * size), 5, 8);
                }
            }
            Try(5, 0.085f, 0.115f, (p, n) => p.z < -0.18f && n.y > 0.35f && Mathf.Abs(p.x) < 0.42f, 2, true);
            Try(26, 0.03f, 0.075f, (p, n) => n.y > 0.1f && p.z < 0.2f && p.y > 0.55f, 0, false);
            Try(16, 0.02f, 0.045f, (p, n) => n.y > -0.1f && p.z < 0.25f && p.y > 0.4f, 1, false);
            return shape.Build();
        }

        // Pen strokes for the digits, in a box one wide and two high round the middle.
        static readonly Dictionary<int, Vector2[]> Digits = new()
        {
            [1] = new Vector2[] { new(-0.3f, 0.55f), new(0.1f, 1f), new(0.1f, -1f) },
            [2] = new Vector2[] { new(-0.45f, 0.6f), new(-0.2f, 0.95f), new(0.25f, 0.95f), new(0.45f, 0.55f), new(0.3f, 0.1f), new(-0.5f, -0.95f), new(0.5f, -0.95f) },
            [3] = new Vector2[] { new(-0.45f, 0.85f), new(0.1f, 1f), new(0.45f, 0.6f), new(0.1f, 0.1f), new(-0.1f, 0.05f), new(0.15f, 0f), new(0.5f, -0.5f), new(0.1f, -1f), new(-0.5f, -0.8f) },
            [4] = new Vector2[] { new(0.2f, -1f), new(0.2f, 1f), new(-0.5f, -0.3f), new(0.55f, -0.3f) },
            [5] = new Vector2[] { new(0.45f, 0.95f), new(-0.35f, 0.95f), new(-0.42f, 0.1f), new(0.15f, 0.2f), new(0.48f, -0.35f), new(0.15f, -0.95f), new(-0.5f, -0.8f) },
            [6] = new Vector2[] { new(0.35f, 0.95f), new(-0.2f, 0.5f), new(-0.45f, -0.3f), new(-0.2f, -0.95f), new(0.3f, -0.9f), new(0.45f, -0.4f), new(0.15f, 0.02f), new(-0.38f, -0.2f) },
            [7] = new Vector2[] { new(-0.5f, 0.92f), new(0.5f, 0.92f), new(-0.1f, -1f) },
            [8] = new Vector2[] { new(0f, 0.05f), new(-0.38f, 0.5f), new(0f, 0.98f), new(0.38f, 0.5f), new(0f, 0.05f), new(-0.48f, -0.5f), new(0f, -0.98f), new(0.48f, -0.5f), new(0f, 0.05f) },
        };

        // An egg a metre and a quarter tall standing on the ground, speckled, with its number brushed on front and back.
        static Mesh NumberedEgg(int number)
        {
            var shape = new Shape(3);
            Vector3 Form(Vector3 n) => new(n.x * 0.46f * (1f - 0.13f * n.y), n.y * 0.62f, n.z * 0.46f * (1f - 0.13f * n.y));
            var middle = Vector3.up * 0.6f;
            Blob(shape, 0, middle, Form, 12, 16);
            var rng = new System.Random(number * 31);
            for (int i = 0; i < 22; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, y = (float)rng.NextDouble() * 1.7f - 0.85f, r = Mathf.Sqrt(1f - y * y), size = 0.02f + 0.045f * (float)rng.NextDouble();
                var n = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                var turn = Quaternion.FromToRotation(Vector3.up, n);
                Blob(shape, 1, middle + Form(n), d => turn * new Vector3(d.x * size, d.y * size * 0.25f, d.z * size * 1.4f), 4, 7);
            }
            foreach (float back in new[] { 0f, 180f })
            {
                // On the curve of the shell, a hair above it.
                Vector3 On(Vector2 p)
                {
                    var n = (Quaternion.Euler(-p.y * 33f + 4f, back - p.x * 40f, 0f) * Vector3.forward).normalized;
                    return middle + Form(n) + n * 0.012f;
                }
                var line = Digits[number];
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    const int bits = 5;
                    for (int b = 0; b < bits; b++)
                    {
                        Vector2 p = Vector2.Lerp(line[i], line[i + 1], b / (float)bits), q = Vector2.Lerp(line[i], line[i + 1], (b + 1.12f) / bits);
                        Vector2 along = (line[i + 1] - line[i]).normalized, aside = new(along.y, -along.x);
                        aside *= 0.13f + 0.03f * Mathf.Sin(i * 2.1f + b * 0.9f);
                        shape.Quad(2, On(p - aside), On(q - aside), On(q + aside), On(p + aside));
                        shape.Quad(2, On(p + aside), On(q + aside), On(q - aside), On(p - aside));
                    }
                }
                foreach (var corner in line) Blob(shape, 2, On(corner), d => d * 0.05f, 4, 6);
            }
            return shape.Build();
        }

        // Straw trodden into a ring two metres across.
        static Mesh Nest()
        {
            var shape = new Shape(2);
            var rng = new System.Random(3);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            for (int i = 0; i < 120; i++)
            {
                float a = i * 2.39996f, r = Next(0.5f, 0.98f), high = 0.3f * (1f - Mathf.Abs(r - 0.76f) / 0.28f);
                Vector3 at = new(Mathf.Cos(a) * r, Mathf.Max(0.02f, Next(0.2f, 1f) * high), Mathf.Sin(a) * r);
                Vector3 way = (Vector3.Cross(Vector3.up, at).normalized + new Vector3(Next(-0.5f, 0.5f), Next(-0.05f, 0.45f), Next(-0.5f, 0.5f))).normalized;
                float length = Next(0.22f, 0.5f);
                shape.Cone(i % 4 == 0 ? 1 : 0, at - way * (length * 0.35f), at + way * length, Next(0.025f, 0.045f), 4);
                shape.Cone(i % 4 == 0 ? 1 : 0, at - way * (length * 0.35f), at - way * length, Next(0.025f, 0.045f), 4);
            }
            return shape.Build();
        }

        // A bronze bell hanging from its own origin, a metre and a quarter deep, with its clapper.
        static Mesh Bell()
        {
            var shape = new Shape(2);
            float[,] line = { { 0.05f, 0f }, { 0.1f, -0.08f }, { 0.28f, -0.16f }, { 0.37f, -0.32f }, { 0.41f, -0.62f }, { 0.5f, -0.9f }, { 0.68f, -1.08f }, { 0.7f, -1.18f } };
            const int sides = 14;
            Vector3 On(int s, float r, float y) { float a = s * Mathf.PI * 2f / sides; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            for (int i = 0; i + 1 < line.GetLength(0); i++)
                for (int s = 0; s < sides; s++)
                {
                    float r0 = line[i, 0], y0 = line[i, 1], r1 = line[i + 1, 0], y1 = line[i + 1, 1];
                    shape.Quad(i is 2 or 6 ? 1 : 0, On(s, r0, y0), On(s + 1, r0, y0), On(s + 1, r1, y1), On(s, r1, y1));
                    shape.Quad(1, On(s + 1, r0 * 0.9f, y0), On(s, r0 * 0.9f, y0), On(s, r1 * 0.9f, y1), On(s + 1, r1 * 0.9f, y1));
                    if (i == line.GetLength(0) - 2) shape.Quad(0, On(s, r1, y1), On(s + 1, r1, y1), On(s + 1, r1 * 0.9f, y1), On(s, r1 * 0.9f, y1));
                }
            Pipe(shape, 1, new[] { new Vector3(0f, -0.2f, 0f), new(0f, -1.1f, 0f) }, new[] { 0.035f, 0.035f }, 6);
            Blob(shape, 1, new Vector3(0f, -1.18f, 0f), n => n * 0.13f, 6, 9);
            Pipe(shape, 1, new[] { new Vector3(0f, 0.22f, 0f), new(0f, -0.05f, 0f) }, new[] { 0.045f, 0.06f }, 6);
            return shape.Build();
        }

        // A stone plinth a metre high with a gold claw on top, open and waiting to hold something round.
        static Mesh Socket()
        {
            var shape = new Shape(3);
            void Drum(int m, float r0, float y0, float r1, float y1, int sides = 8)
            {
                var rings = new List<Vector3[]>();
                foreach (var (r, y) in new[] { (r0, y0), (r1, y1) })
                {
                    var ring = new Vector3[sides];
                    for (int s = 0; s < sides; s++) { float a = -s * Mathf.PI * 2f / sides; ring[s] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
                    rings.Add(ring);
                }
                shape.Tube(rings, _ => m);
            }
            Drum(1, 0.62f, -0.4f, 0.58f, 0.14f);
            Drum(0, 0.48f, 0.12f, 0.36f, 0.8f);
            Drum(1, 0.48f, 0.78f, 0.52f, 0.94f);
            Drum(2, 0.3f, 0.9f, 0.34f, 1f, 12);
            for (int i = 0; i < 5; i++)
            {
                var turn = Quaternion.Euler(0f, i * 72f, 0f);
                Pipe(shape, 2, new[] { turn * new Vector3(0.28f, 0.96f, 0f), turn * new Vector3(0.44f, 1.12f, 0f), turn * new Vector3(0.45f, 1.34f, 0f), turn * new Vector3(0.33f, 1.52f, 0f) }, new[] { 0.06f, 0.055f, 0.045f, 0.012f }, 6);
            }
            return shape.Build();
        }

        // Two leaning posts and a beam to hang it from, three and a half metres high.
        static Mesh BellPost()
        {
            var shape = new Shape(2);
            foreach (float x in new[] { -1f, 1f })
            {
                Pipe(shape, 0, new[] { new Vector3(x * 1.35f, -0.4f, 0f), new(x * 1.2f, 1.6f, 0f), new(x * 1.12f, 3.55f, 0f) }, new[] { 0.17f, 0.14f, 0.12f }, 7);
                Pipe(shape, 0, new[] { new Vector3(x * 1.17f, 2.5f, 0f), new(x * 0.5f, 3.35f, 0f) }, new[] { 0.08f, 0.08f }, 6);
                Pipe(shape, 1, new[] { new Vector3(x * 1.21f, 1.28f, 0f), new(x * 1.2f, 1.46f, 0f) }, new[] { 0.18f, 0.18f }, 7);
                foreach (float z in new[] { -1f, 1f })
                    Pipe(shape, 0, new[] { new Vector3(x * 1.28f, 0.9f, 0f), new(x * 1.34f, -0.3f, z * 0.62f) }, new[] { 0.08f, 0.09f }, 6);
            }
            Pipe(shape, 0, new[] { new Vector3(-1.6f, 3.34f, 0f), new(0f, 3.42f, 0f), new(1.6f, 3.36f, 0f) }, new[] { 0.13f, 0.15f, 0.13f }, 7);
            Pipe(shape, 1, new[] { new Vector3(-0.12f, 3.42f, 0f), new(0.12f, 3.42f, 0f) }, new[] { 0.2f, 0.2f }, 8);
            return shape.Build();
        }
    }
}
