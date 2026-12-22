using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The little bombs a dodge can drop: round and dark with a cap, a spark, and eyes that go wide once they're armed.</summary>
    public sealed class MineRenderer
    {
        const int Most = 32;
        readonly InstancedBatch body, cap, spark, white, black;
        readonly float armTime;

        public MineRenderer(GraftConfig graft, MaterialFactory mats)
        {
            armTime = graft.mineArmTime;
            var ball = MeshLibrary.Get(PrimitiveType.Sphere);
            body = new InstancedBatch(ball, mats.Shiny(graft.mineSkin, 0.5f, 0.08f), Most);
            cap = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Cylinder), mats.Get(graft.graftColor), Most);
            spark = new InstancedBatch(ball, mats.Glow(graft.graftColor), Most, castShadows: false);
            white = new InstancedBatch(ball, mats.Get(new Color(1f, 0.98f, 0.92f)), Most * 2, castShadows: false);
            black = new InstancedBatch(ball, mats.Get(new Color(0.08f, 0.05f, 0.1f)), Most * 2, castShadows: false);
        }

        public void Render(IReadOnlyList<BodyGraftSim.Mine> mines, float time, Vector3 watched)
        {
            if (mines.Count == 0) return;
            body.Clear(); cap.Clear(); spark.Clear(); white.Clear(); black.Clear();
            for (int i = 0; i < mines.Count; i++)
            {
                var mine = mines[i];
                float armed = Mathf.Clamp01(mine.age / Mathf.Max(0.01f, armTime));
                float size = Mathf.Lerp(0.22f, 0.38f, armed) + (armed >= 1f ? 0.03f * Mathf.Sin(time * 14f) : 0f);
                Vector3 flat = watched - mine.at;
                flat.y = 0f;
                var turn = Quaternion.LookRotation(flat.sqrMagnitude > 0.01f ? flat : Vector3.back) * Quaternion.Euler(0f, 0f, 5f * Mathf.Sin(time * 9f + i));
                Vector3 at = mine.at + Vector3.up * (size * 0.48f);
                body.Add(Matrix4x4.TRS(at, turn, Vector3.one * size));
                cap.Add(Matrix4x4.TRS(at + turn * new Vector3(0f, size * 0.5f, 0f), turn, new Vector3(size * 0.4f, size * 0.08f, size * 0.4f)));
                spark.Add(Matrix4x4.TRS(at + turn * new Vector3(0f, size * 0.72f, 0f), turn, Vector3.one * (size * (0.2f + 0.08f * Mathf.Sin(time * 31f + i)))));
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 eye = at + turn * new Vector3(side * 0.18f, 0.08f, 0.4f) * size;
                    float wide = size * Mathf.Lerp(0.18f, 0.28f, armed);
                    white.Add(Matrix4x4.TRS(eye, turn, Vector3.one * wide));
                    black.Add(Matrix4x4.TRS(eye + turn * new Vector3(0f, 0f, 0.07f) * size, turn, Vector3.one * (wide * 0.55f)));
                }
            }
            body.Draw(); cap.Draw(); spark.Draw(); white.Draw(); black.Draw();
        }
    }
}
