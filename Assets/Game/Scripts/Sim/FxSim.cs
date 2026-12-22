using UnityEngine;

namespace Roguelike
{
    /// <summary>Short-lived spheres for death pops, explosions, sparks and shards. Purely visual.</summary>
    public sealed class FxSim
    {
        public readonly Vector3[] Position;
        public readonly float[] StartScale;
        public readonly float[] EndScale;
        public readonly float[] Age;
        public readonly float[] Duration;
        public readonly int[] ColorIndex;
        /// <summary>Vertical squash: 1 = round, lower = a flat pancake on the ground.</summary>
        public readonly float[] HeightScale;
        public readonly Vector3[] Velocity;
        public readonly float[] Gravity;
        /// <summary>A flying bit, even once it has landed.</summary>
        public readonly bool[] Shard;
        /// <summary>Different for every effect, so the view can vary them.</summary>
        public readonly int[] Serial;
        int serial;
        readonly SlotPool pool;

        public FxSim(int capacity)
        {
            Position = new Vector3[capacity];
            StartScale = new float[capacity];
            EndScale = new float[capacity];
            Age = new float[capacity];
            Duration = new float[capacity];
            ColorIndex = new int[capacity];
            HeightScale = new float[capacity];
            Velocity = new Vector3[capacity];
            Gravity = new float[capacity];
            Shard = new bool[capacity];
            Serial = new int[capacity];
            pool = new SlotPool(capacity);
        }

        /// <summary>The map's ground, or null for the flat arena at y = 0. Shards land on it.</summary>
        public GroundMap Ground { get; set; }

        public int Count => pool.Count;
        public int[] Live => pool.Live;

        public void Spawn(Vector3 at, float startScale, float endScale, float duration, int colorIndex, float heightScale = 1f)
        {
            int id = pool.Allocate();
            if (id < 0) return;
            Position[id] = at;
            StartScale[id] = startScale;
            EndScale[id] = endScale;
            Age[id] = 0f;
            Duration[id] = duration;
            ColorIndex[id] = colorIndex;
            HeightScale[id] = heightScale;
            Velocity[id] = Vector3.zero;
            Gravity[id] = 0f;
            Shard[id] = false;
            Serial[id] = ++serial;
        }

        /// <summary>A flying shard: moves and falls instead of staying put. Purely visual.</summary>
        public void SpawnShard(Vector3 at, Vector3 velocity, float gravity, float size, float duration, int colorIndex)
        {
            int id = pool.Allocate();
            if (id < 0) return;
            Position[id] = at;
            StartScale[id] = size;
            EndScale[id] = size;
            Age[id] = 0f;
            Duration[id] = duration;
            ColorIndex[id] = colorIndex;
            HeightScale[id] = 1f;
            Velocity[id] = velocity;
            Gravity[id] = gravity;
            Shard[id] = true;
            Serial[id] = ++serial;
        }

        /// <summary>Current diameter of an effect: grows quickly, then shrinks away at the end.</summary>
        public float CurrentScale(int id)
        {
            float t = Mathf.Clamp01(Age[id] / Duration[id]);
            float grow = 1f - (1f - t) * (1f - t);
            float fade = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
            return Mathf.Lerp(StartScale[id], EndScale[id], grow) * fade;
        }

        public void Tick(float dt)
        {
            int[] live = pool.Live;
            for (int k = pool.Count - 1; k >= 0; k--)
            {
                int id = live[k];
                Age[id] += dt;
                if (Gravity[id] != 0f || Velocity[id] != Vector3.zero)
                {
                    Velocity[id].y -= Gravity[id] * dt;
                    Vector3 p = Position[id] + Velocity[id] * dt;
                    float floor = Ground != null ? Ground.Height(p) : 0f;
                    if (p.y < floor) { p.y = floor; Velocity[id] = Vector3.zero; Gravity[id] = 0f; }   // land and stay
                    Position[id] = p;
                }
                if (Age[id] >= Duration[id]) pool.Release(id);
            }
        }
    }
}
