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

        /// <summary>Changes the bullets' colour, for another gun.</summary>
        public void SetBulletColor(Color color, int capacity) =>
            bulletBatch = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Get(color), capacity, castShadows: false);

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

        public void Render()
        {
            bulletBatch.Clear();
            int[] live = bullets.Live;
            for (int k = 0; k < bullets.Count; k++)
            {
                int id = live[k];
                float d = bullets.Radius[id] * 2f;
                bulletBatch.Add(Matrix4x4.TRS(bullets.Position[id], Quaternion.identity, new Vector3(d, d, d)));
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
