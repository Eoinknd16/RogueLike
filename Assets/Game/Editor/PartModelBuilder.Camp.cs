using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>What the camp keeps things on and in: a rack for guns, a pen, and a post for a crown.</summary>
    static partial class PartModelBuilder
    {
        const string CampOut = "Assets/Game/Art/LivingArsenal/Camp/";

        [MenuItem("Roguelike/Build Camp Models")]
        static void BuildCamp()
        {
            Directory.CreateDirectory(CampOut);
            AssetDatabase.Refresh();
            var wood = Paint("Camp_wood", "A4632F");
            var woodDark = Paint("Camp_woodDark", "6E3A22");
            var rope = Paint("Camp_rope", "EFD19E");
            var iron = Paint("Camp_iron", "5C6277");
            var cloth = Paint("Camp_cloth", "14957F");
            var gold = Paint("Camp_gold", "FFC23C");
            var red = Paint("Camp_red", "C93A4B");
            var straw = Paint("Camp_straw", "F2BE55");
            var water = Paint("Camp_water", "36B9C9");
            string old = outFolder;
            outFolder = CampOut;
            try
            {
                Save("Camp_Rack", GunRack(), wood, woodDark, iron, cloth, gold);
                Save("Camp_Pen", Pen(), wood, woodDark, rope, straw, water, red);
                Save("Camp_Post", CrownPost(), wood, woodDark, red, gold);
                var stone = Paint("Camp_stone", "D9A56C");
                var dark = Paint("Camp_dark", "1A0E1C");
                var light = Paint("Camp_lampGlow", "FFD36B");
                Save("Reel_Post", RingPost(), wood, woodDark, iron, gold, cloth);
                Save("Reel_Chest", TreasureChest(false), wood, woodDark, gold, dark);
                Save("Reel_ChestOpen", TreasureChest(true), wood, woodDark, gold, dark);
                Save("Camp_Hatch", Hatch(), stone, woodDark, wood, iron, dark, light, cloth);
                Save("Camp_Ladder", Ladder(), wood, woodDark, rope, light, iron);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        static void Beam(Shape shape, int m, Vector3 a, Vector3 b, float wide, float deep, Vector3 up)
        {
            Vector3 along = (b - a).normalized, side = Vector3.Cross(up, along).normalized * (wide * 0.5f), top = Vector3.Cross(along, side).normalized * (deep * 0.5f);
            Vector3 C(Vector3 p, float s, float t) => p + side * s + top * t;
            float[,] ring = { { 1, 1 }, { 1, -1 }, { -1, -1 }, { -1, 1 } };
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                shape.Quad(m, C(a, ring[i, 0], ring[i, 1]), C(b, ring[i, 0], ring[i, 1]), C(b, ring[j, 0], ring[j, 1]), C(a, ring[j, 0], ring[j, 1]));
            }
            shape.Quad(m, C(a, 1, 1), C(a, 1, -1), C(a, -1, -1), C(a, -1, 1));
            shape.Quad(m, C(b, 1, 1), C(b, -1, 1), C(b, -1, -1), C(b, 1, -1));
        }

        // Four and a half metres of rack facing +Z, with pegs for eight guns in two rows and an awning over it.
        static Mesh GunRack()
        {
            const int wood = 0, dark = 1, iron = 2, cloth = 3, gold = 4;
            var shape = new Shape(5);
            foreach (float x in new[] { -2.25f, 0f, 2.25f })
            {
                Beam(shape, dark, new Vector3(x, -0.2f, 0f), new Vector3(x, 2.45f, 0f), 0.13f, 0.13f, Vector3.forward);
                Beam(shape, dark, new Vector3(x, 0.02f, 0.02f), new Vector3(x, 0.95f, -0.42f), 0.09f, 0.09f, Vector3.right);
                Blob(shape, gold, new Vector3(x, 2.49f, 0f), n => n * 0.085f, 5, 8);
            }
            foreach (float y in new[] { 0.62f, 1.05f, 1.42f, 1.85f }) Beam(shape, wood, new Vector3(-2.4f, y, 0.06f), new Vector3(2.4f, y, 0.06f), 0.15f, 0.05f, Vector3.forward);
            for (int row = 0; row < 2; row++)
                for (int c = 0; c < 4; c++)
                    foreach (float off in new[] { -0.17f, 0.17f })
                    {
                        var at = new Vector3(-1.68f + 1.12f * c + off, (row == 0 ? 1.62f : 0.82f) - 0.17f, 0.07f);
                        Pipe(shape, iron, new[] { at, at + new Vector3(0f, 0f, 0.2f), at + new Vector3(0f, 0.05f, 0.25f) }, new[] { 0.02f, 0.02f, 0.014f }, 6);
                    }
            // The awning, striped, sagging between its beams.
            const int strips = 12;
            Vector3 On(int i, float t) { float x = Mathf.Lerp(-2.5f, 2.5f, i / (float)strips); return new Vector3(x, 2.42f - 0.32f * t - 0.05f * Mathf.Sin(Mathf.PI * Mathf.Repeat(x / 2.25f, 1f)) * (0.4f + t), -0.12f + 0.95f * t); }
            for (int i = 0; i < strips; i++)
                for (int k = 0; k < 3; k++)
                {
                    float a = k / 3f, b = (k + 1f) / 3f;
                    int m = i % 2 == 0 ? cloth : gold;
                    shape.Quad(m, On(i, a), On(i, b), On(i + 1, b), On(i + 1, a));
                    shape.Quad(m, On(i, b), On(i, a), On(i + 1, a), On(i + 1, b));
                    if (k < 2) continue;
                    Vector3 drop = Vector3.down * 0.16f, mid = (On(i, 1f) + On(i + 1, 1f)) * 0.5f + drop * 1.5f;
                    shape.Tri(m, On(i, 1f), mid, On(i + 1, 1f));
                    shape.Tri(m, On(i, 1f), On(i + 1, 1f), mid);
                }
            foreach (float x in new[] { -2.25f, 2.25f }) Beam(shape, dark, new Vector3(x, 1.75f, 0.03f), new Vector3(x, 2.12f, 0.8f), 0.07f, 0.07f, Vector3.right);
            return shape.Build();
        }

        // A round pen with room for a circle 2.9 metres out: stakes, two ropes, straw, a hutch and a dish. The gate's at +Z, and shut.
        static Mesh Pen()
        {
            const int wood = 0, dark = 1, rope = 2, straw = 3, water = 4, red = 5, stakes = 16;
            const float r = 3.1f;
            var shape = new Shape(6);
            Vector3 On(float i, float far, float y) { float a = i * Mathf.PI * 2f / stakes; return new Vector3(Mathf.Sin(a) * far, y, Mathf.Cos(a) * far); }
            for (int i = 0; i < stakes; i++)
            {
                float tall = 0.82f + 0.09f * Mathf.Sin(i * 2.7f);
                Pipe(shape, i % 3 == 0 ? dark : wood, new[] { On(i, r, -0.25f), On(i, r, tall), On(i, r, tall + 0.13f) }, new[] { 0.065f, 0.058f, 0.006f }, 6);
                foreach (float y in new[] { 0.32f, 0.62f })
                    Pipe(shape, rope, new[] { On(i, r, y), On(i + 0.5f, r * 0.985f, y - 0.05f), On(i + 1f, r, y) }, new[] { 0.024f, 0.021f, 0.024f }, 5);
            }
            Beam(shape, wood, On(-0.42f, r + 0.03f, 0.18f), On(0.42f, r + 0.03f, 0.18f), 0.1f, 0.05f, Vector3.forward);
            Beam(shape, wood, On(-0.42f, r + 0.03f, 0.5f), On(0.42f, r + 0.03f, 0.5f), 0.1f, 0.05f, Vector3.forward);
            // Straw to lie on.
            Blob(shape, straw, new Vector3(-0.9f, 0f, -1f), n => new Vector3(n.x * 1.25f, n.y * 0.11f, n.z * 1f), 6, 14);
            for (int i = 0; i < 26; i++)
            {
                float a = i * 2.39996f, d = 0.25f * Mathf.Sqrt(i);
                var at = new Vector3(-0.9f + Mathf.Cos(a) * d, 0.09f, -1f + Mathf.Sin(a) * d * 0.8f);
                Vector3 lie = new Vector3(Mathf.Cos(i * 1.7f), 0.12f, Mathf.Sin(i * 1.7f)) * 0.22f;
                Pipe(shape, straw, new[] { at - lie, at + lie }, new[] { 0.012f, 0.008f }, 4);
            }
            // The hutch: a barrel on its side with a red roof on.
            Vector3 hut = new(-1.5f, 0.42f, -1.75f), way = new Vector3(0.55f, 0f, 0.83f).normalized;
            Pipe(shape, wood, new[] { hut - way * 0.5f, hut - way * 0.3f, hut + way * 0.3f, hut + way * 0.5f }, new[] { 0.42f, 0.5f, 0.5f, 0.42f }, 12);
            Pipe(shape, dark, new[] { hut + way * 0.5f, hut + way * 0.512f }, new[] { 0.3f, 0.29f }, 12);
            foreach (float t in new[] { -0.34f, 0.34f }) Pipe(shape, dark, new[] { hut + way * (t - 0.035f), hut + way * (t + 0.035f) }, new[] { 0.508f, 0.508f }, 12);
            Vector3 across = Vector3.Cross(Vector3.up, way);
            foreach (float s in new[] { -1f, 1f }) Beam(shape, red, hut + Vector3.up * 0.5f + across * (s * 0.24f) - way * 0.62f, hut + Vector3.up * 0.5f + across * (s * 0.24f) + way * 0.62f, 0.56f, 0.05f, (Vector3.up + across * (s * 0.75f)).normalized);
            // A dish of water.
            Pipe(shape, dark, new[] { new Vector3(1.4f, -0.02f, 0.5f), new(1.4f, 0.1f, 0.5f) }, new[] { 0.3f, 0.38f }, 12);
            Pipe(shape, water, new[] { new Vector3(1.4f, 0.1f, 0.5f), new(1.4f, 0.106f, 0.5f) }, new[] { 0.33f, 0.32f }, 12);
            return shape.Build();
        }

        // A gallows with a ring on it, reaching out along +Z: the ring's middle is at (0, 3.1, 1.9).
        static Mesh RingPost()
        {
            const int wood = 0, dark = 1, iron = 2, gold = 3, cloth = 4;
            var shape = new Shape(5);
            Beam(shape, wood, new Vector3(0f, -0.4f, 0f), new Vector3(0f, 4.2f, 0f), 0.24f, 0.24f, Vector3.forward);
            Beam(shape, wood, new Vector3(0f, 4.02f, -0.5f), new Vector3(0f, 4.02f, 2.25f), 0.2f, 0.2f, Vector3.up);
            Beam(shape, dark, new Vector3(0f, 2.9f, 0.05f), new Vector3(0f, 3.95f, 1.1f), 0.13f, 0.13f, Vector3.right);
            Beam(shape, dark, new Vector3(0f, 0.02f, -1.1f), new Vector3(0f, 1.6f, -0.05f), 0.13f, 0.13f, Vector3.right);
            foreach (float y in new[] { 0.5f, 3.6f }) Beam(shape, iron, new Vector3(0f, y - 0.08f, 0f), new Vector3(0f, y + 0.08f, 0f), 0.28f, 0.28f, Vector3.forward);
            Pipe(shape, iron, new[] { new Vector3(0f, 3.95f, 1.9f), new(0f, 3.62f, 1.9f) }, new[] { 0.035f, 0.035f }, 6);
            var ring = new List<Vector3>();
            for (int i = 0; i <= 24; i++) { float a = i * Mathf.PI * 2f / 24f; ring.Add(new Vector3(Mathf.Cos(a) * 0.5f, 3.1f + Mathf.Sin(a) * 0.5f, 1.9f)); }
            Pipe(shape, gold, ring.ToArray(), ring.ConvertAll(_ => 0.085f).ToArray(), 8);
            // Ribbons, to be seen from the road.
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                {
                    Vector3 F(float t, float d) => new(s * (0.1f + 0.05f * d), 3.92f - 1.3f * t, 0.45f + 0.24f * d + 0.12f * Mathf.Sin(t * 5f + s));
                    float a = i / 4f, b = (i + 1f) / 4f;
                    shape.Quad(cloth, F(a, 0f), F(b, 0f), F(b, 1f), F(a, 1f));
                    shape.Quad(cloth, F(b, 0f), F(a, 0f), F(a, 1f), F(b, 1f));
                }
            return shape.Build();
        }

        // A chest a metre wide, facing +Z. Open, its lid's back and there's gold in it.
        static Mesh TreasureChest(bool open)
        {
            const int wood = 0, dark = 1, gold = 2, black = 3;
            var shape = new Shape(4);
            Beam(shape, wood, new Vector3(-0.55f, 0.28f, 0f), new Vector3(0.55f, 0.28f, 0f), 0.68f, 0.56f, Vector3.up);
            foreach (float x in new[] { -0.46f, 0f, 0.46f }) Beam(shape, gold, new Vector3(x - 0.05f, 0.28f, 0f), new Vector3(x + 0.05f, 0.28f, 0f), 0.73f, 0.6f, Vector3.up);
            var lid = open ? Quaternion.Euler(-108f, 0f, 0f) : Quaternion.identity;
            Vector3 hinge = new(0f, 0.56f, -0.34f);
            Vector3 L(float x, float a, float r) => hinge + lid * new Vector3(x, Mathf.Sin(a) * r * 0.86f, 0.34f - Mathf.Cos(a) * r);
            for (int i = 0; i < 8; i++)
            {
                float a = Mathf.PI * i / 8f, b = Mathf.PI * (i + 1) / 8f;
                foreach (var (x0, x1, r, m) in new[] { (-0.55f, 0.55f, 0.34f, i % 2 == 0 ? wood : dark), (-0.51f, -0.41f, 0.37f, gold), (-0.05f, 0.05f, 0.37f, gold), (0.41f, 0.51f, 0.37f, gold) })
                {
                    shape.Quad(m, L(x0, a, r), L(x0, b, r), L(x1, b, r), L(x1, a, r));
                    if (open) shape.Quad(black, L(x1, a, r - 0.05f), L(x1, b, r - 0.05f), L(x0, b, r - 0.05f), L(x0, a, r - 0.05f));
                }
                shape.Tri(dark, L(-0.55f, a, 0.34f), hinge + lid * new Vector3(-0.55f, 0f, 0.34f), L(-0.55f, b, 0.34f));
                shape.Tri(dark, L(0.55f, b, 0.34f), hinge + lid * new Vector3(0.55f, 0f, 0.34f), L(0.55f, a, 0.34f));
            }
            Blob(shape, gold, new Vector3(0f, 0.53f, 0.37f), n => new Vector3(n.x * 0.09f, n.y * 0.11f, n.z * 0.05f), 5, 8);
            if (!open) return shape.Build();
            Beam(shape, black, new Vector3(-0.5f, 0.565f, 0f), new Vector3(0.5f, 0.565f, 0f), 0.58f, 0.03f, Vector3.up);
            var rng = new System.Random(8);
            for (int i = 0; i < 26; i++)
            {
                Vector3 at = new(-0.42f + 0.84f * (float)rng.NextDouble(), 0.58f + 0.09f * (float)rng.NextDouble(), -0.24f + 0.48f * (float)rng.NextDouble());
                var lie = Quaternion.Euler(60f * (float)rng.NextDouble() - 30f, i * 50f, 60f * (float)rng.NextDouble() - 30f);
                Pipe(shape, gold, new[] { at, at + lie * Vector3.up * 0.025f }, new[] { 0.08f, 0.08f }, 8);
            }
            return shape.Build();
        }

        // A hole with a stone rim, its lid thrown open behind it, a ladder's end sticking out and a lamp on a stick. Two metres across, facing +Z.
        static Mesh Hatch()
        {
            const int stone = 0, dark = 1, wood = 2, iron = 3, black = 4, light = 5, cloth = 6;
            var shape = new Shape(7);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f, tall = 0.12f + 0.04f * Mathf.Sin(i * 3.1f);
                Vector3 out_ = new(Mathf.Sin(a), 0f, Mathf.Cos(a)), side = new(out_.z, 0f, -out_.x);
                Blob(shape, stone, out_ * 0.86f + Vector3.up * 0.05f, n => out_ * (Pow(n.z) * 0.15f) + side * (Pow(n.x) * 0.24f) + Vector3.up * (Pow(n.y) * tall), 5, 8);
            }
            Blob(shape, black, new Vector3(0f, 0.06f, 0f), n => new Vector3(n.x * 0.78f, n.y * 0.03f, n.z * 0.78f), 4, 16);
            // The lid, leaning back.
            var lean = Quaternion.Euler(-66f, 0f, 0f);
            Vector3 hinge = new(0f, 0.12f, -0.95f);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.6f + 0.3f * i, half = Mathf.Sqrt(1f - x * x * 0.85f) * 0.72f;
                Beam(shape, i % 2 == 0 ? wood : dark, hinge + lean * new Vector3(x, 0f, 0.05f), hinge + lean * new Vector3(x, 0f, 0.05f + half * 2f), 0.28f, 0.07f, lean * Vector3.up);
            }
            foreach (float z in new[] { 0.4f, 1f }) Beam(shape, iron, hinge + lean * new Vector3(-0.68f, 0.05f, z), hinge + lean * new Vector3(0.68f, 0.05f, z), 0.1f, 0.04f, lean * Vector3.up);
            // The ladder's top.
            foreach (float x in new[] { -0.24f, 0.24f }) Beam(shape, wood, new Vector3(x, -0.4f, 0.4f), new Vector3(x, 1.05f, 0.62f), 0.08f, 0.08f, Vector3.right);
            foreach (float y in new[] { 0.25f, 0.6f, 0.92f }) Pipe(shape, dark, new[] { new Vector3(-0.24f, y, 0.5f + y * 0.13f), new(0.24f, y, 0.5f + y * 0.13f) }, new[] { 0.03f, 0.03f }, 6);
            // A lamp, and a bit of cloth to see from a way off.
            Vector3 pole = new(1.12f, 0f, -0.35f);
            Beam(shape, dark, pole + Vector3.down * 0.2f, pole + Vector3.up * 2.3f, 0.09f, 0.09f, Vector3.forward);
            Pipe(shape, iron, new[] { pole + Vector3.up * 2.15f, pole + new Vector3(-0.3f, 2.22f, 0.05f), pole + new Vector3(-0.42f, 2.08f, 0.07f) }, new[] { 0.025f, 0.025f, 0.02f }, 5);
            Vector3 lamp = pole + new Vector3(-0.42f, 1.88f, 0.07f);
            Pipe(shape, iron, new[] { lamp + Vector3.up * 0.2f, lamp + Vector3.up * 0.13f }, new[] { 0.03f, 0.14f }, 8);
            Pipe(shape, light, new[] { lamp + Vector3.up * 0.13f, lamp, lamp + Vector3.down * 0.13f }, new[] { 0.09f, 0.12f, 0.09f }, 8);
            Pipe(shape, iron, new[] { lamp + Vector3.down * 0.13f, lamp + Vector3.down * 0.17f }, new[] { 0.13f, 0.11f }, 8);
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f, b = (i + 1f) / 5f;
                Vector3 F(float t, float d) => pole + new Vector3(0.05f + 0.75f * t, 2.25f - 0.42f * d * (1f - t * 0.6f) - 0.12f * t, 0.05f * Mathf.Sin(t * 6f));
                shape.Quad(cloth, F(a, 0f), F(b, 0f), F(b, 1f), F(a, 1f));
                shape.Quad(cloth, F(b, 0f), F(a, 0f), F(a, 1f), F(b, 1f));
            }
            return shape.Build();
        }

        static float Pow(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), 0.6f);

        // A ladder up out of a room, seven metres of it, with a lamp at its foot. Its front's +Z.
        static Mesh Ladder()
        {
            const int wood = 0, dark = 1, rope = 2, light = 3, iron = 4;
            var shape = new Shape(5);
            foreach (float x in new[] { -0.32f, 0.32f }) Beam(shape, wood, new Vector3(x, -0.1f, 0.35f), new Vector3(x, 7f, -0.55f), 0.1f, 0.09f, Vector3.right);
            for (int i = 0; i < 17; i++)
            {
                float y = 0.3f + 0.4f * i, z = 0.35f - 0.127f * y;
                Pipe(shape, dark, new[] { new Vector3(-0.38f, y, z), new(0.38f, y, z) }, new[] { 0.035f, 0.035f }, 6);
                if (i % 4 == 1) foreach (float x in new[] { -0.32f, 0.32f }) Pipe(shape, rope, new[] { new Vector3(x, y - 0.07f, z), new(x, y + 0.07f, z) }, new[] { 0.085f, 0.085f }, 7);
            }
            Vector3 lamp = new(0.72f, 0.16f, 0.4f);
            Pipe(shape, iron, new[] { lamp + Vector3.down * 0.16f, lamp + Vector3.down * 0.1f }, new[] { 0.16f, 0.15f }, 9);
            Pipe(shape, light, new[] { lamp + Vector3.down * 0.1f, lamp + Vector3.up * 0.05f, lamp + Vector3.up * 0.18f }, new[] { 0.1f, 0.135f, 0.1f }, 9);
            Pipe(shape, iron, new[] { lamp + Vector3.up * 0.18f, lamp + Vector3.up * 0.28f }, new[] { 0.15f, 0.03f }, 9);
            return shape.Build();
        }

        // A carved post with a cushion on top, a metre and a half up.
        static Mesh CrownPost()
        {
            const int wood = 0, dark = 1, red = 2, gold = 3;
            var shape = new Shape(4);
            Pipe(shape, dark, new[] { new Vector3(0f, -0.2f, 0f), new(0f, 0.12f, 0f), new(0f, 0.2f, 0f) }, new[] { 0.34f, 0.32f, 0.2f }, 10);
            Pipe(shape, wood, new[] { new Vector3(0f, 0.2f, 0f), new(0f, 0.45f, 0f), new(0f, 0.7f, 0f), new(0f, 1f, 0f), new(0f, 1.3f, 0f) }, new[] { 0.13f, 0.17f, 0.12f, 0.16f, 0.12f }, 10);
            foreach (float y in new[] { 0.57f, 0.86f }) Pipe(shape, gold, new[] { new Vector3(0f, y - 0.025f, 0f), new(0f, y + 0.025f, 0f) }, new[] { 0.165f, 0.165f }, 10);
            Pipe(shape, dark, new[] { new Vector3(0f, 1.28f, 0f), new(0f, 1.36f, 0f) }, new[] { 0.3f, 0.34f }, 10);
            Blob(shape, red, new Vector3(0f, 1.46f, 0f), n =>
            {
                float P(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), 0.55f);
                return new Vector3(P(n.x) * 0.36f, n.y * 0.12f - 0.05f * Mathf.Max(0f, n.y), P(n.z) * 0.36f);
            }, 8, 16);
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    Blob(shape, gold, new Vector3(x * 0.34f, 1.44f, z * 0.34f), n => n * 0.045f, 4, 6);
            return shape.Build();
        }
    }
}
