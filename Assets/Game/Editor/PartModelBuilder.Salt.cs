using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>What there is on the Salt Flats: sails to put up, the caravans, the lamp and its mirrors, and the King.</summary>
    static partial class PartModelBuilder
    {
        const string OuterOut = "Assets/Game/Art/LivingArsenal/Outer/";

        [MenuItem("Roguelike/Build Salt Flats Models")]
        static void BuildSalt()
        {
            Directory.CreateDirectory(OuterOut);
            AssetDatabase.Refresh();
            var coral = Paint("Salt_coral", "F0705A");
            var cream = Paint("Salt_cream", "FFF1D8");
            var blue = Paint("Salt_blue", "3F9CC4");
            var deep = Paint("Salt_deep", "235B86");
            var wood = Paint("Salt_wood", "C98F5E");
            var dark = Paint("Salt_dark", "6A3F33");
            var brass = Paint("Salt_brass", "FFB72F");
            var brassDark = Paint("Salt_brassDark", "B4691F");
            var iron = Paint("Salt_iron", "3B3550");
            var glass = Paint("Salt_glass", "BFF3FF");
            var rope = Paint("Salt_rope", "E2B978");
            var red = Paint("Salt_red", "D42F3C");
            var pink = Paint("Salt_pink", "FFB3A6");
            var white = Paint("Salt_white", "FFFFFF");
            var black = Paint("Salt_black", "1C1420");
            var rut = Paint("Salt_rut", "D9A987");

            string old = outFolder;
            outFolder = OuterOut;
            try
            {
                Save("Sail_Posts", SailPosts(), dark, wood, rope, brass);
                Save("Sail_Cloth", SailCloth(), coral, cream, blue);
                Save("Caravan_Load", CaravanLoad(), wood, dark, coral, cream, brass, blue, rope);
                Save("Caravan_Track", CaravanTrack(), rut);
                Save("Beam_Tower", BeamTower(), dark, brass, brassDark, glass, wood);
                Save("Beam_Mirror", BeamMirrorStand(), dark, brass, brassDark, wood);
                Save("Beam_Glass", BeamGlass(), glass, brass, white);
                Save("Beam_Stop", BeamStop(), dark, brass, brassDark, cream, red);
                Save("King_Head", KingHead(), wood, dark, brass, cream, red, black, glass);
                Save("King_Cart", KingCart(), coral, cream, dark, brass, wood, deep);
                Save("King_Joint", KingJoint(), iron, brassDark);
                Save("King_Mill", KingMill(), cream, coral, dark, blue, brass, wood);
                Save("King_Sails", KingSails(), dark, coral, cream, brass);
                Save("King_Tail", KingTail(), coral, cream, dark, brass, blue);
                Save("King_Thigh", KingLimb(3.4f, false), wood, dark, brass, coral);
                Save("King_Shin", KingLimb(4.4f, true), wood, dark, brass, coral);
                Save("King_Brake", KingBrake(), rope, red, brass, dark);
                Save("King_Driver", KingDriver(), pink, cream, brass, red, black, white);
                Save("Walker_Legs", WalkerLegs(), brass, brassDark, iron, coral);
                Save("Odo_Table", OdosTable(), wood, dark, cream, blue, brass, coral);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        // A mast behind and two short poles in front, all leaning the way the ropes pull them. The mast's at -3 in Z.
        static Mesh SailPosts()
        {
            const int dark = 0, wood = 1, rope = 2, brass = 3;
            var shape = new Shape(4);
            Vector3 foot = new(0f, -0.4f, -3f), top = new(0f, 5f, -3.15f);
            Pipe(shape, dark, new[] { foot, new(0f, 2.4f, -3.02f), top }, new[] { 0.16f, 0.13f, 0.09f }, 9);
            Blob(shape, brass, top + Vector3.up * 0.1f, n => n * 0.17f, 7, 10);
            for (int i = 0; i < 5; i++) Hoopy(shape, brass, new Vector3(0f, 0.6f + i * 0.95f, -3f - 0.03f * i), 0.155f - 0.014f * i, 0.03f);
            foreach (float x in new[] { -1f, 1f })
            {
                Vector3 a = new(x * 3.5f, -0.4f, 2.9f), b = new(x * 3.4f, 2.75f, 2.6f);
                Pipe(shape, wood, new[] { a, (a + b) * 0.5f, b }, new[] { 0.11f, 0.095f, 0.08f }, 8);
                Blob(shape, brass, b, n => n * 0.12f, 5, 8);
                // Guy ropes, to pegs.
                Vector3 peg = new(x * 4.6f, 0f, 3.8f);
                Pipe(shape, rope, new[] { b, (b + peg) * 0.5f + Vector3.down * 0.1f, peg }, new[] { 0.022f, 0.022f, 0.022f }, 5);
                shape.Cone(dark, peg + new Vector3(0f, 0.16f, 0f), peg + new Vector3(-x * 0.05f, -0.2f, -0.05f), 0.055f, 6);
                peg = new Vector3(x * 1.9f, 0f, -4.4f);
                Pipe(shape, rope, new[] { top + Vector3.down * 0.2f, (top + peg) * 0.5f + Vector3.down * 0.12f, peg }, new[] { 0.022f, 0.022f, 0.022f }, 5);
                shape.Cone(dark, peg + new Vector3(0f, 0.16f, 0f), peg + new Vector3(-x * 0.05f, -0.2f, 0.05f), 0.055f, 6);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f, r = 0.36f, s = 0.18f + 0.05f * (i % 3);
                Blob(shape, wood, new Vector3(Mathf.Cos(a) * r, s * 0.2f, -3f + Mathf.Sin(a) * r), n => new Vector3(n.x * s, n.y * s * 0.7f, n.z * s), 5, 8);
            }
            return shape.Build();
        }

        // A ring of rope or metal round something upright.
        static void Hoopy(Shape shape, int material, Vector3 at, float radius, float thick)
        {
            var rings = new List<Vector3[]>();
            const int around = 12, sides = 5;
            for (int i = 0; i <= around; i++)
            {
                float a = i * Mathf.PI * 2f / around;
                Vector3 dir = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var ring = new Vector3[sides];
                for (int s = 0; s < sides; s++) { float b = s * Mathf.PI * 2f / sides; ring[s] = at + dir * (radius + Mathf.Cos(b) * thick) + Vector3.up * (Mathf.Sin(b) * thick); }
                rings.Add(ring);
            }
            shape.Tube(rings, _ => material);
        }

        // Three corners of cloth from the masthead to the two poles, striped, with a belly in it. Its origin's the mast's foot.
        static Mesh SailCloth()
        {
            const int coral = 0, cream = 1, blue = 2, along = 14, across = 14;
            var shape = new Shape(3);
            Vector3 top = new(0f, 4.75f, 0.05f), left = new(-3.4f, 2.72f, 5.6f), right = new(3.4f, 2.72f, 5.6f);
            Vector3 On(int i, int k)
            {
                float u = i / (float)along, v = k / (float)across;
                Vector3 p = Vector3.Lerp(top, Vector3.Lerp(left, right, v), u);
                p.y -= 0.55f * Mathf.Sin(u * Mathf.PI) * (0.4f + 0.6f * Mathf.Sin(v * Mathf.PI)) + (i == along ? 0.32f * Mathf.Sin(v * Mathf.PI) : 0f);
                if (i == along) p.z -= 0.55f * Mathf.Sin(v * Mathf.PI);
                return p;
            }
            for (int i = 0; i < along; i++)
                for (int k = 0; k < across; k++)
                {
                    int m = i >= along - 1 ? blue : k / 2 % 2 == 0 ? coral : cream;
                    shape.Quad(m, On(i, k), On(i + 1, k), On(i + 1, k + 1), On(i, k + 1));
                    shape.Quad(m, On(i, k + 1), On(i + 1, k + 1), On(i + 1, k), On(i, k));
                }
            // Bunting along the front.
            for (int k = 1; k < across; k += 2)
            {
                Vector3 a = On(along, k), b = On(along, k + 1 > across ? across : k + 1), tip = (a + b) * 0.5f + Vector3.down * 0.42f;
                shape.Tri(k % 4 == 1 ? cream : coral, a, tip, b);
                shape.Tri(k % 4 == 1 ? cream : coral, b, tip, a);
            }
            return shape.Build();
        }

        // Roped to a snail: a platform, an awning, bundles, jugs and a lantern on a stick out in front.
        static Mesh CaravanLoad()
        {
            const int wood = 0, dark = 1, coral = 2, cream = 3, brass = 4, blue = 5, rope = 6;
            var shape = new Shape(7);
            const float deck = 1.28f;
            for (int i = 0; i < 6; i++) Beam(shape, i % 2 == 0 ? wood : dark, new Vector3(-0.55f + i * 0.22f, deck, -0.95f), new Vector3(-0.55f + i * 0.22f, deck, 0.55f), 0.2f, 0.07f, Vector3.up);
            foreach (float z in new[] { -0.85f, 0.45f }) Beam(shape, dark, new Vector3(-0.72f, deck - 0.07f, z), new Vector3(0.72f, deck - 0.07f, z), 0.12f, 0.08f, Vector3.up);
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -0.85f, 0.45f }) Pipe(shape, dark, new[] { new Vector3(x * 0.62f, deck, z), new(x * 0.66f, deck + 1.05f, z) }, new[] { 0.035f, 0.03f }, 6);
                // Down round its shell.
                Pipe(shape, rope, new[] { new Vector3(x * 0.7f, deck, -0.85f), new(x * 0.86f, deck - 0.55f, -0.6f), new(x * 0.7f, deck - 1f, -0.4f) }, new[] { 0.03f, 0.03f, 0.03f }, 5);
                Pipe(shape, rope, new[] { new Vector3(x * 0.7f, deck, 0.45f), new(x * 0.84f, deck - 0.5f, 0.3f), new(x * 0.7f, deck - 1f, 0.1f) }, new[] { 0.03f, 0.03f, 0.03f }, 5);
            }
            // The awning, arched and striped, thick enough to have an inside.
            const int along = 8, over = 8;
            Vector3 On(int i, int k, float off)
            {
                float z = Mathf.Lerp(-1.1f, 0.72f, i / (float)along), a = Mathf.Lerp(-1f, 1f, k / (float)over);
                return new Vector3(a * 0.8f, deck + 1.02f + 0.34f * Mathf.Cos(a * 1.45f) + off + 0.03f * Mathf.Sin(i * 2.1f), z);
            }
            for (int i = 0; i < along; i++)
                for (int k = 0; k < over; k++)
                {
                    int m = i % 2 == 0 ? coral : cream;
                    shape.Quad(m, On(i, k, 0f), On(i + 1, k, 0f), On(i + 1, k + 1, 0f), On(i, k + 1, 0f));
                    shape.Quad(m, On(i, k + 1, -0.03f), On(i + 1, k + 1, -0.03f), On(i + 1, k, -0.03f), On(i, k, -0.03f));
                }
            Blob(shape, blue, new Vector3(-0.28f, deck + 0.22f, -0.5f), n => new Vector3(n.x * 0.3f, n.y * 0.24f, n.z * 0.34f), 7, 10);
            Blob(shape, cream, new Vector3(0.3f, deck + 0.2f, -0.55f), n => new Vector3(n.x * 0.27f, n.y * 0.22f, n.z * 0.3f), 7, 10);
            Blob(shape, coral, new Vector3(0.05f, deck + 0.55f, -0.55f), n => new Vector3(n.x * 0.32f, n.y * 0.2f, n.z * 0.27f), 7, 10);
            foreach (var (x, z) in new[] { (-0.36f, 0.14f), (0.02f, 0.22f), (0.38f, 0.1f) })
            {
                Pipe(shape, brass, new[] { new Vector3(x, deck, z), new(x, deck + 0.16f, z), new(x, deck + 0.3f, z), new(x, deck + 0.42f, z) }, new[] { 0.09f, 0.15f, 0.12f, 0.06f }, 9);
            }
            // The lantern.
            Vector3 stick = new(0.55f, deck + 0.9f, 0.7f), end = new(0.35f, deck + 1.2f, 1.55f);
            Pipe(shape, dark, new[] { stick, (stick + end) * 0.5f + Vector3.up * 0.12f, end }, new[] { 0.035f, 0.03f, 0.025f }, 6);
            Pipe(shape, rope, new[] { end, end + Vector3.down * 0.2f }, new[] { 0.012f, 0.012f }, 4);
            Pipe(shape, brass, new[] { end + Vector3.down * 0.2f, end + Vector3.down * 0.27f, end + Vector3.down * 0.5f, end + Vector3.down * 0.57f }, new[] { 0.03f, 0.11f, 0.11f, 0.05f }, 8);
            Blob(shape, cream, end + Vector3.down * 0.385f, n => new Vector3(n.x * 0.125f, n.y * 0.09f, n.z * 0.125f), 5, 8);
            return shape.Build();
        }

        // Two ruts and where its foot's been, a metre and a bit long, lying flat.
        static Mesh CaravanTrack()
        {
            var shape = new Shape(1);
            void Strip(float x, float wide, float from, float to)
            {
                const int steps = 4;
                Vector3 P(int i, float side) { float u = i / (float)steps; return new Vector3(x + side * wide * (0.9f + 0.2f * Mathf.Sin(u * 9f + x * 3f)), 0f, Mathf.Lerp(from, to, u)); }
                for (int i = 0; i < steps; i++) shape.Quad(0, P(i, -1f), P(i + 1, -1f), P(i + 1, 1f), P(i, 1f));
            }
            Strip(-0.42f, 0.07f, -0.55f, 0.55f);
            Strip(0.42f, 0.07f, -0.55f, 0.55f);
            Strip(0f, 0.2f, -0.42f, 0.2f);
            return shape.Build();
        }

        // A lamp as tall as a man in a brass cage, on three legs, its lens at a metre and a half.
        static Mesh BeamTower()
        {
            const int dark = 0, brass = 1, brassDark = 2, glass = 3, wood = 4;
            var shape = new Shape(5);
            for (int i = 0; i < 3; i++)
            {
                var q = Quaternion.Euler(0f, 60f + i * 120f, 0f);
                Pipe(shape, dark, new[] { q * new Vector3(0f, -0.2f, 0.95f), q * new Vector3(0f, 0.6f, 0.5f), q * new Vector3(0f, 1.08f, 0.24f) }, new[] { 0.1f, 0.085f, 0.075f }, 7);
                Blob(shape, wood, q * new Vector3(0f, 0.02f, 0.95f), n => new Vector3(n.x * 0.2f, n.y * 0.13f, n.z * 0.2f), 5, 8);
            }
            Pipe(shape, brassDark, new[] { new Vector3(0f, 1f, 0f), new(0f, 1.1f, 0f), new(0f, 1.16f, 0f) }, new[] { 0.3f, 0.5f, 0.48f }, 12);
            Blob(shape, glass, new Vector3(0f, 1.5f, 0f), n => new Vector3(n.x * 0.36f, n.y * 0.36f, n.z * 0.36f), 9, 14);
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 3f;
                Vector3 p = new(Mathf.Cos(a) * 0.45f, 0f, Mathf.Sin(a) * 0.45f);
                Pipe(shape, brass, new[] { p + Vector3.up * 1.12f, p * 1.06f + Vector3.up * 1.5f, p + Vector3.up * 1.9f }, new[] { 0.035f, 0.035f, 0.035f }, 6);
            }
            Pipe(shape, brass, new[] { new Vector3(0f, 1.86f, 0f), new(0f, 1.94f, 0f), new(0f, 2.2f, 0f), new(0f, 2.36f, 0f) }, new[] { 0.52f, 0.5f, 0.2f, 0.07f }, 12);
            Blob(shape, brassDark, new Vector3(0f, 2.42f, 0f), n => n * 0.1f, 6, 9);
            return shape.Build();
        }

        // A fork on a post with a wheel to turn it by. The glass sits in the fork at a metre and a half.
        static Mesh BeamMirrorStand()
        {
            const int dark = 0, brass = 1, brassDark = 2, wood = 3;
            var shape = new Shape(4);
            Pipe(shape, dark, new[] { new Vector3(0f, -0.3f, 0f), new(0f, 0.3f, 0f), new(0f, 0.6f, 0f) }, new[] { 0.3f, 0.17f, 0.13f }, 9);
            Pipe(shape, brassDark, new[] { new Vector3(0f, 0.52f, 0f), new(0f, 0.6f, 0f), new(0f, 0.68f, 0f) }, new[] { 0.2f, 0.24f, 0.16f }, 10);
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f, s = 0.17f + 0.04f * (i * 3 % 4);
                Blob(shape, wood, new Vector3(Mathf.Cos(a) * 0.42f, s * 0.15f, Mathf.Sin(a) * 0.42f), n => new Vector3(n.x * s, n.y * s * 0.7f, n.z * s), 5, 8);
            }
            // The wheel, round the post.
            Hoopy(shape, brass, new Vector3(0f, 0.86f, 0f), 0.5f, 0.045f);
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0f, i * 90f + 20f, 0f);
                Beam(shape, brassDark, new Vector3(0f, 0.86f, 0f), q * new Vector3(0f, 0f, 0.5f) + Vector3.up * 0.86f, 0.06f, 0.05f, Vector3.up);
                Blob(shape, brass, q * new Vector3(0f, 0f, 0.58f) + Vector3.up * 0.86f, n => n * 0.07f, 5, 7);
            }
            return shape.Build();
        }

        // Round, a metre and a half across, facing +Z, bright on both sides, in a brass ring with a stem.
        static Mesh BeamGlass()
        {
            const int glass = 0, brass = 1, white = 2, around = 26;
            const float r = 0.72f;
            var shape = new Shape(3);
            foreach (float z in new[] { 1f, -1f })
                for (int s = 0; s < around; s++)
                {
                    float a = s * Mathf.PI * 2f / around, b = (s + 1) * Mathf.PI * 2f / around;
                    Vector3 p = new(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0.03f * z), q = new(Mathf.Cos(b) * r, Mathf.Sin(b) * r, 0.03f * z), mid = new(0f, 0f, 0.055f * z);
                    int m = s % 13 is 3 or 4 ? white : glass;
                    if (z > 0f) shape.Tri(m, mid, p, q); else shape.Tri(m, mid, q, p);
                }
            Hoop(shape, brass, r + 0.02f, 0.065f, 0f, 360f, 26);
            Pipe(shape, brass, new[] { new Vector3(0f, -0.92f, 0f), new(0f, -r, 0f) }, new[] { 0.08f, 0.07f }, 7);
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f + 0.3f; Blob(shape, brass, new Vector3(Mathf.Cos(a) * (r + 0.1f), Mathf.Sin(a) * (r + 0.1f), 0f), n => n * 0.075f, 5, 7); }
            return shape.Build();
        }

        // Something to light: a dish at a metre and a half to catch it, and a lamp on top of a tall post for him to see.
        static Mesh BeamStop()
        {
            const int dark = 0, brass = 1, brassDark = 2, cream = 3, red = 4;
            var shape = new Shape(5);
            Pipe(shape, dark, new[] { new Vector3(0f, -0.4f, 0f), new(0f, 1.4f, 0f), new(0f, 2.75f, 0f) }, new[] { 0.2f, 0.14f, 0.1f }, 9);
            Blob(shape, cream, new Vector3(0f, 1.5f, 0f), n => new Vector3(n.x * 0.4f, n.y * 0.4f, n.z * 0.4f), 8, 12);
            Hoopy(shape, brass, new Vector3(0f, 1.5f, 0f), 0.42f, 0.06f);
            foreach (float x in new[] { -1f, 1f }) Pipe(shape, brassDark, new[] { new Vector3(x * 0.42f, 1.5f, 0f), new(x * 0.5f, 2.1f, 0f), new(x * 0.16f, 2.7f, 0f) }, new[] { 0.045f, 0.045f, 0.045f }, 6);
            Pipe(shape, brass, new[] { new Vector3(0f, 2.62f, 0f), new(0f, 2.72f, 0f), new(0f, 2.78f, 0f) }, new[] { 0.2f, 0.36f, 0.34f }, 12);
            Pipe(shape, brass, new[] { new Vector3(0f, 3.4f, 0f), new(0f, 3.46f, 0f), new(0f, 3.66f, 0f) }, new[] { 0.4f, 0.38f, 0.06f }, 12);
            for (int i = 0; i < 4; i++) { float a = (i + 0.5f) * Mathf.PI * 0.5f; Pipe(shape, brassDark, new[] { new Vector3(Mathf.Cos(a) * 0.33f, 2.75f, Mathf.Sin(a) * 0.33f), new(Mathf.Cos(a) * 0.36f, 3.42f, Mathf.Sin(a) * 0.36f) }, new[] { 0.03f, 0.03f }, 5); }
            // STOP, for anybody who can read a hand.
            Beam(shape, red, new Vector3(-0.42f, 2.28f, 0.14f), new Vector3(0.42f, 2.28f, 0.14f), 0.3f, 0.05f, Vector3.forward);
            Beam(shape, cream, new Vector3(-0.3f, 2.28f, 0.175f), new Vector3(0.3f, 2.28f, 0.175f), 0.08f, 0.03f, Vector3.forward);
            return shape.Build();
        }

        // ---------- the King ----------

        // A carved face as big as a cart: long nose, round lantern eyes, teeth, a rope beard and a crown that's too big.
        static Mesh KingHead()
        {
            const int wood = 0, dark = 1, brass = 2, cream = 3, red = 4, black = 5, glass = 6;
            var shape = new Shape(7);
            Blob(shape, wood, new Vector3(0f, 0.1f, 0f), n => new Vector3(n.x * (1.05f + 0.1f * n.y), n.y * 1.12f, n.z * 1.15f + (n.z > 0f ? 0.25f * (1f - n.y * n.y) : 0f)), 12, 18);
            // The nose, and what's under it.
            Pipe(shape, wood, new[] { new Vector3(0f, 0.25f, 1.05f), new(0f, 0.1f, 1.75f), new(0f, -0.12f, 2.15f) }, new[] { 0.34f, 0.32f, 0.38f }, 10);
            Blob(shape, dark, new Vector3(0f, -0.1f, 2.28f), n => new Vector3(n.x * 0.36f, n.y * 0.3f, n.z * 0.26f), 7, 10);
            Blob(shape, dark, new Vector3(0f, -0.62f, 0.85f), n => new Vector3(n.x * 0.8f, n.y * 0.3f, n.z * 0.62f), 8, 14);
            for (int i = 0; i < 8; i++)
            {
                float x = (i - 3.5f) * 0.19f, z = 1.4f - x * x * 0.55f;
                shape.Cone(cream, new Vector3(x, -0.48f, z), new Vector3(x, -0.82f - 0.05f * (i % 2), z + 0.05f), 0.095f, 6);
            }
            foreach (float x in new[] { -1f, 1f })
            {
                Vector3 eye = new(x * 0.6f, 0.48f, 0.98f);
                Blob(shape, glass, eye, n => n * 0.33f, 9, 14);
                Blob(shape, black, eye + new Vector3(x * 0.03f, 0f, 0.26f), n => new Vector3(n.x * 0.12f, n.y * 0.16f, n.z * 0.1f), 6, 9);
                // A heavy brow, so he always looks put out.
                Pipe(shape, dark, new[] { eye + new Vector3(-x * 0.42f, 0.16f, 0.16f), eye + new Vector3(0f, 0.42f, 0.18f), eye + new Vector3(x * 0.42f, 0.34f, -0.06f) }, new[] { 0.1f, 0.13f, 0.08f }, 7);
                Blob(shape, wood, new Vector3(x * 1.08f, 0.2f, -0.1f), n => new Vector3(n.x * 0.2f, n.y * 0.4f, n.z * 0.28f), 6, 9);
                Pipe(shape, brass, new[] { new Vector3(x * 1.18f, -0.12f, -0.1f), new(x * 1.2f, -0.4f, -0.1f) }, new[] { 0.05f, 0.11f }, 7);
            }
            // His beard.
            for (int i = 0; i < 9; i++)
            {
                float x = (i - 4f) * 0.19f, long_ = 0.75f + 0.5f * (1f - Mathf.Abs(i - 4f) / 4f);
                Pipe(shape, i % 2 == 0 ? red : cream, new[] { new Vector3(x, -0.8f, 0.95f - x * x * 0.3f), new(x * 1.05f, -0.8f - long_ * 0.5f, 1.02f - x * x * 0.3f), new(x * 0.95f, -0.8f - long_, 0.92f) }, new[] { 0.075f, 0.085f, 0.03f }, 6);
            }
            // The crown, a bit off straight.
            var tip = Quaternion.Euler(-8f, 0f, 9f);
            Vector3 C(float a, float r, float y) => new Vector3(0f, 1.02f, -0.08f) + tip * new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            const int points = 9;
            for (int s = 0; s < points * 2; s++)
            {
                float a = s * Mathf.PI / points, b = (s + 1) * Mathf.PI / points, ha = s % 2 == 0 ? 0.85f : 0.38f, hb = s % 2 == 0 ? 0.38f : 0.85f;
                shape.Quad(brass, C(b, 0.82f, 0f), C(a, 0.82f, 0f), C(a, 0.95f, ha), C(b, 0.95f, hb));
                shape.Quad(brass, C(a, 0.74f, 0f), C(b, 0.74f, 0f), C(b, 0.88f, hb), C(a, 0.88f, ha));
                shape.Quad(brass, C(a, 0.95f, ha), C(a, 0.88f, ha), C(b, 0.88f, hb), C(b, 0.95f, hb));
                shape.Quad(brass, C(b, 0.82f, 0f), C(b, 0.74f, 0f), C(a, 0.74f, 0f), C(a, 0.82f, 0f));
                if (s % 2 == 0) Blob(shape, s % 4 == 0 ? red : glass, C(a, 0.93f, 0.93f), n => n * 0.12f, 6, 8);
            }
            return shape.Build();
        }

        // One length of him: a covered cart, bowed like a barrel, its floor at zero. Four metres nose to tail.
        static Mesh KingCart()
        {
            const int coral = 0, cream = 1, dark = 2, brass = 3, wood = 4, deep = 5, along = 8, around = 16;
            var shape = new Shape(6);
            float Bow(int i) { float u = i / (float)along * 2f - 1f; return 1f - 0.2f * u * u; }
            Vector3 On(int i, int s)
            {
                float a = s * Mathf.PI * 2f / around, z = Mathf.Lerp(-1.65f, 1.65f, i / (float)along), b = Bow(i);
                return new Vector3(Mathf.Cos(a) * 1.18f * b, 0.85f + Mathf.Sin(a) * 1.05f * b, z);
            }
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= along; i++) { var ring = new Vector3[around]; for (int s = 0; s < around; s++) ring[s] = On(i, s); rings.Add(ring); }
            shape.Tube(rings, i => i % 2 == 0 ? coral : cream);
            foreach (int i in new[] { 0, 3, 5, 8 })
            {
                var hoop = new List<Vector3>();
                for (int s = 0; s <= around; s++) hoop.Add(On(i, s % around) + (On(i, s % around) - new Vector3(0f, 0.85f, On(i, 0).z)).normalized * 0.03f);
                Pipe(shape, i is 0 or 8 ? dark : brass, hoop.ToArray(), hoop.Select(_ => i is 0 or 8 ? 0.12f : 0.075f).ToArray(), 6);
            }
            // The keel, and where his legs go in.
            Beam(shape, dark, new Vector3(0f, -0.18f, -1.7f), new Vector3(0f, -0.18f, 1.7f), 0.55f, 0.3f, Vector3.up);
            foreach (float x in new[] { -1f, 1f })
            {
                Blob(shape, dark, new Vector3(x * 0.9f, -0.08f, 0f), n => new Vector3(n.x * 0.42f, n.y * 0.42f, n.z * 0.5f), 8, 12);
                Hoop3(shape, brass, new Vector3(x * 1.05f, -0.08f, 0f), Vector3.right * x, 0.34f, 0.07f);
                // Little shutters.
                foreach (float z in new[] { -0.72f, 0.72f })
                {
                    Vector3 at = new(x * 1.14f, 1.0f, z);
                    Beam(shape, deep, at + Vector3.down * 0.26f, at + Vector3.up * 0.26f, 0.42f, 0.1f, Vector3.right);
                    Beam(shape, wood, at + new Vector3(x * 0.03f, -0.32f, -0.27f), at + new Vector3(x * 0.03f, -0.32f, 0.27f), 0.12f, 0.1f, Vector3.up);
                }
            }
            // Things people have tied on.
            Pipe(shape, wood, new[] { new Vector3(-0.5f, 1.98f, -0.9f), new(-0.45f, 2.02f, 0.5f) }, new[] { 0.09f, 0.09f }, 7);
            Pipe(shape, cream, new[] { new Vector3(-0.2f, 2f, -0.7f), new(-0.16f, 2.03f, 0.35f) }, new[] { 0.12f, 0.12f }, 8);
            return shape.Build();
        }

        // A ring round any axis.
        static void Hoop3(Shape shape, int material, Vector3 at, Vector3 axis, float radius, float thick, int around = 14, int sides = 6)
        {
            var q = Quaternion.FromToRotation(Vector3.up, axis);
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= around; i++)
            {
                float a = i * Mathf.PI * 2f / around;
                Vector3 dir = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var ring = new Vector3[sides];
                for (int s = 0; s < sides; s++) { float b = s * Mathf.PI * 2f / sides; ring[s] = at + q * (dir * (radius + Mathf.Cos(b) * thick) + Vector3.up * (Mathf.Sin(b) * thick)); }
                rings.Add(ring);
            }
            shape.Tube(rings, _ => material);
        }

        // What holds one length to the next: an iron ball in a collar, half a metre across.
        static Mesh KingJoint()
        {
            var shape = new Shape(2);
            Blob(shape, 0, Vector3.zero, n => n * 0.5f, 8, 12);
            Hoop3(shape, 1, Vector3.zero, Vector3.forward, 0.56f, 0.12f);
            return shape.Build();
        }

        // The mill: eight-sided, up off the back of a cart, with a cap and a balcony. The hub's at 5.2, out in front.
        static Mesh KingMill()
        {
            const int cream = 0, coral = 1, dark = 2, blue = 3, brass = 4, wood = 5, sides = 8;
            var shape = new Shape(6);
            Vector3 On(float y, float r, int s) { float a = (s + 0.5f) * Mathf.PI * 2f / sides; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            float[,] line = { { 1.55f, 1.18f }, { 2.5f, 1.06f }, { 3.4f, 0.96f }, { 4.3f, 0.88f }, { 5.7f, 0.8f } };
            var rings = new List<Vector3[]>();
            for (int i = 0; i < line.GetLength(0); i++) { var ring = new Vector3[sides]; for (int s = 0; s < sides; s++) ring[s] = On(line[i, 0], line[i, 1], sides - 1 - s); rings.Add(ring); }
            shape.Tube(rings, i => i % 2 == 0 ? cream : coral);
            for (int s = 0; s < sides; s++) Pipe(shape, dark, new[] { On(1.5f, 1.2f, s), On(3.4f, 0.98f, s), On(5.7f, 0.82f, s) }, new[] { 0.07f, 0.06f, 0.06f }, 5);
            Hoopy(shape, wood, new Vector3(0f, 3.42f, 0f), 1.12f, 0.16f);
            for (int s = 0; s < 12; s++) { float a = s * Mathf.PI / 6f; Vector3 p = new(Mathf.Cos(a) * 1.24f, 3.5f, Mathf.Sin(a) * 1.24f); Pipe(shape, dark, new[] { p, p + Vector3.up * 0.4f }, new[] { 0.035f, 0.035f }, 5); }
            Hoopy(shape, dark, new Vector3(0f, 3.92f, 0f), 1.24f, 0.04f);
            // The cap.
            Pipe(shape, blue, new[] { new Vector3(0f, 5.6f, 0f), new(0f, 5.75f, 0f), new(0f, 6.5f, -0.05f), new(0f, 7f, -0.12f) }, new[] { 1.05f, 1.02f, 0.5f, 0.06f }, 12);
            Blob(shape, brass, new Vector3(0f, 7.08f, -0.12f), n => n * 0.14f, 6, 9);
            Pipe(shape, dark, new[] { new Vector3(0f, 5.2f, 0.6f), new(0f, 5.2f, 1.3f) }, new[] { 0.16f, 0.13f }, 8);
            Beam(shape, blue, new Vector3(0f, 2.05f, 1.06f), new Vector3(0f, 2.9f, 0.98f), 0.5f, 0.1f, Vector3.forward);
            Blob(shape, brass, new Vector3(0.16f, 2.45f, 1.09f), n => n * 0.05f, 5, 7);
            Blob(shape, dark, new Vector3(0f, 4.55f, 0.84f), n => new Vector3(n.x * 0.2f, n.y * 0.24f, n.z * 0.08f), 6, 10);
            return shape.Build();
        }

        // Four of them, three metres long, turning about Z. Cloth on lattice.
        static Mesh KingSails()
        {
            const int dark = 0, coral = 1, cream = 2, brass = 3;
            var shape = new Shape(4);
            Blob(shape, brass, Vector3.zero, n => new Vector3(n.x * 0.24f, n.y * 0.24f, n.z * 0.2f), 7, 10);
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0f, 0f, i * 90f);
                Vector3 P(float x, float y, float z = 0f) => q * new Vector3(x, y, z);
                Beam(shape, dark, P(0f, 0f), P(0f, 3.1f), 0.13f, 0.1f, Vector3.forward);
                Beam(shape, dark, P(0.82f, 0.62f, 0.02f), P(0.82f, 3f, 0.02f), 0.07f, 0.06f, Vector3.forward);
                for (int k = 0; k < 6; k++) Beam(shape, dark, P(0f, 0.65f + k * 0.47f, 0.02f), P(0.82f, 0.65f + k * 0.47f, 0.02f), 0.06f, 0.05f, Vector3.forward);
                for (int k = 0; k < 5; k++) Beam(shape, (k + i) % 2 == 0 ? coral : cream, P(0.42f, 0.69f + k * 0.47f, 0.05f), P(0.42f, 1.08f + k * 0.47f, 0.05f), 0.72f, 0.035f, Vector3.forward);
            }
            return shape.Build();
        }

        // Off the back of the last cart: a step, a lantern on a curl of iron, and a pennant.
        static Mesh KingTail()
        {
            const int coral = 0, cream = 1, dark = 2, brass = 3, blue = 4;
            var shape = new Shape(5);
            Vector3[] curl = { new(0f, 0.7f, -1.6f), new(0f, 1.1f, -2.4f), new(0f, 2f, -3f), new(0f, 2.8f, -2.9f), new(0f, 3f, -2.4f), new(0f, 2.7f, -2.15f) };
            Pipe(shape, dark, curl, new[] { 0.2f, 0.16f, 0.12f, 0.09f, 0.07f, 0.05f }, 8);
            Pipe(shape, brass, new[] { new Vector3(0f, 2.62f, -2.15f), new(0f, 2.55f, -2.15f), new(0f, 2.2f, -2.15f), new(0f, 2.1f, -2.15f) }, new[] { 0.05f, 0.2f, 0.2f, 0.07f }, 9);
            Blob(shape, cream, new Vector3(0f, 2.37f, -2.15f), n => new Vector3(n.x * 0.22f, n.y * 0.14f, n.z * 0.22f), 6, 10);
            for (int i = 0; i < 5; i++) Beam(shape, i % 2 == 0 ? coral : blue, new Vector3(0f, 2.75f - 0.06f * i, -3.05f - i * 0.28f), new Vector3(0f, 2.72f - 0.07f * i, -3.34f - i * 0.28f), 0.04f, 0.5f * (1f - i / 5.5f), Vector3.up);
            Beam(shape, dark, new Vector3(-0.6f, 0.1f, -1.9f), new Vector3(0.6f, 0.1f, -1.9f), 0.4f, 0.1f, Vector3.up);
            return shape.Build();
        }

        // A leg bone along +Z from the joint it hangs by. The lower one ends in a hoof with an iron shoe on.
        static Mesh KingLimb(float length, bool lower)
        {
            const int wood = 0, dark = 1, brass = 2, coral = 3;
            var shape = new Shape(4);
            Vector3 Z(float z, float y = 0f) => new(0f, y, z);
            if (!lower)
            {
                Pipe(shape, wood, new[] { Z(0f), Z(length * 0.3f, 0.1f), Z(length * 0.7f, 0.08f), Z(length) }, new[] { 0.26f, 0.3f, 0.23f, 0.2f }, 9);
                Pipe(shape, coral, new[] { Z(length * 0.32f, 0.1f), Z(length * 0.44f, 0.1f) }, new[] { 0.32f, 0.31f }, 9);
            }
            else
            {
                Pipe(shape, wood, new[] { Z(0f), Z(length * 0.25f, 0.05f), Z(length * 0.75f, 0.03f), Z(length - 0.45f) }, new[] { 0.21f, 0.23f, 0.15f, 0.17f }, 9);
                Pipe(shape, coral, new[] { Z(length * 0.68f, 0.03f), Z(length * 0.8f, 0.03f) }, new[] { 0.19f, 0.19f }, 9);
                Pipe(shape, dark, new[] { Z(length - 0.5f), Z(length - 0.25f), Z(length + 0.02f) }, new[] { 0.2f, 0.33f, 0.42f }, 10);
                Hoop3(shape, brass, Z(length), Vector3.forward, 0.38f, 0.07f);
            }
            Blob(shape, brass, Vector3.zero, n => n * (lower ? 0.32f : 0.3f), 7, 10);
            return shape.Build();
        }

        // On a rope off his belly: something red to pull, about chest high when he's up.
        static Mesh KingBrake()
        {
            const int rope = 0, red = 1, brass = 2, dark = 3;
            var shape = new Shape(4);
            Pipe(shape, rope, new[] { new Vector3(0f, -0.2f, 0f), new(0.05f, -1.4f, 0f), new(0f, -2.75f, 0f) }, new[] { 0.045f, 0.045f, 0.045f }, 6);
            Pipe(shape, brass, new[] { new Vector3(0f, -2.7f, 0f), new(0f, -2.78f, 0f), new(0f, -2.9f, 0f) }, new[] { 0.06f, 0.14f, 0.06f }, 8);
            Hoop3(shape, red, new Vector3(0f, -3.2f, 0f), Vector3.forward, 0.3f, 0.075f);
            for (int i = 0; i < 5; i++) { float a = i * Mathf.PI * 0.4f; Pipe(shape, red, new[] { new Vector3(0f, -3.52f, 0f), new(Mathf.Cos(a) * 0.09f, -3.78f, Mathf.Sin(a) * 0.09f) }, new[] { 0.04f, 0.015f }, 5); }
            Beam(shape, dark, new Vector3(-0.3f, -0.16f, 0f), new Vector3(0.3f, -0.16f, 0f), 0.14f, 0.1f, Vector3.up);
            return shape.Build();
        }

        // Whoever was driving: no taller than your knee, with a crown, a cape and nowhere to go.
        static Mesh KingDriver()
        {
            const int pink = 0, cream = 1, brass = 2, red = 3, black = 4, white = 5;
            var shape = new Shape(6);
            Blob(shape, pink, new Vector3(0f, 0.5f, 0f), n => new Vector3(n.x * 0.36f, n.y * 0.4f, n.z * 0.34f), 10, 14);
            Blob(shape, cream, new Vector3(0f, 0.42f, 0.09f), n => new Vector3(n.x * 0.27f, n.y * 0.3f, n.z * 0.28f), 8, 12);
            foreach (float x in new[] { -1f, 1f })
            {
                Vector3 eye = new(x * 0.14f, 0.66f, 0.26f);
                Blob(shape, white, eye, n => n * 0.11f, 7, 10);
                Blob(shape, black, eye + new Vector3(x * 0.01f, 0f, 0.075f), n => new Vector3(n.x * 0.05f, n.y * 0.065f, n.z * 0.045f), 5, 8);
                Pipe(shape, pink, new[] { new Vector3(x * 0.16f, 0.18f, 0f), new(x * 0.2f, 0.06f, 0.04f), new(x * 0.2f, 0.02f, 0.14f) }, new[] { 0.08f, 0.07f, 0.075f }, 7);
                Pipe(shape, pink, new[] { new Vector3(x * 0.32f, 0.5f, 0.06f), new(x * 0.48f, 0.62f, 0.12f), new(x * 0.52f, 0.8f, 0.12f) }, new[] { 0.06f, 0.05f, 0.06f }, 6);
                Pipe(shape, pink, new[] { new Vector3(x * 0.12f, 0.86f, 0.02f), new(x * 0.22f, 1.04f, 0f), new(x * 0.34f, 1.08f, 0.04f) }, new[] { 0.025f, 0.02f, 0.035f }, 5);
            }
            // The cape.
            for (int i = 0; i < 6; i++)
            {
                float a0 = Mathf.Lerp(200f, 340f, i / 6f) * Mathf.Deg2Rad, a1 = Mathf.Lerp(200f, 340f, (i + 1) / 6f) * Mathf.Deg2Rad;
                Vector3 T(float a, float r, float y) => new(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                Vector3 p = T(a0, 0.36f, 0.68f), q = T(a1, 0.36f, 0.68f), s = T(a1, 0.52f, 0.1f), t = T(a0, 0.52f, 0.1f);
                shape.Quad(red, p, q, s, t);
                shape.Quad(red, t, s, q, p);
            }
            const int points = 5;
            Vector3 C(float a, float r, float y) => new(Mathf.Cos(a) * r, 0.86f + y, Mathf.Sin(a) * r);
            for (int s = 0; s < points * 2; s++)
            {
                float a = s * Mathf.PI / points, b = (s + 1) * Mathf.PI / points, ha = s % 2 == 0 ? 0.24f : 0.1f, hb = s % 2 == 0 ? 0.1f : 0.24f;
                shape.Quad(brass, C(b, 0.17f, 0f), C(a, 0.17f, 0f), C(a, 0.2f, ha), C(b, 0.2f, hb));
                shape.Quad(brass, C(a, 0.14f, 0f), C(b, 0.14f, 0f), C(b, 0.17f, hb), C(a, 0.17f, ha));
                shape.Quad(brass, C(a, 0.2f, ha), C(a, 0.17f, ha), C(b, 0.17f, hb), C(b, 0.2f, hb));
                shape.Quad(brass, C(b, 0.17f, 0f), C(b, 0.14f, 0f), C(a, 0.14f, 0f), C(a, 0.17f, 0f));
            }
            return shape.Build();
        }

        // Three of his legs, cut down, holding a seat a metre up.
        static Mesh WalkerLegs()
        {
            const int brass = 0, brassDark = 1, iron = 2, coral = 3;
            var shape = new Shape(4);
            Hoopy(shape, brassDark, new Vector3(0f, 0.86f, 0f), 0.2f, 0.05f);
            Pipe(shape, iron, new[] { new Vector3(0f, 0.72f, 0f), new(0f, 0.8f, 0f), new(0f, 0.9f, 0f) }, new[] { 0.08f, 0.2f, 0.13f }, 9);
            for (int i = 0; i < 3; i++)
            {
                var q = Quaternion.Euler(0f, 60f + i * 120f, 0f);
                Vector3 hip = q * new Vector3(0f, 0.82f, 0.18f), knee = q * new Vector3(0f, 1.02f, 0.62f), foot = q * new Vector3(0f, 0f, 0.86f);
                Pipe(shape, coral, new[] { hip, knee }, new[] { 0.05f, 0.045f }, 7);
                Pipe(shape, brass, new[] { knee, (knee + foot) * 0.5f, foot }, new[] { 0.045f, 0.035f, 0.05f }, 7);
                Blob(shape, brassDark, knee, n => n * 0.07f, 5, 8);
                Blob(shape, iron, foot, n => new Vector3(n.x * 0.09f, n.y * 0.05f, n.z * 0.09f), 5, 8);
            }
            return shape.Build();
        }

        // A folding table with more maps on it than anybody needs, a lamp, and a bit of somebody's gun.
        static Mesh OdosTable()
        {
            const int wood = 0, dark = 1, cream = 2, blue = 3, brass = 4, coral = 5;
            var shape = new Shape(6);
            for (int i = 0; i < 5; i++) Beam(shape, i % 2 == 0 ? wood : dark, new Vector3(-0.85f, 0.86f, -0.32f + i * 0.16f), new Vector3(0.85f, 0.86f, -0.32f + i * 0.16f), 0.15f, 0.06f, Vector3.up);
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                Beam(shape, dark, new Vector3(x, 0f, -0.34f), new Vector3(x, 0.84f, 0.3f), 0.07f, 0.06f, Vector3.right);
                Beam(shape, dark, new Vector3(x + 0.08f, 0f, 0.34f), new Vector3(x + 0.08f, 0.84f, -0.3f), 0.07f, 0.06f, Vector3.right);
            }
            Beam(shape, cream, new Vector3(-0.3f, 0.905f, -0.1f), new Vector3(0.42f, 0.905f, 0.02f), 0.5f, 0.015f, Vector3.up);
            Beam(shape, coral, new Vector3(-0.1f, 0.918f, -0.05f), new Vector3(0.24f, 0.918f, 0.02f), 0.04f, 0.01f, Vector3.up);
            Beam(shape, blue, new Vector3(-0.2f, 0.918f, 0.08f), new Vector3(0.02f, 0.918f, 0.1f), 0.1f, 0.01f, Vector3.up);
            for (int i = 0; i < 5; i++)
            {
                float y = 0.95f + (i > 2 ? 0.09f : 0f), z = -0.26f + (i % 3) * 0.1f + (i > 2 ? 0.05f : 0f);
                Pipe(shape, i % 2 == 0 ? cream : blue, new[] { new Vector3(-0.82f, y, z), new(-0.36f, y, z + 0.02f) }, new[] { 0.045f, 0.045f }, 7);
            }
            Pipe(shape, brass, new[] { new Vector3(0.64f, 0.89f, -0.16f), new(0.64f, 0.93f, -0.16f), new(0.64f, 1.12f, -0.16f), new(0.64f, 1.2f, -0.16f) }, new[] { 0.12f, 0.1f, 0.1f, 0.03f }, 9);
            Pipe(shape, dark, new[] { new Vector3(0.5f, 0.94f, 0.2f), new(0.78f, 0.96f, 0.1f) }, new[] { 0.05f, 0.035f }, 7);
            // More of them in a barrel.
            Pipe(shape, wood, new[] { new Vector3(1.25f, 0f, 0.05f), new(1.25f, 0.32f, 0.05f), new(1.25f, 0.62f, 0.05f) }, new[] { 0.24f, 0.29f, 0.25f }, 11);
            for (int i = 0; i < 6; i++) { float a = i * 1.05f; Pipe(shape, i % 3 == 0 ? coral : i % 2 == 0 ? blue : cream, new[] { new Vector3(1.25f + Mathf.Cos(a) * 0.1f, 0.5f, 0.05f + Mathf.Sin(a) * 0.1f), new(1.25f + Mathf.Cos(a) * 0.24f, 1.02f + 0.07f * (i % 3), 0.05f + Mathf.Sin(a) * 0.24f) }, new[] { 0.045f, 0.045f }, 6); }
            return shape.Build();
        }
    }
}
