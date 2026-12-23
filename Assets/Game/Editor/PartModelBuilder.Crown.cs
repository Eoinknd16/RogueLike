using System.IO;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>What's round the Mother Toad's arena: the kerb that holds the water, the wheel that lets it in, rafts, and the belt her eggs come in on.</summary>
    static partial class PartModelBuilder
    {
        const string CrownOut = "Assets/Game/Art/LivingArsenal/Crown/";
        const float KerbRadius = 49f;   // the same as the toad's Pool Radius

        [MenuItem("Roguelike/Build Crown Models")]
        static void BuildCrown()
        {
            Directory.CreateDirectory(CrownOut);
            AssetDatabase.Refresh();
            var wood = Paint("Crown_wood", "A4632F");
            var dark = Paint("Crown_woodDark", "6E3A22");
            var iron = Paint("Crown_iron", "5C6277");
            var brass = Paint("Crown_brass", "E7A83A");
            var red = Paint("Crown_red", "D93A3F");
            var rope = Paint("Crown_rope", "EFD19E");
            var stone = Paint("Crown_stone", "E2B377");
            var stoneDark = Paint("Crown_stoneDark", "B97A4B");
            var teal = Paint("Crown_teal", "1FA393");
            var straw = Paint("Crown_straw", "F2BE55");
            var black = Paint("Crown_black", "241428");
            Paint("Crown_water", "12B3BC");
            string old = outFolder;
            outFolder = CrownOut;
            try
            {
                Save("Crown_Kerb", Kerb(), stone, stoneDark);
                Save("Crown_Raft", Raft(), wood, dark, rope, teal, red);
                Save("Crown_Sluice", Sluice(), stone, stoneDark, iron, brass, teal);
                Save("Crown_Wheel", SluiceWheel(), red, brass, iron);
                Save("Belt_Frame", BeltFrame(), wood, dark, iron, brass, red, black);
                Save("Belt_Slat", BeltSlat(), dark, iron);
                Save("Belt_Stamp", BeltStamp(), brass, iron, red, black);
                Save("Belt_Latch", BeltLatch(), iron, red, brass);
                Save("Belt_Basket", Basket(), straw, dark, red);
                var silver = Paint("Crown_silver", "BFE8F5");
                var glint = Paint("Crown_glint", "F4FDFF");
                var violet = Paint("Crown_violet", "7A3FA8");
                Save("Mirror_Frame", MirrorFrame(), brass, violet, dark);
                Save("Mirror_Glass", MirrorGlass(), silver, glint);
                Save("Plume_Grate", PlumeGrate(), stone, stoneDark, black, iron);
                Save("Plume_Slat", PlumeSlat(), iron, brass);
                Save("Plume_Lever", PlumeLever(), stoneDark, iron, brass);
                Save("Plume_Handle", PlumeHandle(), iron, red);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        // A ring of sloped stones, low enough to walk over. Every so often one's gone dark.
        static Mesh Kerb()
        {
            const int stone = 0, dark = 1, stones = 92;
            var shape = new Shape(2);
            for (int i = 0; i < stones; i++)
            {
                float gap = 0.006f, a = (i / (float)stones + gap * 0.1f) * Mathf.PI * 2f, b = ((i + 1) / (float)stones - gap * 0.1f) * Mathf.PI * 2f;
                float tall = 0.4f + 0.035f * ((i * 7 % 5) - 2) * 0.5f, set = 0.05f * ((i * 11 % 7) - 3) / 3f;
                Vector3 P(float ang, float r, float y) => new(Mathf.Sin(ang) * (KerbRadius + r + set), y, Mathf.Cos(ang) * (KerbRadius + r + set));
                int m = i % 6 == 2 ? dark : stone;
                float[] rs = { -0.75f, -0.32f, 0.36f, 0.85f }, ys = { -0.25f, tall, tall, -0.25f };
                for (int k = 0; k < 3; k++) shape.Quad(m, P(a, rs[k], ys[k]), P(a, rs[k + 1], ys[k + 1]), P(b, rs[k + 1], ys[k + 1]), P(b, rs[k], ys[k]));
                shape.Quad(m, P(a, rs[0], ys[0]), P(a, rs[3], ys[3]), P(a, rs[2], ys[2]), P(a, rs[1], ys[1]));
                shape.Quad(m, P(b, rs[0], ys[0]), P(b, rs[1], ys[1]), P(b, rs[2], ys[2]), P(b, rs[3], ys[3]));
            }
            return shape.Build();
        }

        // Planks lashed over four barrels, 0.95 high, with a rag on a stick.
        static Mesh Raft()
        {
            const int wood = 0, dark = 1, rope = 2, teal = 3, red = 4;
            var shape = new Shape(5);
            foreach (float x in new[] { -0.95f, 0.95f })
                foreach (float z in new[] { -0.8f, 0.8f })
                {
                    Vector3 c = new(x, 0.38f, z);
                    Pipe(shape, (x > 0f) == (z > 0f) ? teal : red, new[] { c + Vector3.back * 0.62f, c + Vector3.back * 0.6f, c + Vector3.back * 0.25f, c + Vector3.forward * 0.25f, c + Vector3.forward * 0.6f, c + Vector3.forward * 0.62f }, new[] { 0.02f, 0.29f, 0.37f, 0.37f, 0.29f, 0.02f }, 12);
                    foreach (float at in new[] { -0.36f, 0.36f })
                        Pipe(shape, dark, new[] { c + Vector3.forward * (at - 0.04f), c + Vector3.forward * (at + 0.04f) }, new[] { 0.365f, 0.365f }, 12);
                }
            foreach (float z in new[] { -0.8f, 0.8f }) Beam(shape, dark, new Vector3(-1.7f, 0.8f, z), new Vector3(1.7f, 0.8f, z), 0.16f, 0.12f, Vector3.up);
            for (int i = 0; i < 8; i++)
            {
                float x = -1.5f + i * 0.43f, long_ = 1.55f + 0.1f * ((i * 5 % 4) - 1.5f), up = 0.9f + 0.012f * ((i * 3 % 5) - 2);
                Beam(shape, i % 3 == 1 ? dark : wood, new Vector3(x, up, -long_), new Vector3(x + 0.02f * (i % 2), up, long_), 0.38f, 0.1f, Vector3.up);
            }
            foreach (float z in new[] { -0.8f, 0.8f })
                foreach (float x in new[] { -1.25f, 0.1f, 1.3f })
                    Pipe(shape, rope, new[] { new Vector3(x, 0.68f, z - 0.15f), new(x, 0.985f, z - 0.12f), new(x, 0.985f, z + 0.12f), new(x, 0.68f, z + 0.15f) }, new[] { 0.035f, 0.045f, 0.045f, 0.035f }, 6);
            Pipe(shape, dark, new[] { new Vector3(1.35f, 0.9f, 1.3f), new(1.38f, 2.3f, 1.32f) }, new[] { 0.045f, 0.03f }, 6);
            Vector3 f = new(1.37f, 2.22f, 1.31f);
            shape.Quad(red, f, f + new Vector3(-0.62f, -0.08f, 0.12f), f + new Vector3(-0.5f, -0.42f, 0.05f), f + new Vector3(0f, -0.45f, 0f));
            shape.Quad(red, f + new Vector3(0f, -0.45f, 0f), f + new Vector3(-0.5f, -0.42f, 0.05f), f + new Vector3(-0.62f, -0.08f, 0.12f), f);
            return shape.Build();
        }

        // A block with a pipe over the top and down the back, and somewhere for the wheel. Its front is +Z.
        static Mesh Sluice()
        {
            const int stone = 0, dark = 1, iron = 2, brass = 3, teal = 4;
            var shape = new Shape(5);
            void Box(int m, Vector3 low, Vector3 high) => Beam(shape, m, new Vector3((low.x + high.x) * 0.5f, low.y, (low.z + high.z) * 0.5f), new Vector3((low.x + high.x) * 0.5f, high.y, (low.z + high.z) * 0.5f), high.x - low.x, high.z - low.z, Vector3.forward);
            Box(dark, new Vector3(-0.95f, -0.3f, -0.55f), new Vector3(0.95f, 0.22f, 0.55f));
            Box(stone, new Vector3(-0.78f, 0.22f, -0.42f), new Vector3(0.78f, 1.95f, 0.36f));
            Box(dark, new Vector3(-0.88f, 1.95f, -0.5f), new Vector3(0.88f, 2.15f, 0.44f));
            Pipe(shape, brass, new[] { new Vector3(0f, 1.35f, 0.34f), new(0f, 1.35f, 0.4f), new(0f, 1.35f, 0.42f) }, new[] { 0.32f, 0.3f, 0.12f }, 14);
            // Pipes out of both sides, and away into the ground.
            foreach (float s in new[] { -1f, 1f })
            {
                Pipe(shape, teal, new[] { new Vector3(0.7f * s, 0.95f, -0.05f), new(1.05f * s, 0.95f, -0.05f), new(1.35f * s, 0.85f, -0.05f), new(1.48f * s, 0.55f, -0.05f), new(1.5f * s, -0.3f, -0.05f) }, new[] { 0.19f, 0.19f, 0.19f, 0.19f, 0.19f }, 12);
                Pipe(shape, iron, new[] { new Vector3(0.78f * s, 0.95f, -0.05f), new(0.9f * s, 0.95f, -0.05f) }, new[] { 0.27f, 0.27f }, 10);
                Pipe(shape, iron, new[] { new Vector3(1.5f * s, 0.3f, -0.05f), new(1.5f * s, 0.18f, -0.05f) }, new[] { 0.27f, 0.27f }, 10);
            }
            // A gauge nobody's read in years.
            Pipe(shape, brass, new[] { new Vector3(0f, 2.15f, 0f), new(0f, 2.32f, 0f) }, new[] { 0.06f, 0.06f }, 8);
            Pipe(shape, brass, new[] { new Vector3(0f, 2.55f, -0.07f), new(0f, 2.55f, 0.07f), new(0f, 2.55f, 0.09f) }, new[] { 0.25f, 0.25f, 0.21f }, 16);
            Pipe(shape, stone, new[] { new Vector3(0f, 2.55f, 0.085f), new(0f, 2.55f, 0.1f) }, new[] { 0.2f, 0.2f }, 16);
            Beam(shape, dark, new Vector3(0f, 2.55f, 0.115f), new Vector3(-0.12f, 2.68f, 0.115f), 0.03f, 0.02f, Vector3.forward);
            return shape.Build();
        }

        // Turns about Z, at its own middle.
        static Mesh SluiceWheel()
        {
            const int red = 0, brass = 1, iron = 2;
            var shape = new Shape(3);
            const int parts = 20;
            const float r = 0.62f;
            var ring = new Vector3[parts + 1];
            var thick = new float[parts + 1];
            for (int i = 0; i <= parts; i++)
            {
                float a = i * Mathf.PI * 2f / parts;
                ring[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0.1f);
                thick[i] = 0.065f;
            }
            Pipe(shape, red, ring, thick, 8);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f + 0.3f;
                Vector3 way = new(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Pipe(shape, red, new[] { way * 0.1f + Vector3.forward * 0.1f, way * r + Vector3.forward * 0.1f }, new[] { 0.055f, 0.04f }, 6);
                Blob(shape, brass, way * (r + 0.05f) + Vector3.forward * 0.1f, n => n * 0.085f, 5, 8);
            }
            Pipe(shape, iron, new[] { new Vector3(0f, 0f, -0.1f), new(0f, 0f, 0.16f) }, new[] { 0.09f, 0.09f }, 10);
            Blob(shape, brass, new Vector3(0f, 0f, 0.17f), n => Vector3.Scale(n, new Vector3(0.14f, 0.14f, 0.08f)), 6, 10);
            return shape.Build();
        }

        // Eight metres of belt along X at 1.05, a hopper at one end and a crate at the other, and the stamp's posts in the middle. The road's at +Z.
        static Mesh BeltFrame()
        {
            const int wood = 0, dark = 1, iron = 2, brass = 3, red = 4, black = 5;
            var shape = new Shape(6);
            foreach (float z in new[] { -0.55f, 0.55f })
            {
                Beam(shape, dark, new Vector3(-4.3f, 0.93f, z), new Vector3(4.3f, 0.93f, z), 0.1f, 0.24f, Vector3.up);
                for (int i = 0; i < 5; i++)
                {
                    float x = -3.7f + i * 1.85f;
                    Beam(shape, wood, new Vector3(x, 0.9f, z), new Vector3(x + (i % 2 == 0 ? 0.12f : -0.12f), -0.3f, z * 1.25f), 0.13f, 0.13f, Vector3.forward);
                }
            }
            for (int i = 0; i < 5; i++) Beam(shape, dark, new Vector3(-3.7f + i * 1.85f, 0.4f, -0.62f), new Vector3(-3.7f + i * 1.85f, 0.4f, 0.62f), 0.09f, 0.09f, Vector3.up);
            // Rollers, with cogs on the road's side.
            for (int i = 0; i < 9; i++)
            {
                float x = -4f + i;
                Pipe(shape, iron, new[] { new Vector3(x, 0.93f, -0.52f), new(x, 0.93f, 0.52f) }, new[] { 0.075f, 0.075f }, 8);
                if (i % 2 != 0) continue;
                Pipe(shape, brass, new[] { new Vector3(x, 0.93f, 0.61f), new(x, 0.93f, 0.68f) }, new[] { 0.2f, 0.2f }, 10);
                for (int t = 0; t < 8; t++)
                {
                    float a = t * Mathf.PI / 4f;
                    Vector3 c = new(x + Mathf.Cos(a) * 0.21f, 0.93f + Mathf.Sin(a) * 0.21f, 0.645f);
                    Blob(shape, brass, c, n => n * 0.045f, 4, 5);
                }
            }
            // The hopper they come out of.
            Pipe(shape, brass, new[] { new Vector3(-4.35f, 1.35f, 0f), new(-4.35f, 1.75f, 0f), new(-4.35f, 2.5f, 0f), new(-4.35f, 2.62f, 0f) }, new[] { 0.52f, 0.52f, 0.98f, 1f }, 16);
            Pipe(shape, black, new[] { new Vector3(-4.35f, 2.63f, 0f), new(-4.35f, 2.64f, 0f) }, new[] { 0.9f, 0.9f }, 16);
            Beam(shape, wood, new Vector3(-4.75f, -0.3f, 0f), new Vector3(-4.75f, 1.9f, 0f), 0.5f, 0.9f, Vector3.forward);
            Pipe(shape, iron, new[] { new Vector3(-4.35f, 2.0f, 0f), new(-4.35f, 2.1f, 0f) }, new[] { 0.72f, 0.78f }, 16);
            // The crate they go into, with an arrow on it.
            Beam(shape, wood, new Vector3(4.55f, 0.35f, 0f), new Vector3(4.55f, 2.05f, 0f), 0.95f, 1.35f, Vector3.forward);
            Beam(shape, black, new Vector3(4.06f, 1.08f, 0f), new Vector3(4.06f, 1.78f, 0f), 0.02f, 0.8f, Vector3.forward);
            foreach (float y in new[] { 0.42f, 1.98f }) Beam(shape, dark, new Vector3(4.04f, y, 0.69f), new Vector3(5.06f, y, 0.69f), 0.14f, 0.05f, Vector3.forward);
            Beam(shape, dark, new Vector3(4.55f, -0.3f, 0f), new Vector3(4.55f, 0.35f, 0f), 0.8f, 1.1f, Vector3.forward);
            Beam(shape, red, new Vector3(4.28f, 1.2f, 0.7f), new Vector3(4.72f, 1.2f, 0.7f), 0.12f, 0.03f, Vector3.forward);
            shape.Quad(red, new Vector3(4.68f, 1.42f, 0.715f), new Vector3(4.92f, 1.2f, 0.715f), new Vector3(4.92f, 1.2f, 0.715f), new Vector3(4.68f, 0.98f, 0.715f));
            shape.Quad(red, new Vector3(4.68f, 0.98f, 0.715f), new Vector3(4.92f, 1.2f, 0.715f), new Vector3(4.92f, 1.2f, 0.715f), new Vector3(4.68f, 1.42f, 0.715f));
            // Two posts for the stamp to slide on, and what the latch hangs from.
            foreach (float x in new[] { -0.82f, 0.82f })
            {
                Beam(shape, dark, new Vector3(x, -0.3f, -0.1f), new Vector3(x, 4.1f, -0.1f), 0.16f, 0.2f, Vector3.forward);
                Blob(shape, brass, new Vector3(x, 4.18f, -0.1f), n => n * 0.13f, 6, 8);
            }
            Beam(shape, wood, new Vector3(-1f, 3.98f, -0.1f), new Vector3(1f, 3.98f, -0.1f), 0.2f, 0.24f, Vector3.up);
            Beam(shape, iron, new Vector3(-0.82f, 2.95f, -0.34f), new Vector3(0.82f, 2.95f, -0.34f), 0.08f, 0.12f, Vector3.up);
            return shape.Build();
        }

        static Mesh BeltSlat()
        {
            const int dark = 0, iron = 1;
            var shape = new Shape(2);
            Beam(shape, dark, new Vector3(0f, 0f, -0.48f), new Vector3(0f, 0f, 0.48f), 0.43f, 0.07f, Vector3.up);
            foreach (float z in new[] { -0.36f, 0.36f }) Blob(shape, iron, new Vector3(0f, 0.035f, z), n => n * 0.035f, 4, 6);
            return shape.Build();
        }

        // Stands on the belt when it's down: a brass block with a face like a coin, and a handle nobody's got hold of.
        static Mesh BeltStamp()
        {
            const int brass = 0, iron = 1, red = 2, black = 3;
            var shape = new Shape(4);
            Beam(shape, black, new Vector3(0f, 0.32f, 0f), new Vector3(0f, 0.42f, 0f), 1.02f, 0.86f, Vector3.forward);
            Beam(shape, brass, new Vector3(0f, 0.42f, 0f), new Vector3(0f, 1.9f, 0f), 1.24f, 0.74f, Vector3.forward);
            Beam(shape, iron, new Vector3(0f, 1.78f, 0f), new Vector3(0f, 1.98f, 0f), 1.36f, 0.84f, Vector3.forward);
            Beam(shape, iron, new Vector3(0f, 0.42f, 0f), new Vector3(0f, 0.58f, 0f), 1.36f, 0.84f, Vector3.forward);
            // An egg, stamped on the front of it.
            Blob(shape, red, new Vector3(0f, 1.16f, 0.375f), n => new Vector3(n.x * 0.27f, n.y * (0.37f - 0.03f * n.y), n.z * 0.05f), 10, 16);
            Beam(shape, brass, new Vector3(-0.02f, 1.0f, 0.44f), new Vector3(-0.02f, 1.34f, 0.44f), 0.07f, 0.03f, Vector3.forward);
            Beam(shape, brass, new Vector3(0.09f, 1.24f, 0.44f), new Vector3(-0.02f, 1.34f, 0.44f), 0.06f, 0.03f, Vector3.forward);
            foreach (float x in new[] { -0.56f, 0.56f }) foreach (float y in new[] { 0.68f, 1.66f }) Blob(shape, iron, new Vector3(x, y, 0.38f), n => n * 0.05f, 4, 6);
            Pipe(shape, iron, new[] { new Vector3(0f, 1.98f, 0f), new(0f, 2.35f, 0f) }, new[] { 0.1f, 0.1f }, 8);
            Pipe(shape, red, new[] { new Vector3(-0.42f, 2.38f, 0f), new(-0.4f, 2.38f, 0f), new(0.4f, 2.38f, 0f), new(0.42f, 2.38f, 0f) }, new[] { 0.03f, 0.085f, 0.085f, 0.03f }, 8);
            return shape.Build();
        }

        // A hook holding a chain, with something round and red on it to aim at. Hangs from its own middle.
        static Mesh BeltLatch()
        {
            const int iron = 0, red = 1, brass = 2;
            var shape = new Shape(3);
            Pipe(shape, iron, new[] { new Vector3(0f, 0.4f, -0.1f), new(0f, 0.2f, -0.05f), new(0f, 0f, 0f) }, new[] { 0.04f, 0.05f, 0.06f }, 8);
            Pipe(shape, red, new[] { new Vector3(0f, 0f, -0.05f), new(0f, 0f, 0.05f) }, new[] { 0.34f, 0.34f }, 18);
            Pipe(shape, brass, new[] { new Vector3(0f, 0f, 0.045f), new(0f, 0f, 0.07f) }, new[] { 0.23f, 0.23f }, 18);
            Pipe(shape, red, new[] { new Vector3(0f, 0f, 0.065f), new(0f, 0f, 0.095f) }, new[] { 0.11f, 0.1f }, 14);
            return shape.Build();
        }

        // A dressing mirror three and a half metres tall, facing +Z, on two clawed feet.
        static Mesh MirrorFrame()
        {
            const int brass = 0, violet = 1, dark = 2;
            var shape = new Shape(3);
            Beam(shape, dark, new Vector3(0f, 0.36f, -0.1f), new Vector3(0f, 3.2f, -0.1f), 1.9f, 0.06f, Vector3.forward);
            foreach (float x in new[] { -1f, 1f })
            {
                Beam(shape, violet, new Vector3(x, 0.3f, 0f), new Vector3(x, 3.1f, 0f), 0.24f, 0.24f, Vector3.forward);
                Beam(shape, brass, new Vector3(x * 0.86f, 0.36f, 0.1f), new Vector3(x * 0.86f, 3.06f, 0.1f), 0.06f, 0.08f, Vector3.forward);
                Blob(shape, brass, new Vector3(x, 3.22f, 0f), n => n * 0.19f, 7, 10);
                Pipe(shape, brass, new[] { new Vector3(x, 0.42f, 0f), new(x, 0.2f, 0.1f), new(x * 1.06f, 0.02f, 0.42f), new(x * 1.06f, -0.15f, 0.52f) }, new[] { 0.13f, 0.12f, 0.1f, 0.05f }, 8);
                Pipe(shape, brass, new[] { new Vector3(x, 0.42f, 0f), new(x, 0.2f, -0.1f), new(x * 1.06f, 0.02f, -0.42f), new(x * 1.06f, -0.15f, -0.52f) }, new[] { 0.13f, 0.12f, 0.1f, 0.05f }, 8);
            }
            foreach (float y in new[] { 0.34f, 3.08f }) Beam(shape, violet, new Vector3(-1f, y, 0f), new Vector3(1f, y, 0f), 0.22f, 0.22f, Vector3.up);
            // A crest with an eye in it. Something's always looking.
            Pipe(shape, violet, new[] { new Vector3(-0.8f, 3.14f, 0f), new(-0.45f, 3.42f, 0f), new(0f, 3.56f, 0f), new(0.45f, 3.42f, 0f), new(0.8f, 3.14f, 0f) }, new[] { 0.08f, 0.13f, 0.16f, 0.13f, 0.08f }, 8);
            Blob(shape, brass, new Vector3(0f, 3.5f, 0.1f), n => Vector3.Scale(n, new Vector3(0.24f, 0.16f, 0.12f)), 8, 14);
            Blob(shape, dark, new Vector3(0f, 3.5f, 0.2f), n => Vector3.Scale(n, new Vector3(0.05f, 0.12f, 0.04f)), 6, 8);
            return shape.Build();
        }

        static Mesh MirrorGlass()
        {
            const int silver = 0, glint = 1;
            var shape = new Shape(2);
            Beam(shape, silver, new Vector3(0f, 0.42f, 0f), new Vector3(0f, 3f, 0f), 1.72f, 0.06f, Vector3.forward);
            // Two bars of light across it, on both faces.
            foreach (var (low, wide) in new[] { (0.9f, 0.34f), (1.62f, 0.13f) })
            {
                Vector3 a = new(-0.82f, low, 0.034f), b = new(0.82f, low + 1.05f, 0.034f), up = Vector3.up * wide;
                shape.Quad(glint, a, b, b + up, a + up);
                shape.Quad(glint, a + up, b + up, b, a);
            }
            return shape.Build();
        }

        // A square hole in the road with a stone lip, three metres across.
        static Mesh PlumeGrate()
        {
            const int stone = 0, dark = 1, black = 2, iron = 3;
            var shape = new Shape(4);
            foreach (float s in new[] { -1f, 1f })
            {
                Beam(shape, stone, new Vector3(-1.95f, 0.02f, s * 1.72f), new Vector3(1.95f, 0.02f, s * 1.72f), 0.46f, 0.3f, Vector3.up);
                Beam(shape, dark, new Vector3(s * 1.72f, 0.0f, -1.5f), new Vector3(s * 1.72f, 0.0f, 1.5f), 0.46f, 0.28f, Vector3.up);
                Beam(shape, iron, new Vector3(-1.5f, 0.1f, s * 1.46f), new Vector3(1.5f, 0.1f, s * 1.46f), 0.08f, 0.1f, Vector3.up);
            }
            Beam(shape, black, new Vector3(-1.52f, 0.01f, 0f), new Vector3(1.52f, 0.01f, 0f), 3.04f, 0.04f, Vector3.up);
            return shape.Build();
        }

        // Turns about X, at its own middle.
        static Mesh PlumeSlat()
        {
            const int iron = 0, brass = 1;
            var shape = new Shape(2);
            Beam(shape, iron, new Vector3(-1.44f, 0f, 0f), new Vector3(1.44f, 0f, 0f), 0.4f, 0.045f, Vector3.up);
            Pipe(shape, brass, new[] { new Vector3(-1.5f, 0f, 0f), new(1.5f, 0f, 0f) }, new[] { 0.035f, 0.035f }, 6);
            return shape.Build();
        }

        static Mesh PlumeLever()
        {
            const int stone = 0, iron = 1, brass = 2;
            var shape = new Shape(3);
            Beam(shape, stone, new Vector3(0f, -0.25f, 0f), new Vector3(0f, 0.32f, 0f), 0.72f, 0.72f, Vector3.forward);
            Beam(shape, iron, new Vector3(0f, 0.32f, 0f), new Vector3(0f, 0.88f, 0f), 0.34f, 0.46f, Vector3.forward);
            Pipe(shape, brass, new[] { new Vector3(-0.24f, 0.95f, 0f), new(0.24f, 0.95f, 0f) }, new[] { 0.2f, 0.2f }, 14);
            Pipe(shape, iron, new[] { new Vector3(-0.29f, 0.95f, 0f), new(0.29f, 0.95f, 0f) }, new[] { 0.08f, 0.08f }, 8);
            return shape.Build();
        }

        // Up from its own pivot.
        static Mesh PlumeHandle()
        {
            const int iron = 0, red = 1;
            var shape = new Shape(2);
            Pipe(shape, iron, new[] { new Vector3(0f, 0f, 0f), new(0f, 0.95f, 0f) }, new[] { 0.05f, 0.04f }, 8);
            Blob(shape, red, new Vector3(0f, 1.02f, 0f), n => n * 0.13f, 8, 12);
            return shape.Build();
        }

        // Straw, wide at the top, half full of more straw.
        static Mesh Basket()
        {
            const int straw = 0, dark = 1, red = 2;
            var shape = new Shape(3);
            Pipe(shape, straw, new[] { new Vector3(0f, -0.05f, 0f), new(0f, 0f, 0f), new(0f, 0.25f, 0f), new(0f, 0.55f, 0f), new(0f, 0.6f, 0f), new(0f, 0.52f, 0f), new(0f, 0.3f, 0f) }, new[] { 0.5f, 0.55f, 0.68f, 0.78f, 0.74f, 0.68f, 0.6f }, 18);
            foreach (float y in new[] { 0.14f, 0.34f }) Pipe(shape, dark, new[] { new Vector3(0f, y, 0f), new(0f, y + 0.05f, 0f) }, new[] { 0.63f + 0.32f * y, 0.64f + 0.32f * y }, 18);
            Blob(shape, straw, new Vector3(0f, 0.26f, 0f), n => new Vector3(n.x * 0.62f, n.y * 0.1f + 0.03f * Mathf.Sin(n.x * 14f) * Mathf.Sin(n.z * 11f), n.z * 0.62f), 8, 16);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 0.7f + i * i * 0.13f, r = 0.35f + 0.25f * ((i * 5 % 7) / 7f);
                Vector3 p = new(Mathf.Cos(a) * r, 0.32f, Mathf.Sin(a) * r), way = new Vector3(Mathf.Cos(a * 2.3f), 0.5f, Mathf.Sin(a * 2.3f)) * 0.22f;
                Pipe(shape, straw, new[] { p, p + way }, new[] { 0.018f, 0.006f }, 4);
            }
            foreach (float s in new[] { -1f, 1f })
                Pipe(shape, red, new[] { new Vector3(0.75f * s, 0.5f, -0.2f), new(0.92f * s, 0.62f, -0.1f), new(0.92f * s, 0.62f, 0.1f), new(0.75f * s, 0.5f, 0.2f) }, new[] { 0.035f, 0.04f, 0.04f, 0.035f }, 6);
            return shape.Build();
        }
    }
}
