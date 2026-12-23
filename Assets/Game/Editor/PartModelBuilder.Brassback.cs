using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>The Brassback's things: a crab's rig gone grey-green with age, and the bath he wears.</summary>
    static partial class PartModelBuilder
    {
        [MenuItem("Roguelike/Build Brassback Models")]
        static void BuildBrassback()
        {
            Directory.CreateDirectory(ToadOut);
            AssetDatabase.Refresh();
            var shell = Paint("Brassback_shell", "2E8C82");
            var dark = Paint("Brassback_dark", "1C5A5C");
            var pale = Paint("Brassback_pale", "7FD0B4");
            var leg = Paint("Brassback_leg", "3B4F8F");
            var legDark = Paint("Brassback_legDark", "27336B");
            var legPale = Paint("Brassback_legPale", "6C8AD6");
            var brass = Paint("Brassback_brass", "FFB52E");
            var brassDark = Paint("Brassback_brassDark", "B8661B");
            var enamel = Paint("Brassback_enamel", "FFF1DC");
            var weed = Paint("Brassback_weed", "3FA34D");

            var rig = AssetDatabase.LoadAllAssetsAtPath(Creatures + "Armoured_Crab_Rig.asset").OfType<CreatureRig>().First();
            Repaint(rig, "Brassback_Rig", m =>
                m.name.EndsWith("redDark") ? dark : m.name.EndsWith("redLight") ? pale : m.name.EndsWith("_red") ? shell
                : m.name.EndsWith("purpleDark") ? legDark : m.name.EndsWith("purpleLight") ? legPale : m.name.EndsWith("purple") ? leg : m);

            string old = outFolder;
            outFolder = ToadOut;
            try
            {
                Save("Brassback_Tub", Tub(false), brass, brassDark, enamel, weed);
                Save("Brassback_TubCracked", Tub(true), brass, brassDark, enamel, weed);
            }
            finally { outFolder = old; }
            AssetDatabase.SaveAssets();
        }

        // A roll-top bath upside down over a crab's back, in the crab's own units: its rim at shoulder height, four lion's
        // feet in the air, a tap at the back end. Cracked, a third of one side is gone.
        static Mesh Tub(bool cracked)
        {
            var shape = new Shape(4);
            const int around = 30, up = 7;
            const float rim = 0.52f, high = 0.82f;
            // How far out the side is at each height, as an egg-shaped oval a bit longer than it's wide.
            Vector3 On(int s, float h, float grow)
            {
                float a = s * Mathf.PI * 2f / around, x = Mathf.Sin(a), z = Mathf.Cos(a);
                float w = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(h, 2.6f))), wide = 0.86f * w + grow, deep = (0.8f + 0.07f * z) * w + grow;
                return new Vector3(x * wide, rim + h * high, z * deep - 0.1f);
            }
            var rng = new System.Random(9);
            bool Gone(int s, int h)
            {
                if (!cracked) return false;
                int d = Mathf.Min((s - 6 + around) % around, (6 - s + around) % around);
                return h < 5 && d < 6 - h + (h * 7 + s * 5) % 3;
            }
            for (int h = 0; h < up; h++)
                for (int s = 0; s < around; s++)
                {
                    if (Gone(s, h)) continue;
                    float h0 = h / (float)up, h1 = (h + 1f) / up;
                    shape.Quad(h == 3 ? 1 : 0, On(s + 1, h0, 0f), On(s + 1, h1, 0f), On(s, h1, 0f), On(s, h0, 0f));
                    shape.Quad(2, On(s, h0, -0.045f), On(s, h1, -0.045f), On(s + 1, h1, -0.045f), On(s + 1, h0, -0.045f));
                    // Torn edges show how thick it is.
                    if (Gone((s + 1) % around, h)) shape.Quad(1, On(s + 1, h0, -0.045f), On(s + 1, h1, -0.045f), On(s + 1, h1, 0f), On(s + 1, h0, 0f));
                    if (Gone((s + around - 1) % around, h)) shape.Quad(1, On(s, h0, 0f), On(s, h1, 0f), On(s, h1, -0.045f), On(s, h0, -0.045f));
                }
            // The rolled rim.
            var roll = new List<Vector3[]>();
            for (int s = 0; s <= around; s++)
            {
                if (Gone(s % around, 0)) { if (roll.Count > 1) shape.Tube(roll, _ => 1); roll = new List<Vector3[]>(); continue; }
                Vector3 mid = On(s, 0f, 0.03f), out_ = new Vector3(mid.x, 0f, mid.z + 0.1f).normalized;
                var ring = new Vector3[7];
                for (int k = 0; k < 7; k++) { float b = -k * Mathf.PI * 2f / 7f; ring[k] = mid + out_ * (Mathf.Cos(b) * 0.075f) + Vector3.up * (Mathf.Sin(b) * 0.075f); }
                roll.Add(ring);
            }
            if (roll.Count > 1) shape.Tube(roll, _ => 1);
            // Rivets, feet and the tap.
            for (int s = 0; s < around; s += 2) if (!Gone(s, 0) && !Gone(s, 1)) Blob(shape, 1, On(s, 0.2f, 0.01f), n => n * 0.032f, 4, 6);
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                {
                    if (cracked && x > 0f && z > 0f) continue;   // that one came off
                    var foot = new Vector3(x * 0.35f, rim + high * 0.8f, z * 0.34f - 0.1f);
                    Pipe(shape, 1, new[] { foot, foot + new Vector3(x * 0.1f, 0.13f, z * 0.08f), foot + new Vector3(x * 0.07f, 0.27f, z * 0.06f) }, new[] { 0.11f, 0.075f, 0.09f }, 7);
                    for (int c = -1; c <= 1; c++) shape.Cone(2, foot + new Vector3(x * 0.07f + c * 0.055f, 0.28f, z * 0.1f), foot + new Vector3(x * 0.1f + c * 0.075f, 0.38f, z * 0.2f), 0.036f, 5);
                }
            Pipe(shape, 1, new[] { new Vector3(0f, rim + 0.3f, -0.92f), new(0f, rim + 0.34f, -1.08f), new(0f, rim + 0.2f, -1.16f), new(0f, rim + 0.08f, -1.15f) }, new[] { 0.06f, 0.055f, 0.05f, 0.06f }, 7);
            foreach (float x in new[] { -1f, 1f }) Blob(shape, 2, new Vector3(x * 0.16f, rim + 0.36f, -0.98f), n => new Vector3(n.x * 0.075f, n.y * 0.05f, n.z * 0.075f), 5, 8);
            // Weed, and a barnacle or two, from sitting still so long.
            for (int i = 0; i < 7; i++)
            {
                int s = (i * 11 + 13) % around;
                if (Gone(s, 0) || Gone(s, 1)) continue;
                Vector3 top = On(s, 0.75f, 0.015f), mid = On(s, 0.45f, 0.03f), low = On(s, 0.12f, 0.05f);
                Pipe(shape, 3, new[] { top, mid, low, low + Vector3.down * (0.1f + 0.12f * (float)rng.NextDouble()) }, new[] { 0.03f, 0.055f, 0.05f, 0.012f }, 5);
            }
            for (int i = 0; i < 5; i++)
            {
                int s = (i * 7 + 16) % around;
                if (Gone(s, 3)) continue;
                Vector3 at = On(s, 0.52f, 0f), way = new Vector3(at.x, 0.3f, at.z + 0.1f).normalized;
                Pipe(shape, 2, new[] { at, at + way * 0.07f }, new[] { 0.06f, 0.03f }, 6);
            }
            return shape.Build();
        }
    }
}
