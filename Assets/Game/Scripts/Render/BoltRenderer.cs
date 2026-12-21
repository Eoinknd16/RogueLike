using UnityEngine;

namespace Roguelike
{
    /// <summary>Lightning bolts drawn as thin stretched boxes that thin out and vanish. Purely visual.</summary>
    public sealed class BoltRenderer
    {
        readonly Vector3[] from, to;
        readonly float[] age;
        readonly SlotPool pool;
        readonly InstancedBatch batch;
        readonly float width, duration;

        public BoltRenderer(int capacity, Color color, float boltWidth, float boltDuration, MaterialFactory mats)
        {
            from = new Vector3[capacity];
            to = new Vector3[capacity];
            age = new float[capacity];
            pool = new SlotPool(capacity);
            width = boltWidth;
            duration = boltDuration;
            batch = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Cube), mats.Get(color), capacity, castShadows: false);
        }

        public void Add(Vector3 a, Vector3 b)
        {
            int id = pool.Allocate();
            if (id < 0) return;
            from[id] = a;
            to[id] = b;
            age[id] = 0f;
        }

        public void Tick(float dt)
        {
            int[] live = pool.Live;
            for (int k = pool.Count - 1; k >= 0; k--)
            {
                int id = live[k];
                age[id] += dt;
                if (age[id] >= duration) pool.Release(id);
            }
        }

        public void Render()
        {
            batch.Clear();
            int[] live = pool.Live;
            for (int k = 0; k < pool.Count; k++)
            {
                int id = live[k];
                Vector3 d = to[id] - from[id];
                float len = d.magnitude;
                if (len < 1e-3f) continue;
                float w = width * (1f - age[id] / duration);
                batch.Add(Matrix4x4.TRS(from[id] + d * 0.5f, Quaternion.LookRotation(d / len, Vector3.up), new Vector3(w, w, len)));
            }
            batch.Draw();
        }
    }
}
