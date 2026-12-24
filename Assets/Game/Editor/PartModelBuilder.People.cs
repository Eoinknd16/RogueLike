using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>What the people in the Basin have round them: a tray, a basket, a bench, a kettle and a torn scarf.</summary>
    static partial class PartModelBuilder
    {
        const string PeopleOut = "Assets/Game/Art/LivingArsenal/People/";

        [MenuItem("Roguelike/Build People's Things")]
        static void BuildPeople()
        {
            Directory.CreateDirectory(PeopleOut);
            AssetDatabase.Refresh();
            var wood = Paint("People_wood", "A4632F");
            var dark = Paint("People_woodDark", "6E3A22");
            var iron = Paint("People_iron", "5C6277");
            var steel = Paint("People_steel", "B9C2D0");
            var cloth = Paint("People_cloth", "F1E4CB");
            var blood = Paint("People_blood", "A3121F");
            var meat = Paint("People_meat", "F26B7D");
            var glass = Paint("People_glass", "8FD3D6");
            var straw = Paint("People_straw", "E3B45C");
            var cap = Paint("People_cap", "2FA9C9");
            var capDark = Paint("People_capDark", "1D6F96");
            var stem = Paint("People_stem", "FFF0D8");
            var spot = Paint("People_spot", "D9F7FF");
            var leather = Paint("People_leather", "B5652F");
            var sole = Paint("People_sole", "3E2418");
            var brass = Paint("People_brass", "FFC04A");
            var scarf = Paint("People_scarf", "35B6D6");
            var scarfDark = Paint("People_scarfDark", "1C7F9E");
            string old = outFolder;
            outFolder = PeopleOut;
            try
            {
                Save("People_Tray", SurgeonsTray(), wood, dark, cloth, steel, blood, meat, glass);
                Save("People_Caps", BasketOfCaps(), straw, dark, cap, capDark, stem, spot);
                Save("People_Bench", CobblersBench(), wood, dark, leather, sole, brass, iron);
                Save("People_Kettle", KettleOnAStand(), iron, dark, brass, cloth);
                Save("People_ScarfPole", ScarfPole(), dark, scarfDark);
                Save("People_Scarf", TornScarf(), scarf, scarfDark);
                Save("People_Boot", LoneBoot(), leather, sole, brass);
                Save("People_Crates", StackOfCrates(), wood, dark, iron, cloth);
                Save("People_FlagPole", FlagPole(), dark, wood, brass, iron);
                Save("People_Flag", SightingFlag(), Paint("People_flag", "F2553D"), Paint("People_flagDark", "B32E2B"), cloth);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        // A trestle with a cloth on it. On that, tools in a row, and two jars: a tongue in one and a tendon in the other.
        static Mesh SurgeonsTray()
        {
            const int wood = 0, dark = 1, cloth = 2, steel = 3, blood = 4, meat = 5, glass = 6;
            var shape = new Shape(7);
            foreach (float x in new[] { -0.62f, 0.62f })
                foreach (float z in new[] { -1f, 1f })
                    Beam(shape, dark, new Vector3(x, -0.12f, z * 0.3f), new Vector3(x, 0.78f, z * 0.1f), 0.07f, 0.07f, Vector3.right);
            Beam(shape, wood, new Vector3(-0.85f, 0.81f, 0f), new Vector3(0.85f, 0.81f, 0f), 0.62f, 0.06f, Vector3.up);
            Beam(shape, cloth, new Vector3(-0.72f, 0.852f, 0f), new Vector3(0.72f, 0.852f, 0f), 0.66f, 0.022f, Vector3.up);
            // It hangs down at the front, and it's been used.
            Beam(shape, cloth, new Vector3(-0.72f, 0.72f, 0.335f), new Vector3(0.72f, 0.72f, 0.335f), 0.28f, 0.02f, Vector3.forward);
            foreach (var (x, y, r) in new[] { (-0.4f, 0.7f, 0.07f), (-0.31f, 0.65f, 0.035f), (0.18f, 0.74f, 0.05f), (0.5f, 0.66f, 0.03f) })
                Blob(shape, blood, new Vector3(x, y, 0.345f), n => new Vector3(n.x * r, n.y * r * 1.25f, n.z * 0.006f), 4, 9);
            // A saw, a hook, a knife and a hammer.
            Beam(shape, steel, new Vector3(-0.62f, 0.873f, -0.12f), new Vector3(-0.62f, 0.873f, 0.2f), 0.1f, 0.014f, Vector3.up);
            for (int i = 0; i < 6; i++) Blob(shape, steel, new Vector3(-0.565f, 0.873f, -0.1f + i * 0.055f), n => new Vector3(n.x * 0.022f, n.y * 0.008f, n.z * 0.02f), 3, 5);
            Pipe(shape, dark, new[] { new Vector3(-0.62f, 0.885f, -0.13f), new(-0.62f, 0.885f, -0.26f) }, new[] { 0.026f, 0.032f }, 7);
            Pipe(shape, steel, new[] { new Vector3(-0.42f, 0.88f, -0.08f), new(-0.42f, 0.88f, 0.14f), new(-0.4f, 0.88f, 0.21f), new(-0.35f, 0.88f, 0.22f), new(-0.33f, 0.88f, 0.17f) }, new[] { 0.011f, 0.011f, 0.011f, 0.01f, 0.003f }, 6);
            Pipe(shape, dark, new[] { new Vector3(-0.42f, 0.885f, -0.07f), new(-0.42f, 0.885f, -0.24f) }, new[] { 0.022f, 0.028f }, 7);
            Beam(shape, steel, new Vector3(-0.24f, 0.872f, -0.04f), new Vector3(-0.22f, 0.872f, 0.22f), 0.045f, 0.01f, Vector3.up);
            Pipe(shape, dark, new[] { new Vector3(-0.24f, 0.88f, -0.03f), new(-0.25f, 0.88f, -0.22f) }, new[] { 0.02f, 0.026f }, 7);
            Blob(shape, blood, new Vector3(-0.17f, 0.866f, 0.12f), n => new Vector3(n.x * 0.09f, n.y * 0.004f, n.z * 0.06f), 4, 10);
            // The jars: open at the top, with what's in them standing up out of the water.
            foreach (var (x, tongue) in new[] { (0.16f, true), (0.5f, false) })
            {
                Pipe(shape, glass, new[] { new Vector3(x, 0.862f, 0f), new(x, 0.88f, 0f), new(x, 1.02f, 0f) }, new[] { 0.1f, 0.115f, 0.115f }, 14);
                Pipe(shape, steel, new[] { new Vector3(x, 1.02f, 0f), new(x, 1.045f, 0f) }, new[] { 0.122f, 0.122f }, 14);
                if (tongue) Pipe(shape, meat, new[] { new Vector3(x, 0.98f, 0f), new(x, 1.16f, 0f), new(x + 0.03f, 1.27f, 0.03f), new(x + 0.1f, 1.3f, 0.08f), new(x + 0.15f, 1.24f, 0.11f), new(x + 0.14f, 1.2f, 0.1f) }, new[] { 0.05f, 0.048f, 0.052f, 0.06f, 0.05f, 0.01f }, 9);
                else
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * 2.1f;
                        Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.035f;
                        Pipe(shape, k == 0 ? blood : cloth, new[] { new Vector3(x, 0.98f, 0f) + o, new Vector3(x, 1.1f, 0f) + o * 0.4f, new Vector3(x, 1.24f, 0f) + o * 1.8f, new Vector3(x, 1.3f, 0f) + o * 3f }, new[] { 0.026f, 0.02f, 0.022f, 0.006f }, 7);
                    }
            }
            return shape.Build();
        }

        // Blue mushrooms, picked, in a basket with more beside it.
        static Mesh BasketOfCaps()
        {
            const int straw = 0, dark = 1, cap = 2, capDark = 3, stem = 4, spot = 5;
            var shape = new Shape(6);
            Pipe(shape, straw, new[] { new Vector3(0f, -0.04f, 0f), new(0f, 0f, 0f), new(0f, 0.2f, 0f), new(0f, 0.42f, 0f), new(0f, 0.46f, 0f), new(0f, 0.38f, 0f), new(0f, 0.3f, 0f) }, new[] { 0.36f, 0.4f, 0.5f, 0.57f, 0.54f, 0.5f, 0.02f }, 16);
            foreach (float y in new[] { 0.1f, 0.26f }) Pipe(shape, dark, new[] { new Vector3(0f, y, 0f), new(0f, y + 0.045f, 0f) }, new[] { 0.465f + 0.32f * y, 0.475f + 0.32f * y }, 16);
            void Mushroom(Vector3 at, float size, Quaternion lean, bool deep)
            {
                Pipe(shape, stem, new[] { at, at + lean * Vector3.up * (0.2f * size) }, new[] { 0.045f * size, 0.036f * size }, 8);
                Vector3 top = at + lean * Vector3.up * (0.19f * size);
                Blob(shape, deep ? capDark : cap, top, n => lean * new Vector3(n.x * 0.15f, n.y > 0f ? n.y * 0.12f : n.y * 0.025f, n.z * 0.15f) * size, 8, 12);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 1.7f + size * 9f;
                    Vector3 n = new Vector3(Mathf.Cos(a) * 0.6f, 0.75f, Mathf.Sin(a) * 0.6f).normalized;
                    Blob(shape, spot, top + lean * Vector3.Scale(n, new Vector3(0.15f, 0.12f, 0.15f)) * size, m => m * (0.022f * size), 4, 6);
                }
            }
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.39996f, r = 0.15f * Mathf.Sqrt(i);
                Mushroom(new Vector3(Mathf.Cos(a) * r, 0.3f, Mathf.Sin(a) * r), 0.95f + 0.25f * (i * 5 % 3), Quaternion.Euler(Mathf.Sin(a) * 26f * r * 2.4f, 0f, -Mathf.Cos(a) * 26f * r * 2.4f), i % 3 == 1);
            }
            Mushroom(new Vector3(0.72f, -0.02f, 0.18f), 1.2f, Quaternion.Euler(0f, 0f, -14f), false);
            Mushroom(new Vector3(0.62f, -0.02f, 0.46f), 0.8f, Quaternion.Euler(16f, 0f, 4f), true);
            Mushroom(new Vector3(-0.66f, -0.02f, 0.36f), 1f, Quaternion.Euler(12f, 0f, 12f), false);
            return shape.Build();
        }

        // A low bench with an iron foot to hammer on, one boot on it and the rest along the shelf, none of them pairs.
        static Mesh CobblersBench()
        {
            const int wood = 0, dark = 1, leather = 2, sole = 3, brass = 4, iron = 5;
            var shape = new Shape(6);
            foreach (float x in new[] { -0.8f, 0.8f })
                foreach (float z in new[] { -0.24f, 0.24f }) Beam(shape, dark, new Vector3(x, -0.15f, z), new Vector3(x * 0.96f, 0.7f, z), 0.09f, 0.09f, Vector3.right);
            Beam(shape, wood, new Vector3(-0.98f, 0.74f, 0f), new Vector3(0.98f, 0.74f, 0f), 0.62f, 0.08f, Vector3.up);
            Beam(shape, wood, new Vector3(-0.84f, 0.24f, 0f), new Vector3(0.84f, 0.24f, 0f), 0.46f, 0.05f, Vector3.up);
            // The last: a foot, upside down on a post.
            Pipe(shape, iron, new[] { new Vector3(-0.42f, 0.78f, 0f), new(-0.42f, 0.82f, 0f), new(-0.42f, 1.02f, 0f) }, new[] { 0.09f, 0.045f, 0.045f }, 9);
            Blob(shape, iron, new Vector3(-0.42f, 1.05f, 0.05f), n => new Vector3(n.x * 0.06f, n.y * 0.04f, n.z * 0.16f), 6, 10);
            Boot(shape, leather, sole, brass, new Vector3(0.12f, 0.78f, -0.03f), Quaternion.Euler(0f, 28f, 0f), 1.15f);
            Boot(shape, leather, sole, brass, new Vector3(0.45f, 0.86f, 0.04f), Quaternion.Euler(0f, -60f, 88f), 1f);
            for (int i = 0; i < 5; i++) Boot(shape, i % 2 == 0 ? leather : dark, sole, brass, new Vector3(-0.66f + i * 0.33f, 0.27f, 0.02f), Quaternion.Euler(0f, i * 37f % 50f - 20f, 0f), 0.85f + 0.12f * (i * 3 % 4));
            // A hammer, and a tin of nails that's gone over.
            Pipe(shape, wood, new[] { new Vector3(-0.2f, 0.81f, 0.2f), new(0.05f, 0.81f, 0.24f) }, new[] { 0.018f, 0.022f }, 7);
            Beam(shape, iron, new Vector3(-0.21f, 0.815f, 0.13f), new Vector3(-0.22f, 0.815f, 0.27f), 0.05f, 0.05f, Vector3.up);
            Pipe(shape, brass, new[] { new Vector3(0.72f, 0.83f, 0.1f), new(0.72f, 0.83f, 0.24f) }, new[] { 0.055f, 0.055f }, 10);
            for (int i = 0; i < 7; i++)
            {
                Vector3 p = new(0.7f + 0.13f * Mathf.Sin(i * 2.2f), 0.786f, 0.27f + 0.018f * i % 0.05f), way = new Vector3(Mathf.Cos(i * 1.9f), 0f, Mathf.Sin(i * 1.9f)) * 0.035f;
                Pipe(shape, iron, new[] { p - way, p + way }, new[] { 0.006f, 0.002f }, 4);
            }
            // A sign over it: a boot, for anybody who can't read.
            foreach (float x in new[] { -0.9f, 0.9f }) Beam(shape, dark, new Vector3(x, 0.7f, -0.28f), new Vector3(x, 1.95f, -0.28f), 0.07f, 0.07f, Vector3.forward);
            Beam(shape, wood, new Vector3(-1.05f, 1.92f, -0.28f), new Vector3(1.05f, 1.92f, -0.28f), 0.09f, 0.09f, Vector3.up);
            Boot(shape, brass, brass, iron, new Vector3(0f, 1.42f, -0.28f), Quaternion.Euler(0f, 90f, 0f), 1.4f);
            Pipe(shape, iron, new[] { new Vector3(0f, 1.86f, -0.28f), new(0.02f, 1.9f, -0.28f) }, new[] { 0.012f, 0.012f }, 5);
            return shape.Build();
        }

        // Three poles over a fire with a kettle hung from where they meet. The fire's somebody else's job.
        static Mesh KettleOnAStand()
        {
            const int iron = 0, dark = 1, brass = 2, cloth = 3;
            var shape = new Shape(4);
            Vector3 top = new(0f, 1.78f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + 0.4f;
                Vector3 foot = new(Mathf.Cos(a) * 1.02f, -0.12f, Mathf.Sin(a) * 1.02f);
                Pipe(shape, dark, new[] { foot, Vector3.Lerp(foot, top, 0.98f), Vector3.LerpUnclamped(foot, top, 1.09f) }, new[] { 0.042f, 0.036f, 0.026f }, 7);
            }
            Pipe(shape, cloth, new[] { top + Vector3.down * 0.07f, top + Vector3.up * 0.05f }, new[] { 0.085f, 0.075f }, 9);
            Pipe(shape, iron, new[] { top + Vector3.down * 0.05f, new Vector3(0f, 1.3f, 0f) }, new[] { 0.012f, 0.012f }, 5);
            Pipe(shape, iron, new[] { new Vector3(0f, 0.78f, 0f), new(0f, 0.8f, 0f), new(0f, 0.92f, 0f), new(0f, 1.06f, 0f), new(0f, 1.12f, 0f) }, new[] { 0.14f, 0.21f, 0.26f, 0.21f, 0.12f }, 16);
            Pipe(shape, brass, new[] { new Vector3(0f, 1.11f, 0f), new(0f, 1.145f, 0f), new(0f, 1.16f, 0f) }, new[] { 0.135f, 0.115f, 0.02f }, 14);
            Blob(shape, brass, new Vector3(0f, 1.18f, 0f), n => n * 0.032f, 5, 8);
            Pipe(shape, iron, new[] { new Vector3(0.2f, 0.92f, 0f), new(0.34f, 0.98f, 0f), new(0.4f, 1.1f, 0f) }, new[] { 0.05f, 0.032f, 0.026f }, 8);
            var hoop = new List<Vector3>();
            var thick = new List<float>();
            for (int i = 0; i <= 10; i++) { float a = Mathf.PI * i / 10f; hoop.Add(new Vector3(0f, 1.05f + Mathf.Sin(a) * 0.25f, Mathf.Cos(a) * 0.21f)); thick.Add(0.014f); }
            Pipe(shape, iron, hoop.ToArray(), thick.ToArray(), 6);
            return shape.Build();
        }

        // A stick stuck in the ground, with a knot of the same cloth still round it.
        static Mesh ScarfPole()
        {
            var shape = new Shape(2);
            Pipe(shape, 0, new[] { new Vector3(0f, -0.35f, 0f), new(0.03f, 0.5f, 0.01f), new(-0.02f, 1.2f, -0.01f), new(0.01f, 1.86f, 0.01f) }, new[] { 0.05f, 0.045f, 0.036f, 0.018f }, 7);
            Pipe(shape, 0, new[] { new Vector3(0f, 1.3f, 0f), new(0.12f, 1.46f, 0.05f), new(0.2f, 1.7f, 0.06f) }, new[] { 0.022f, 0.016f, 0.005f }, 5);
            Blob(shape, 1, new Vector3(0f, 1.62f, 0f), n => Vector3.Scale(n, new Vector3(0.075f, 0.065f, 0.075f)), 6, 9);
            return shape.Build();
        }

        // A strip of it, blowing out along +Z from the knot, both sides, and torn at the end.
        static Mesh TornScarf()
        {
            var shape = new Shape(2);
            const int long_ = 12;
            Vector3 On(int i, float s)
            {
                float u = i / (float)long_, wide = Mathf.Lerp(0.05f, 0.17f, Mathf.SmoothStep(0f, 1f, u * 3f));
                float end = i == long_ ? 0.13f * Mathf.Sin(s * 7f + 1f) : 0f;
                return new Vector3(s * 0.05f * Mathf.Sin(u * 8f) + 0.06f * Mathf.Sin(u * 6.5f), s * wide - 0.16f * u * u, u * 1.35f + end);
            }
            float[] across = { -1f, -0.45f, 0.1f, 0.55f, 1f };
            for (int i = 0; i < long_; i++)
                for (int k = 0; k + 1 < across.Length; k++)
                {
                    int m = k == 1 || i % 5 == 4 ? 1 : 0;
                    Vector3 a = On(i, across[k]), b = On(i, across[k + 1]), c = On(i + 1, across[k + 1]), d = On(i + 1, across[k]);
                    shape.Quad(m, a, b, c, d);
                    shape.Quad(m, d, c, b, a);
                }
            return shape.Build();
        }

        // Four crates somebody was in a hurry to climb: two, then one across them, then one on top.
        static Mesh StackOfCrates()
        {
            const int wood = 0, dark = 1, iron = 2, cloth = 3;
            var shape = new Shape(4);
            void Crate(Vector3 at, float turn, float size)
            {
                var q = Quaternion.Euler(0f, turn, 0f);
                Vector3 P(float x, float y, float z) => at + q * new Vector3(x * size, y * size, z * size);
                Beam(shape, wood, P(0f, 0.04f, -0.46f), P(0f, 0.04f, 0.46f), 0.92f * size, 0.07f * size, Vector3.up);
                Beam(shape, wood, P(0f, 0.9f, -0.46f), P(0f, 0.9f, 0.46f), 0.92f * size, 0.07f * size, Vector3.up);
                for (int s = 0; s < 4; s++)
                {
                    var face = q * Quaternion.Euler(0f, s * 90f, 0f);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = -0.345f + i * 0.23f;
                        Beam(shape, i % 3 == 1 ? dark : wood, at + face * new Vector3(x, 0.06f, 0.44f) * size, at + face * new Vector3(x, 0.88f, 0.44f) * size, 0.215f * size, 0.05f * size, face * Vector3.forward);
                    }
                    Beam(shape, dark, at + face * new Vector3(-0.4f, 0.12f, 0.485f) * size, at + face * new Vector3(0.4f, 0.82f, 0.485f) * size, 0.12f * size, 0.04f * size, face * Vector3.forward);
                    foreach (float y in new[] { 0.06f, 0.88f }) Beam(shape, iron, at + face * new Vector3(-0.47f, y, 0.475f) * size, at + face * new Vector3(0.47f, y, 0.475f) * size, 0.07f * size, 0.05f * size, face * Vector3.forward);
                }
            }
            Crate(new Vector3(-0.5f, -0.06f, 0.06f), 8f, 0.92f);
            Crate(new Vector3(0.52f, -0.06f, -0.08f), -14f, 0.95f);
            Crate(new Vector3(0.02f, 0.77f, 0f), 31f, 0.98f);
            // Whatever was in them.
            foreach (var (x, z, r) in new[] { (1.25f, 0.5f, 0.17f), (-1.2f, -0.42f, 0.2f), (0.2f, 1.15f, 0.15f) })
                Blob(shape, cloth, new Vector3(x, r * 0.55f, z), n => new Vector3(n.x * r * 1.25f, n.y * r * 0.8f + 0.02f * Mathf.Sin(n.x * 9f), n.z * r), 6, 10);
            return shape.Build();
        }

        // Three metres of pole in a heap of stones, with a cleat to tie off to and a gold knob.
        static Mesh FlagPole()
        {
            const int dark = 0, wood = 1, brass = 2, iron = 3;
            var shape = new Shape(4);
            Pipe(shape, dark, new[] { new Vector3(0f, -0.4f, 0f), new(0.01f, 1.2f, 0f), new(0f, 3.15f, 0f) }, new[] { 0.075f, 0.062f, 0.045f }, 9);
            Blob(shape, brass, new Vector3(0f, 3.2f, 0f), n => n * 0.085f, 7, 10);
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f + 0.2f, r = 0.24f + 0.03f * (i % 3), s = 0.13f + 0.03f * (i * 5 % 4);
                Blob(shape, wood, new Vector3(Mathf.Cos(a) * r, s * 0.3f, Mathf.Sin(a) * r), n => new Vector3(n.x * s, n.y * s * 0.75f, n.z * s), 5, 8);
            }
            Beam(shape, iron, new Vector3(0.07f, 0.95f, -0.11f), new Vector3(0.07f, 0.95f, 0.11f), 0.035f, 0.035f, Vector3.up);
            // The rope, up one side and down the other.
            Pipe(shape, brass, new[] { new Vector3(0.075f, 0.95f, 0f), new(0.072f, 3f, 0.015f) }, new[] { 0.009f, 0.009f }, 5);
            return shape.Build();
        }

        // A swallow-tailed flag a metre and a half long, out along +Z from the pole, with a pale eye on it. Both sides.
        static Mesh SightingFlag()
        {
            const int red = 0, dark = 1, pale = 2, long_ = 34, down = 16;
            var shape = new Shape(3);
            Vector3 On(float u, float v)
            {
                // The tail's cut to a V.
                float end = 1.5f - 0.4f * u * (1f - Mathf.Abs(v * 2f - 1f));
                return new Vector3(0.09f * Mathf.Sin(u * 7f) * u, 0.34f - v * 0.78f - 0.07f * u * u, 0.05f + u * end);
            }
            for (int i = 0; i < long_; i++)
                for (int k = 0; k < down; k++)
                {
                    float u0 = i / (float)long_, u1 = (i + 1f) / long_, v0 = k / (float)down, v1 = (k + 1f) / down, um = (u0 + u1) * 0.5f - 0.38f, vm = (v0 + v1) * 0.5f - 0.5f;
                    float eye = um * um * 26f + vm * vm * 15f;
                    int m = eye < 0.16f ? dark : eye < 1.05f ? pale : k == 0 || k == down - 1 ? dark : red;
                    Vector3 a = On(u0, v0), b = On(u1, v0), c = On(u1, v1), d = On(u0, v1);
                    shape.Quad(m, a, b, c, d);
                    shape.Quad(m, d, c, b, a);
                }
            return shape.Build();
        }

        // To hold up and look at.
        static Mesh LoneBoot()
        {
            var shape = new Shape(3);
            Boot(shape, 0, 1, 2, new Vector3(0f, -0.1f, -0.03f), Quaternion.Euler(0f, 90f, 0f), 0.95f);
            return shape.Build();
        }
    }
}
