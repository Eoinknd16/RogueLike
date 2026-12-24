using System;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Fireflies over the ground round somebody, each keeping to its own few metres, coming and going. They all go out at
    /// once, and don't come back.
    /// </summary>
    public sealed class Fireflies : MonoBehaviour
    {
        const float Cell = 4.2f;
        InstancedBatch batch;
        Transform round;
        Func<Vector3, Vector3> ground;
        BeforeConfig cfg;
        float lit = 0f, wants = 1f;

        public static Fireflies Build(BeforeConfig config, MaterialFactory mats, Transform parent, Transform who, Func<Vector3, Vector3> onGround)
        {
            var f = new GameObject("Fireflies").AddComponent<Fireflies>();
            f.transform.SetParent(parent, false);
            (f.cfg, f.round, f.ground) = (config, who, onGround);
            f.batch = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Glow(config.fireflyColor), Mathf.Max(1, config.fireflies), castShadows: false);
            return f;
        }

        /// <summary>Out, all of them, now.</summary>
        public void Out() => wants = 0f;

        // The same number every time for the same square.
        static float Chance(int x, int z, int n)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + n * 974634777);
                h = (h ^ h >> 13) * 1274126177u;
                return ((h ^ h >> 16) & 0xFFFFFF) / 16777215f;
            }
        }

        void LateUpdate()
        {
            lit = Mathf.MoveTowards(lit, wants, Time.deltaTime * (wants > lit ? 0.4f : 5f));
            if (lit <= 0f) { if (wants <= 0f) Destroy(gameObject); return; }
            batch.Clear();
            Vector3 who = round.position, eye = Camera.main != null ? Camera.main.transform.position : who + Vector3.up * 50f;
            float far = cfg.firefliesWithin, t = Time.time;
            int cx = Mathf.FloorToInt(who.x / Cell), cz = Mathf.FloorToInt(who.z / Cell), span = Mathf.CeilToInt(far / Cell);
            // Some squares have more than one, and some none, so there are drifts of them.
            float each = cfg.fireflies / Mathf.Max(1f, Mathf.PI * span * span);
            for (int z = cz - span; z <= cz + span; z++)
                for (int x = cx - span; x <= cx + span; x++)
                {
                    float crowd = each * 2f * Chance(x >> 1, z >> 1, 9);
                    for (int n = 0; n < crowd; n++)
                    {
                        if (n + Chance(x, z, 20 + n) > crowd) continue;
                        float a = Chance(x, z, n * 5 + 1) * 40f, b = Chance(x, z, n * 5 + 2), c = Chance(x, z, n * 5 + 3), pace = 0.35f + 0.4f * b;
                        var at = new Vector3((x + b) * Cell + 1.3f * Mathf.Sin(t * pace + a), 0f, (z + c) * Cell + 1.3f * Mathf.Cos(t * pace * 0.83f + a * 1.7f));
                        float dx = at.x - who.x, dz = at.z - who.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d > far) continue;
                        // On for a while, off for a while, each in its own time.
                        float blink = Mathf.Clamp01(1.6f * Mathf.Sin(t * (0.7f + 0.6f * c) + a * 3f) + 0.35f);
                        float size = cfg.fireflySize * blink * lit * Mathf.Clamp01((far - d) / 5f) * (0.75f + 0.5f * b);
                        if (size < 0.004f) continue;
                        at.y = ground(at).y + 0.5f + 1.5f * c + 0.35f * Mathf.Sin(t * 0.9f + a * 2f);
                        // Not in anybody's eye.
                        size *= Mathf.Clamp01(((at - eye).magnitude - 1.5f) / 2.5f);
                        if (size > 0.004f) batch.Add(Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * size));
                    }
                }
            batch.Draw();
        }
    }
}
