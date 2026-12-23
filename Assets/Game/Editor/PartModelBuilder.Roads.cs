using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>What there is on the Basin's roads: springy mushrooms, bursting pods on stalks, and a millstone to hide behind.</summary>
    static partial class PartModelBuilder
    {
        const string RoadOut = "Assets/Game/Art/LivingArsenal/Roads/";

        [MenuItem("Roguelike/Build Road Models")]
        static void BuildRoads()
        {
            Directory.CreateDirectory(RoadOut);
            AssetDatabase.Refresh();
            var cap = Paint("Road_cap", "FF4F8B");
            var capDark = Paint("Road_capDark", "B92A6B");
            var spot = Paint("Road_spot", "FFE27A");
            var gill = Paint("Road_gill", "FFC9D8");
            var stem = Paint("Road_stem", "FFF0D8");
            var pod = Paint("Road_pod", "F0412E");
            var podDark = Paint("Road_podDark", "A81F2C");
            var podGlow = Paint("Road_podGlow", "FFB02E");
            var leaf = Paint("Road_leaf", "2FA36B");
            var leafDark = Paint("Road_leafDark", "1B6E57");
            var stone = Paint("Road_stone", "E9BE86");
            var stoneDark = Paint("Road_stoneDark", "B07E56");
            var iron = Paint("Road_iron", "5C6277");
            string old = outFolder;
            outFolder = RoadOut;
            try
            {
                Save("Road_Cap", SpringCap(), cap, capDark, spot, gill, stem);
                Save("Road_Pod", BurstPod(), pod, podDark, podGlow, leaf);
                Save("Road_Stalk", PodStalk(), leaf, leafDark);
                Save("Road_Wheel", Millstone(), stone, stoneDark, iron);
                Save("Elite_Horn", CatchingHorn(), Paint("Elite_brass", "FFC23C"), Paint("Elite_brassDark", "B8701E"), Paint("Elite_dark", "3A1430"), Paint("Elite_strap", "5B3322"));
                Save("Road_Slab", PavingSlab(), stone, stoneDark);
                var wood = Paint("Road_wood", "A4632F");
                var woodDark = Paint("Road_woodDark", "6E3A22");
                var cloth = Paint("Road_cloth", "E8DCC2");
                var gold = Paint("Road_gold", "FFC23C");
                Save("Road_Cart", BuriedCart(false), wood, woodDark, iron, cloth, gold);
                Save("Road_CartBroken", BuriedCart(true), wood, woodDark, iron, cloth, gold);
                var paint = Paint("Road_pumpPaint", "2FA39A");
                var paintDark = Paint("Road_pumpDark", "1D6B70");
                var brass = Paint("Road_brass", "FFC04A");
                var dial = Paint("Road_dial", "FFF6E2");
                var red = Paint("Road_red", "D93C3C");
                Save("Road_Pump", PumpBody(), paint, paintDark, stone, stoneDark, brass, dial, red);
                Save("Road_Valve", PumpValve(), red, brass);
                Save("Road_Shield", ManholeCover(), iron, Paint("Road_ironLight", "8A93AC"), brass);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        // A fat mushroom just over a metre tall and nearly four across, with rings round it like a trampoline.
        static Mesh SpringCap()
        {
            const int cap = 0, dark = 1, spot = 2, gill = 3, stem = 4, around = 28;
            var shape = new Shape(5);
            Pipe(shape, stem, new[] { new Vector3(0f, -0.3f, 0f), new(0f, 0.05f, 0f), new(0f, 0.35f, 0f), new(0f, 0.62f, 0f) }, new[] { 1.05f, 0.92f, 0.74f, 0.8f }, 14);
            Pipe(shape, gill, new[] { new Vector3(0f, 0.5f, 0f), new(0f, 0.6f, 0f) }, new[] { 0.9f, 1.72f }, around);
            // The top in bands: a rolled lip, then rings up to a dip in the middle where people land.
            float[,] line = { { 1.72f, 0.56f }, { 1.95f, 0.64f }, { 2f, 0.76f }, { 1.86f, 0.9f }, { 1.55f, 1.02f }, { 1.38f, 1.055f }, { 1f, 1.1f }, { 0.82f, 1.105f }, { 0.4f, 1.08f }, { 0.02f, 1.06f } };
            Vector3 On(int i, int s) { float a = -s * Mathf.PI * 2f / around; return new Vector3(Mathf.Cos(a) * line[i, 0], line[i, 1], Mathf.Sin(a) * line[i, 0]); }
            for (int i = 0; i + 1 < line.GetLength(0); i++)
                for (int s = 0; s < around; s++)
                    shape.Quad(i == 4 || i == 6 ? dark : cap, On(i, s), On(i, s + 1), On(i + 1, s + 1), On(i + 1, s));
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2f / 9f, r = i % 2 == 0 ? 1.72f : 1.2f, y = i % 2 == 0 ? 0.95f : 1.07f, size = i % 2 == 0 ? 0.17f : 0.13f;
                var at = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                var turn = Quaternion.FromToRotation(Vector3.up, new Vector3(Mathf.Cos(a) * (i % 2 == 0 ? 0.9f : 0.1f), 1f, Mathf.Sin(a) * (i % 2 == 0 ? 0.9f : 0.1f)));
                Blob(shape, spot, at, n => turn * new Vector3(n.x * size, n.y * 0.045f, n.z * size), 5, 9);
            }
            return shape.Build();
        }

        // A red pod a metre and a half long about its middle, splitting along its seams, with its cap of leaves at the top.
        static Mesh BurstPod()
        {
            const int skin = 0, dark = 1, glow = 2, leaf = 3, sides = 12;
            var shape = new Shape(4);
            float[,] line = { { -0.86f, 0.03f }, { -0.68f, 0.26f }, { -0.36f, 0.5f }, { 0f, 0.58f }, { 0.32f, 0.47f }, { 0.56f, 0.26f }, { 0.66f, 0.12f } };
            Vector3 On(int i, int s)
            {
                float a = -s * Mathf.PI * 2f / sides, r = line[i, 1] * (s % 3 == 0 ? 0.86f : 1.04f);
                return new Vector3(Mathf.Cos(a) * r, line[i, 0], Mathf.Sin(a) * r);
            }
            for (int i = 0; i + 1 < line.GetLength(0); i++)
                for (int s = 0; s < sides; s++)
                    shape.Quad(i < 1 ? dark : skin, On(i, s), On(i, s + 1), On(i + 1, s + 1), On(i + 1, s));
            for (int k = 0; k < 4; k++)
            {
                // What's inside shows through the seams.
                float a = -k * 3 * Mathf.PI * 2f / sides;
                Vector3 Seam(float y, float r) => new(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                Pipe(shape, glow, new[] { Seam(-0.6f, 0.27f), Seam(-0.34f, 0.44f), Seam(0f, 0.515f), Seam(0.3f, 0.42f), Seam(0.48f, 0.3f) }, new[] { 0.015f, 0.05f, 0.065f, 0.05f, 0.015f }, 6);
            }
            for (int k = 0; k < 5; k++)
            {
                float a = k * Mathf.PI * 2f / 5f;
                Vector3 out_ = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Pipe(shape, leaf, new[] { new Vector3(0f, 0.66f, 0f), out_ * 0.24f + Vector3.up * 0.68f, out_ * 0.46f + Vector3.up * 0.5f, out_ * 0.58f + Vector3.up * 0.3f }, new[] { 0.07f, 0.09f, 0.06f, 0.01f }, 5);
            }
            Pipe(shape, leaf, new[] { new Vector3(0f, 0.62f, 0f), new(0f, 0.95f, 0f) }, new[] { 0.09f, 0.06f }, 6);
            return shape.Build();
        }

        // A stalk growing from the roadside and hooking over: from the ground at zero to (3.4, 6, 0).
        static Mesh PodStalk()
        {
            var shape = new Shape(2);
            var points = new List<Vector3>();
            var thick = new List<float>();
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                points.Add(new Vector3(3.4f * Mathf.Pow(t, 2.6f) - 0.55f * Mathf.Sin(t * Mathf.PI), -0.2f + 6.9f * Mathf.Sin(t * 1.85f) / Mathf.Sin(1.85f) * (1f - 0.1f * t), 0.12f * Mathf.Sin(t * 7f)));
                thick.Add(Mathf.Lerp(0.26f, 0.07f, t));
            }
            // Ends exactly where the pod starts.
            Vector3 off = new Vector3(3.4f, 6f, 0f) - points[^1];
            for (int i = 0; i < points.Count; i++) points[i] += off * (i / (float)(points.Count - 1));
            Pipe(shape, 0, points.ToArray(), thick.ToArray(), 8);
            for (int k = 0; k < 7; k++)
            {
                float a = k * 0.9f + 0.3f, long_ = 1.1f + 0.5f * Mathf.Sin(k * 2.3f);
                Vector3 out_ = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Pipe(shape, k % 2, new[] { Vector3.zero, out_ * (0.35f * long_) + Vector3.up * (0.55f * long_), out_ * (0.8f * long_) + Vector3.up * (0.7f * long_), out_ * (1.25f * long_) + Vector3.up * (0.42f * long_) }, new[] { 0.1f, 0.17f, 0.13f, 0.01f }, 5);
            }
            foreach (int i in new[] { 5, 9, 12 })
            {
                Vector3 at = points[i], out_ = new Vector3(i % 2 == 0 ? 0.5f : -0.6f, 0.35f, i % 2 == 0 ? 0.7f : -0.6f).normalized;
                Pipe(shape, 1, new[] { at, at + out_ * 0.35f, at + out_ * 0.7f + Vector3.down * 0.05f, at + out_ * 0.95f + Vector3.down * 0.25f }, new[] { 0.05f, 0.12f, 0.09f, 0.01f }, 5);
            }
            return shape.Build();
        }

        // Three metres of old paving, in five cracked pieces, a hand high.
        static Mesh PavingSlab()
        {
            var shape = new Shape(2);
            float[] cuts = { -1.5f, -0.45f, 0.6f, 1.5f };
            for (int x = 0; x < 3; x++)
                for (int z = 0; z < 3; z++)
                {
                    if (x == 2 && z == 0) continue;   // that one's gone
                    float lift = 0.13f + 0.03f * Mathf.Sin(x * 2.1f + z * 3.7f), gap = 0.035f;
                    Vector3 a = new(cuts[x] + gap, 0f, cuts[z] + gap), b = new(cuts[x + 1] - gap, 0f, cuts[z + 1] - gap), tip = new(0.02f * Mathf.Sin(x * 5f + z), 0f, 0.02f * Mathf.Cos(z * 4f + x));
                    Vector3 P(float px, float pz, bool top) => new(px, top ? lift + tip.x * px + tip.z * pz : -0.2f, pz);
                    float c = 0.07f;
                    shape.Quad((x + z) % 3 == 0 ? 1 : 0, P(a.x + c, a.z + c, true), P(a.x + c, b.z - c, true), P(b.x - c, b.z - c, true), P(b.x - c, a.z + c, true));
                    Vector3[] outer = { P(a.x, a.z, false), P(a.x, b.z, false), P(b.x, b.z, false), P(b.x, a.z, false) }, inner = { P(a.x + c, a.z + c, true), P(a.x + c, b.z - c, true), P(b.x - c, b.z - c, true), P(b.x - c, a.z + c, true) };
                    for (int k = 0; k < 4; k++)
                    {
                        int j = (k + 1) % 4;
                        Vector3 m0 = new(outer[k].x, inner[k].y - 0.06f, outer[k].z), m1 = new(outer[j].x, inner[j].y - 0.06f, outer[j].z);
                        shape.Quad(1, outer[k], outer[j], m1, m0);
                        shape.Quad(0, m0, m1, inner[j], inner[k]);
                    }
                }
            return shape.Build();
        }

        // A trader's cart up to its axles in sand, a cover over hoops and a chest showing. Broken, it's open, and everybody's gold is out.
        static Mesh BuriedCart(bool broken)
        {
            const int wood = 0, dark = 1, iron = 2, cloth = 3, gold = 4;
            var shape = new Shape(5);
            for (int i = 0; i < 5; i++)
            {
                if (broken && i is 1 or 3 && broken) continue;
                float x = -0.72f + 0.36f * i;
                Beam(shape, i % 2 == 0 ? wood : dark, new Vector3(x, 0.32f, -1.35f), new Vector3(x + (broken ? 0.05f * i : 0f), 0.32f + (broken ? 0.12f * (i - 2) : 0f), 1.35f), 0.33f, 0.07f, Vector3.up);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                if (!broken || s < 0f) for (int k = 0; k < 2; k++) Beam(shape, k == 0 ? wood : dark, new Vector3(s * 0.92f, 0.5f + 0.27f * k, -1.4f), new Vector3(s * 0.98f, 0.5f + 0.27f * k, 1.4f), 0.07f, 0.24f, Vector3.up);
                // Wheels, half under.
                var hub = new Vector3(s * 1.14f, 0.16f, -0.75f);
                var turn = broken && s > 0f ? Quaternion.Euler(0f, 20f, 62f) : Quaternion.identity;
                if (broken && s > 0f) hub += new Vector3(0.7f, -0.02f, 0.4f);
                var rim = new List<Vector3>();
                for (int i = 0; i <= 18; i++) { float a = i * Mathf.PI * 2f / 18f; rim.Add(hub + turn * new Vector3(0f, Mathf.Sin(a) * 0.66f, Mathf.Cos(a) * 0.66f)); }
                Pipe(shape, dark, rim.ToArray(), rim.Select(_ => 0.065f).ToArray(), 6);
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI * 2f / 8f; Pipe(shape, wood, new[] { hub, hub + turn * new Vector3(0f, Mathf.Sin(a) * 0.64f, Mathf.Cos(a) * 0.64f) }, new[] { 0.04f, 0.032f }, 5); }
                Blob(shape, iron, hub, n => n * 0.11f, 5, 8);
            }
            Beam(shape, dark, new Vector3(-0.3f, 0.2f, 1.3f), new Vector3(-0.55f, 0.75f, 2.9f), 0.09f, 0.09f, Vector3.right);
            Beam(shape, dark, new Vector3(0.3f, 0.2f, 1.3f), new Vector3(0.5f, 0.05f, 2.8f), 0.09f, 0.09f, Vector3.right);
            if (!broken)
            {
                // The cover, over three hoops, sagging.
                Vector3 On(int i, float z) { float a = Mathf.Lerp(-8f, 188f, i / 12f) * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a) * 0.98f, 0.95f + Mathf.Sin(a) * (0.95f - 0.09f * Mathf.Abs(Mathf.Sin(z * 2.6f))), z); }
                float[] zs = { -1.3f, -0.7f, -0.1f, 0.5f, 1.05f };
                for (int i = 0; i < 12; i++)
                    for (int k = 0; k + 1 < zs.Length; k++)
                    {
                        shape.Quad(cloth, On(i, zs[k]), On(i, zs[k + 1]), On(i + 1, zs[k + 1]), On(i + 1, zs[k]));
                        shape.Quad(cloth, On(i + 1, zs[k]), On(i + 1, zs[k + 1]), On(i, zs[k + 1]), On(i, zs[k]));
                    }
                foreach (float z in new[] { -1.3f, -0.1f, 1.05f }) { var hoop = new List<Vector3>(); for (int i = 0; i <= 12; i++) hoop.Add(On(i, z)); Pipe(shape, dark, hoop.ToArray(), hoop.Select(_ => 0.035f).ToArray(), 5); }
                Beam(shape, wood, new Vector3(-0.35f, 0.56f, 1.12f), new Vector3(0.35f, 0.56f, 1.12f), 0.42f, 0.4f, Vector3.up);
                foreach (float x in new[] { -0.28f, 0.28f }) Beam(shape, gold, new Vector3(x, 0.565f, 0.895f), new Vector3(x, 0.565f, 1.345f), 0.06f, 0.42f, Vector3.up);
            }
            else
            {
                Blob(shape, cloth, new Vector3(-1.5f, 0.1f, 0.4f), n => new Vector3(n.x * 0.7f, n.y * 0.14f + 0.05f * Mathf.Sin(n.x * 9f), n.z * 0.95f), 7, 12);
                Beam(shape, wood, new Vector3(0.25f, 0.22f, 1.75f), new Vector3(0.95f, 0.22f, 1.95f), 0.42f, 0.36f, Vector3.up);
                var rng = new System.Random(3);
                for (int i = 0; i < 34; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = 0.25f + 1.1f * (float)rng.NextDouble();
                    Vector3 at = new(0.6f + Mathf.Cos(a) * r, 0.05f + 0.35f * Mathf.Max(0f, 0.6f - r), 2f + Mathf.Sin(a) * r);
                    var lie = Quaternion.Euler(50f * (float)rng.NextDouble() - 25f, i * 40f, 50f * (float)rng.NextDouble() - 25f);
                    Pipe(shape, gold, new[] { at, at + lie * Vector3.up * 0.025f }, new[] { 0.075f, 0.075f }, 8);
                }
                for (int i = 0; i < 5; i++) { float a = i * 1.35f; Vector3 at = new(Mathf.Cos(a) * 1.9f, 0.08f, Mathf.Sin(a) * 1.7f); Beam(shape, i % 2 == 0 ? wood : dark, at, at + new Vector3(Mathf.Sin(a * 2f) * 0.8f, 0.12f, Mathf.Cos(a * 2f) * 0.8f), 0.2f, 0.06f, Vector3.up); }
            }
            return shape.Build();
        }

        // An old pump facing +Z: a tank on a plinth with a dial, a pipe up to the aqueduct behind it, and a spout over a trough.
        static Mesh PumpBody()
        {
            const int paint = 0, dark = 1, stone = 2, stoneDark = 3, brass = 4, dial = 5, red = 6;
            var shape = new Shape(7);
            Beam(shape, stone, new Vector3(-1f, 0f, -0.05f), new Vector3(1f, 0f, -0.05f), 1.5f, 0.5f, Vector3.up);
            Beam(shape, stoneDark, new Vector3(-0.82f, 0.28f, -0.05f), new Vector3(0.82f, 0.28f, -0.05f), 1.2f, 0.12f, Vector3.up);
            Pipe(shape, paint, new[] { new Vector3(0f, 0.3f, 0f), new(0f, 0.42f, 0f), new(0f, 1.95f, 0f), new(0f, 2.2f, 0f), new(0f, 2.36f, 0f) }, new[] { 0.62f, 0.55f, 0.55f, 0.42f, 0.12f }, 18);
            foreach (float y in new[] { 0.5f, 1.12f, 1.86f }) Pipe(shape, dark, new[] { new Vector3(0f, y - 0.05f, 0f), new(0f, y + 0.05f, 0f) }, new[] { 0.6f, 0.6f }, 18);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                foreach (float y in new[] { 0.5f, 1.86f }) Blob(shape, brass, new Vector3(Mathf.Sin(a) * 0.6f, y, Mathf.Cos(a) * 0.6f), n => n * 0.036f, 4, 6);
            }
            // The dial, well into the red.
            Vector3 face = new(0f, 1.52f, 0.53f);
            Pipe(shape, brass, new[] { face, face + Vector3.forward * 0.09f }, new[] { 0.25f, 0.25f }, 16);
            Pipe(shape, dial, new[] { face + Vector3.forward * 0.09f, face + Vector3.forward * 0.1f }, new[] { 0.205f, 0.2f }, 16);
            Vector3 mid = face + Vector3.forward * 0.112f;
            for (int i = 0; i < 4; i++) { float a = (-40f - 25f * i) * Mathf.Deg2Rad; Blob(shape, red, mid + new Vector3(-Mathf.Sin(a) * 0.15f, Mathf.Cos(a) * 0.15f, 0f), n => new Vector3(n.x * 0.026f, n.y * 0.026f, n.z * 0.01f), 4, 6); }
            Pipe(shape, dark, new[] { mid, mid + new Vector3(0.12f, 0.03f, 0f) }, new[] { 0.018f, 0.006f }, 5);
            // Pipework: up and back to the arches, the spout, and the stub the wheel's on.
            Pipe(shape, dark, new[] { new Vector3(-0.25f, 1.7f, -0.35f), new(-0.3f, 1.9f, -0.75f), new(-0.3f, 2.6f, -0.95f), new(-0.3f, 6.2f, -1.05f), new(-0.3f, 6.9f, -1.5f), new(-0.3f, 7.1f, -4.6f) }, new[] { 0.15f, 0.16f, 0.16f, 0.16f, 0.17f, 0.16f }, 10);
            foreach (float y in new[] { 2.9f, 4.4f, 5.8f }) Pipe(shape, brass, new[] { new Vector3(-0.3f, y - 0.07f, -0.99f), new(-0.3f, y + 0.07f, -0.99f) }, new[] { 0.215f, 0.215f }, 10);
            Pipe(shape, brass, new[] { new Vector3(0f, 1.2f, 0.45f), new(0f, 1.24f, 0.85f), new(0f, 1.2f, 1.08f), new(0f, 1.02f, 1.18f), new(0f, 0.92f, 1.19f) }, new[] { 0.12f, 0.105f, 0.105f, 0.105f, 0.14f }, 10);
            Pipe(shape, dark, new[] { new Vector3(0.5f, 1.35f, 0f), new(0.74f, 1.35f, 0f) }, new[] { 0.11f, 0.07f }, 8);
            // The trough.
            foreach (var (a, b, w) in new[] { (new Vector3(-0.8f, 0.24f, 0.92f), new Vector3(0.8f, 0.24f, 0.92f), 0.14f), (new Vector3(-0.8f, 0.24f, 1.72f), new Vector3(0.8f, 0.24f, 1.72f), 0.14f), (new Vector3(-0.75f, 0.24f, 0.95f), new Vector3(-0.75f, 0.24f, 1.7f), 0.14f), (new Vector3(0.75f, 0.24f, 0.95f), new Vector3(0.75f, 0.24f, 1.7f), 0.14f) })
                Beam(shape, stone, a, b, w, 0.54f, Vector3.up);
            Beam(shape, stoneDark, new Vector3(-0.7f, 0.1f, 1.32f), new Vector3(0.7f, 0.1f, 1.32f), 0.7f, 0.12f, Vector3.up);
            return shape.Build();
        }

        // A wheel to turn, half a metre across, facing +Z.
        static Mesh PumpValve()
        {
            var shape = new Shape(2);
            var rim = new List<Vector3>();
            for (int i = 0; i <= 20; i++) { float a = i * Mathf.PI * 2f / 20f; rim.Add(new Vector3(Mathf.Cos(a) * 0.36f, Mathf.Sin(a) * 0.36f, 0.05f)); }
            Pipe(shape, 0, rim.ToArray(), rim.Select(_ => 0.045f).ToArray(), 7);
            for (int i = 0; i < 5; i++) { float a = i * Mathf.PI * 2f / 5f; Pipe(shape, 0, new[] { new Vector3(0f, 0f, 0.04f), new(Mathf.Cos(a) * 0.35f, Mathf.Sin(a) * 0.35f, 0.05f) }, new[] { 0.04f, 0.028f }, 6); }
            Blob(shape, 1, new Vector3(0f, 0f, 0.06f), n => new Vector3(n.x * 0.09f, n.y * 0.09f, n.z * 0.06f), 6, 10);
            return shape.Build();
        }

        // A manhole cover two crabs wide in a crab's own units, facing +Z, waffled like they are, with a dent in it.
        static Mesh ManholeCover()
        {
            const int iron = 0, light = 1, brass = 2, around = 28;
            const float r = 0.92f;
            var shape = new Shape(3);
            Pipe(shape, iron, new[] { new Vector3(0f, 0f, -0.06f), new(0f, 0f, 0.04f), new(0f, 0f, 0.07f) }, new[] { r, r, r * 0.95f }, around);
            var rim = new List<Vector3>();
            for (int i = 0; i <= around; i++) { float a = i * Mathf.PI * 2f / around; rim.Add(new Vector3(Mathf.Cos(a) * r * 0.95f, Mathf.Sin(a) * r * 0.95f, 0.05f)); }
            Pipe(shape, light, rim.ToArray(), rim.Select(_ => 0.05f).ToArray(), 6);
            for (int x = -3; x <= 3; x++)
                for (int y = -3; y <= 3; y++)
                {
                    var at = new Vector3(x * 0.23f + (y & 1) * 0.115f, y * 0.21f, 0.07f);
                    if (new Vector2(at.x, at.y).magnitude > r * 0.78f) continue;
                    Blob(shape, light, at, n => new Vector3(n.x * 0.085f, n.y * 0.07f, n.z * 0.045f), 4, 6);
                }
            foreach (float x in new[] { -1f, 1f }) Pipe(shape, brass, new[] { new Vector3(x * 0.55f, -0.14f, 0.08f), new(x * 0.58f, -0.07f, 0.17f), new(x * 0.58f, 0.07f, 0.17f), new(x * 0.55f, 0.14f, 0.08f) }, new[] { 0.032f, 0.03f, 0.03f, 0.032f }, 6);
            return shape.Build();
        }

        // The horn off a gramophone, opening towards +Z from its middle, on a strap. As wide as whoever wears it.
        static Mesh CatchingHorn()
        {
            const int brass = 0, dark = 1, inside = 2, strap = 3, around = 20;
            var shape = new Shape(4);
            float[,] line = { { -0.55f, 0.1f }, { -0.35f, 0.13f }, { -0.1f, 0.2f }, { 0.14f, 0.34f }, { 0.32f, 0.56f }, { 0.42f, 0.86f } };
            // Fluted at the lip.
            Vector3 On(int i, int s, float off) { float a = s * Mathf.PI * 2f / around, r = (line[i, 1] + off) * (1f + 0.05f * (i / 5f) * Mathf.Cos(a * 10f)); return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, line[i, 0]); }
            for (int i = 0; i + 1 < line.GetLength(0); i++)
                for (int s = 0; s < around; s++)
                {
                    shape.Quad((s / 2) % 2 == 0 ? brass : dark, On(i, s, 0f), On(i, s + 1, 0f), On(i + 1, s + 1, 0f), On(i + 1, s, 0f));
                    shape.Quad(i < 3 ? inside : brass, On(i, s + 1, -0.025f), On(i, s, -0.025f), On(i + 1, s, -0.025f), On(i + 1, s + 1, -0.025f));
                }
            var lip = new List<Vector3>();
            for (int s = 0; s <= around; s++) lip.Add(On(5, s, -0.01f));
            Pipe(shape, dark, lip.ToArray(), lip.Select(_ => 0.035f).ToArray(), 5);
            Blob(shape, inside, new Vector3(0f, 0f, -0.4f), n => n * 0.11f, 5, 8);
            Pipe(shape, strap, new[] { new Vector3(0f, -0.1f, -0.5f), new(0f, -0.35f, -0.62f), new(0f, -0.62f, -0.5f) }, new[] { 0.06f, 0.07f, 0.05f }, 6);
            return shape.Build();
        }

        // A millstone on its edge, facing +Z, half a hand into the ground.
        static Mesh Millstone()
        {
            const int stone = 0, dark = 1, iron = 2, around = 26;
            const float r = 1.2f, hole = 0.24f, thick = 0.24f, up = 1.05f;
            var shape = new Shape(3);
            float Rim(int s) => r * (1f + 0.018f * Mathf.Sin(s * 5.1f)) * ((s % around) is 4 or 5 or 17 ? 0.93f : 1f);
            Vector3 On(int s, float far, float z) { float a = s * Mathf.PI * 2f / around; return new Vector3(Mathf.Cos(a) * far, up + Mathf.Sin(a) * far, z); }
            for (int s = 0; s < around; s++)
            {
                float a = Rim(s), b = Rim(s + 1);
                shape.Quad(dark, On(s, a, thick * 0.8f), On(s, a, -thick * 0.8f), On(s + 1, b, -thick * 0.8f), On(s + 1, b, thick * 0.8f));
                foreach (float z in new[] { 1f, -1f })
                {
                    void Face(int m, float r0, float z0, float r1, float z1, float n0, float n1)
                    {
                        Vector3 p = On(s, r0, z0 * z), q = On(s + 1, n0, z0 * z), t = On(s + 1, n1, z1 * z), u = On(s, r1, z1 * z);
                        if (z > 0f) shape.Quad(m, p, q, t, u); else shape.Quad(m, q, p, u, t);
                    }
                    Face(stone, a, thick * 0.8f, a * 0.93f, thick, b, b * 0.93f);
                    Face(s % 4 == 0 ? dark : stone, a * 0.93f, thick, 0.52f, thick, b * 0.93f, 0.52f);   // grooves
                    Face(iron, 0.52f, thick, 0.5f, thick + 0.05f, 0.52f, 0.5f);
                    Face(iron, 0.5f, thick + 0.05f, hole, thick + 0.05f, 0.5f, hole);
                }
                shape.Quad(dark, On(s, hole, -thick), On(s, hole, thick), On(s + 1, hole, thick), On(s + 1, hole, -thick));
            }
            // Sand drifted against its foot.
            Blob(shape, dark, new Vector3(0.1f, -0.05f, 0f), n => new Vector3(n.x * 1f, n.y * 0.17f, n.z * 0.52f), 6, 12);
            return shape.Build();
        }
    }
}
