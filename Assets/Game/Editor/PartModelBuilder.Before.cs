using System.IO;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>What there is before there's a gun: a flower, and what floats up off somebody who's been petted.</summary>
    static partial class PartModelBuilder
    {
        const string BeforeOut = "Assets/Game/Art/LivingArsenal/Before/";

        [MenuItem("Roguelike/Build Friendly Models")]
        static void BuildBefore()
        {
            Directory.CreateDirectory(BeforeOut);
            AssetDatabase.Refresh();
            string old = outFolder;
            outFolder = BeforeOut;
            try
            {
                Save("Before_Flower", FriendlyFlower(), Paint("Before_petal", "FF8FC8"), Paint("Before_petalDeep", "F0559F"), Paint("Before_middle", "FFD24A"), Paint("Before_stem", "4FA85A"));
                Save("Before_Heart", LoveHeart(), Paint("Before_heartGlow", "FF2E63"));
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        // Half a metre of it, growing out of its origin: two rings of round petals and a fat middle, looking up and a little to the front.
        static Mesh FriendlyFlower()
        {
            const int petal = 0, deep = 1, middle = 2, stem = 3;
            var shape = new Shape(4);
            var head = new Vector3(0f, 0.46f, 0.03f);
            var tilt = Quaternion.Euler(24f, 0f, 0f);
            Pipe(shape, stem, new[] { new Vector3(0f, -0.06f, 0f), new(0.02f, 0.14f, -0.015f), new(0.012f, 0.32f, -0.01f), head }, new[] { 0.02f, 0.018f, 0.016f, 0.024f }, 7);
            foreach (float side in new[] { -1f, 1f })
            {
                var leaf = Quaternion.Euler(0f, side * 70f + 15f, side * -8f);
                Blob(shape, stem, new Vector3(0.015f, side > 0f ? 0.13f : 0.2f, 0f), n =>
                {
                    float along = (n.x + 1f) * 0.5f;
                    return leaf * new Vector3(along * 0.17f, n.y * 0.012f + 0.055f * Mathf.Sin(along * Mathf.PI), n.z * 0.045f);
                }, 6, 10);
            }
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < 6; i++)
                {
                    float a = (i + ring * 0.5f) * 60f, far = ring == 0 ? 0.125f : 0.082f, wide = ring == 0 ? 0.072f : 0.05f;
                    var turn = tilt * Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(ring == 0 ? -10f : -30f, 0f, 0f);
                    Blob(shape, ring == 0 ? petal : deep, head + tilt * Vector3.up * (0.012f + ring * 0.014f), n => turn * new Vector3(n.x * wide, n.y * 0.019f, n.z * wide * 1.12f + far), 7, 10);
                }
            Blob(shape, middle, head + tilt * Vector3.up * 0.038f, n => tilt * Vector3.Scale(n, new Vector3(0.056f, 0.04f, 0.056f)), 7, 12);
            return shape.Build();
        }

        // A fat one, facing +Z, a quarter of a metre across.
        static Mesh LoveHeart()
        {
            var shape = new Shape(1);
            Blob(shape, 0, Vector3.zero, n =>
            {
                float x = Mathf.Abs(n.x), y = n.y;
                return new Vector3(n.x * (1f - 0.12f * Mathf.Max(0f, -y)), y * 0.92f + 0.62f * Mathf.Pow(x, 0.85f) - 0.24f, n.z * 0.55f * (1f - 0.35f * Mathf.Max(0f, -y))) * 0.125f;
            }, 14, 24);
            return shape.Build();
        }
    }
}
