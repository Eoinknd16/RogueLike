using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>What there is in the Hollowroot: flowers that listen, singers, horns, a very yellow beetle, and the Shepherd.</summary>
    static partial class PartModelBuilder
    {
        [MenuItem("Roguelike/Build Hollowroot Models")]
        static void BuildRoot()
        {
            Directory.CreateDirectory(OuterOut);
            AssetDatabase.Refresh();
            var root = Paint("Root_root", "7A3F2C");
            var rootDark = Paint("Root_rootDark", "4A2430");
            var moss = Paint("Root_moss", "4FBF62");
            var mossDark = Paint("Root_mossDark", "1F7F63");
            var petal = Paint("Root_petal", "FF5FA2");
            var petalPale = Paint("Root_petalPale", "FFC2DC");
            var yellow = Paint("Root_yellow", "FFD24A");
            var teal = Paint("Root_teal", "24C2B4");
            var bone = Paint("Root_bone", "FFF0D2");
            var black = Paint("Root_black", "1E1226");
            var soil = Paint("Root_soil", "5B3A34");
            var straw = Paint("Root_straw", "E9B94E");
            var strawDark = Paint("Root_strawDark", "B47A2C");
            var sack = Paint("Root_sack", "C99A6B");
            var red = Paint("Root_red", "D9364B");
            var blue = Paint("Root_blue", "5A8CFF");

            // The pollen beetle: an acid beetle that's been in the flowers.
            var rig = AssetDatabase.LoadAllAssetsAtPath(Creatures + "Acid_Beetle_Rig.asset").OfType<CreatureRig>().First();
            var fluff = Paint("Pollen_fluff", "FFD84F");
            var fluffDark = Paint("Pollen_fluffDark", "E59A2B");
            var cream = Paint("Pollen_cream", "FFF3C4");
            Repaint(rig, "Pollen_Beetle_Rig", m =>
                m.name.EndsWith("_coral") ? fluff : m.name.EndsWith("coralLight") ? cream : m.name.EndsWith("_red") ? fluffDark : m.name.EndsWith("greenGlow") ? cream : m.name.EndsWith("rust") || m.name.EndsWith("rustp") ? fluffDark : m);

            string old = outFolder;
            outFolder = OuterOut;
            try
            {
                Save("Ear_Stalk", EarStalk(), mossDark, moss, root);
                Save("Ear_Horn", EarHorn(), petal, petalPale, mossDark, yellow);
                Save("Ear_Stump", EarStump(), mossDark, moss, petalPale);
                Save("Song_Flower", SongFlower(), petal, petalPale, mossDark, moss, black);
                Save("Song_Post", SongPost(), root, rootDark, blue, yellow, bone, black);
                Save("Horn_Stand", HornStand(), root, rootDark, moss);
                Save("Horn_Bell", HornBell(), teal, yellow, petalPale, mossDark);
                Save("Horn_Plug", HornPlug(), moss, mossDark, petal);
                Save("Shepherd_Body", ShepherdBody(), mossDark, moss, bone, black, root, rootDark, petal);
                Save("Shepherd_Arm", ShepherdArm(), root, rootDark, moss);
                Save("Shepherd_Mound", ShepherdMound(), soil, moss, mossDark, bone);
                Save("Shepherd_Sprout", ShepherdSprout(), moss, petal, yellow);
                Save("Shepherd_Puppet", ShepherdPuppet(), sack, straw, strawDark, rootDark, black, red, moss);
                Save("Shepherd_PuppetArm", ShepherdPuppetArm(), sack, straw, rootDark, red);
                Save("Shepherd_Thorns", ShepherdThorns(), rootDark, root, red);
                Save("Shepherd_Vine", ShepherdVine(), root, moss);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        static void Leaf(Shape shape, int material, Vector3 at, Vector3 along, Vector3 up, float length, float wide)
        {
            // Thick enough to have two sides.
            along = along.normalized;
            Vector3 side = Vector3.Cross(up, along).normalized, n = Vector3.Cross(along, side).normalized;
            var rings = new List<Vector3[]>();
            const int steps = 6;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps, w = wide * Mathf.Sin(Mathf.Pow(u, 0.7f) * Mathf.PI) + 0.012f, droop = -0.35f * u * u * length;
                Vector3 mid = at + along * (u * length) + n * droop;
                rings.Add(new[] { mid + side * w, mid + n * 0.035f, mid - side * w, mid - n * 0.02f });
            }
            shape.Tube(rings, _ => material);
        }

        // A bent stem to a metre and a half, with two leaves. The horn goes on the top of it.
        static Mesh EarStalk()
        {
            var shape = new Shape(3);
            Pipe(shape, 0, new[] { new Vector3(0.05f, -0.2f, -0.05f), new(-0.06f, 0.5f, -0.08f), new(0.05f, 1.05f, -0.05f), new(0f, 1.5f, 0f) }, new[] { 0.13f, 0.09f, 0.075f, 0.085f }, 8);
            Leaf(shape, 1, new Vector3(-0.03f, 0.32f, -0.05f), new Vector3(-1f, 0.7f, 0.2f), Vector3.up, 0.95f, 0.2f);
            Leaf(shape, 1, new Vector3(0f, 0.5f, -0.05f), new Vector3(0.9f, 0.8f, -0.4f), Vector3.up, 0.8f, 0.17f);
            Leaf(shape, 0, new Vector3(0f, 0.1f, 0f), new Vector3(0.2f, 0.5f, 1f), Vector3.up, 0.7f, 0.16f);
            for (int i = 0; i < 5; i++) { float a = i * 1.26f; Pipe(shape, 2, new[] { new Vector3(0f, 0.08f, 0f), new(Mathf.Cos(a) * 0.3f, 0.02f, Mathf.Sin(a) * 0.3f), new(Mathf.Cos(a) * 0.52f, -0.12f, Mathf.Sin(a) * 0.52f) }, new[] { 0.07f, 0.05f, 0.02f }, 6); }
            return shape.Build();
        }

        // An ear and a flower at once: a fluted trumpet facing +Z, a metre and a bit across.
        static Mesh EarHorn()
        {
            const int petal = 0, pale = 1, green = 2, yellow = 3, around = 24;
            var shape = new Shape(4);
            float[,] line = { { -0.42f, 0.07f }, { -0.25f, 0.13f }, { -0.02f, 0.2f }, { 0.18f, 0.34f }, { 0.31f, 0.54f }, { 0.34f, 0.76f } };
            Vector3 On(int i, int s, float off)
            {
                float a = s * Mathf.PI * 2f / around, k = i / 5f, r = (line[i, 1] + off) * (1f + 0.17f * k * k * Mathf.Cos(a * 6f));
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, line[i, 0] + 0.09f * k * k * Mathf.Cos(a * 6f));
            }
            for (int i = 0; i < 5; i++)
                for (int s = 0; s < around; s++)
                {
                    shape.Quad(i == 0 ? green : petal, On(i, s, 0f), On(i, s + 1, 0f), On(i + 1, s + 1, 0f), On(i + 1, s, 0f));
                    shape.Quad(s % 4 == 0 && i > 1 ? petal : pale, On(i, s + 1, -0.03f), On(i, s, -0.03f), On(i + 1, s, -0.03f), On(i + 1, s + 1, -0.03f));
                }
            for (int s = 0; s < around; s++) shape.Quad(petal, On(5, s, 0f), On(5, s + 1, 0f), On(5, s + 1, -0.03f), On(5, s, -0.03f));
            // Hairs that feel for a sound.
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f + 0.3f;
                Vector3 dir = new(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Pipe(shape, yellow, new[] { dir * 0.08f + Vector3.forward * -0.1f, dir * 0.14f + Vector3.forward * 0.3f, dir * 0.24f + Vector3.forward * 0.52f }, new[] { 0.018f, 0.014f, 0.01f }, 5);
                Blob(shape, yellow, dir * 0.25f + Vector3.forward * 0.54f, n => n * 0.035f, 5, 7);
            }
            Blob(shape, green, new Vector3(0f, 0f, -0.42f), n => n * 0.11f, 6, 9);
            return shape.Build();
        }

        static Mesh EarStump()
        {
            var shape = new Shape(3);
            Pipe(shape, 0, new[] { new Vector3(0.05f, -0.2f, -0.05f), new(-0.03f, 0.26f, -0.06f), new(0f, 0.42f, -0.02f) }, new[] { 0.13f, 0.095f, 0.09f }, 8);
            Blob(shape, 2, new Vector3(0f, 0.43f, -0.02f), n => new Vector3(n.x * 0.075f, n.y * 0.03f, n.z * 0.075f), 4, 8);
            Leaf(shape, 1, new Vector3(-0.02f, 0.18f, -0.05f), new Vector3(-1f, 0.4f, 0.2f), Vector3.up, 0.7f, 0.15f);
            Leaf(shape, 1, new Vector3(0f, 0.2f, 0f), new Vector3(0.8f, 0.4f, 0.6f), Vector3.up, 0.6f, 0.14f);
            return shape.Build();
        }

        // Shut like a tulip, as big as somebody crouching, with a mouth in the front of it facing +Z.
        static Mesh SongFlower()
        {
            const int petal = 0, pale = 1, green = 2, moss = 3, black = 4;
            var shape = new Shape(5);
            Pipe(shape, green, new[] { new Vector3(0f, -0.2f, 0f), new(0f, 0.15f, 0f), new(0f, 0.3f, 0f) }, new[] { 0.3f, 0.2f, 0.36f }, 10);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f + Mathf.PI / 6f;
                Vector3 dir = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Blob(shape, i % 2 == 0 ? petal : pale, dir * 0.3f + Vector3.up * 0.86f, n =>
                {
                    // Each petal cups the next, and comes to a point.
                    float up = n.y * 0.66f, in_ = 0.16f * Mathf.Max(0f, n.y);
                    Vector3 side = Vector3.Cross(Vector3.up, dir);
                    return dir * (Vector3.Dot(n, dir) * 0.22f - in_) + side * (Vector3.Dot(n, side) * 0.36f * (1f - 0.55f * Mathf.Max(0f, n.y))) + Vector3.up * up;
                }, 9, 12);
            }
            // Lips.
            Blob(shape, black, new Vector3(0f, 0.86f, 0.44f), n => new Vector3(n.x * 0.19f, n.y * 0.13f, n.z * 0.11f), 7, 12);
            Hoop3(shape, petal, new Vector3(0f, 0.86f, 0.52f), Vector3.forward, 0.19f, 0.06f);
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; Leaf(shape, i % 2 == 0 ? moss : green, new Vector3(0f, 0.08f, 0f), new Vector3(Mathf.Cos(a), 0.3f, Mathf.Sin(a)), Vector3.up, 0.95f, 0.2f); }
            return shape.Build();
        }

        // A stump with a small blue bird on it that's very pleased with itself.
        static Mesh SongPost()
        {
            const int root = 0, dark = 1, blue = 2, yellow = 3, bone = 4, black = 5;
            var shape = new Shape(6);
            Pipe(shape, root, new[] { new Vector3(0f, -0.3f, 0f), new(0.04f, 0.5f, 0f), new(0f, 1.3f, 0f) }, new[] { 0.32f, 0.2f, 0.17f }, 9);
            Blob(shape, bone, new Vector3(0f, 1.3f, 0f), n => new Vector3(n.x * 0.15f, n.y * 0.03f, n.z * 0.15f), 4, 9);
            Pipe(shape, dark, new[] { new Vector3(0.12f, 0.9f, 0f), new(0.45f, 1.15f, 0.05f), new(0.55f, 1.4f, 0.02f) }, new[] { 0.06f, 0.045f, 0.03f }, 6);
            Vector3 b = new(0f, 1.53f, 0f);
            Blob(shape, blue, b, n => new Vector3(n.x * 0.19f, n.y * 0.21f, n.z * 0.23f), 9, 12);
            Blob(shape, bone, b + new Vector3(0f, -0.04f, 0.07f), n => new Vector3(n.x * 0.14f, n.y * 0.15f, n.z * 0.175f), 7, 10);
            shape.Cone(yellow, b + new Vector3(0f, 0.05f, 0.2f), b + new Vector3(0f, 0.09f, 0.37f), 0.05f, 6);
            foreach (float x in new[] { -1f, 1f })
            {
                Blob(shape, black, b + new Vector3(x * 0.1f, 0.1f, 0.175f), n => n * 0.032f, 5, 7);
                Blob(shape, blue, b + new Vector3(x * 0.19f, 0f, -0.03f), n => new Vector3(n.x * 0.05f, n.y * 0.12f, n.z * 0.17f), 6, 9);
                Pipe(shape, yellow, new[] { b + new Vector3(x * 0.06f, -0.18f, 0.03f), b + new Vector3(x * 0.07f, -0.23f, 0.06f) }, new[] { 0.018f, 0.018f }, 5);
            }
            Pipe(shape, blue, new[] { b + new Vector3(0f, 0.02f, -0.18f), b + new Vector3(0f, 0.12f, -0.42f) }, new[] { 0.07f, 0.045f }, 6);
            for (int i = 0; i < 3; i++) shape.Cone(yellow, b + new Vector3((i - 1) * 0.035f, 0.18f, 0f), b + new Vector3((i - 1) * 0.08f, 0.33f - 0.03f * Mathf.Abs(i - 1), -0.05f), 0.028f, 5);
            return shape.Build();
        }

        // Three roots plaited up to two metres and a bit. The horn sits on it.
        static Mesh HornStand()
        {
            var shape = new Shape(3);
            for (int i = 0; i < 3; i++)
            {
                var line = new List<Vector3>();
                var thick = new List<float>();
                for (int k = 0; k <= 9; k++)
                {
                    float u = k / 9f, a = i * Mathf.PI * 2f / 3f + u * 5f, r = Mathf.Lerp(0.85f, 0.16f, Mathf.Pow(u, 0.45f));
                    line.Add(new Vector3(Mathf.Cos(a) * r, u * 2.55f - 0.25f, Mathf.Sin(a) * r));
                    thick.Add(Mathf.Lerp(0.2f, 0.12f, u));
                }
                Pipe(shape, i == 0 ? 1 : 0, line.ToArray(), thick.ToArray(), 8);
            }
            for (int i = 0; i < 5; i++) { float a = i * 1.25f + 0.5f; Leaf(shape, 2, new Vector3(Mathf.Cos(a) * 0.2f, 0.8f + 0.3f * i, Mathf.Sin(a) * 0.2f), new Vector3(Mathf.Cos(a), 0.3f, Mathf.Sin(a)), Vector3.up, 0.55f, 0.13f); }
            return shape.Build();
        }

        // Grown, not made: a great curled trumpet facing +Z, a metre and a half across the mouth.
        static Mesh HornBell()
        {
            const int teal = 0, yellow = 1, pale = 2, green = 3, around = 22;
            var shape = new Shape(4);
            Vector3[] mid = { new(0f, -0.1f, -0.1f), new(0f, 0.12f, -0.5f), new(0f, 0.42f, -0.6f), new(0f, 0.62f, -0.3f), new(0f, 0.6f, 0.1f), new(0f, 0.52f, 0.5f), new(0f, 0.46f, 0.85f), new(0f, 0.44f, 1.05f) };
            float[] wide = { 0.1f, 0.13f, 0.16f, 0.2f, 0.27f, 0.38f, 0.58f, 0.84f };
            Vector3 On(int i, int s, float off)
            {
                Vector3 along = (mid[Mathf.Min(i + 1, mid.Length - 1)] - mid[Mathf.Max(0, i - 1)]).normalized, side = Vector3.right, other = Vector3.Cross(along, side);
                float a = s * Mathf.PI * 2f / around, k = i / 7f;
                return mid[i] + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * ((wide[i] + off) * (1f + 0.09f * k * k * Mathf.Cos(a * 8f)));
            }
            for (int i = 0; i + 1 < mid.Length; i++)
                for (int s = 0; s < around; s++)
                {
                    shape.Quad(i % 2 == 0 ? teal : green, On(i, s, 0f), On(i, s + 1, 0f), On(i + 1, s + 1, 0f), On(i + 1, s, 0f));
                    if (i > 2) shape.Quad(i > 5 ? yellow : pale, On(i, s + 1, -0.04f), On(i, s, -0.04f), On(i + 1, s, -0.04f), On(i + 1, s + 1, -0.04f));
                }
            for (int s = 0; s < around; s++) shape.Quad(yellow, On(7, s, 0f), On(7, s + 1, 0f), On(7, s + 1, -0.04f), On(7, s, -0.04f));
            return shape.Build();
        }

        // Stuffed in the end of it: a ball of leaves with a flower stuck on.
        static Mesh HornPlug()
        {
            var shape = new Shape(3);
            Vector3 at = new(0f, 0.45f, 0.98f);
            Blob(shape, 1, at, n => new Vector3(n.x * 0.72f, n.y * 0.72f, n.z * 0.3f) * (1f + 0.05f * Mathf.Sin(n.x * 9f + n.y * 7f)), 9, 14);
            for (int i = 0; i < 9; i++) { float a = i * Mathf.PI * 2f / 9f; Leaf(shape, 0, at + Vector3.forward * 0.22f, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.25f), Vector3.forward, 0.75f, 0.17f); }
            for (int i = 0; i < 5; i++) { float a = i * Mathf.PI * 0.4f; Blob(shape, 2, at + new Vector3(Mathf.Cos(a) * 0.12f, Mathf.Sin(a) * 0.12f, 0.36f), n => new Vector3(n.x * 0.1f, n.y * 0.1f, n.z * 0.05f), 5, 8); }
            return shape.Build();
        }

        // ---------- the Shepherd ----------

        // A gown of hanging moss with nothing in it but roots, and a bone face with two holes. Feet at zero, facing +Z.
        static Mesh ShepherdBody()
        {
            const int green = 0, moss = 1, bone = 2, black = 3, root = 4, dark = 5, petal = 6;
            var shape = new Shape(7);
            Pipe(shape, dark, new[] { new Vector3(0f, 0.1f, 0f), new(0f, 0.9f, -0.04f), new(0f, 1.7f, -0.02f), new(0f, 2f, 0.04f) }, new[] { 0.5f, 0.4f, 0.24f, 0.12f }, 10);
            for (int row = 0; row < 4; row++)
                for (int i = 0; i < 11; i++)
                {
                    float a = (i + row * 0.5f) * Mathf.PI * 2f / 11f, top = 1.72f - row * 0.4f, r = 0.24f + row * 0.13f;
                    Vector3 dir = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float long_ = 0.72f + 0.16f * ((i * 7 + row * 3) % 4);
                    Pipe(shape, (i + row) % 3 == 0 ? moss : green, new[] { dir * r + Vector3.up * top, dir * (r + 0.1f) + Vector3.up * (top - long_ * 0.55f), dir * (r + 0.13f) + Vector3.up * (top - long_) }, new[] { 0.1f, 0.095f, 0.02f }, 5);
                }
            // Her face, long and pale and a little to one side.
            Vector3 f = new(0f, 2.16f, 0.12f);
            Blob(shape, bone, f, n => new Vector3(n.x * (0.27f - 0.05f * Mathf.Max(0f, -n.y)), n.y * 0.4f, n.z * 0.17f), 11, 15);
            foreach (float x in new[] { -1f, 1f })
            {
                Blob(shape, black, f + new Vector3(x * 0.11f, 0.06f, 0.125f), n => new Vector3(n.x * 0.07f, n.y * 0.11f, n.z * 0.06f), 7, 10);
                // Antlers of root, with a few flowers.
                Vector3 p = f + new Vector3(x * 0.15f, 0.3f, -0.05f);
                Pipe(shape, root, new[] { p, p + new Vector3(x * 0.24f, 0.32f, -0.04f), p + new Vector3(x * 0.3f, 0.72f, 0.02f), p + new Vector3(x * 0.2f, 1f, 0.08f) }, new[] { 0.07f, 0.055f, 0.04f, 0.015f }, 7);
                Pipe(shape, root, new[] { p + new Vector3(x * 0.24f, 0.32f, -0.04f), p + new Vector3(x * 0.52f, 0.46f, 0.05f), p + new Vector3(x * 0.66f, 0.7f, 0.05f) }, new[] { 0.045f, 0.035f, 0.012f }, 6);
                Pipe(shape, root, new[] { p + new Vector3(x * 0.3f, 0.7f, 0.02f), p + new Vector3(x * 0.46f, 0.92f, -0.04f) }, new[] { 0.035f, 0.012f }, 6);
                foreach (var at in new[] { p + new Vector3(x * 0.66f, 0.7f, 0.05f), p + new Vector3(x * 0.2f, 1f, 0.08f) }) Blob(shape, petal, at, n => n * 0.075f, 5, 8);
            }
            Blob(shape, black, f + new Vector3(0f, -0.2f, 0.13f), n => new Vector3(n.x * 0.05f, n.y * 0.075f, n.z * 0.04f), 5, 8);
            Blob(shape, green, f + new Vector3(0f, 0.1f, -0.13f), n => new Vector3(n.x * 0.36f, n.y * 0.42f, n.z * 0.22f), 8, 12);
            // What she's rooted by.
            for (int i = 0; i < 7; i++) { float a = i * Mathf.PI * 2f / 7f; Pipe(shape, root, new[] { new Vector3(Mathf.Cos(a) * 0.25f, 0.3f, Mathf.Sin(a) * 0.25f), new(Mathf.Cos(a) * 0.6f, 0.12f, Mathf.Sin(a) * 0.6f), new(Mathf.Cos(a) * 0.95f, -0.1f, Mathf.Sin(a) * 0.95f) }, new[] { 0.1f, 0.07f, 0.02f }, 6); }
            return shape.Build();
        }

        // Hangs down from the shoulder, longer than it ought to be, with four twigs for fingers.
        static Mesh ShepherdArm()
        {
            const int root = 0, dark = 1, moss = 2;
            var shape = new Shape(3);
            Vector3 elbow = new(0.05f, -0.62f, -0.05f), wrist = new(0f, -1.22f, 0.12f);
            Pipe(shape, root, new[] { Vector3.zero, elbow, wrist }, new[] { 0.09f, 0.065f, 0.055f }, 7);
            Blob(shape, dark, elbow, n => n * 0.085f, 5, 8);
            for (int i = 0; i < 4; i++) Pipe(shape, dark, new[] { wrist, wrist + new Vector3((i - 1.5f) * 0.09f, -0.2f, 0.08f), wrist + new Vector3((i - 1.5f) * 0.12f, -0.42f, 0.02f) }, new[] { 0.035f, 0.025f, 0.008f }, 5);
            for (int i = 0; i < 4; i++) Pipe(shape, moss, new[] { Vector3.Lerp(Vector3.zero, elbow, 0.2f + i * 0.22f), Vector3.Lerp(Vector3.zero, elbow, 0.2f + i * 0.22f) + new Vector3(0.03f, -0.34f, -0.06f) }, new[] { 0.06f, 0.012f }, 5);
            return shape.Build();
        }

        static Mesh ShepherdMound()
        {
            const int soil = 0, moss = 1, green = 2, bone = 3;
            var shape = new Shape(4);
            Blob(shape, soil, new Vector3(0f, -0.1f, 0f), n => new Vector3(n.x * 1.5f, n.y * 0.86f, n.z * 1.45f) * (1f + 0.04f * Mathf.Sin(n.x * 7f + n.z * 5f)), 10, 18);
            Blob(shape, moss, new Vector3(0.05f, 0.1f, -0.05f), n => new Vector3(n.x * 1.2f, n.y * 0.72f, n.z * 1.15f) * (1f + 0.07f * Mathf.Sin(n.x * 6f) * Mathf.Cos(n.z * 7f)), 9, 16);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f + 0.2f, s = 0.16f + 0.05f * (i * 3 % 4);
                Blob(shape, i % 3 == 0 ? bone : soil, new Vector3(Mathf.Cos(a) * 1.4f, 0.04f, Mathf.Sin(a) * 1.35f), n => new Vector3(n.x * s, n.y * s * 0.7f, n.z * s), 5, 8);
            }
            for (int i = 0; i < 9; i++) { float a = i * 0.7f, r = 0.5f + 0.5f * (i % 3) / 2f; Vector3 at = new(Mathf.Cos(a) * r, 0.72f - 0.3f * r * r, Mathf.Sin(a) * r); Leaf(shape, green, at, new Vector3(Mathf.Cos(a) * 0.4f, 1f, Mathf.Sin(a) * 0.4f), new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), 0.4f, 0.05f); }
            return shape.Build();
        }

        static Mesh ShepherdSprout()
        {
            var shape = new Shape(3);
            Vector3 at = new(0.05f, 0.75f, -0.05f);
            Pipe(shape, 0, new[] { at, at + new Vector3(0.04f, 0.25f, 0f), at + new Vector3(0f, 0.46f, 0.04f) }, new[] { 0.035f, 0.028f, 0.022f }, 6);
            Leaf(shape, 0, at + Vector3.up * 0.14f, new Vector3(-1f, 0.5f, 0f), Vector3.up, 0.32f, 0.08f);
            Leaf(shape, 0, at + Vector3.up * 0.2f, new Vector3(1f, 0.6f, 0.3f), Vector3.up, 0.3f, 0.07f);
            for (int i = 0; i < 5; i++) { float a = i * Mathf.PI * 0.4f; Blob(shape, 1, at + new Vector3(Mathf.Cos(a) * 0.09f, 0.49f, 0.04f + Mathf.Sin(a) * 0.09f), n => new Vector3(n.x * 0.075f, n.y * 0.04f, n.z * 0.075f), 5, 8); }
            Blob(shape, 2, at + new Vector3(0f, 0.52f, 0.04f), n => n * 0.05f, 5, 8);
            return shape.Build();
        }

        // A scarecrow on a root: a sack for a body, a sack for a head, and buttons. Feet (there aren't any) at zero.
        static Mesh ShepherdPuppet()
        {
            const int sack = 0, straw = 1, strawDark = 2, dark = 3, black = 4, red = 5, moss = 6;
            var shape = new Shape(7);
            Pipe(shape, dark, new[] { new Vector3(0f, -0.3f, 0f), new(0.05f, 0.5f, 0f), new(0f, 1.1f, 0f) }, new[] { 0.12f, 0.09f, 0.08f }, 7);
            Blob(shape, sack, new Vector3(0f, 1.35f, 0f), n => new Vector3(n.x * 0.42f, n.y * 0.56f, n.z * 0.32f) * (1f + 0.04f * Mathf.Sin(n.y * 9f)), 9, 13);
            // Straw out of the bottom, and out of the neck.
            for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; Vector3 d = new(Mathf.Cos(a), 0f, Mathf.Sin(a)); Pipe(shape, i % 2 == 0 ? straw : strawDark, new[] { d * 0.2f + Vector3.up * 0.95f, d * 0.36f + Vector3.up * 0.66f, d * 0.42f + Vector3.up * (0.36f + 0.05f * (i % 3)) }, new[] { 0.07f, 0.055f, 0.012f }, 5); }
            for (int i = 0; i < 9; i++) { float a = i * Mathf.PI * 2f / 9f; Vector3 d = new(Mathf.Cos(a), 0f, Mathf.Sin(a)); Pipe(shape, straw, new[] { d * 0.12f + Vector3.up * 1.88f, d * 0.32f + Vector3.up * 1.76f }, new[] { 0.045f, 0.01f }, 5); }
            Vector3 h = new(0.02f, 2.18f, 0.02f);
            Blob(shape, sack, h, n => new Vector3(n.x * 0.31f, n.y * 0.33f, n.z * 0.29f), 9, 13);
            Blob(shape, black, h + new Vector3(-0.12f, 0.05f, 0.25f), n => new Vector3(n.x * 0.075f, n.y * 0.075f, n.z * 0.035f), 5, 9);
            Blob(shape, red, h + new Vector3(0.12f, 0.03f, 0.25f), n => new Vector3(n.x * 0.055f, n.y * 0.055f, n.z * 0.035f), 5, 9);
            // Stitched up to stop it saying anything.
            for (int i = 0; i < 5; i++) Beam(shape, black, h + new Vector3(-0.12f + i * 0.06f, -0.09f, 0.268f - 0.02f * Mathf.Abs(i - 2)), h + new Vector3(-0.12f + i * 0.06f, -0.17f, 0.255f - 0.02f * Mathf.Abs(i - 2)), 0.02f, 0.02f, Vector3.forward);
            Beam(shape, black, h + new Vector3(-0.15f, -0.13f, 0.25f), h + new Vector3(0.15f, -0.13f, 0.25f), 0.018f, 0.018f, Vector3.up);
            // A hat, of a kind.
            Pipe(shape, strawDark, new[] { h + new Vector3(0f, 0.2f, 0f), h + new Vector3(0f, 0.24f, 0f), h + new Vector3(0f, 0.27f, 0f) }, new[] { 0.5f, 0.52f, 0.3f }, 13);
            Pipe(shape, straw, new[] { h + new Vector3(0f, 0.25f, 0f), h + new Vector3(0.02f, 0.45f, -0.03f), h + new Vector3(0.12f, 0.62f, -0.1f) }, new[] { 0.27f, 0.2f, 0.05f }, 11);
            // Whatever's holding it up.
            Pipe(shape, dark, new[] { new Vector3(0f, 1.8f, -0.24f), new(0f, 1.2f, -0.42f), new(0f, 0.3f, -0.36f), new(0f, -0.2f, -0.2f) }, new[] { 0.05f, 0.07f, 0.075f, 0.08f }, 6);
            for (int i = 0; i < 4; i++) Leaf(shape, moss, new Vector3(0f, 0.6f + i * 0.35f, -0.4f), new Vector3(i % 2 == 0 ? 1f : -1f, 0.4f, -0.5f), Vector3.up, 0.32f, 0.08f);
            return shape.Build();
        }

        // Hangs from the shoulder, with half a rake on the end.
        static Mesh ShepherdPuppetArm()
        {
            const int sack = 0, straw = 1, dark = 2, red = 3;
            var shape = new Shape(4);
            Pipe(shape, sack, new[] { new Vector3(0f, 0.04f, 0f), new(0f, -0.4f, 0f), new(0f, -0.78f, 0.03f) }, new[] { 0.13f, 0.12f, 0.15f }, 8);
            Pipe(shape, red, new[] { new Vector3(0f, -0.66f, 0.02f), new(0f, -0.72f, 0.02f) }, new[] { 0.165f, 0.165f }, 8);
            for (int i = 0; i < 7; i++) { float a = i * Mathf.PI * 2f / 7f; Pipe(shape, straw, new[] { new Vector3(Mathf.Cos(a) * 0.07f, -0.74f, 0.03f + Mathf.Sin(a) * 0.07f), new(Mathf.Cos(a) * 0.17f, -0.95f, 0.03f + Mathf.Sin(a) * 0.17f) }, new[] { 0.04f, 0.01f }, 5); }
            Pipe(shape, dark, new[] { new Vector3(0f, -0.7f, 0.03f), new(0f, -1.12f, 0.05f) }, new[] { 0.035f, 0.035f }, 6);
            Beam(shape, dark, new Vector3(-0.24f, -1.12f, 0.05f), new Vector3(0.24f, -1.12f, 0.05f), 0.07f, 0.06f, Vector3.up);
            for (int i = 0; i < 5; i++) shape.Cone(dark, new Vector3(-0.22f + i * 0.11f, -1.13f, 0.05f), new Vector3(-0.22f + i * 0.11f, -1.4f, 0.16f), 0.03f, 5);
            return shape.Build();
        }

        // Up out of the ground all at once. About three and a half metres across.
        static Mesh ShepherdThorns()
        {
            const int dark = 0, root = 1, red = 2;
            var shape = new Shape(3);
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2f / 8f, r = i == 8 ? 0f : 0.75f + 0.25f * (i % 2), high = i == 8 ? 2.3f : 1.35f + 0.4f * (i % 3) / 2f;
                Vector3 d = new(Mathf.Cos(a), 0f, Mathf.Sin(a)), foot = d * r * 0.6f + Vector3.down * 0.3f, tip = d * (r + 0.55f) + Vector3.up * high;
                Pipe(shape, i % 2 == 0 ? dark : root, new[] { foot, d * (r * 0.8f) + Vector3.up * high * 0.45f, d * (r + 0.3f) + Vector3.up * high * 0.8f, tip }, new[] { 0.2f, 0.15f, 0.08f, 0.012f }, 7);
                shape.Cone(red, tip - (tip - d * (r + 0.3f) - Vector3.up * high * 0.8f).normalized * 0.12f, tip + (d * 0.25f + Vector3.up).normalized * 0.1f, 0.035f, 5);
                shape.Cone(root, d * (r * 0.85f) + Vector3.up * high * 0.5f, d * (r * 0.85f + 0.35f) + Vector3.up * (high * 0.5f + 0.12f), 0.06f, 5);
            }
            return shape.Build();
        }

        // A metre of it, up Y, to be stretched.
        static Mesh ShepherdVine()
        {
            var shape = new Shape(2);
            Pipe(shape, 0, new[] { new Vector3(0f, 0f, 0f), new(0.02f, 0.33f, 0.015f), new(-0.02f, 0.66f, 0f), new(0f, 1f, 0f) }, new[] { 0.1f, 0.12f, 0.11f, 0.1f }, 7);
            Pipe(shape, 1, new[] { new Vector3(0.08f, 0.02f, 0.05f), new(-0.05f, 0.35f, 0.1f), new(-0.1f, 0.65f, -0.04f), new(0.05f, 0.98f, -0.08f) }, new[] { 0.03f, 0.04f, 0.04f, 0.03f }, 5);
            return shape.Build();
        }
    }
}
