using System.IO;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>What each of Pip's frames has bolted to it. Real size, about the middle of the barrel, which is about 9 cm thick and runs along Z.</summary>
    static partial class PartModelBuilder
    {
        const string FrameOut = "Assets/Game/Art/LivingArsenal/Frames/";

        [MenuItem("Roguelike/Build Frame Models")]
        static void BuildFrames()
        {
            Directory.CreateDirectory(FrameOut);
            AssetDatabase.Refresh();
            var teal = Paint("Frame_teal", "2F8F98");
            var cream = Paint("Frame_cream", "FFF1D6");
            var orange = Paint("Frame_orange", "FF7A35");
            var gold = Paint("Frame_gold", "FFC94A");
            var iron = Paint("Frame_iron", "3C4258");
            var ironLight = Paint("Frame_ironLight", "7A86A3");
            var red = Paint("Frame_red", "C2363B");
            var tooth = Paint("Frame_tooth", "F4E3BE");
            string old = outFolder;
            outFolder = FrameOut;
            try
            {
                Save("Frame_ScoutFin", ScoutFin(), teal, cream, gold);
                Save("Frame_ScoutPennant", ScoutPennant(), ironLight, orange, cream);
                Save("Frame_IronPlate", IronPlate(), iron, ironLight, red, tooth);
                Save("Frame_IronSpikes", IronSpikes(), iron, ironLight, tooth);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        // A swept vane for the +X side: two feathers of sheet metal on a bracket, the lower one shorter.
        static Mesh ScoutFin()
        {
            const int teal = 0, cream = 1, gold = 2;
            var shape = new Shape(3);
            void Vane(Vector3 root, float back, float high, float deep, int face, int edge)
            {
                // Root to tip: up, out and back.
                Vector3 a = root + new Vector3(0f, 0f, deep * 0.5f), b = root + new Vector3(0f, 0f, -deep * 0.5f);
                Vector3 tipA = root + new Vector3(high * 0.55f, high, -back), tipB = tipA + new Vector3(0.004f, 0.006f, -deep * 0.55f), n = Vector3.Cross(b - a, tipA - a).normalized * 0.005f;
                foreach (float s in new[] { 1f, -1f })
                {
                    Vector3 o = n * s;
                    if (s > 0f) shape.Quad(face, a + o, b + o, tipB + o, tipA + o); else shape.Quad(face, b + o, a + o, tipA + o, tipB + o);
                    // A stripe near the tip.
                    Vector3 L(Vector3 p, Vector3 q, float t) => Vector3.Lerp(p, q, t) + o * 1.4f;
                    if (s > 0f) shape.Quad(edge, L(a, tipA, 0.66f), L(b, tipB, 0.66f), L(b, tipB, 0.84f), L(a, tipA, 0.84f)); else shape.Quad(edge, L(b, tipB, 0.66f), L(a, tipA, 0.66f), L(a, tipA, 0.84f), L(b, tipB, 0.84f));
                }
                Pipe(shape, face, new[] { a, tipA }, new[] { 0.007f, 0.005f }, 5);
                Pipe(shape, face, new[] { tipA, tipB }, new[] { 0.005f, 0.005f }, 5);
                Pipe(shape, face, new[] { tipB, b }, new[] { 0.005f, 0.006f }, 5);
            }
            Vane(new Vector3(0.005f, 0.012f, 0.03f), 0.13f, 0.115f, 0.13f, teal, cream);
            Vane(new Vector3(0.012f, -0.02f, 0.02f), 0.1f, 0.05f, 0.09f, teal, gold);
            Blob(shape, gold, new Vector3(0.006f, -0.004f, 0.045f), n => new Vector3(n.x * 0.014f, n.y * 0.026f, n.z * 0.05f), 5, 8);
            return shape.Build();
        }

        // A whip off the back with a pennant streaming from it. Stands up from its foot.
        static Mesh ScoutPennant()
        {
            const int metal = 0, cloth = 1, pale = 2;
            var shape = new Shape(3);
            Blob(shape, metal, Vector3.zero, n => new Vector3(n.x * 0.018f, n.y * 0.014f, n.z * 0.018f), 5, 8);
            Vector3 On(float t) => new(0f, 0.27f * t, -0.09f * t * t);
            Pipe(shape, metal, new[] { On(0f), On(0.25f), On(0.5f), On(0.75f), On(1f) }, new[] { 0.007f, 0.0055f, 0.0045f, 0.004f, 0.0035f }, 6);
            Blob(shape, cloth, On(1.02f), n => n * 0.01f, 4, 6);
            // Swallow-tailed, with a wave in it.
            Vector3 Flag(float along, float down)
            {
                Vector3 top = On(0.97f), foot = On(0.66f);
                float narrow = 1f - along * 0.55f;
                Vector3 staff = Vector3.Lerp(top, foot, 0.5f + (down - 0.5f) * narrow);
                float notch = along > 0.99f ? -0.035f * (1f - Mathf.Abs(down - 0.5f) * 2f) : 0f;
                return staff + new Vector3(0.016f * Mathf.Sin(along * 5.5f + down), 0.012f * Mathf.Sin(along * 4f), -0.17f * along - notch);
            }
            const int steps = 6;
            for (int i = 0; i < steps; i++)
                for (int k = 0; k < 4; k++)
                {
                    float a = i / (float)steps, b = (i + 1f) / steps, c = k / 4f, d = (k + 1f) / 4f;
                    int m = i == 1 || i == 3 ? pale : cloth;
                    shape.Quad(m, Flag(a, c), Flag(b, c), Flag(b, d), Flag(a, d));
                    shape.Quad(m, Flag(b, c), Flag(a, c), Flag(a, d), Flag(b, d));
                }
            return shape.Build();
        }

        // Boiler plate for the +X side, curved to the barrel, riveted, with teeth along its lower edge.
        static Mesh IronPlate()
        {
            const int iron = 0, light = 1, red = 2, tooth = 3;
            var shape = new Shape(4);
            const float r = 0.098f, front = 0.15f, back = -0.14f;
            Vector3 On(float degrees, float z, float off) { float a = degrees * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a) * (r + off), Mathf.Sin(a) * (r + off), z); }
            float[] arc = { -50f, -30f, -8f, 14f, 36f, 56f };
            // Two plates, the front one over the back one.
            foreach (var (z0, z1, lift) in new[] { (back, 0.03f, 0.012f), (0f, front, 0.024f) })
                for (int i = 0; i + 1 < arc.Length; i++)
                {
                    float a = arc[i], b = arc[i + 1];
                    shape.Quad(i == 2 ? red : iron, On(a, z0, lift), On(b, z0, lift), On(b, z1, lift), On(a, z1, lift));
                    shape.Quad(light, On(a, z1, 0f), On(a, z1, lift), On(b, z1, lift), On(b, z1, 0f));
                    shape.Quad(light, On(b, z0, 0f), On(b, z0, lift), On(a, z0, lift), On(a, z0, 0f));
                }
            foreach (var (z0, z1, lift) in new[] { (back, 0.03f, 0.012f), (0f, front, 0.024f) })
                foreach (float a in new[] { arc[0], arc[^1] })
                {
                    Pipe(shape, light, new[] { On(a, z0, lift * 0.7f), On(a, z1, lift * 0.7f) }, new[] { 0.008f, 0.008f }, 5);
                    for (int k = 0; k < 3; k++) Blob(shape, light, On(a * 0.72f, Mathf.Lerp(z0 + 0.025f, z1 - 0.025f, k / 2f), lift), n => n * 0.0095f, 4, 6);
                }
            for (int k = 0; k < 6; k++)
            {
                Vector3 root = On(-46f, Mathf.Lerp(back + 0.02f, front - 0.02f, k / 5f), 0.012f), out_ = On(-62f, 0f, 0f).normalized;
                shape.Cone(tooth, root, root + (out_ + new Vector3(0.35f, 0f, 0.25f)).normalized * (k % 2 == 0 ? 0.062f : 0.045f), 0.015f, 5);
            }
            return shape.Build();
        }

        // A ridge of spikes along the back of the barrel, raked backwards.
        static Mesh IronSpikes()
        {
            const int iron = 0, light = 1, tooth = 2;
            var shape = new Shape(3);
            Pipe(shape, iron, new[] { new Vector3(0f, 0f, 0.07f), new(0f, 0.006f, 0f), new(0f, 0f, -0.08f) }, new[] { 0.014f, 0.022f, 0.016f }, 7);
            for (int k = 0; k < 4; k++)
            {
                float z = 0.055f - 0.04f * k, tall = 0.05f + 0.014f * k;
                Pipe(shape, light, new[] { new Vector3(0f, 0.008f, z), new(0f, 0.022f, z - 0.004f) }, new[] { 0.019f, 0.016f }, 7);
                shape.Cone(tooth, new Vector3(0f, 0.018f, z), new Vector3(0f, 0.018f + tall, z - tall * 0.7f), 0.0145f, 6);
            }
            return shape.Build();
        }
    }
}
