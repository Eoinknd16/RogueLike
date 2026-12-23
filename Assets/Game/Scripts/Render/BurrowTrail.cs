using UnityEngine;

namespace Roguelike
{
    /// <summary>The lumps something leaves behind it as it goes along under the sand. They come up as it passes and sink again after.</summary>
    public sealed class BurrowTrail
    {
        const float Every = 0.85f, Stays = 1.6f, Sinks = 1.7f;

        readonly RunController run;
        readonly Transform[] lumps;
        readonly float[] age, size;
        int next;
        Vector3 last;

        public BurrowTrail(PrefabModel mound, int most, RunController controller, MaterialFactory mats, Transform parent)
        {
            run = controller;
            lumps = new Transform[most];
            age = new float[most];
            size = new float[most];
            for (int i = 0; i < most; i++)
            {
                lumps[i] = new GameObject("Trail").transform;
                lumps[i].SetParent(parent, false);
                mats.Convert(mound.Spawn(lumps[i], "Model"));
                lumps[i].gameObject.SetActive(false);
                age[i] = 99f;
            }
        }

        /// <summary>It's somewhere new, and didn't dig its way there.</summary>
        public void Start(Vector3 at) => last = at;

        /// <summary>It's dug as far as here.</summary>
        public void Dig(Vector3 at)
        {
            Vector3 gone = Flat(at - last);
            if (gone.magnitude > 12f) { last = at; return; }   // it was put somewhere
            for (; gone.magnitude > Every; gone = Flat(at - last))
            {
                last += gone.normalized * Every;
                Vector3 p = last + Random.insideUnitSphere * 0.25f;
                if (run.Horde.Ground != null)
                {
                    if (!run.Horde.Ground.Walkable(p)) continue;   // under a rock
                    p.y = run.Horde.Ground.Height(p);
                }
                lumps[next].gameObject.SetActive(true);
                lumps[next].SetPositionAndRotation(p + Vector3.down * 0.1f, Quaternion.Euler(Random.Range(-9f, 9f), Random.value * 360f, Random.Range(-9f, 9f)));
                lumps[next].localScale = Vector3.zero;
                age[next] = 0f;
                size[next] = Random.Range(1.35f, 1.9f);
                next = (next + 1) % lumps.Length;
            }
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < lumps.Length; i++)
            {
                if (age[i] > Stays + Sinks) continue;
                float t = age[i] += dt;
                float up = Mathf.Clamp01(t / 0.1f) * (1f + 0.25f * Mathf.Exp(-t * 8f)), left = 1f - Mathf.Clamp01((t - Stays) / Sinks);
                lumps[i].localScale = new Vector3(1f, up * left, 1f) * size[i];
                if (t > Stays + Sinks) lumps[i].gameObject.SetActive(false);
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
