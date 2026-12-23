using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// Pip as he was before the surgery, after the cutscene: a plump little thing with a plated back, a leafy tail and
    /// one enormous eye. In pieces, each with its own joint at its origin, so he can blink, look about and wag.
    /// About 0.9 metres tall, facing +Z, feet at zero.
    /// </summary>
    static partial class PartModelBuilder
    {
        const string PipOut = "Assets/Game/Art/LivingArsenal/Pip/";

        [MenuItem("Roguelike/Build Loose Pip Models")]
        static void BuildPip()
        {
            Directory.CreateDirectory(PipOut);
            AssetDatabase.Refresh();
            string old = outFolder;
            outFolder = PipOut;
            try
            {
                var side = Paint("Pip_side", "DB5230");
                var orange = Paint("Pip_orange", "F2783C");
                var bib = Paint("Pip_bib", "F9BC6C");
                var lip = Paint("Pip_lip", "FCAB5C");
                var plate = Paint("Pip_plate", "8E2A40");
                var plateDark = Paint("Pip_plateDark", "571332");
                var rim = Paint("Pip_rim", "D85A62");
                var spot = Paint("Pip_spot", "FF9D70");
                var freckle = Paint("Pip_freckle", "C2461F");
                var mouth = Paint("Pip_mouthline", "571332");
                var fang = Paint("Pip_fang", "FFF3D2");
                var amber = Paint("Pip_amber", "FFC01A");      // its name marks it as an eye, for the looks that drain colour
                var black = Paint("Pip_amber_black", "1B1026");
                var white = Paint("Pip_amber_white", "FFFDF2");
                var seed = Paint("Pip_seed", "FFCB2E");
                var seedDark = Paint("Pip_seedDark", "F09A16");
                Save("Pip_Body", PipBodyMesh(), side, orange, bib, lip, plate, plateDark, spot, freckle, mouth, fang, Paint("Pip_plateLight", "A8384A"));
                Save("Pip_Hood", PipHood(), plate, rim, plateDark);
                Save("Pip_Eye", PipEye(), amber, black, white);
                Save("Pip_Lid", PipLid(), plate, plateDark);
                Save("Pip_ArmL", PipArm(1f), orange, lip);
                Save("Pip_ArmR", PipArm(-1f), orange, lip);
                Save("Pip_Tail", PipTail(), plate, rim, plateDark);
                Save("Pip_Seed", PipSeed(), seed, seedDark);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        // An egg by its half-widths, optionally bent by a function of the direction.
        static void Egg(Shape shape, int material, Vector3 at, Vector3 half, int rings = 12, int sides = 18, System.Func<Vector3, Vector3> bend = null) =>
            Blob(shape, material, at, n => { var p = Vector3.Scale(n, half); return bend != null ? p + bend(n) : p; }, rings, sides);

        static Mesh PipBodyMesh()
        {
            const int side = 0, orange = 1, bib = 2, lip = 3, plate = 4, plateDark = 5, spot = 6, freckle = 7, mouth = 8, fang = 9, plateLight = 10;
            var shape = new Shape(11);

            // The barrel of him, nose to tail.
            float[,] line = { { -0.45f, 0.1f, 0.27f }, { -0.38f, 0.165f, 0.265f }, { -0.25f, 0.235f, 0.27f }, { -0.08f, 0.275f, 0.28f }, { 0.1f, 0.287f, 0.287f }, { 0.26f, 0.27f, 0.29f }, { 0.38f, 0.2f, 0.29f }, { 0.45f, 0.08f, 0.29f } };
            var body = new List<Vector3[]>();
            const int around = 20;
            for (int i = 0; i < line.GetLength(0); i++)
            {
                var ring = new Vector3[around];
                for (int s = 0; s < around; s++)
                {
                    float a = s * Mathf.PI * 2f / around;
                    // Flat underneath, where he sits.
                    ring[s] = new Vector3(Mathf.Sin(a) * line[i, 1] * 1.05f, Mathf.Max(0.035f, line[i, 2] + Mathf.Cos(a) * line[i, 1]), line[i, 0]);
                }
                body.Add(ring);
            }
            shape.Tube(body, _ => side);
            Egg(shape, bib, new Vector3(0f, 0.245f, 0.2f), new Vector3(0.262f, 0.215f, 0.285f));
            // A crease across the bib.
            Pipe(shape, lip, new[] { new Vector3(-0.12f, 0.17f, 0.445f), new(0f, 0.135f, 0.462f), new(0.12f, 0.17f, 0.445f) }, new[] { 0.006f, 0.011f, 0.006f }, 5);

            // Four plates over his back, each tucked under the one before.
            float[,] plates = { { 0.2f, 0f, 0.285f, 0.334f, 0.315f }, { 0.04f, -0.14f, 0.268f, 0.324f, 0.3f }, { -0.1f, -0.28f, 0.244f, 0.294f, 0.285f }, { -0.24f, -0.44f, 0.206f, 0.226f, 0.272f } };
            const int arch = 14;
            for (int k = 0; k < plates.GetLength(0); k++)
            {
                float z0 = plates[k, 0], z1 = plates[k, 1], r0 = plates[k, 2], r1 = plates[k, 3], y = plates[k, 4];
                Vector3 On(int s, float t, float grow)
                {
                    float a = Mathf.Lerp(-88f, 88f, s / (float)arch) * Mathf.Deg2Rad, edge = Mathf.Pow(Mathf.Abs(s / (float)arch * 2f - 1f), 3f);
                    float r = Mathf.Lerp(r0, r1, Mathf.Sin(t * Mathf.PI * 0.5f)) + grow;
                    // The lower corners sweep back.
                    return new Vector3(Mathf.Sin(a) * r * 1.04f, y + Mathf.Cos(a) * r, Mathf.Lerp(z0, z1, t) - 0.035f * edge);
                }
                for (int s = 0; s < arch; s++)
                {
                    for (int t = 0; t < 4; t++) shape.Quad(k % 2 == 0 ? plate : plateLight, On(s, t / 4f, 0f), On(s + 1, t / 4f, 0f), On(s + 1, (t + 1) / 4f, 0f), On(s, (t + 1) / 4f, 0f));
                    shape.Quad(plateDark, On(s, 1f, 0f), On(s + 1, 1f, 0f), On(s + 1, 1f, -0.05f), On(s, 1f, -0.05f));
                }
                foreach (int s in new[] { 0, arch })
                    for (int t = 0; t < 4; t++)
                    {
                        Vector3 a = On(s, t / 4f, 0f), b = On(s, (t + 1) / 4f, 0f), c = On(s, (t + 1) / 4f, -0.045f), d = On(s, t / 4f, -0.045f);
                        if (s == 0) shape.Quad(plateDark, a, b, c, d); else shape.Quad(plateDark, d, c, b, a);
                    }
            }

            foreach (float x in new[] { -1f, 1f })
            {
                // A row of pale dots below the plates.
                for (int i = 0; i < 8; i++)
                {
                    float z = 0.05f - i * 0.055f, r = Mathf.Lerp(0.283f, 0.2f, Mathf.Pow(i / 7f, 1.7f)), size = 0.017f + 0.005f * Mathf.Sin(i * 2.6f);
                    Blob(shape, spot, new Vector3(x * r * 1.05f, 0.215f + 0.012f * Mathf.Sin(i * 1.9f), z), n => new Vector3(n.x * 0.008f, n.y * size * 1.15f, n.z * size), 5, 8);
                }
                // Feet, with three fat toes each.
                foreach (var (at, size) in new[] { (new Vector3(x * 0.17f, 0.055f, 0.24f), 0.082f), (new Vector3(x * 0.21f, 0.06f, -0.15f), 0.095f) })
                {
                    Egg(shape, orange, at, new Vector3(size, size * 0.72f, size * 1.1f), 8, 12);
                    for (int t = -1; t <= 1; t++) Egg(shape, lip, at + new Vector3(t * size * 0.55f + x * 0.012f, -size * 0.28f, size * 1f), new Vector3(size * 0.33f, size * 0.38f, size * 0.42f), 6, 8);
                }
            }

            // His muzzle, turned up at the corners, and the lip under it.
            float Smile(float x) => 0.17f * x * x;
            Egg(shape, orange, new Vector3(0f, 0.41f, 0.33f), new Vector3(0.29f, 0.118f, 0.188f), 12, 22, n => Vector3.up * Smile(n.x * 0.9f) * 0.62f);
            Egg(shape, lip, new Vector3(0f, 0.335f, 0.335f), new Vector3(0.222f, 0.085f, 0.168f), 9, 18, n => Vector3.up * Smile(n.x) * 0.42f);
            Vector3 Lip(float x, float up)
            {
                float z = 0.33f + 0.19f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(x / 0.292f, 2f))) + 0.002f;
                return new Vector3(x, 0.366f + 1.55f * x * x + up, z - Mathf.Abs(up) * 0.2f);
            }
            var grin = new Vector3[13];
            var thick = new float[13];
            for (int i = 0; i < 13; i++) { grin[i] = Lip(Mathf.Lerp(-0.225f, 0.225f, i / 12f), 0f); thick[i] = 0.004f + 0.0085f * Mathf.Sin(i / 12f * Mathf.PI); }
            Pipe(shape, mouth, grin, thick, 6);
            foreach (float x in new[] { -1f, 1f })
            {
                Vector3 root = Lip(x * 0.148f, -0.012f);
                Pipe(shape, fang, new[] { root, root + new Vector3(x * 0.004f, 0.05f, 0.012f), root + new Vector3(x * 0.012f, 0.108f, 0.002f) }, new[] { 0.033f, 0.025f, 0.002f }, 8);
                foreach (var (fx, fy, size) in new[] { (0.232f, 0.452f, 0.015f), (0.205f, 0.482f, 0.011f), (0.257f, 0.476f, 0.009f) })
                {
                    float z = 0.33f + 0.188f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(fx / 0.29f, 2f) - Mathf.Pow((fy - 0.41f - 0.62f * Smile(0.72f)) / 0.118f, 2f) * 0.6f));
                    Blob(shape, freckle, new Vector3(x * fx, fy, z), n => n * size, 5, 7);
                }
            }
            return shape.Build();
        }

        // The hood his eye sits in, round the eye's own middle: a dome behind and a thick rim in front.
        static Mesh PipHood()
        {
            var shape = new Shape(3);
            const int rings = 9, sides = 24;
            Vector3 On(int r, int s, float size)
            {
                float a = Mathf.Lerp(0f, 100f, r / (float)rings) * Mathf.Deg2Rad, b = s * Mathf.PI * 2f / sides;
                return new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b), -Mathf.Cos(a)) * size;
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++) shape.Quad(0, On(r, s, 0.292f), On(r, s + 1, 0.292f), On(r + 1, s + 1, 0.292f), On(r + 1, s, 0.292f));
            Hoop(shape, 1, 0.288f, 0.031f, 0f, 360f, 30, 0.052f, 9);
            Hoop(shape, 2, 0.266f, 0.02f, 0f, 360f, 30, 0.068f, 7);
            return shape.Build();
        }

        static Mesh PipEye()
        {
            var shape = new Shape(3);
            const float r = 0.258f;
            Blob(shape, 0, Vector3.zero, n => n * r, 14, 22);
            // On the ball, this far right and up of dead ahead, degrees.
            Vector3 On(float right, float up, float off) => Quaternion.Euler(-up, right, 0f) * Vector3.forward * (r + off);
            void Dot(int material, float right, float up, float wide, float tall, float off)
            {
                const int around = 18;
                Vector3 mid = On(right, up, off + 0.004f);
                for (int s = 0; s < around; s++)
                {
                    float a = s * Mathf.PI * 2f / around, b = (s + 1) * Mathf.PI * 2f / around;
                    Vector3 p = On(right + Mathf.Cos(a) * wide, up + Mathf.Sin(a) * tall, off), q = On(right + Mathf.Cos(b) * wide, up + Mathf.Sin(b) * tall, off);
                    shape.Tri(material, mid, p, q);
                    shape.Tri(material, mid, q, p);
                }
            }
            Dot(1, 0f, 0f, 14f, 23f, 0.004f);
            Dot(2, -4.5f, 9f, 4.2f, 5.8f, 0.009f);
            // The window it reflects, and a speck beside it.
            Vector3 W(float x, float y) { float a = 38f * Mathf.Deg2Rad; return On(-29f + x * Mathf.Cos(a) - y * Mathf.Sin(a), 30f + x * Mathf.Sin(a) + y * Mathf.Cos(a), 0.007f); }
            shape.Quad(2, W(-9f, -4f), W(-9f, 4f), W(9f, 4f), W(9f, -4f));
            shape.Quad(2, W(9f, -4f), W(9f, 4f), W(-9f, 4f), W(-9f, -4f));
            Dot(2, -40f, 17f, 2.4f, 2.4f, 0.007f);
            return shape.Build();
        }

        // Half a shell a little bigger than the eye, open side down: turned forward it shuts, turned back it's under the hood.
        static Mesh PipLid()
        {
            var shape = new Shape(2);
            const int rings = 6, sides = 24;
            Vector3 On(int r, int s, float size) { float a = r * 92f / rings * Mathf.Deg2Rad, b = s * Mathf.PI * 2f / sides; return new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)) * size; }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++) shape.Quad(0, On(r, s, 0.268f), On(r, s + 1, 0.268f), On(r + 1, s + 1, 0.268f), On(r + 1, s, 0.268f));
            var edge = new List<Vector3[]>();
            for (int s = 0; s <= sides; s++)
            {
                Vector3 mid = On(rings, s, 0.266f), out_ = mid.normalized;
                var ring = new Vector3[6];
                for (int k = 0; k < 6; k++) { float b = -k * Mathf.PI * 2f / 6f; ring[k] = mid + out_ * (Mathf.Cos(b) * 0.011f) + Vector3.up * (Mathf.Sin(b) * 0.011f); }
                edge.Add(ring);
            }
            shape.Tube(edge, _ => 1);
            return shape.Build();
        }

        // A little arm from the shoulder, reaching forward and in, with a fist of three fingers.
        static Mesh PipArm(float side)
        {
            var shape = new Shape(2);
            Vector3 P(float x, float y, float z) => new(x * side, y, z);
            Pipe(shape, 0, new[] { P(0f, 0f, -0.03f), P(0.015f, -0.03f, 0.05f), P(-0.02f, -0.055f, 0.14f), P(-0.09f, -0.045f, 0.195f) }, new[] { 0.05f, 0.064f, 0.056f, 0.045f }, 9);
            Egg(shape, 0, P(-0.105f, -0.04f, 0.2f), new Vector3(0.05f, 0.052f, 0.048f), 7, 10);
            for (int i = 0; i < 3; i++) Egg(shape, 1, P(-0.135f, -0.005f - i * 0.035f, 0.222f), new Vector3(0.036f, 0.019f, 0.03f), 6, 9);
            return shape.Build();
        }

        // Five leaves fanned out behind, from where they join him.
        static Mesh PipTail()
        {
            var shape = new Shape(3);
            foreach (var (around, out_, length) in new[] { (0f, 34f, 0.25f), (62f, 42f, 0.23f), (-62f, 42f, 0.23f), (118f, 36f, 0.2f), (-118f, 36f, 0.2f) })
            {
                var turn = Quaternion.Euler(0f, 0f, around) * Quaternion.Euler(out_, 0f, 0f);
                // Along -Z, wide across X, a ridge down the middle.
                Vector3 P(float x, float y, float along) => turn * new Vector3(x, y, -along * length);
                float[] t = { 0f, 0.3f, 0.62f, 1f }, wide = { 0.022f, 0.062f, 0.055f, 0f };
                for (int i = 0; i < 3; i++)
                {
                    float r0 = i == 0 ? 0.02f : 0.026f, r1 = i == 2 ? 0f : 0.026f;
                    Vector3 l0 = P(-wide[i], 0f, t[i]), l1 = P(-wide[i + 1], 0f, t[i + 1]), m0 = P(0f, r0, t[i]), m1 = P(0f, r1, t[i + 1]), h0 = P(wide[i], 0f, t[i]), h1 = P(wide[i + 1], 0f, t[i + 1]);
                    Vector3 u0 = P(0f, -r0 * 0.7f, t[i]), u1 = P(0f, -r1 * 0.7f, t[i + 1]);
                    shape.Quad(0, l0, l1, m1, m0);
                    shape.Quad(0, m0, m1, h1, h0);
                    shape.Quad(2, u0, u1, l1, l0);
                    shape.Quad(2, h0, h1, u1, u0);
                }
                Pipe(shape, 1, new[] { P(0f, 0.023f, 0.12f), P(0f, 0.029f, 0.4f), P(0f, 0.022f, 0.74f) }, new[] { 0.004f, 0.0085f, 0.002f }, 5);
            }
            Egg(shape, 0, new Vector3(0f, 0f, 0.03f), new Vector3(0.1f, 0.1f, 0.08f), 7, 12);
            return shape.Build();
        }

        // The seed from the cutscene: a fat golden drop, cut like a stone.
        static Mesh PipSeed()
        {
            var shape = new Shape(2);
            const int sides = 7;
            float[,] line = { { 0f, -0.085f }, { 0.05f, -0.055f }, { 0.064f, -0.01f }, { 0.04f, 0.055f }, { 0f, 0.115f } };
            Vector3 On(int s, int i) { float a = s * Mathf.PI * 2f / sides; return new Vector3(Mathf.Cos(a) * line[i, 0], line[i, 1], Mathf.Sin(a) * line[i, 0]); }
            for (int i = 0; i + 1 < line.GetLength(0); i++)
                for (int s = 0; s < sides; s++) shape.Quad((s + i) % 2, On(s, i), On(s, i + 1), On(s + 1, i + 1), On(s + 1, i));
            return shape.Build();
        }
    }
}
