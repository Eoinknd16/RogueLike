using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws a SporeFeedSim: moss and little mushrooms on painted ground, globs in the air and rolling clouds.</summary>
    public sealed class SporeRenderer
    {
        const int MushroomsEach = 4, PuffsEach = 11;

        readonly SporeFeedSim feed;
        readonly GoreSim.Ground ground;
        readonly MaterialFactory mats;
        readonly Dictionary<int, (Vector3 point, Vector3 normal)> settled = new();
        readonly List<int> gone = new();
        SporeFeedConfig look;
        InstancedBatch stems, caps, puffs, globs;
        InstancedBatch[] moss;

        public SporeRenderer(SporeFeedSim sim, GoreSim.Ground groundUnder, MaterialFactory materials)
        {
            feed = sim;
            ground = groundUnder;
            mats = materials;
        }

        /// <summary>Uses this feed's colours. Null keeps the last ones, for whatever is still on the ground.</summary>
        public void Use(SporeFeedConfig cfg)
        {
            if (cfg == null || cfg == look) return;
            look = cfg;
            moss = new InstancedBatch[GoreSim.Shapes];
            for (int i = 0; i < moss.Length; i++)
                moss[i] = new InstancedBatch(GoreRenderer.Stain(i), mats.Get(Color.Lerp(cfg.mossColor, cfg.sporeColor, i * 0.12f)), cfg.maxPatches * 2, castShadows: false);
            stems = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Cylinder), mats.Get(cfg.stemColor), cfg.maxPatches * MushroomsEach);
            caps = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Get(cfg.capColor), cfg.maxPatches * MushroomsEach);
            globs = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Get(cfg.sporeColor), 32, castShadows: false);
            puffs = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), Puff(cfg), 24 * PuffsEach, castShadows: false);
        }

        Material Puff(SporeFeedConfig cfg)
        {
            if (cfg.puffShader == null) return mats.GetTransparent(cfg.puffColor);
            var m = new Material(cfg.puffShader) { name = "Spore Puff", enableInstancing = true };
            m.SetColor("_BaseColor", cfg.puffColor);
            m.SetColor("_ShadeColor", cfg.puffShade);
            return m;
        }

        // Cheap repeatable random numbers from a patch's own number, so nothing flickers.
        static float Noise(int serial, int i) => Mathf.Repeat(Mathf.Sin(serial * 12.9898f + i * 78.233f) * 43758.547f, 1f);

        public void Render(float time)
        {
            if (look == null) return;
            foreach (var b in moss) b.Clear();
            stems.Clear(); caps.Clear(); puffs.Clear(); globs.Clear();

            foreach (var p in feed.Patches)
            {
                if (!settled.TryGetValue(p.serial, out var on))
                {
                    ground(p.at, out on.point, out on.normal);
                    settled[p.serial] = on;
                }
                float grown = 1f - Mathf.Pow(1f - Mathf.Clamp01(p.age / 0.3f), 3f), left = Mathf.Clamp01(p.left / 0.8f);
                float wide = p.radius * 2.5f * grown * left;
                var turn = Quaternion.FromToRotation(Vector3.up, on.normal);
                moss[p.serial % moss.Length].Add(Matrix4x4.TRS(on.point + on.normal * (0.02f + 0.0005f * (p.serial % 30)), turn * Quaternion.Euler(0f, Noise(p.serial, 0) * 360f, 0f), new Vector3(wide, 1f, wide)));
                for (int i = 0; i < MushroomsEach; i++)
                {
                    // They pop up one after another, and nod.
                    float up = Mathf.Clamp01((p.age - 0.15f - i * 0.13f) / 0.25f) * left;
                    if (up <= 0f) continue;
                    up *= 1f + 0.25f * Mathf.Sin(Mathf.Clamp01((p.age - 0.15f - i * 0.13f) / 0.45f) * Mathf.PI);
                    float a = (Noise(p.serial, 10 + i) + i) * Mathf.PI * 2f / MushroomsEach * 1.7f, d = p.radius * (0.2f + 0.65f * Noise(p.serial, 20 + i));
                    float size = (0.14f + 0.2f * Noise(p.serial, 30 + i)) * up;
                    var lean = turn * Quaternion.Euler(Mathf.Sin(time * 2.3f + p.serial + i) * 6f, 0f, Mathf.Cos(time * 1.9f + i * 2f) * 6f);
                    Vector3 foot = on.point + turn * new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), top = lean * Vector3.up;
                    stems.Add(Matrix4x4.TRS(foot + top * (size * 0.5f), lean, new Vector3(size * 0.32f, size * 0.5f, size * 0.32f)));
                    caps.Add(Matrix4x4.TRS(foot + top * size, lean, new Vector3(size * 1.25f, size * 0.7f, size * 1.25f)));
                }
            }

            foreach (var l in feed.Lobs)
            {
                float arc = Mathf.Sin(l.t * Mathf.PI) * (0.6f + Vector3.Distance(l.from, l.to) * 0.12f), size = 0.25f + 0.3f * l.pressure;
                globs.Add(Matrix4x4.TRS(Vector3.Lerp(l.from, l.to, l.t) + Vector3.up * arc, Quaternion.Euler(l.t * 500f, l.t * 300f, 0f), new Vector3(size, size * 0.8f, size)));
            }

            foreach (var c in feed.Clouds)
            {
                float grown = 1f - Mathf.Pow(1f - Mathf.Clamp01(c.age / 0.35f), 3f), left = Mathf.Clamp01(c.left / 1.2f);
                for (int i = 0; i < PuffsEach; i++)
                {
                    // One in the middle, the rest rolling round it.
                    float n = Noise(c.serial, i), a = i * 2.4f + time * (0.25f + 0.35f * n), d = i == 0 ? 0f : c.radius * (0.35f + 0.35f * n) * grown;
                    float size = c.radius * (i == 0 ? 1.15f : 0.65f + 0.35f * Noise(c.serial, 40 + i)) * grown * (0.35f + 0.65f * left);
                    var at = c.at + new Vector3(Mathf.Cos(a) * d, size * 0.3f + 0.2f * Mathf.Sin(time * 1.4f + i), Mathf.Sin(a) * d);
                    puffs.Add(Matrix4x4.TRS(at, Quaternion.identity, new Vector3(size, size * 0.75f, size)));
                }
            }

            foreach (var b in moss) b.Draw();
            stems.Draw(); caps.Draw(); globs.Draw(); puffs.Draw();
            Forget();
        }

        // Drops what's no longer on the ground, now and then.
        void Forget()
        {
            if (settled.Count < 160) return;
            gone.Clear();
            foreach (int serial in settled.Keys)
            {
                bool there = false;
                foreach (var p in feed.Patches) if (p.serial == serial) { there = true; break; }
                if (!there) gone.Add(serial);
            }
            foreach (int serial in gone) settled.Remove(serial);
        }
    }
}
