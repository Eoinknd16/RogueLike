using UnityEngine;

namespace Roguelike
{
    /// <summary>A ring of stones, some logs and a fire. It flickers, and it's put out by switching it off.</summary>
    public sealed class Campfire : MonoBehaviour
    {
        RunController run;
        Light glow;
        float bright, flameIn;

        public static Campfire Build(RunController run, MaterialFactory mats, Transform parent, Vector3 at, Color colour, float range, float intensity)
        {
            var fire = new GameObject("Fire").AddComponent<Campfire>();
            fire.transform.SetParent(parent, false);
            fire.transform.position = at;
            (fire.run, fire.bright) = (run, intensity);
            var wood = new Color(0.32f, 0.17f, 0.12f);
            var stone = new Color(0.5f, 0.42f, 0.5f);
            for (int i = 0; i < 6; i++)
            {
                var log = mats.Primitive(PrimitiveType.Cylinder, wood, fire.transform, "Log", keepCollider: false).transform;
                var turn = Quaternion.Euler(0f, i * 60f + 12f, 0f);
                log.localPosition = turn * new Vector3(0f, 0.24f, 0.36f);
                log.localRotation = turn * Quaternion.Euler(-52f, 0f, 0f);
                log.localScale = new Vector3(0.17f, 0.44f, 0.17f);
            }
            for (int i = 0; i < 11; i++)
            {
                var rock = mats.Primitive(PrimitiveType.Sphere, stone, fire.transform, "Stone", keepCollider: false).transform;
                rock.localPosition = Quaternion.Euler(0f, i * 360f / 11f, 0f) * Vector3.forward * 0.95f + Vector3.up * 0.07f;
                rock.localScale = new Vector3(0.42f, 0.3f, 0.36f) * (0.85f + 0.3f * ((i * 7) % 5) / 5f);
            }
            fire.glow = new GameObject("Light").AddComponent<Light>();
            fire.glow.transform.SetParent(fire.transform, false);
            fire.glow.transform.localPosition = Vector3.up * 1.5f;
            (fire.glow.type, fire.glow.color, fire.glow.range, fire.glow.intensity) = (LightType.Point, colour, range, intensity);
            return fire;
        }

        void Update()
        {
            if (run == null || run.Player == null || GameMenu.Frozen || (run.Player.transform.position - transform.position).sqrMagnitude > 90f * 90f) return;
            glow.intensity = bright * (0.75f + 0.35f * Mathf.PerlinNoise(Time.time * 6f, transform.position.x));
            if ((flameIn -= Time.deltaTime) > 0f) return;
            flameIn = 0.045f;
            Vector2 off = Random.insideUnitCircle * 0.42f;
            Vector3 from = transform.position + new Vector3(off.x, 0.25f, off.y);
            var h = run.Config.horde;
            run.Fx.SpawnShard(from, new Vector3(-off.x * 0.9f, 1.7f + Random.value, -off.y * 0.9f), -1.5f, 0.55f + 0.35f * Random.value, 0.5f, run.SoftFx(Random.value < 0.6f ? h.explosionFire : h.explosionFlash));
            if (Random.value < 0.25f) run.Fx.SpawnShard(from + Vector3.up, new Vector3(Random.value - 0.5f, 2.6f, Random.value - 0.5f), -0.5f, 0.05f, 1.3f, run.FxColor(new Color(1f, 0.7f, 0.25f)));
        }
    }
}
