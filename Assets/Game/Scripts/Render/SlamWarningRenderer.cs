using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Where an elder's slam will land: a dashed ring on the ground at its edge, and a second one that runs out to
    /// meet it over the wind-up. When they touch, it lands.
    /// </summary>
    public sealed class SlamWarningRenderer
    {
        const int Dashes = 44, MostElders = 8;
        readonly HordeSim horde;
        readonly InstancedBatch batch;

        public SlamWarningRenderer(HordeSim hordeSim, Color color, MaterialFactory mats)
        {
            horde = hordeSim;
            batch = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Cube), mats.Glow(color), Dashes * 2 * MostElders, castShadows: false);
        }

        public void Render(float time)
        {
            var terr = horde.Territory;
            if (terr == null) return;
            batch.Clear();
            int[] live = horde.Live;
            for (int k = 0; k < horde.Count; k++)
            {
                int id = live[k];
                if (horde.Elder[id] < 0 || horde.SlamWindup[id] < 0f) continue;
                var elder = terr.elders[horde.Elder[id]];
                float t = 1f - Mathf.Clamp01(horde.SlamWindup[id] / Mathf.Max(0.01f, elder.slamWindup));
                float flash = 1f + 0.35f * t * Mathf.Sin(time * 38f);
                Ring(horde.Position[id], elder.slamRadius, 0.2f * flash, time * 0.5f);
                Ring(horde.Position[id], elder.slamRadius * Mathf.Lerp(0.15f, 1f, t * t), 0.1f, -time * 0.8f);
            }
            batch.Draw();
        }

        void Ring(Vector3 middle, float radius, float thick, float turn)
        {
            float length = radius * Mathf.PI * 2f / Dashes * 0.62f;
            for (int i = 0; i < Dashes; i++)
            {
                float a = i * Mathf.PI * 2f / Dashes + turn;
                Vector3 along = new(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 at = On(middle, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
                // Lies along the slope between its two ends.
                Vector3 slope = On(at, along * (length * 0.5f)) - On(at, along * (-length * 0.5f));
                batch.Add(Matrix4x4.TRS(at + Vector3.up * 0.05f, Quaternion.LookRotation(slope.sqrMagnitude > 1e-4f ? slope : along), new Vector3(thick, 0.05f, length)));
            }
        }

        // A point on the ground. Across an edge it stays level with the middle instead.
        Vector3 On(Vector3 from, Vector3 off)
        {
            Vector3 p = from + off;
            if (horde.Ground == null) return p;
            float y = horde.Ground.Height(p);
            p.y = Mathf.Abs(y - from.y) < 1.5f ? y : from.y;
            return p;
        }
    }
}
