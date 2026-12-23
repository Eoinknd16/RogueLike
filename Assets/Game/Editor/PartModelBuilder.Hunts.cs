using System.IO;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>The board posters hang on, and what whoever's on them wears.</summary>
    static partial class PartModelBuilder
    {
        const string HuntOut = "Assets/Game/Art/LivingArsenal/Hunts/";

        [MenuItem("Roguelike/Build Hunt Models")]
        static void BuildHunts()
        {
            Directory.CreateDirectory(HuntOut);
            AssetDatabase.Refresh();
            var wood = Paint("Hunt_wood", "A4632F");
            var dark = Paint("Hunt_woodDark", "6E3A22");
            var iron = Paint("Hunt_iron", "5C6277");
            var gold = Paint("Hunt_gold", "FFC23C");
            var red = Paint("Hunt_red", "C93A4B");
            var paper = Paint("Hunt_paper", "F2DCA0");
            var felt = Paint("Hunt_felt", "3A2A4E");
            var cream = Paint("Hunt_cream", "FFF1CF");
            var teal = Paint("Hunt_teal", "17A594");
            var copper = Paint("Hunt_copper", "D9743A");
            string old = outFolder;
            outFolder = HuntOut;
            try
            {
                Save("Hunt_Board", WantedBoard(), wood, dark, iron, gold, red, paper);
                Save("Hunt_Bowler", Bowler(), felt, red, gold);
                Save("Hunt_PartyHat", PartyHat(), teal, cream, red);
                Save("Hunt_Saucepan", Saucepan(), copper, dark, iron);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        // Three metres of planks between two posts, facing +Z, under a small roof. The corners of older posters are still nailed to it.
        static Mesh WantedBoard()
        {
            const int wood = 0, dark = 1, iron = 2, gold = 3, red = 4, paper = 5;
            var shape = new Shape(6);
            foreach (float x in new[] { -1.55f, 1.55f })
            {
                Beam(shape, dark, new Vector3(x, -0.3f, 0f), new Vector3(x, 2.5f, 0f), 0.17f, 0.17f, Vector3.forward);
                Beam(shape, dark, new Vector3(x, 0f, -0.05f), new Vector3(x, 0.95f, -0.62f), 0.1f, 0.1f, Vector3.right);
                foreach (float y in new[] { 0.72f, 2.12f })
                {
                    Beam(shape, iron, new Vector3(x - 0.1f, y, 0.02f), new Vector3(x + 0.1f, y, 0.02f), 0.09f, 0.2f, Vector3.forward);
                    Blob(shape, gold, new Vector3(x, y, 0.13f), n => n * 0.03f, 4, 6);
                }
            }
            // Planks, none of them quite level.
            for (int i = 0; i < 6; i++)
            {
                float y = 0.72f + i * 0.27f, tilt = ((i * 7 % 5) - 2) * 0.008f, inset = (i * 3 % 4) * 0.02f;
                Beam(shape, i % 3 == 1 ? dark : wood, new Vector3(-1.62f + inset, y - tilt, -0.02f), new Vector3(1.62f - inset, y + tilt, -0.02f), 0.075f, 0.25f, new Vector3(0f, 1f, i % 2 == 0 ? 0.16f : -0.14f));
            }
            // The roof: two slopes of shingles over a ridge.
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 9; i++)
                {
                    float x = -1.76f + i * 0.44f, drop = (i * 5 % 3) * 0.012f;
                    for (int r = 0; r < 2; r++)
                    {
                        Vector3 top = new(x, 2.78f - r * 0.13f + 0.02f * (1 - r), side * (0.02f + r * 0.21f)), low = new(x, 2.78f - (r + 1) * 0.145f - drop, side * (0.02f + (r + 1) * 0.225f));
                        Beam(shape, (i + r) % 4 == 0 ? dark : red, top, low, 0.42f, 0.045f, Vector3.Cross(Vector3.right, low - top) * -side);
                    }
                }
            Beam(shape, dark, new Vector3(-2f, 2.82f, 0f), new Vector3(2f, 2.82f, 0f), 0.1f, 0.1f, Vector3.up);
            foreach (float x in new[] { -2f, 2f }) Blob(shape, gold, new Vector3(x, 2.82f, 0f), n => n * 0.085f, 6, 8);
            // Corners somebody tore the rest off.
            foreach (var (x, y, turn) in new[] { (-1.28f, 1.98f, 0f), (0.52f, 2.02f, 90f), (1.3f, 0.9f, 180f), (-0.42f, 0.8f, 200f), (0.9f, 2.0f, 20f), (-0.9f, 0.84f, 100f) })
            {
                Vector3 P(float a, float r) => new(x + Mathf.Cos((turn + a) * Mathf.Deg2Rad) * r, y + Mathf.Sin((turn + a) * Mathf.Deg2Rad) * r, 0.045f);
                shape.Quad(paper, P(0f, 0.05f), P(90f, 0.13f), P(160f, 0.06f), P(270f, 0.1f));
                shape.Quad(paper, P(270f, 0.1f), P(160f, 0.06f), P(90f, 0.13f), P(0f, 0.05f));
                Blob(shape, iron, new Vector3(x, y, 0.05f), n => n * 0.02f, 4, 6);
            }
            foreach (float x in new[] { -0.95f, 0f, 0.95f }) Blob(shape, gold, new Vector3(x, 2.0f, 0.13f), n => n * 0.032f, 5, 8);
            // A lamp on a hook, so it can be read at night.
            Pipe(shape, iron, new[] { new Vector3(1.6f, 2.36f, 0.05f), new(1.68f, 2.42f, 0.24f), new(1.72f, 2.36f, 0.4f) }, new[] { 0.022f, 0.022f, 0.016f }, 6);
            Pipe(shape, gold, new[] { new Vector3(1.72f, 2.02f, 0.4f), new(1.72f, 2.06f, 0.4f), new(1.72f, 2.17f, 0.4f), new(1.72f, 2.28f, 0.4f), new(1.72f, 2.34f, 0.4f) }, new[] { 0.09f, 0.11f, 0.125f, 0.1f, 0.03f }, 8);
            Pipe(shape, iron, new[] { new Vector3(1.72f, 1.98f, 0.4f), new(1.72f, 2.03f, 0.4f) }, new[] { 0.12f, 0.12f }, 8);
            return shape.Build();
        }

        // Hats are made for a head one radius across, standing on their brims.
        static Mesh Bowler()
        {
            const int felt = 0, band = 1, gold = 2;
            var shape = new Shape(3);
            const int sides = 20;
            Pipe(shape, felt, new[] { new Vector3(0f, 0.05f, 0f), new(0f, 0f, 0f), new(0f, 0.02f, 0f), new(0f, 0.1f, 0f) }, new[] { 0.5f, 0.6f, 0.78f, 0.82f }, sides);
            Pipe(shape, felt, new[] { new Vector3(0f, 0.1f, 0f), new(0f, 0.07f, 0f) }, new[] { 0.8f, 0.5f }, sides);
            Pipe(shape, felt, new[] { new Vector3(0f, 0.04f, 0f), new(0f, 0.28f, 0f), new(0f, 0.48f, 0f), new(0f, 0.62f, 0f), new(0f, 0.7f, 0f), new(0f, 0.72f, 0f) }, new[] { 0.5f, 0.52f, 0.47f, 0.35f, 0.18f, 0.03f }, sides);
            Pipe(shape, band, new[] { new Vector3(0f, 0.08f, 0f), new(0f, 0.22f, 0f) }, new[] { 0.525f, 0.54f }, sides);
            Blob(shape, gold, new Vector3(0.53f, 0.16f, 0.06f), n => Vector3.Scale(n, new Vector3(0.04f, 0.08f, 0.08f)), 5, 8);
            // Somebody's feather.
            Pipe(shape, band, new[] { new Vector3(0.52f, 0.16f, 0f), new(0.6f, 0.42f, -0.1f), new(0.6f, 0.66f, -0.26f), new(0.52f, 0.8f, -0.44f) }, new[] { 0.02f, 0.07f, 0.06f, 0.005f }, 6);
            return shape.Build();
        }

        static Mesh PartyHat()
        {
            const int teal = 0, cream = 1, red = 2;
            var shape = new Shape(3);
            const int bands = 6;
            const float tall = 1.25f, wide = 0.56f;
            for (int i = 0; i < bands; i++)
            {
                float a = i / (float)bands, b = (i + 1) / (float)bands;
                Pipe(shape, i % 2 == 0 ? teal : cream, new[] { new Vector3(0f, a * tall, 0f), new(0f, b * tall, 0f) }, new[] { wide * (1f - a) + 0.01f, wide * (1f - b) + 0.01f }, 16);
            }
            Blob(shape, red, new Vector3(0f, tall + 0.04f, 0f), n => n * (0.15f + 0.03f * Mathf.Sin(n.x * 19f) * Mathf.Sin(n.y * 17f) * Mathf.Sin(n.z * 23f)), 8, 12);
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f;
                Blob(shape, red, new Vector3(Mathf.Cos(a) * wide, 0.02f, Mathf.Sin(a) * wide), n => n * 0.07f, 4, 6);
            }
            return shape.Build();
        }

        // On upside down, with the handle out over one ear.
        static Mesh Saucepan()
        {
            const int copper = 0, dark = 1, iron = 2;
            var shape = new Shape(3);
            const int sides = 20;
            Pipe(shape, copper, new[] { new Vector3(0f, 0f, 0f), new(0f, 0.04f, 0f), new(0f, 0.08f, 0f), new(0f, 0.5f, 0f), new(0f, 0.58f, 0f), new(0f, 0.6f, 0f) }, new[] { 0.66f, 0.68f, 0.62f, 0.6f, 0.53f, 0.02f }, sides);
            Pipe(shape, iron, new[] { new Vector3(0.58f, 0.3f, 0f), new(0.78f, 0.34f, 0f) }, new[] { 0.06f, 0.05f }, 8);
            Pipe(shape, dark, new[] { new Vector3(0.76f, 0.335f, 0f), new(0.9f, 0.36f, 0f), new(1.2f, 0.4f, 0f), new(1.45f, 0.42f, 0f), new(1.5f, 0.42f, 0f) }, new[] { 0.05f, 0.08f, 0.065f, 0.085f, 0.04f }, 8);
            foreach (float z in new[] { -0.09f, 0.09f }) Blob(shape, iron, new Vector3(0.6f, 0.3f, z), n => n * 0.035f, 4, 6);
            // A dent from last time.
            Blob(shape, dark, new Vector3(-0.2f, 0.595f, 0.18f), n => Vector3.Scale(n, new Vector3(0.13f, 0.012f, 0.1f)), 4, 8);
            return shape.Build();
        }
    }
}
