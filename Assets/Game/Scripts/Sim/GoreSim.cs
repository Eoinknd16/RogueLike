using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Flying blood, the stains it leaves and tumbling chunks. Visual only: plain arrays, fixed limits, no
    /// allocations while it runs, and its own random numbers so it never disturbs a run's.
    /// </summary>
    public sealed class GoreSim
    {
        /// <summary>The ground under a point: its height, and which way it faces. False: nothing there.</summary>
        public delegate bool Ground(Vector3 at, out Vector3 point, out Vector3 normal);

        public struct Drop { public Vector3 at, velocity; public float size, age; public bool stains; }
        public struct Stain { public Vector3 at, normal; public float width, age, turn; public int shape; public bool live; }
        public struct Chunk { public Vector3 at, velocity, spin; public Quaternion turn; public float size, age, drip; public bool bone, resting, live; }

        /// <summary>Different stain outlines (see GoreRenderer).</summary>
        public const int Shapes = 4;
        const float DropLife = 4f;

        readonly GoreConfig cfg;
        readonly Ground ground;
        readonly System.Random rng = new(1234);
        public readonly Drop[] Drops;
        public readonly Stain[] Stains;
        public readonly Chunk[] Chunks;
        public int DropCount { get; private set; }
        int nextStain, nextChunk;

        public GoreSim(GoreConfig config, Ground groundUnder)
        {
            cfg = config;
            ground = groundUnder;
            Drops = new Drop[cfg.maxDrops];
            Stains = new Stain[cfg.maxStains];
            Chunks = new Chunk[cfg.maxChunks];
        }

        public GoreConfig Config => cfg;
        /// <summary>How far a stain can spread from a point before it would hang off something. Null: anywhere.</summary>
        public System.Func<Vector3, float> StainRoom { get; set; }
        float Next() => (float)rng.NextDouble();
        float Between(Vector2 range) => Mathf.Lerp(range.x, range.y, Next());

        Vector3 InSphere()
        {
            var v = new Vector3(Next() * 2f - 1f, Next() * 2f - 1f, Next() * 2f - 1f);
            return v.sqrMagnitude > 1e-4f ? v.normalized * Mathf.Pow(Next(), 0.33f) : Vector3.up;
        }

        /// <summary>Drops thrown mostly along a direction.</summary>
        /// <param name="spread">0: a jet. 1: every way.</param>
        public void Spray(Vector3 at, Vector3 direction, int count, float speed, float spread, float sizeScale = 1f)
        {
            Vector3 dir = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.up;
            for (int i = 0; i < count && DropCount < Drops.Length; i++)
            {
                Vector3 v = Vector3.Lerp(dir, InSphere(), spread) * (speed * (0.35f + 0.9f * Next()));
                // Small ones are common and big ones rare.
                float size = Mathf.Lerp(cfg.dropSize.x, cfg.dropSize.y, Next() * Next()) * sizeScale;
                Drops[DropCount++] = new Drop { at = at + InSphere() * 0.05f, velocity = v, size = size, stains = Next() < cfg.stainChance };
            }
        }

        /// <summary>Something burst: drops every way and up, chunks, and a pool underneath.</summary>
        public void Burst(Vector3 at, float scale, int drops, int chunks, float speed, float pool)
        {
            Spray(at, Vector3.up, Mathf.RoundToInt(drops * scale), speed, 0.75f, Mathf.Sqrt(scale));
            for (int i = 0; i < Mathf.RoundToInt(chunks * scale); i++)
                Throw(at + InSphere() * (0.25f * scale), (InSphere() + Vector3.up * 0.8f) * (speed * 0.75f), Mathf.Sqrt(scale));
            if (pool > 0f && ground(at, out Vector3 point, out Vector3 normal)) AddStain(point, normal, pool * scale);
        }

        /// <summary>One chunk of meat or bone.</summary>
        public void Throw(Vector3 at, Vector3 velocity, float sizeScale = 1f)
        {
            if (Chunks.Length == 0) return;
            Chunks[nextChunk] = new Chunk
            {
                at = at, velocity = velocity, spin = InSphere() * 900f,
                turn = Quaternion.Euler(Next() * 360f, Next() * 360f, Next() * 360f),
                size = Between(cfg.chunkSize) * sizeScale, bone = Next() < cfg.boneShare, live = true,
            };
            nextChunk = (nextChunk + 1) % Chunks.Length;
        }

        public void AddStain(Vector3 at, Vector3 normal, float width)
        {
            if (StainRoom != null) width = Mathf.Min(width, StainRoom(at) * 2f);
            if (Stains.Length == 0 || width <= 0.005f) return;
            // Each sits a hair above the last, so overlapping ones don't flicker.
            float lift = 0.012f + 0.0004f * (nextStain % 40);
            Stains[nextStain] = new Stain { at = at + normal * lift, normal = normal, width = width, turn = Next() * 360f, shape = rng.Next(Shapes), live = true };
            nextStain = (nextStain + 1) % Stains.Length;
        }

        /// <summary>How big a stain is now: spreads out fast, then shrinks away at the end of its life.</summary>
        public float StainWidth(in Stain s)
        {
            float spread = 1f - Mathf.Pow(1f - Mathf.Clamp01(s.age / 0.35f), 3f);
            return s.width * (0.3f + 0.7f * spread) * Mathf.Clamp01((cfg.stainSeconds - s.age) / 4f);
        }

        public float ChunkSize(in Chunk c) => c.size * Mathf.Clamp01((cfg.chunkSeconds - c.age) / 1.5f);

        public void Clear()
        {
            DropCount = 0;
            for (int i = 0; i < Stains.Length; i++) Stains[i].live = false;
            for (int i = 0; i < Chunks.Length; i++) Chunks[i].live = false;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            for (int i = DropCount - 1; i >= 0; i--)
            {
                ref var d = ref Drops[i];
                d.age += dt;
                d.velocity.y -= cfg.gravity * dt;
                d.at += d.velocity * dt;
                bool gone = d.age > DropLife;
                if (!gone && d.velocity.y < 0f && ground(d.at, out Vector3 point, out Vector3 normal) && d.at.y <= point.y)
                {
                    if (d.stains) AddStain(point, normal, d.size * Between(cfg.stainSpread));
                    gone = true;
                }
                if (gone) Drops[i] = Drops[--DropCount];
            }

            for (int i = 0; i < Stains.Length; i++)
                if (Stains[i].live && (Stains[i].age += dt) >= cfg.stainSeconds) Stains[i].live = false;

            for (int i = 0; i < Chunks.Length; i++)
            {
                ref var c = ref Chunks[i];
                if (!c.live) continue;
                c.age += dt;
                if (c.age >= cfg.chunkSeconds) { c.live = false; continue; }
                if (c.resting) continue;
                c.velocity.y -= cfg.gravity * dt;
                c.at += c.velocity * dt;
                c.turn = (Quaternion.Euler(c.spin * dt) * c.turn).normalized;
                // It bleeds as it flies.
                c.drip -= dt;
                if (c.drip <= 0f && !c.bone) { c.drip = 0.1f; Spray(c.at, c.velocity, 1, 0.6f, 0.6f); }
                if (c.velocity.y >= 0f || !ground(c.at, out Vector3 point, out Vector3 normal) || c.at.y > point.y + c.size * 0.3f) continue;
                c.at.y = point.y + c.size * 0.3f;
                if (c.velocity.y < -2f)
                {
                    AddStain(point, normal, c.size * 2.2f);
                    c.velocity = Vector3.Reflect(c.velocity, normal) * cfg.chunkBounce;
                    c.spin *= 0.5f;
                }
                else c.resting = true;
            }
        }
    }
}
