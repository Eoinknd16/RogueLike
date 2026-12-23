using UnityEngine;

namespace Roguelike
{
    /// <summary>The lamps along the roads: which are near enough to see, how bright they are at this hour, and the fireflies round them.</summary>
    public sealed class NightLamps : MonoBehaviour
    {
        LampConfig cfg;
        SkyClock sky;
        InstancedBatch flies;
        Transform[] posts;
        Light[] lights;
        float lookAgain;

        public static NightLamps Build(LampConfig config, SkyClock clock, MaterialFactory mats, Transform parent)
        {
            if (config == null || !config.model.IsSet || config.spots.Count == 0) return null;
            var view = new GameObject("Road Lamps").AddComponent<NightLamps>();
            view.transform.SetParent(parent, false);
            (view.cfg, view.sky) = (config, clock);
            int n = config.spots.Count;
            (view.posts, view.lights) = (new Transform[n], new Light[n]);
            for (int i = 0; i < n; i++)
            {
                var spot = config.spots[i];
                var post = new GameObject("Lamp").transform;
                post.SetParent(view.transform, false);
                post.SetPositionAndRotation(spot.at, Quaternion.Euler(0f, spot.yaw, 0f));
                config.model.Spawn(post, "Model");
                mats.Convert(post.gameObject, scenery: true);
                var light = new GameObject("Light").AddComponent<Light>();
                light.transform.SetParent(post, false);
                light.transform.localPosition = config.jar;
                (light.type, light.color, light.range, light.shadows, light.enabled) = (LightType.Point, config.light, config.range, LightShadows.None, false);
                (view.posts[i], view.lights[i]) = (post, light);
            }
            view.flies = new InstancedBatch(MeshLibrary.Get(PrimitiveType.Sphere), mats.Glow(Color.Lerp(config.light, Color.white, 0.35f)), Mathf.Max(1, n * config.flies), castShadows: false);
            return view;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            float night = sky != null ? sky.Night01 : 1f, time = Time.time;
            bool look = (lookAgain -= Time.deltaTime) <= 0f;
            if (look) lookAgain = 0.4f;
            flies.Clear();
            for (int i = 0; i < posts.Length; i++)
            {
                float far = (posts[i].position - eye).sqrMagnitude;
                if (look && posts[i].gameObject.activeSelf != far < cfg.seenWithin * cfg.seenWithin) posts[i].gameObject.SetActive(!posts[i].gameObject.activeSelf);
                bool lit = night > 0.02f && far < cfg.litWithin * cfg.litWithin;
                if (lights[i].enabled != lit) lights[i].enabled = lit;
                if (!lit) continue;
                float waver = 1f - cfg.waver * Mathf.PerlinNoise(time * cfg.waverSpeed, i * 7.31f);
                // They come up as you come near, instead of all at once.
                float near = Mathf.Clamp01((cfg.litWithin - Mathf.Sqrt(far)) / 12f);
                lights[i].intensity = cfg.intensity * night * waver * near;
                Vector3 jar = posts[i].TransformPoint(cfg.jar);
                for (int f = 0; f < cfg.flies; f++)
                {
                    float a = time * (0.5f + 0.23f * f) + i * 1.9f + f * 2.4f, b = time * (0.37f + 0.17f * f) + f * 1.3f;
                    var off = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(b * 1.3f) * 0.8f, Mathf.Cos(a)) * (cfg.flyReach * (0.55f + 0.45f * Mathf.Sin(b * 0.7f + f)));
                    // Each blinks to its own time.
                    float size = cfg.flySize * near * Mathf.Clamp01(1.3f * Mathf.Sin(time * (1.1f + 0.3f * f) + f * 2f + i) + 0.7f);
                    if (size > 0.002f) flies.Add(Matrix4x4.TRS(jar + off, Quaternion.identity, Vector3.one * size));
                }
            }
            flies.Draw();
        }
    }
}
