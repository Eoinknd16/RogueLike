using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Draws bullets and effects. One effect in FxSim can look four ways: flying bits are small and solid, flat
    /// ones are ragged patches lying along the ground, small ones a soft puff, and big ones a rolling cluster of them.
    /// </summary>
    public sealed class FxRenderer
    {
        // Flatter than this is something on the ground.
        const float Flat = 0.2f;
        const int ClusterPuffs = 7, MostPatches = 13;

        // Everything one colour needs.
        sealed class Look
        {
            public InstancedBatch solid, soft, bits;
            public InstancedBatch[] patches;
            public bool alwaysSoft, liquid;
        }

        readonly BulletSim bullets;
        readonly FxSim fx;
        // The first is the player's own gun. The rest are friends'.
        readonly List<(InstancedBatch batch, float streak)> bulletLooks = new() { default };
        readonly List<Look> looks = new();
        readonly MaterialFactory mats;
        readonly int fxCapacity;
        readonly Dictionary<Color, int> colorIndex = new(), softIndex = new(), liquidIndex = new();
        readonly float opacity;

        public FxRenderer(BulletSim bulletSim, Color bulletColor, int bulletCapacity, FxSim fxSim, int fxCapacity, MaterialFactory materials, float effectOpacity)
        {
            opacity = effectOpacity;
            bullets = bulletSim;
            fx = fxSim;
            mats = materials;
            this.fxCapacity = fxCapacity;
            SetBullets(bulletColor, 0f, bulletCapacity);
        }

        /// <summary>Changes how bullets look, for another gun.</summary>
        /// <param name="streakSeconds">Drawn as a streak this many seconds of flight long. 0: a ball.</param>
        public void SetBullets(Color color, float streakSeconds, int capacity) => bulletLooks[0] = (Bullets(color, capacity), streakSeconds);

        /// <summary>One more way for a bullet to look: somebody else's gun. Gives the number for BulletSim.</summary>
        public int AddBullets(Color color, float streakSeconds, int capacity)
        {
            bulletLooks.Add((Bullets(color, capacity), streakSeconds));
            return bulletLooks.Count - 1;
        }

        InstancedBatch Bullets(Color color, int capacity) =>
            new(MeshLibrary.Get(PrimitiveType.Sphere), MaterialFactory.Vital(mats.Shiny(color, 0f, 0.05f)), capacity, castShadows: false);

        /// <summary>The same as ColorIndex, for a liquid: its flying bits are drops instead of lumps.</summary>
        public int LiquidIndex(Color color)
        {
            if (liquidIndex.TryGetValue(color, out int i)) return i;
            i = Add(color, color, false);
            looks[i].liquid = true;
            return liquidIndex[color] = i;
        }

        /// <summary>Returns the index to pass to FxSim.Spawn for this colour.</summary>
        public int ColorIndex(Color color)
        {
            if (colorIndex.TryGetValue(color, out int i)) return i;
            color.a = 1f;
            return colorIndex[color] = Add(color, new Color(color.r, color.g, color.b, Mathf.Clamp01(opacity * 1.6f)), false);
        }

        /// <summary>The same, but soft however it moves (steam, ink). Alpha is how solid it is.</summary>
        /// <param name="shaded">Its darker side, if that has a colour of its own (fire).</param>
        public int SoftIndex(Color color, Color? shaded = null)
        {
            if (softIndex.TryGetValue(color, out int i)) return i;
            return softIndex[color] = Add(color, color, true, shaded);
        }

        int Add(Color solid, Color soft, bool alwaysSoft, Color? shaded = null)
        {
            var ball = MeshLibrary.Get(PrimitiveType.Sphere);
            solid.a = 1f;
            var look = new Look
            {
                alwaysSoft = alwaysSoft,
                solid = new InstancedBatch(ball, mats.Get(solid), fxCapacity, castShadows: false),
                soft = new InstancedBatch(ball, mats.Puff(soft, shaded), fxCapacity * 2, castShadows: false),
                bits = new InstancedBatch(GoreRenderer.Lump, mats.Get(solid), fxCapacity, castShadows: false),
                patches = new InstancedBatch[GoreSim.Shapes],
            };
            for (int s = 0; s < look.patches.Length; s++) look.patches[s] = new InstancedBatch(GoreRenderer.Stain(s), mats.Get(solid), fxCapacity / 2, castShadows: false);
            looks.Add(look);
            return looks.Count - 1;
        }

        static float Noise(int seed, int i) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f + i * 78.233f) * 43758.547f, 1f);

        public void Render(float time)
        {
            foreach (var b in bulletLooks) b.batch.Clear();
            int[] live = bullets.Live;
            for (int k = 0; k < bullets.Count; k++)
            {
                int id = live[k];
                var (bulletBatch, streak) = bulletLooks[bullets.Look[id]];
                float d = bullets.Radius[id] * 2f;
                Vector3 v = bullets.Velocity[id];
                float trail = v.magnitude * streak;
                if (trail > d) bulletBatch.Add(Matrix4x4.TRS(bullets.Position[id] - v * (streak * 0.5f), Quaternion.LookRotation(v), new Vector3(d, d, trail)));
                else bulletBatch.Add(Matrix4x4.TRS(bullets.Position[id], Quaternion.identity, new Vector3(d, d, d)));
            }
            foreach (var b in bulletLooks) b.batch.Draw();

            foreach (var l in looks)
            {
                l.solid.Clear(); l.soft.Clear(); l.bits.Clear();
                foreach (var p in l.patches) p.Clear();
            }
            live = fx.Live;
            for (int k = 0; k < fx.Count; k++)
            {
                int id = live[k];
                var look = looks[fx.ColorIndex[id]];
                float d = fx.CurrentScale(id), tall = fx.HeightScale[id];
                Vector3 at = fx.Position[id];
                if (fx.Shard[id] && !look.alwaysSoft) Bit(look, id, at, d);
                else if (tall < Flat) Patch(look, fx.Serial[id], at, d, fx.Duration[id], time);
                else if (tall < 0.75f && d > 1.2f) Cluster(look, fx.Serial[id], at, d, tall, time);
                else look.soft.Add(Matrix4x4.TRS(at, Quaternion.identity, new Vector3(d, d * tall, d)));
            }
            foreach (var l in looks)
            {
                l.solid.Draw(); l.soft.Draw(); l.bits.Draw();
                foreach (var p in l.patches) p.Draw();
            }
        }

        // A lump tumbling as it flies, or a drop drawn out along its flight.
        void Bit(Look look, int id, Vector3 at, float d)
        {
            Vector3 v = fx.Velocity[id];
            float speed = v.magnitude;
            int seed = fx.Serial[id];
            if (look.liquid)
            {
                float stretch = 1f + Mathf.Min(2f, speed * 0.2f), thin = d / Mathf.Sqrt(stretch);
                look.solid.Add(Matrix4x4.TRS(at, speed > 0.1f ? Quaternion.LookRotation(v) : Quaternion.identity, new Vector3(thin, thin, d * stretch)));
                return;
            }
            // Turning stops when it lands.
            float turn = Noise(seed, 1) * 360f + (speed > 0.1f ? fx.Age[id] * 700f : 0f);
            look.bits.Add(Matrix4x4.TRS(at, Quaternion.Euler(turn, Noise(seed, 2) * 360f, turn * 0.6f), new Vector3(d, d * (0.5f + 0.4f * Noise(seed, 3)), d * (0.8f + 0.5f * Noise(seed, 4)))));
        }

        // A spill on the ground: overlapping ragged blots, each lying the way the ground does just there. One that
        // stays a while bubbles.
        void Patch(Look look, int seed, Vector3 at, float wide, float duration, float time)
        {
            if (wide < 0.02f) return;
            int count = Mathf.Clamp(Mathf.RoundToInt(wide * 2.6f), 1, MostPatches);
            float piece = count == 1 ? wide * 1.15f : Mathf.Max(wide * 0.5f, 0.6f);
            for (int i = 0; i < count; i++)
            {
                // Spread evenly from the middle out.
                float a = i * 2.39996f + Noise(seed, 1) * 6.28f, r = count == 1 ? 0f : Mathf.Sqrt((i + 0.35f) / count) * Mathf.Max(0f, wide * 0.5f - piece * 0.3f);
                Vector3 p = at + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                Vector3 normal = Ground(ref p, at.y);
                float w = piece * (0.8f + 0.4f * Noise(seed, 10 + i));
                look.patches[(seed + i) % look.patches.Length].Add(Matrix4x4.TRS(p + normal * (0.02f + 0.0015f * ((seed + i) % 20)),
                    Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Noise(seed, 30 + i) * 360f, 0f), new Vector3(w, 1f, w)));
            }
            if (duration < 1.2f) return;
            for (int i = 0; i < 4; i++)
            {
                float t = time * (0.7f + 0.5f * Noise(seed, 50 + i)) + Noise(seed, 60 + i), u = Mathf.Repeat(t, 1f);
                int turn = Mathf.FloorToInt(t);
                float a = Noise(seed + turn, 70 + i) * 6.28f, r = Mathf.Sqrt(Noise(seed + turn, 80 + i)) * wide * 0.4f;
                Vector3 p = at + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                Vector3 normal = Ground(ref p, at.y);
                // Swells up through the surface, then pops.
                float s = u < 0.85f ? Mathf.Sin(u / 0.85f * Mathf.PI * 0.5f) * (0.1f + 0.12f * Noise(seed, 90 + i)) : 0f;
                look.solid.Add(Matrix4x4.TRS(p + normal * (0.02f + s * 0.25f), Quaternion.identity, new Vector3(s, s * 0.8f, s)));
            }
        }

        Vector3 Ground(ref Vector3 p, float otherwise)
        {
            if (fx.Ground == null) { p.y = otherwise; return Vector3.up; }
            const float d = 0.35f;
            p.y = fx.Ground.Height(p);
            // Off an edge or up a wall: stay level with the rest.
            if (Mathf.Abs(p.y - otherwise) > 1.2f) { p.y = otherwise; return Vector3.up; }
            float x = fx.Ground.Height(p + Vector3.left * d) - fx.Ground.Height(p + Vector3.right * d), z = fx.Ground.Height(p + Vector3.back * d) - fx.Ground.Height(p + Vector3.forward * d);
            return new Vector3(Mathf.Clamp(x, -1f, 1f), 2f * d, Mathf.Clamp(z, -1f, 1f)).normalized;
        }

        void Cluster(Look look, int seed, Vector3 at, float wide, float tall, float time)
        {
            for (int i = 0; i < ClusterPuffs; i++)
            {
                float n = Noise(seed, i), a = i * 2.4f + time * (0.3f + 0.4f * n), r = i == 0 ? 0f : wide * (0.18f + 0.17f * n);
                float s = wide * (i == 0 ? 0.6f : 0.34f + 0.2f * Noise(seed, 20 + i));
                look.soft.Add(Matrix4x4.TRS(at + new Vector3(Mathf.Cos(a) * r, s * 0.25f + 0.1f * Mathf.Sin(time * 1.6f + i), Mathf.Sin(a) * r), Quaternion.identity, new Vector3(s, s * Mathf.Clamp(tall * 1.6f, 0.5f, 0.9f), s)));
            }
        }
    }
}
