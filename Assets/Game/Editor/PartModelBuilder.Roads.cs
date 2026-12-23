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
