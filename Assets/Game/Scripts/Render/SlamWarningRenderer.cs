using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Where an elder's slam will land: a dashed ring on the ground at its edge, and a second one that runs out to
    /// meet it over the wind-up. When they touch, it lands.
    /// </summary>
    public sealed class SlamWarningRenderer
    {
        const int Dashes = 44, MostWarnings = 32;
        readonly HordeSim horde;
        // Red and white by turns, like the tape round a hole: it has to show on orange sand, snow and grass alike.
        readonly InstancedBatch red, white;
        int dash;

        public SlamWarningRenderer(HordeSim hordeSim, Color color, MaterialFactory mats)
        {
            horde = hordeSim;
            var cube = MeshLibrary.Get(PrimitiveType.Cube);
            red = new InstancedBatch(cube, MaterialFactory.Vital(mats.Shiny(color, 0f, 0.05f)), Dashes * MostWarnings, castShadows: false);
            white = new InstancedBatch(cube, mats.Glow(new Color(1f, 0.96f, 0.9f)), Dashes * MostWarnings, castShadows: false);
        }

        void Add(in Matrix4x4 at) => (dash++ % 2 == 0 ? red : white).Add(at);

        void Start()
        {
            red.Clear();
            white.Clear();
            dash = 0;
        }

        /// <param name="more">Other places about to be hit: a warden's.</param>
        public void Render(float time, List<GroundWarning> more = null)
        {
            var terr = horde.Territory;
            if (terr == null) return;
            Start();
            Elders(terr, time);   // before the rest: if there's too much to draw, it isn't these that go
            if (more != null)
                foreach (var w in more)
                {
                    float flash = 1f + 0.35f * w.t * Mathf.Sin(time * 38f);
                    // Asked for a little off the ground (on water): it's all that far off it.
                    lift = horde.Ground != null ? Mathf.Clamp(w.at.y - horde.Ground.Height(w.at), 0f, 1f) : 0f;
                    if (w.length > 0f) { Strip(w, 0.2f * flash, time); continue; }
                    if (w.fence > 0f) { Ring(w.at, w.radius, w.fence, 0f, Mathf.Clamp(Mathf.RoundToInt(w.radius * 1.2f) * 2, Dashes, Dashes * 4)); continue; }
                    Ring(w.at, w.radius, 0.24f * flash, time * 0.5f);
                    Ring(w.at, w.radius * Mathf.Lerp(0.15f, 1f, w.t * w.t), 0.12f, -time * 0.8f);
                }
            red.Draw();
            white.Draw();
        }

        void Elders(TerritoryConfig terr, float time)
        {
            lift = 0f;
            int[] live = horde.Live;
            for (int k = 0; k < horde.Count; k++)
            {
                int id = live[k];
                if (horde.Elder[id] < 0 || horde.SlamWindup[id] < 0f) continue;
                var elder = terr.elders[horde.Elder[id]];
                float t = 1f - Mathf.Clamp01(horde.SlamWindup[id] / Mathf.Max(0.01f, elder.slamWindup));
                float flash = 1f + 0.35f * t * Mathf.Sin(time * 38f);
                // On the ground under it, for the ones that fly.
                Vector3 under = horde.Position[id];
                under.y = horde.Ground != null ? horde.Ground.Height(under) : 0f;
                Ring(under, elder.slamRadius, 0.2f * flash, time * 0.5f);
                Ring(under, elder.slamRadius * Mathf.Lerp(0.15f, 1f, t * t), 0.1f, -time * 0.8f);
            }
        }

        // Two dashed lines down its sides, and bars across that run out along it.
        void Strip(in GroundWarning w, float thick, float time)
        {
            Vector3 side = Vector3.Cross(Vector3.up, w.along);
            const float step = 1.1f;
            for (float d = 1.5f; d < w.length; d += step)
                for (int s = -1; s <= 1; s += 2) Dash(w.at, w.along * d + side * (s * w.radius), w.along, step * 0.62f, thick);
            Dash(w.at, w.along * w.length, side, w.radius * 2f, thick);
            float far = w.length * w.t;
            for (float d = Mathf.Repeat(time * 9f, 1.8f) + 1.5f; d < far; d += 1.8f) Dash(w.at, w.along * d, side, w.radius * 1.2f, 0.1f);
        }

        void Dash(Vector3 middle, Vector3 off, Vector3 along, float length, float thick)
        {
            Vector3 at = On(middle, off), slope = On(at, along * (length * 0.5f)) - On(at, along * (-length * 0.5f));
            Add(Matrix4x4.TRS(at + Vector3.up * 0.06f, Quaternion.LookRotation(slope.sqrMagnitude > 1e-4f ? slope : along), new Vector3(thick, 0.05f, length)));
        }

        void Ring(Vector3 middle, float radius, float thick, float turn, int dashes = Dashes)
        {
            float length = radius * Mathf.PI * 2f / dashes * 0.62f;
            for (int i = 0; i < dashes; i++)
            {
                float a = i * Mathf.PI * 2f / dashes + turn;
                Vector3 along = new(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 at = On(middle, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
                // Lies along the slope between its two ends.
                Vector3 slope = On(at, along * (length * 0.5f)) - On(at, along * (-length * 0.5f));
                Add(Matrix4x4.TRS(at + Vector3.up * 0.05f, Quaternion.LookRotation(slope.sqrMagnitude > 1e-4f ? slope : along), new Vector3(thick, 0.05f, length)));
            }
        }

        float lift;

        // A point on the ground. Across an edge it stays level with the middle instead.
        Vector3 On(Vector3 from, Vector3 off)
        {
            Vector3 p = from + off;
            if (horde.Ground == null) return p;
            float y = horde.Ground.Height(p);
            p.y = Mathf.Abs(y - from.y) < 1.5f ? y + lift : from.y;
            return p;
        }
    }
}
