using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws morsels as wet tumbling lumps of meat, tinged with their family's colour, on a stub of bone. They blink before they rot.</summary>
    public sealed class MorselRenderer
    {
        readonly MorselSim morsels;
        readonly InstancedBatch[] batches;   // one per family
        readonly InstancedBatch bones;

        public MorselRenderer(MorselSim morselSim, GameConfig config, MaterialFactory mats)
        {
            morsels = morselSim;
            var cfg = morselSim.Config;
            batches = new InstancedBatch[config.families.Count];
            for (int f = 0; f < batches.Length; f++)
            {
                Color c = Color.Lerp(config.families[f].uiColor, cfg.meatColor, cfg.meatTint);
                batches[f] = new InstancedBatch(GoreRenderer.Lump, GoreRenderer.Wet(mats, c, cfg.meatShine), cfg.capacity, castShadows: true);
            }
            bones = new InstancedBatch(GoreRenderer.BoneShape, mats.Get(cfg.boneColor), cfg.capacity, castShadows: true);
        }

        public void Render(float time)
        {
            foreach (var b in batches) b.Clear();
            bones.Clear();
            var cfg = morsels.Config;
            int[] live = morsels.Live;
            for (int k = 0; k < morsels.Count; k++)
            {
                int id = live[k];
                // Blink faster and faster as it rots.
                if (!morsels.Slurping[id] && morsels.Life[id] < cfg.blinkSeconds)
                {
                    float rate = Mathf.Lerp(12f, 4f, morsels.Life[id] / Mathf.Max(0.01f, cfg.blinkSeconds));
                    if (Mathf.Repeat(time * rate, 1f) < 0.35f) continue;
                }
                float s = morsels.Size(id);
                // A lumpy, slowly tumbling chunk that wobbles like it's still twitching.
                float spin = time * (morsels.Slurping[id] ? 720f : 40f) + id * 47f;
                var rot = Quaternion.Euler(spin * 0.7f + id * 13f, spin, id * 29f);
                float wobble = 1f + 0.12f * Mathf.Sin(time * 9f + id);
                var scale = new Vector3(s * 1.2f * wobble, s * 0.95f / wobble, s * 1.1f);
                batches[morsels.Family[id]].Add(Matrix4x4.TRS(morsels.Position[id], rot, scale));
                // Through the middle and out of one end. The mesh is two metres long.
                float half = s * cfg.boneLength * 0.5f;
                if (half > 0f) bones.Add(Matrix4x4.TRS(morsels.Position[id] + rot * new Vector3(s * 0.45f, 0f, 0f), rot * Quaternion.Euler(0f, 0f, 90f), new Vector3(s * 0.26f, half, s * 0.26f)));
            }
            foreach (var b in batches) b.Draw();
            bones.Draw();
        }
    }
}
