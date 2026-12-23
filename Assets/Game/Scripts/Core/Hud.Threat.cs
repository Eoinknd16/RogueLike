using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Which way trouble is, round the crosshair: claw marks where a hit came from, and a faint tick for anything about
    /// to spring from out of sight. Hard is fine. Not knowing what killed you isn't.
    /// </summary>
    public partial class Hud
    {
        const int MostScratches = 6;
        readonly (Vector3 from, float at, float strength)[] scratches = new (Vector3, float, float)[MostScratches];
        int nextScratch;
        Texture2D clawTex, tickTex;

        void Scratched(float taken)
        {
            // The worst of what's just landed.
            float most = 0f;
            Vector3 from = default;
            foreach (var h in run.Horde.PlayerHits) if (h.damage > most) (most, from) = (h.damage, h.from);
            if (most <= 0f) return;
            scratches[nextScratch] = (from, Time.time, Mathf.Clamp01(0.45f + taken / 30f));
            nextScratch = (nextScratch + 1) % MostScratches;
        }

        void DrawThreats(float w)
        {
            var feel = run.Config.feel;
            var cam = Camera.main;
            if (feel == null || cam == null || Event.current.type != EventType.Repaint) return;
            if (clawTex == null) MakeThreatArt();
            Vector2 middle = new(w * 0.5f, ReferenceHeight * 0.5f);
            foreach (var (from, at, strength) in scratches)
            {
                float age = (Time.time - at) / Mathf.Max(0.05f, feel.scratchSeconds);
                if (at <= 0f || age >= 1f) continue;
                float pop = 1f + 0.35f * Mathf.Pow(1f - age, 6f);
                Mark(middle, Bearing(cam, from), feel.scratchRing, new Vector2(108f, 84f) * pop, clawTex, Faded(feel.scratchColor, strength * (1f - age * age)));
            }
            if (feel.tickWithin <= 0f || site == null) return;
            var horde = run.Horde;
            Vector3 me = player.transform.position;
            for (int k = 0; k < horde.Count; k++)
            {
                int id = horde.Live[k];
                bool rearing = horde.AttackLeft[id] >= 0f;
                if (!rearing && !horde.Springing(id) && horde.FuseLeft[id] < 0f) continue;
                Vector3 p = horde.Center(id);
                if ((p - me).sqrMagnitude > feel.tickWithin * feel.tickWithin) continue;
                Vector3 v = cam.WorldToViewportPoint(p);
                if (v.z > 0f && v.x is > 0.02f and < 0.98f && v.y is > 0f and < 1f) continue;   // you can see that one
                float near = rearing ? 1f - Mathf.Clamp01(horde.AttackLeft[id] / Mathf.Max(0.05f, horde.WindupOf(id))) : 1f;
                Mark(middle, Bearing(cam, p), feel.scratchRing + 34f, new Vector2(46f, 26f), tickTex, Faded(feel.tickColor, 0.35f + 0.65f * near));
            }
        }

        // Degrees clockwise from the way the camera looks.
        static float Bearing(Camera cam, Vector3 at)
        {
            Vector3 to = at - cam.transform.position, ahead = cam.transform.forward;
            return Vector2.SignedAngle(new Vector2(to.x, to.z), new Vector2(ahead.x, ahead.z));
        }

        static void Mark(Vector2 middle, float turn, float ring, Vector2 size, Texture2D tex, Color c)
        {
            var matrix = GUI.matrix;
            GameMenu.Turn(turn, middle);
            Fill(new Rect(middle.x - size.x * 0.5f, middle.y - ring - size.y, size.x, size.y), c, tex);
            GUI.matrix = matrix;
        }

        void MakeThreatArt()
        {
            const int n = 96;
            clawTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            tickTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n;
                    // Three slashes, splayed, thick in the middle and gone at both ends.
                    float a = 0f;
                    for (int s = -1; s <= 1; s++)
                    {
                        float line = s * (0.34f + 0.2f * v) + 0.07f * Mathf.Sin(v * 3f + s), thick = 0.12f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01((v - (s == 0 ? 0f : 0.1f)) / (s == 0 ? 1f : 0.85f))), 0.8f);
                        a = Mathf.Max(a, Mathf.Clamp01((thick - Mathf.Abs(u - line)) * n * 0.25f));
                    }
                    clawTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    // A shallow chevron.
                    float up = 0.75f - Mathf.Abs(u) * 0.55f;
                    tickTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((0.16f - Mathf.Abs(v - up)) * n * 0.12f) * Mathf.Clamp01((1f - Mathf.Abs(u)) * 6f)));
                }
            clawTex.Apply();
            tickTex.Apply();
        }

        void DropThreatArt()
        {
            if (clawTex != null) Destroy(clawTex);
            if (tickTex != null) Destroy(tickTex);
        }
    }
}
