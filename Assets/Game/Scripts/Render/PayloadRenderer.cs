using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws PayloadSim's pufferfish: round, spiny, wide-eyed, and swelling until they burst.</summary>
    public sealed class PayloadRenderer
    {
        const int Most = 32;
        static Mesh spikes;

        readonly PayloadSim sim;
        readonly MaterialFactory mats;
        PayloadConfig cfg;
        InstancedBatch skin, belly, spine, white, black;

        public PayloadRenderer(PayloadSim payloads, MaterialFactory materials)
        {
            sim = payloads;
            mats = materials;
        }

        /// <summary>Uses this gun's colours. Null keeps the last ones, for any still in the air.</summary>
        public void Use(PayloadConfig config)
        {
            if (config == null || config == cfg) return;
            cfg = config;
            var ball = MeshLibrary.Get(PrimitiveType.Sphere);
            skin = new InstancedBatch(ball, mats.Get(cfg.skin), Most);
            belly = new InstancedBatch(ball, mats.Get(cfg.belly), Most, castShadows: false);
            spine = new InstancedBatch(Spikes, mats.Get(cfg.spine), Most);
            white = new InstancedBatch(ball, mats.Get(new Color(1f, 0.98f, 0.92f)), Most * 2, castShadows: false);
            black = new InstancedBatch(ball, mats.Get(new Color(0.08f, 0.05f, 0.1f)), Most * 2, castShadows: false);
        }

        /// <param name="watched">What they stare at: whoever threw them.</param>
        public void Render(float time, Vector3 watched)
        {
            if (cfg == null || sim.Live.Count == 0) return;
            skin.Clear(); belly.Clear(); spine.Clear(); white.Clear(); black.Clear();
            foreach (var p in sim.Live)
            {
                float full = sim.Swollen(p);
                // It trembles harder and harder.
                float size = cfg.radius * 2f * Mathf.Lerp(1f, cfg.swells, full * full) * (1f + 0.08f * full * Mathf.Sin(time * Mathf.Lerp(18f, 60f, full)));
                // It looks back at whoever threw it, rolling as it flies and rocking once it's down.
                Vector3 flat = watched - p.at;
                flat.y = 0f;
                float roll = p.bounces == 0 ? p.age * 420f : 24f * Mathf.Sin(time * 13f + p.serial) * Mathf.Clamp01(p.velocity.magnitude / 3f);
                var turn = Quaternion.LookRotation(flat.sqrMagnitude > 0.01f ? flat : Vector3.back) * Quaternion.Euler(0f, 0f, roll);
                Vector3 one = Vector3.one * size;
                Vector3 middle = p.at + Vector3.up * Mathf.Max(0f, size * 0.5f - cfg.radius);   // swelling lifts it off the ground
                skin.Add(Matrix4x4.TRS(middle, turn, one));
                belly.Add(Matrix4x4.TRS(middle + turn * new Vector3(0f, -0.09f, 0.03f) * size, turn, one * 0.88f));
                spine.Add(Matrix4x4.TRS(middle, turn, one * Mathf.Lerp(0.85f, 1.1f, full)));
                for (int side = -1; side <= 1; side += 2)
                {
                    // The eyes go wide as it swells.
                    Vector3 eye = middle + turn * new Vector3(side * 0.23f, 0.17f, 0.36f) * size;
                    float wide = size * Mathf.Lerp(0.24f, 0.32f, full);
                    white.Add(Matrix4x4.TRS(eye, turn, Vector3.one * wide));
                    black.Add(Matrix4x4.TRS(eye + turn * new Vector3(side * 0.02f, 0f, 0.075f) * size, turn, Vector3.one * (wide * 0.55f)));
                }
            }
            skin.Draw(); belly.Draw(); spine.Draw(); white.Draw(); black.Draw();
        }

        // Cones all over a ball one metre across.
        static Mesh Spikes
        {
            get
            {
                if (spikes != null) return spikes;
                var verts = new List<Vector3>();
                var tris = new List<int>();
                const int count = 34, sides = 4;
                for (int i = 0; i < count; i++)
                {
                    float y = 1f - (i + 0.5f) * 2f / count, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f;
                    var dir = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    if (dir.z > 0.72f) continue;   // not out of its face
                    var turn = Quaternion.FromToRotation(Vector3.up, dir);
                    int first = verts.Count;
                    verts.Add(dir * 0.72f);
                    for (int s = 0; s < sides; s++)
                    {
                        float b = s * Mathf.PI * 2f / sides;
                        verts.Add(dir * 0.46f + turn * new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * 0.055f);
                        tris.Add(first); tris.Add(first + 1 + (s + 1) % sides); tris.Add(first + 1 + s);
                    }
                }
                spikes = new Mesh { name = "Puffer Spikes" };
                spikes.SetVertices(verts);
                spikes.SetTriangles(tris, 0);
                spikes.RecalculateNormals();
                spikes.RecalculateBounds();
                return spikes;
            }
        }
    }
}
