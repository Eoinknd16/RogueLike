using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// The Pack Thief's things: a sandworm's rig in a striped jersey, with a mask and somebody's pack put on it as two
    /// more bones; the lumps and the hole he makes; and what he throws.
    /// </summary>
    static partial class PartModelBuilder
    {
        [MenuItem("Roguelike/Build Pack Thief Models")]
        static void BuildThief()
        {
            Directory.CreateDirectory(ToadOut);
            AssetDatabase.Refresh();
            var pale = Paint("Thief_pale", "FFF3DC");
            var paleDark = Paint("Thief_paleDark", "E3D2B2");
            var ink = Paint("Thief_ink", "2B2840");
            var inkLight = Paint("Thief_inkLight", "3D3A5C");
            var skin = Paint("Thief_skin", "A85F78");
            var skinDark = Paint("Thief_skinDark", "7C3F5C");
            var spine = Paint("Thief_spine", "C4473C");
            var brass = Paint("Thief_brass", "FFC23C");
            var brassDark = Paint("Thief_brassDark", "C07E1E");
            var mask = Paint("Thief_mask", "14101C");
            var canvas = Paint("Thief_canvas", "C98643");
            var canvasDark = Paint("Thief_canvasDark", "8E5526");
            var strap = Paint("Thief_strap", "5B3322");
            var roll = Paint("Thief_roll", "2F9E95");
            var iron = Paint("Thief_iron", "5C6277");
            var glass = Paint("Thief_glass", "8FD6E0");
            var patch = Paint("Thief_patch", "D8574A");
            var sand = Paint("Thief_sand", "C9661F");
            var sandDark = Paint("Thief_sandDark", "8C3D17");
            var dark = Paint("Thief_dark", "2A0F14");

            string old = outFolder;
            outFolder = ToadOut;
            try
            {
                var packPaint = new[] { canvas, canvasDark, strap, roll, iron, brass, patch, pale };
                Save("Thief_Mask", ThiefMask(), mask);
                Save("Thief_Pack", ThiefPack(false), packPaint);
                Save("Thief_PackSplit", ThiefPack(true), packPaint);
                Save("Thief_Straps", ThiefStraps(), strap, brass);
                Save("Thief_Mound", SandMound(), sand, sandDark);
                Save("Thief_Hole", SandHole(), sand, dark);
                Save("Thief_Pan", JunkPan(), iron, mask, strap);
                Save("Thief_Boot", JunkBoot(), canvasDark, mask, brass);
                Save("Thief_Jug", JunkJug(), roll, pale, mask);
                Save("Thief_Bucket", JunkBucket(), glass, iron, mask);
            }
            finally { outFolder = old; }

            var worm = AssetDatabase.LoadAllAssetsAtPath(Creatures + "Sandworm_Rig.asset").OfType<CreatureRig>().First();
            foreach (var (name, pack) in new[] { ("Thief_Rig", "Thief_Pack"), ("Thief_RigSplit", "Thief_PackSplit") })
            {
                Repaint(worm, name, m => m);
                var rig = AssetDatabase.LoadAssetAtPath<CreatureRig>(ToadOut + name + ".asset");
                foreach (var part in rig.parts)
                {
                    bool segment = part.bone.StartsWith("WormSegment"), light = segment && (part.bone[^1] - '0') % 2 == 0, drill = part.bone == "Drill";
                    part.materials = part.materials.Select(m =>
                    {
                        string n = m.name;
                        if (segment) return n.EndsWith("rustDark") ? spine : n.EndsWith("frogBelly") || n.EndsWith("sandyL") ? light ? pale : ink : light ? paleDark : inkLight;
                        if (drill) return n.EndsWith("orangeFish") ? brass : brassDark;
                        return n.EndsWith("cast") ? skin : n.EndsWith("edge") ? skinDark : m;
                    }).ToArray();
                }
                void Wear(string model, string bone)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ToadOut + model + ".prefab");
                    int on = rig.parts.FindIndex(p => p.bone == bone);
                    rig.parts.Add(new CreatureRig.Part
                    {
                        bone = model, parent = on, pivot = rig.parts[on].pivot, reach = Vector3.zero,
                        mesh = prefab.GetComponent<MeshFilter>().sharedMesh, materials = prefab.GetComponent<MeshRenderer>().sharedMaterials,
                    });
                }
                Wear("Thief_Mask", "Head");
                Wear(pack, "WormSegment_2");
                Wear("Thief_Straps", "WormSegment_2");
                EditorUtility.SetDirty(rig);
            }
            AssetDatabase.SaveAssets();
        }

        // Where the worm's eyes are, in its own units.
        static readonly Vector3 WormEye = new(0.25f, 1.37f, 0.53f);

        // A burglar's mask, knotted behind.
        static Mesh ThiefMask()
        {
            var shape = new Shape(1);
            // One band across both eyes, which stick out through it: dipped over the drill, swept up to a point at each
            // end, and wrapped back along the head.
            Blob(shape, 0, new Vector3(0f, WormEye.y - 0.03f, WormEye.z - 0.03f), n =>
            {
                float far = Mathf.Abs(n.x), tall = 0.2f - 0.055f * Mathf.Pow(1f - far, 2f) - 0.05f * Mathf.Pow(far, 4f);
                return new Vector3(n.x * 0.5f, n.y * tall + 0.07f * Mathf.Pow(far, 3f) - 0.02f, n.z * 0.085f - 0.24f * far * far * far);
            }, 12, 28);
            // Round the back of the head.
            var band = new List<Vector3>();
            var thick = new List<float>();
            for (int i = 0; i <= 18; i++)
            {
                float a = Mathf.Lerp(-118f, 118f, i / 18f) * Mathf.Deg2Rad;
                band.Add(new Vector3(Mathf.Sin(a) * 0.4f, 1.33f + 0.04f * Mathf.Cos(a), 0.4f - Mathf.Cos(a) * 0.4f));
                thick.Add(0.055f);
            }
            Pipe(shape, 0, band.ToArray(), thick.ToArray(), 7);
            Blob(shape, 0, new Vector3(0f, 1.4f, -0.02f), n => new Vector3(n.x * 0.1f, n.y * 0.075f, n.z * 0.07f), 6, 9);
            foreach (float x in new[] { -1f, 1f })
                Pipe(shape, 0, new[] { new Vector3(x * 0.03f, 1.39f, -0.04f), new(x * 0.12f, 1.42f, -0.18f), new(x * 0.2f, 1.33f, -0.32f), new(x * 0.31f, 1.35f, -0.45f) }, new[] { 0.03f, 0.055f, 0.06f, 0.012f }, 6);
            return shape.Build();
        }

        // Somebody's pack, bulging, on a worm's back: a bedroll, a pan, a lantern, patches and a boot sticking out.
        // Split, one side has burst and everything's coming out. Its flat side is against him, towards +Z.
        static Mesh ThiefPack(bool split)
        {
            const int canvas = 0, under = 1, strap = 2, roll = 3, iron = 4, brass = 5, patch = 6, pale = 7;
            var shape = new Shape(8);
            var mid = new Vector3(0f, 0.83f, -0.72f);
            var half = new Vector3(0.42f, 0.44f, 0.27f);
            // A cushion: nearly a box, with bulges.
            Vector3 Cushion(Vector3 n)
            {
                float P(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), 0.62f);
                float bulge = 1f + 0.05f * Mathf.Sin(n.x * 7f + n.y * 5f) + (n.y < 0f ? 0.1f * -n.y : 0f);
                var p = new Vector3(P(n.x) * half.x, P(n.y) * half.y, P(n.z) * half.z) * bulge;
                if (split && n.x > 0.1f && n.y < 0.55f) p += new Vector3(-0.2f, -0.06f, 0.05f) * Mathf.Clamp01((n.x - 0.1f) * 1.6f);   // caved in
                return p;
            }
            Blob(shape, canvas, mid, Cushion, 13, 20);
            // The flap over the top, and its two straps.
            Blob(shape, under, mid + new Vector3(0f, 0.27f, -0.05f), n => new Vector3(Mathf.Sign(n.x) * Mathf.Pow(Mathf.Abs(n.x), 0.6f) * 0.43f, n.y * (n.y > 0f ? 0.2f : 0.24f), n.z * 0.3f), 9, 18);
            foreach (float x in new[] { -0.2f, 0.2f })
            {
                Pipe(shape, strap, new[] { mid + new Vector3(x, 0.46f, 0.02f), mid + new Vector3(x, 0.42f, -0.24f), mid + new Vector3(x, 0.16f, -0.36f), mid + new Vector3(x, -0.1f, -0.33f) }, new[] { 0.03f, 0.036f, 0.036f, 0.03f }, 6);
                Blob(shape, brass, mid + new Vector3(x, 0.04f, -0.36f), n => new Vector3(n.x * 0.055f, n.y * 0.055f, n.z * 0.03f), 5, 8);
            }
            // The bedroll on top.
            Vector3 up = mid + new Vector3(0f, 0.56f, -0.02f);
            Pipe(shape, roll, new[] { up + Vector3.left * 0.5f, up + Vector3.left * 0.48f, up + Vector3.right * 0.48f, up + Vector3.right * 0.5f }, new[] { 0.1f, 0.135f, 0.135f, 0.1f }, 12);
            foreach (float x in new[] { -1f, 1f })
            {
                Pipe(shape, pale, new[] { up + new Vector3(x * 0.49f, 0f, 0f), up + new Vector3(x * 0.512f, 0f, 0f) }, new[] { 0.07f, 0.06f }, 10);
                Pipe(shape, strap, new[] { up + new Vector3(x * 0.27f - 0.02f, 0f, 0f), up + new Vector3(x * 0.27f + 0.02f, 0f, 0f) }, new[] { 0.148f, 0.148f }, 12);
            }
            // Patches.
            Blob(shape, patch, mid + new Vector3(-0.17f, -0.2f, -0.27f), n => new Vector3(n.x * 0.11f, n.y * 0.1f, n.z * 0.035f), 5, 8);
            Blob(shape, pale, mid + new Vector3(-0.42f, 0.02f, -0.02f), n => new Vector3(n.x * 0.03f, n.y * 0.1f, n.z * 0.1f), 5, 8);
            // The pan down one side.
            Vector3 pan = mid + new Vector3(-0.5f, -0.16f, -0.02f);
            Pipe(shape, iron, new[] { pan + Vector3.right * 0.03f, pan, pan + Vector3.left * 0.045f }, new[] { 0.14f, 0.165f, 0.185f }, 14);
            Pipe(shape, under, new[] { pan + Vector3.left * 0.045f, pan + Vector3.left * 0.05f }, new[] { 0.155f, 0.15f }, 14);
            Pipe(shape, iron, new[] { pan + new Vector3(-0.02f, 0.15f, 0f), pan + new Vector3(0f, 0.42f, 0.02f) }, new[] { 0.028f, 0.034f }, 6);
            if (!split)
            {
                // A lantern on the other side, and a boot out of the top.
                Vector3 lamp = mid + new Vector3(0.51f, -0.12f, -0.02f);
                Pipe(shape, iron, new[] { lamp + Vector3.up * 0.2f, lamp + Vector3.up * 0.13f, lamp + Vector3.up * 0.11f }, new[] { 0.02f, 0.085f, 0.09f }, 8);
                Pipe(shape, brass, new[] { lamp + Vector3.up * 0.11f, lamp, lamp + Vector3.down * 0.09f }, new[] { 0.065f, 0.082f, 0.065f }, 8);
                Pipe(shape, iron, new[] { lamp + Vector3.down * 0.09f, lamp + Vector3.down * 0.13f }, new[] { 0.09f, 0.08f }, 8);
                Boot(shape, under, strap, brass, mid + new Vector3(0.24f, 0.5f, -0.2f), Quaternion.Euler(-150f, 40f, 12f), 0.95f);
            }
            else
            {
                // Torn edges, and what's on its way out.
                for (int i = 0; i < 9; i++)
                {
                    float a = i * Mathf.PI * 2f / 9f;
                    Vector3 rim = mid + new Vector3(0.24f, 0f + Mathf.Sin(a) * 0.25f - 0.06f, Mathf.Cos(a) * 0.19f - 0.02f);
                    shape.Cone(under, rim, rim + new Vector3(0.17f + 0.05f * (i % 2), Mathf.Sin(a) * 0.13f, Mathf.Cos(a) * 0.12f), 0.075f, 4);
                }
                Boot(shape, under, strap, brass, mid + new Vector3(0.3f, -0.05f, -0.02f), Quaternion.Euler(20f, 95f, 30f), 1f);
                Blob(shape, pale, mid + new Vector3(0.32f, 0.12f, 0.06f), n => new Vector3(n.x * 0.16f, n.y * 0.08f, n.z * 0.1f), 6, 9);
                Blob(shape, roll, mid + new Vector3(0.34f, -0.24f, -0.06f), n => new Vector3(n.x * 0.13f, n.y * 0.07f, n.z * 0.12f), 6, 9);
                Blob(shape, patch, mid + new Vector3(0.24f, 0f, -0.14f), n => n * 0.11f, 6, 9);
            }
            return shape.Build();
        }

        // What keeps it on him.
        static Mesh ThiefStraps()
        {
            var shape = new Shape(2);
            foreach (var (y, wide, deep, z, slope) in new[] { (0.98f, 0.45f, 0.41f, -0.02f, 0.12f), (0.6f, 0.475f, 0.43f, -0.2f, -0.06f) })
            {
                var ring = new List<Vector3>();
                var thick = new List<float>();
                for (int i = 0; i <= 26; i++)
                {
                    float a = i / 26f * Mathf.PI * 2f;
                    ring.Add(new Vector3(Mathf.Sin(a) * wide, y - slope * Mathf.Cos(a), z + Mathf.Cos(a) * deep));
                    thick.Add(0.042f);
                }
                Pipe(shape, 0, ring.ToArray(), thick.ToArray(), 6);
                Blob(shape, 1, new Vector3(0f, y - slope, z + deep + 0.02f), n => new Vector3(n.x * 0.085f, n.y * 0.075f, n.z * 0.04f), 6, 9);
            }
            return shape.Build();
        }

        // A heap of sand a metre across, cracked where it's been pushed up from below.
        static Mesh SandMound()
        {
            var shape = new Shape(2);
            Blob(shape, 0, Vector3.zero, n =>
            {
                float r = 0.5f * (1f + 0.12f * Mathf.Sin(Mathf.Atan2(n.z, n.x) * 5f) + 0.06f * Mathf.Sin(Mathf.Atan2(n.z, n.x) * 9f + 1f));
                return new Vector3(n.x * r, n.y * (n.y > 0f ? 0.36f + 0.05f * Mathf.Sin(n.x * 9f + n.z * 6f) : 0.08f), n.z * r);
            }, 9, 16);
            var rng = new System.Random(4);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.39996f, r = 0.16f + 0.3f * (float)rng.NextDouble(), size = 0.06f + 0.07f * (float)rng.NextDouble();
                var at = new Vector3(Mathf.Cos(a) * r, 0.34f * Mathf.Sqrt(Mathf.Max(0f, 1f - r * r * 3.4f)), Mathf.Sin(a) * r);
                Blob(shape, i % 3 == 0 ? 1 : 0, at, n => new Vector3(n.x * size, n.y * size * 0.8f, n.z * size), 5, 6);
            }
            return shape.Build();
        }

        // The hole he comes out of: a ring of thrown-up sand a metre across, dark in the middle.
        static Mesh SandHole()
        {
            var shape = new Shape(2);
            Blob(shape, 1, new Vector3(0f, 0.045f, 0f), n => new Vector3(n.x * 0.4f, n.y * 0.03f, n.z * 0.4f), 5, 18);
            const int lumps = 15;
            for (int i = 0; i < lumps; i++)
            {
                float a = i * Mathf.PI * 2f / lumps, big = 0.105f + 0.035f * Mathf.Sin(i * 4.7f), r = 0.42f + 0.03f * Mathf.Sin(i * 2.9f);
                Blob(shape, 0, new Vector3(Mathf.Cos(a) * r, 0.02f, Mathf.Sin(a) * r), n => new Vector3(n.x * big * 1.15f, n.y * big * (1f + 0.3f * Mathf.Sin(i * 3f)), n.z * big * 1.15f), 6, 8);
            }
            return shape.Build();
        }

        // ---------- everybody's things, each about 40 centimetres ----------

        static Mesh JunkPan()
        {
            var shape = new Shape(3);
            Pipe(shape, 0, new[] { Vector3.zero, new Vector3(0f, 0.02f, 0f), new(0f, 0.07f, 0f) }, new[] { 0.17f, 0.2f, 0.23f }, 16);
            Pipe(shape, 1, new[] { new Vector3(0f, 0.07f, 0f), new(0f, 0.074f, 0f) }, new[] { 0.2f, 0.195f }, 16);
            Pipe(shape, 0, new[] { new Vector3(0f, 0.05f, 0.2f), new(0f, 0.08f, 0.33f) }, new[] { 0.022f, 0.026f }, 6);
            Pipe(shape, 2, new[] { new Vector3(0f, 0.08f, 0.32f), new(0f, 0.09f, 0.5f) }, new[] { 0.03f, 0.036f }, 7);
            return shape.Build();
        }

        static void Boot(Shape shape, int leather, int sole, int buckle, Vector3 at, Quaternion turn, float size)
        {
            Vector3 On(float x, float y, float z) => at + turn * (new Vector3(x, y, z) * size);
            Pipe(shape, leather, new[] { On(0f, 0.32f, -0.02f), On(0f, 0.3f, -0.02f), On(0f, 0.14f, 0f), On(0f, 0.085f, 0.05f), On(0f, 0.075f, 0.15f), On(0f, 0.065f, 0.2f) }, new[] { 0.1f * size, 0.092f * size, 0.082f * size, 0.088f * size, 0.08f * size, 0.045f * size }, 10);
            Blob(shape, sole, On(0f, 0.012f, 0.08f), n => turn * (new Vector3(n.x * 0.085f, n.y * 0.025f, n.z * 0.17f) * size), 5, 10);
            Pipe(shape, sole, new[] { On(0f, 0.27f, -0.02f), On(0f, 0.245f, -0.02f) }, new[] { 0.1f * size, 0.098f * size }, 10);
            Blob(shape, buckle, On(0.09f, 0.257f, 0.02f), n => n * (0.03f * size), 4, 6);
        }

        static Mesh JunkBoot()
        {
            var shape = new Shape(3);
            Boot(shape, 0, 1, 2, new Vector3(0f, -0.12f, -0.05f), Quaternion.identity, 1.1f);
            return shape.Build();
        }

        static Mesh JunkJug()
        {
            var shape = new Shape(3);
            Pipe(shape, 0, new[] { new Vector3(0f, -0.2f, 0f), new(0f, -0.17f, 0f), new(0f, -0.04f, 0f), new(0f, 0.08f, 0f), new(0f, 0.15f, 0f), new(0f, 0.22f, 0f) }, new[] { 0.09f, 0.12f, 0.17f, 0.13f, 0.065f, 0.085f }, 14);
            Pipe(shape, 1, new[] { new Vector3(0f, -0.065f, 0f), new(0f, -0.02f, 0f) }, new[] { 0.174f, 0.174f }, 14);
            Pipe(shape, 2, new[] { new Vector3(0f, 0.22f, 0f), new(0f, 0.224f, 0f) }, new[] { 0.062f, 0.06f }, 12);
            Pipe(shape, 0, new[] { new Vector3(0.06f, 0.18f, 0f), new(0.17f, 0.17f, 0f), new(0.2f, 0.07f, 0f), new(0.14f, 0f, 0f) }, new[] { 0.022f, 0.024f, 0.024f, 0.022f }, 6);
            return shape.Build();
        }

        static Mesh JunkBucket()
        {
            var shape = new Shape(3);
            Pipe(shape, 0, new[] { new Vector3(0f, -0.15f, 0f), new(0f, 0.12f, 0f) }, new[] { 0.12f, 0.17f }, 14);
            foreach (float y in new[] { -0.1f, 0.12f }) Pipe(shape, 1, new[] { new Vector3(0f, y - 0.014f, 0f), new(0f, y + 0.014f, 0f) }, new[] { 0.135f + (y > 0f ? 0.045f : 0f), 0.135f + (y > 0f ? 0.045f : 0f) }, 14);
            Pipe(shape, 2, new[] { new Vector3(0f, 0.134f, 0f), new(0f, 0.138f, 0f) }, new[] { 0.155f, 0.15f }, 14);
            var hoop = new List<Vector3>();
            for (int i = 0; i <= 10; i++) { float a = Mathf.PI * i / 10f; hoop.Add(new Vector3(Mathf.Cos(a) * 0.175f, 0.12f + Mathf.Sin(a) * 0.16f, Mathf.Sin(a) * 0.07f)); }
            Pipe(shape, 1, hoop.ToArray(), hoop.Select(_ => 0.013f).ToArray(), 5);
            return shape.Build();
        }
    }
}
