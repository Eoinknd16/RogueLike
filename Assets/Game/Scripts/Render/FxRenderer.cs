using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Draws bullets and effect spheres.</summary>
    public sealed class FxRenderer
    {
        readonly BulletSim bullets;
        readonly FxSim fx;
        InstancedBatch bulletBatch;
        readonly List<InstancedBatch> fxBatches = new();
        readonly MaterialFactory mats;
        readonly int fxCapacity;
        readonly Dictionary<Color, int> colorIndex = new();

        readonly float opacity;

        public FxRenderer(BulletSim bulletSim, Color bulletColor, int bulletCapacity, FxSim fxSim, int fxCapacity, MaterialFactory materials, float effectOpacity)
        {
            opacity = effectOpacity;
            bullets = bulletSim;
            fx = fxSim;
            mats = materials;
            this.fxCapacity = fxCapacity;
            bulletBatch = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Get(bulletColor), bulletCapacity, castShadows: false);
        }

        /// <summary>Changes how bullets look, for another gun.</summary>
        /// <param name="streakSeconds">Drawn as a streak this many seconds of flight long. 0: a ball.</param>
        public void SetBullets(Color color, float streakSeconds, int capacity)
        {
            streak = streakSeconds;
            bulletBatch = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Get(color), capacity, castShadows: false);
        }
        float streak;

        /// <summary>Returns the index to pass to FxSim.Spawn for this colour.</summary>
        public int ColorIndex(Color color)
        {
            if (colorIndex.TryGetValue(color, out int i)) return i;
            i = fxBatches.Count;
            var material = opacity >= 1f ? mats.Get(color) : mats.GetTransparent(new Color(color.r, color.g, color.b, opacity));
            fxBatches.Add(new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), material, fxCapacity, castShadows: false));
            colorIndex[color] = i;
            return i;
        }

        readonly Dictionary<Color, int> softIndex = new();

        /// <summary>The same for a soft puff (steam, dust) drawn with Roguelike/Puff. Without the shader it's an ordinary one.</summary>
        public int SoftIndex(Color color, Shader puff)
        {
            if (puff == null) return ColorIndex(color);
            if (softIndex.TryGetValue(color, out int i)) return i;
            i = fxBatches.Count;
            var material = new Material(puff) { name = "Fx Puff", enableInstancing = true };
            material.SetColor("_BaseColor", color);
            material.SetColor("_ShadeColor", Color.Lerp(color, new Color(0.45f, 0.42f, 0.55f), 0.5f));
            fxBatches.Add(new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), material, fxCapacity, castShadows: false));
            softIndex[color] = i;
            return i;
        }

        public void Render()
        {
            bulletBatch.Clear();
            int[] live = bullets.Live;
            for (int k = 0; k < bullets.Count; k++)
            {
                int id = live[k];
                float d = bullets.Radius[id] * 2f;
                Vector3 v = bullets.Velocity[id];
                float trail = v.magnitude * streak;
                if (trail > d) bulletBatch.Add(Matrix4x4.TRS(bullets.Position[id] - v * (streak * 0.5f), Quaternion.LookRotation(v), new Vector3(d, d, trail)));
                else bulletBatch.Add(Matrix4x4.TRS(bullets.Position[id], Quaternion.identity, new Vector3(d, d, d)));
            }
            bulletBatch.Draw();

            foreach (var b in fxBatches) b.Clear();
            live = fx.Live;
            for (int k = 0; k < fx.Count; k++)
            {
                int id = live[k];
                float d = fx.CurrentScale(id);
                fxBatches[fx.ColorIndex[id]].Add(Matrix4x4.TRS(fx.Position[id], Quaternion.identity, new Vector3(d, d * fx.HeightScale[id], d)));
            }
            foreach (var b in fxBatches) b.Draw();
        }
    }
}
