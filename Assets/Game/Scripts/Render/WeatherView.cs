using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Roguelike
{
    /// <summary>
    /// What the weather puts in the air: rain and its splashes, blown dust, lightning, and how all of it and the night
    /// sound. It goes along with the camera and stops at any door.
    /// </summary>
    public sealed class WeatherView : MonoBehaviour
    {
        const float RainWide = 26f, RainHigh = 17f, DustWide = 46f, DustHigh = 10f;
        const int Clouds = 34;

        SkyClock clock;
        SkyConfig cfg;
        RunController run;
        Func<bool> outside;
        Action<SoundSet, Vector3, float> play;
        Mesh box, ball;
        Material rainLook, dustLook, cloudLook;
        Vector3[] drops, motes, clouds;
        Matrix4x4[] rainAt, dustAt, cloudAt;
        Vector3 rainGone, dustGone;
        AudioSource now, before, night;
        LineRenderer bolt;
        float shown, flashIn = 4f, flash, boltLeft, splashIn;
        readonly List<(float at, Vector3 from)> rolls = new();
        int splash;

        /// <param name="isOutside">False in a room behind a door: no weather there.</param>
        public static WeatherView Build(SkyClock sky, RunController controller, MaterialFactory mats, Transform parent, Func<bool> isOutside, Action<SoundSet, Vector3, float> sound)
        {
            var view = new GameObject("Weather").AddComponent<WeatherView>();
            view.transform.SetParent(parent, false);
            (view.clock, view.cfg, view.run, view.outside, view.play) = (sky, sky.Config, controller, isOutside, sound);
            view.Fill(mats);
            return view;
        }

        static Mesh Shape(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Destroy(go);
            return mesh;
        }

        static Vector3[] Scatter(int many)
        {
            var at = new Vector3[many];
            for (int i = 0; i < many; i++) at[i] = new Vector3(Random.value, Random.value, Random.value);
            return at;
        }

        void Fill(MaterialFactory mats)
        {
            (box, ball) = (Shape(PrimitiveType.Cube), Shape(PrimitiveType.Sphere));
            // Its own copies: their colours follow the time of day.
            rainLook = new Material(mats.GetTransparent(cfg.rain)) { name = "Rain" };
            dustLook = new Material(mats.GetTransparent(cfg.dust)) { name = "Dust" };
            cloudLook = new Material(mats.Puff(cfg.dust)) { name = "Dust Cloud" };
            (drops, motes, clouds) = (Scatter(cfg.rainStreaks), Scatter(cfg.dustStreaks), Scatter(Clouds));
            (rainAt, dustAt, cloudAt) = (new Matrix4x4[Mathf.Max(1, drops.Length)], new Matrix4x4[Mathf.Max(1, motes.Length)], new Matrix4x4[Clouds]);
            splash = run.FxColor(new Color(0.8f, 0.92f, 1f));

            now = Source();
            before = Source();
            night = Source();
            night.clip = cfg.nightLoop;
            var line = new GameObject("Lightning");
            line.transform.SetParent(transform, false);
            bolt = line.AddComponent<LineRenderer>();
            bolt.sharedMaterial = mats.Glow(cfg.bolt);
            bolt.widthCurve = new AnimationCurve(new Keyframe(0f, 1.5f), new Keyframe(0.7f, 0.9f), new Keyframe(1f, 0.25f));
            bolt.numCornerVertices = 0;
            bolt.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bolt.enabled = false;
        }

        AudioSource Source()
        {
            var s = gameObject.AddComponent<AudioSource>();
            (s.loop, s.playOnAwake, s.spatialBlend, s.volume) = (true, false, 0f, 0f);
            return s;
        }

        void OnDestroy()
        {
            foreach (var m in new[] { rainLook, dustLook, cloudLook }) if (m != null) Destroy(m);
            if (LookSwitcher.Current != null) LookSwitcher.Current.Flash = 0f;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (clock == null || cam == null) return;
            float dt = Time.deltaTime;
            bool away = GameMenu.Current == GameMenu.Screen.Surgery || GameMenu.InMenuScene;
            shown = Mathf.MoveTowards(shown, outside() ? 1f : 0f, Time.unscaledDeltaTime * 1.5f);
            Sound(away);
            if (away) { Dark(); return; }
            Vector3 eye = cam.transform.position;
            // Leans round slowly, so it's never quite the same wind.
            float wind = clock.Share(w => w.wind);
            Vector3 blows = Quaternion.Euler(0f, 24f + 26f * Mathf.Sin(Time.time * 0.031f), 0f) * Vector3.right * wind;
            Rain(eye, blows, clock.Share(w => w.falling == Falling.Rain ? w.amount : 0f) * shown, dt);
            Dust(eye, blows, clock.Share(w => w.falling == Falling.Dust ? w.amount : 0f) * shown, dt);
            Lightning(cam, dt);
        }

        // Where one of them is now: somewhere in a box round the camera that it never leaves, only wraps.
        static Vector3 Wrapped(Vector3 seed, Vector3 gone, Vector3 middle, float wide, float high)
        {
            return new Vector3(
                middle.x - wide * 0.5f + Mathf.Repeat(seed.x * wide + gone.x - middle.x, wide),
                middle.y - high * 0.5f + Mathf.Repeat(seed.y * high + gone.y - middle.y, high),
                middle.z - wide * 0.5f + Mathf.Repeat(seed.z * wide + gone.z - middle.z, wide));
        }

        void Rain(Vector3 eye, Vector3 blows, float amount, float dt)
        {
            if (amount <= 0.01f) return;
            Vector3 speed = blows * 0.55f + Vector3.down * 23f;
            rainGone += speed * dt;
            var turn = Quaternion.FromToRotation(Vector3.up, speed.normalized);
            // Mostly where you're looking.
            Vector3 fwd = Camera.main.transform.forward, middle = eye + Vector3.up * 2f + new Vector3(fwd.x, 0f, fwd.z) * (RainWide * 0.36f);
            int many = Mathf.Min(drops.Length, Mathf.CeilToInt(drops.Length * amount)), n = 0;
            for (int i = 0; i < many; i++)
            {
                Vector3 p = Wrapped(drops[i], rainGone * (0.86f + 0.28f * drops[i].x), middle, RainWide, RainHigh);
                // One right by the lens is a pole, not a drop.
                if ((p - eye).sqrMagnitude < 14f) continue;
                rainAt[n++] = Matrix4x4.TRS(p, turn, new Vector3(cfg.rainThick, Mathf.Lerp(cfg.rainLength.x, cfg.rainLength.y, drops[i].z), cfg.rainThick));
            }
            float lit = Mathf.Lerp(1f, cfg.rainAtNight, clock.Night01);
            rainLook.color = new Color(cfg.rain.r * lit, cfg.rain.g * lit, cfg.rain.b * lit, cfg.rain.a * Mathf.Clamp01(amount * 1.6f));
            Draw(rainLook, box, rainAt, n, eye);

            // It lands.
            if (run.Horde.Ground == null) return;
            splashIn = Mathf.Min(splashIn + dt * cfg.rainSplashes * amount, 12f);
            for (; splashIn >= 1f; splashIn--)
            {
                Vector2 off = Random.insideUnitCircle * 11f;
                Vector3 at = run.Player.transform.position + new Vector3(fwd.x, 0f, fwd.z) * 6f + new Vector3(off.x, 0f, off.y);
                float floor = run.Horde.Ground.Height(at);
                if (Mathf.Abs(floor - run.Player.transform.position.y) > 4f) continue;
                at.y = floor + 0.04f;
                run.Fx.SpawnShard(at, new Vector3(Random.Range(-0.8f, 0.8f), 1.7f + Random.value, Random.Range(-0.8f, 0.8f)), 11f, 0.05f, 0.3f, splash);
            }
        }

        void Dust(Vector3 eye, Vector3 blows, float amount, float dt)
        {
            if (amount <= 0.01f) return;
            dustGone += blows * dt;
            Vector3 way = blows.sqrMagnitude > 0.01f ? blows.normalized : Vector3.right;
            var turn = Quaternion.LookRotation(way);
            Color tone = Color.Lerp(cfg.dust, cfg.nightDust, clock.Night01);
            int many = Mathf.Min(motes.Length, Mathf.CeilToInt(motes.Length * amount)), n = 0;
            for (int i = 0; i < many; i++)
            {
                Vector3 gone = dustGone * (0.8f + 0.5f * motes[i].y);
                gone.y = 0.7f * Mathf.Sin(Time.time * 1.3f + i);
                Vector3 p = Wrapped(motes[i], gone, eye, DustWide, DustHigh);
                if ((p - eye).sqrMagnitude < 4f) continue;
                dustAt[n++] = Matrix4x4.TRS(p, turn, new Vector3(0.03f, 0.03f, 1.1f + 1.6f * motes[i].z));
            }
            dustLook.color = new Color(tone.r, tone.g, tone.b, tone.a * amount);
            Draw(dustLook, box, dustAt, n, eye);

            n = 0;
            for (int i = 0; i < Clouds; i++)
            {
                Vector3 p = Wrapped(clouds[i], dustGone * (0.5f + 0.35f * clouds[i].z), eye + Vector3.down * 0.5f, DustWide * 1.7f, DustHigh * 0.8f);
                if (run.Horde.Ground != null) p.y = Mathf.Max(p.y, run.Horde.Ground.Height(p) + 0.6f);
                float far = (p - eye).magnitude;
                if (far < 7f) continue;
                float size = (5f + 5f * clouds[i].y) * Mathf.Clamp01((far - 7f) / 6f);
                cloudAt[n++] = Matrix4x4.TRS(p, turn, new Vector3(size * 0.75f, size * 0.5f, size * 1.5f));
            }
            cloudLook.SetColor("_BaseColor", new Color(tone.r, tone.g, tone.b, tone.a * 0.55f * amount));
            Draw(cloudLook, ball, cloudAt, n, eye);
        }

        static void Draw(Material look, Mesh mesh, Matrix4x4[] at, int many, Vector3 eye)
        {
            if (many <= 0) return;
            Graphics.RenderMeshInstanced(new RenderParams(look) { worldBounds = new Bounds(eye, Vector3.one * 200f), receiveShadows = false }, mesh, 0, at, many);
        }

        // ---------- lightning ----------

        void Dark()
        {
            flash = boltLeft = 0f;
            bolt.enabled = false;
            if (LookSwitcher.Current != null) LookSwitcher.Current.Flash = 0f;
        }

        void Lightning(Camera cam, float dt)
        {
            for (int i = rolls.Count - 1; i >= 0; i--)
            {
                if (Time.time < rolls[i].at) continue;
                play?.Invoke(cfg.thunder, rolls[i].from, Random.Range(0.8f, 1.1f));
                rolls.RemoveAt(i);
            }
            var every = clock.Weather != null && clock.Turned > 0.8f ? clock.Weather.lightning : Vector2.zero;
            if (every.y > 0f && shown > 0.5f && (flashIn -= dt) <= 0f)
            {
                flashIn = Random.Range(every.x, every.y);
                Strike(cam);
            }
            // Twice, as it does: once hard, then a flutter.
            boltLeft -= dt;
            bolt.enabled = boltLeft > 0f && Mathf.Repeat(boltLeft * 17f, 1f) > 0.25f;
            flash = Mathf.Max(0f, flash - dt * (2.2f + 3f * flash));
            if (LookSwitcher.Current != null) LookSwitcher.Current.Flash = flash * cfg.flash * (0.75f + 0.25f * Mathf.Sin(Time.time * 90f));
        }

        void Strike(Camera cam)
        {
            float turn = cam.transform.eulerAngles.y + Random.Range(-55f, 55f), far = Random.Range(70f, 120f);
            Vector3 foot = cam.transform.position + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far;
            foot.y = run.Horde.Ground != null ? run.Horde.Ground.Height(foot) : 0f;
            Vector3 top = foot + new Vector3(Random.Range(-22f, 22f), 95f, Random.Range(-22f, 22f)), side = Vector3.Cross(Vector3.up, (foot - cam.transform.position).normalized);
            const int joints = 13;
            bolt.positionCount = joints;
            for (int i = 0; i < joints; i++)
            {
                float t = i / (joints - 1f), loose = Mathf.Sin(t * Mathf.PI) * 9f + 1.5f;
                bolt.SetPosition(i, Vector3.Lerp(top, foot, t) + side * (Random.Range(-1f, 1f) * loose));
            }
            (flash, boltLeft) = (1f, 0.26f);
            rolls.Add((Time.time + Random.Range(cfg.thunderAfter.x, cfg.thunderAfter.y), cam.transform.position + (foot - cam.transform.position).normalized * 25f));
        }

        // ---------- sound ----------

        void Sound(bool away)
        {
            float all = GameSettings.AmbienceVolume * (away ? 0f : Mathf.Lerp(0.18f, 1f, shown)), step = Time.unscaledDeltaTime * 0.8f, wet = clock.Share(w => w.falling == Falling.Rain ? w.amount : 0f);
            Loop(now, clock.Weather?.loop, clock.Weather != null ? clock.Weather.loopVolume * clock.Turned * all : 0f, step);
            bool same = clock.Before == null || clock.Before == clock.Weather || clock.Before.loop == clock.Weather?.loop;
            Loop(before, same ? before.clip : clock.Before.loop, same ? 0f : clock.Before.loopVolume * (1f - clock.Turned) * all, step);
            Loop(night, cfg.nightLoop, cfg.nightVolume * clock.Night01 * (1f - 0.85f * wet) * all, step);
        }

        static void Loop(AudioSource s, AudioClip clip, float loud, float step)
        {
            if (s.clip != clip)
            {
                // Finish with the last one first.
                s.volume = s.clip == null ? 0f : Mathf.MoveTowards(s.volume, 0f, step * 2f);
                if (s.volume > 0.001f) return;
                s.Stop();
                s.clip = clip;
            }
            if (clip == null) return;
            s.volume = Mathf.MoveTowards(s.volume, loud, step);
            if (s.volume > 0.001f && !s.isPlaying) s.Play();
            else if (s.volume <= 0.001f && s.isPlaying) s.Pause();
        }
    }
}
