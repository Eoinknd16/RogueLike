using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Roguelike
{
    /// <summary>
    /// Lays the chosen LookStyle over the map's own look, and flips between them live: F2, or Look in Settings.
    /// The map's look is noted first, so going back to it puts everything where it was. Looks only.
    /// </summary>
    public sealed class LookSwitcher : MonoBehaviour
    {
        static readonly int OnId = Shader.PropertyToID("_StyleOn"), ShadeId = Shader.PropertyToID("_StyleShade"), GlowId = Shader.PropertyToID("_StyleGlow"),
            BandId = Shader.PropertyToID("_StyleBand"), ColorId = Shader.PropertyToID("_StyleColor"), SurfaceId = Shader.PropertyToID("_StyleSurface"),
            RimId = Shader.PropertyToID("_StyleRim"), Rim2Id = Shader.PropertyToID("_StyleRim2"), SpecId = Shader.PropertyToID("_StyleSpec"), StoneId = Shader.PropertyToID("_StyleStone"),
            MonoId = Shader.PropertyToID("_StyleMono"), PrintId = Shader.PropertyToID("_StylePrint"), PrintInkId = Shader.PropertyToID("_StylePrintInk"), WorldId = Shader.PropertyToID("_StyleWorld"),
            StarsId = Shader.PropertyToID("_StyleStars"), PaintId = Shader.PropertyToID("_StylePaint");
        const float NameSeconds = 3.2f;

        /// <summary>The one in this game, for Settings.</summary>
        public static LookSwitcher Current { get; private set; }

        List<LookStyle> styles;
        VisualConfig look;
        MapConfig map;
        MaterialFactory mats;
        MenuConfig menu;
        GameInput input;
        Light sun;
        Volume finish;
        VolumeProfile profile;
        Before before;
        bool airWaiting, indoors;
        float nameUntil;
        GUIStyle title, line;
        SkyClock clock;
        LookMixer mixer;
        LookStyle held;
        bool flipped;       // F2 has one up in place of the sky's
        float mixIn, sunYaw, flashed;
        Quaternion sunWas = Quaternion.identity;

        // The map's own light and air.
        struct Before
        {
            public Color sun, ambientSky, ambientSides, ambientGround, fog;
            public float sunIntensity, fogDensity;
            public bool fogOn;
        }

        /// <summary>The style in use, or null for the map's own look.</summary>
        public LookStyle Style { get; private set; }
        public string StyleName => Sky ? "Day and night" : Style != null ? Style.displayName : "Original";
        /// <summary>The look's following the time of day and the weather.</summary>
        public bool Sky => clock != null && !flipped && held == null;
        /// <summary>Extra brightness for a moment: lightning.</summary>
        public float Flash { get; set; }

        /// <summary>From now on the look goes with this clock, or with nothing (null): then it's the player's own choice again.</summary>
        public void Follow(SkyClock sky)
        {
            bool same = sky == clock;
            clock = sky;
            if (same && clock == null) return;
            (flipped, held, Flash) = (false, null, 0f);
            Style = clock != null ? Mixed() : Chosen();
            Apply();
        }

        /// <summary>For a cutscene: this look and no other until it's let go of (null). The sky goes on behind it, and nothing's saved.</summary>
        public void Hold(LookStyle style)
        {
            if (held == style) return;
            held = style;
            Style = held != null ? held : clock != null && !flipped ? Mixed() : Chosen();
            Apply();
        }

        /// <summary>One of the project's looks by name, for a cutscene.</summary>
        public LookStyle Find(string displayName) => styles.Find(l => l.displayName == displayName);

        LookStyle Chosen()
        {
            string saved = GameSettings.Look;
            return saved == null ? styles.Count > 0 ? styles[0] : null : Find(saved);
        }

        // Whatever it is between, with the weather on top.
        LookStyle Mixed()
        {
            mixer ??= new LookMixer();
            var (from, to, t) = clock.Looks();
            var s = mixer.Mix(from, to, t);
            float night = clock.Night01, turned = clock.Turned;
            if (clock.Before != clock.Weather) LookMixer.Lay(s, clock.Before, 1f - turned, night);
            LookMixer.Lay(s, clock.Weather, turned, night);
            return s;
        }

        public static LookSwitcher Create(GameObject on, GameConfig config, MaterialFactory materials, GameInput gameInput)
        {
            var s = on.AddComponent<LookSwitcher>();
            s.styles = config.looks.FindAll(l => l != null);
            s.mats = materials;
            s.menu = config.menu;
            s.input = gameInput;
            Current = s;
            s.Style = s.Chosen();
            return s;
        }

        /// <summary>A world was just built and lit: notes how, and lays the style over it.</summary>
        public void Dress(VisualConfig visual, MapConfig onMap, Light worldSun)
        {
            look = visual;
            map = onMap;
            sun = worldSun;
            before = new Before
            {
                sun = sun != null ? sun.color : Color.white, sunIntensity = sun != null ? sun.intensity : 1f,
                ambientSky = RenderSettings.ambientSkyColor, ambientSides = RenderSettings.ambientEquatorColor, ambientGround = RenderSettings.ambientGroundColor,
                fog = RenderSettings.fogColor, fogDensity = RenderSettings.fogDensity, fogOn = RenderSettings.fog,
            };
            if (sun != null)
            {
                sunWas = sun.transform.rotation;
                Vector3 way = sun.transform.forward;
                sunYaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            }
            Apply();
        }

        /// <summary>The next or previous one, with the map's own look among them.</summary>
        public void Step(int by)
        {
            if (styles.Count == 0) return;
            // With a sky, that's the last of them: every look, the map's own, then day and night again.
            int at = Sky ? styles.Count + 1 : Style == null ? styles.Count : styles.IndexOf(Style), n = styles.Count + (clock != null ? 2 : 1);
            at = ((at + by) % n + n) % n;
            if (at <= styles.Count) { Show(at < styles.Count ? styles[at] : null); return; }
            flipped = false;
            Style = Mixed();
            Apply();
            nameUntil = Time.unscaledTime + NameSeconds;
        }

        public void Show(LookStyle style)
        {
            Style = style;
            // Over a sky it's only for a look: next time it's day and night again.
            if (clock != null) flipped = true;
            else GameSettings.Look = StyleName;
            Apply();
            nameUntil = Time.unscaledTime + NameSeconds;
        }

        void Update()
        {
            if (Style != null && indoors != Indoors) Lamps(Style);
            if (input != null && input.NextLookPressed) Step(Keyboard.current != null && Keyboard.current.shiftKey.isPressed ? -1 : 1);
            if (Sky && !GameMenu.Frozen && (mixIn -= Time.unscaledDeltaTime) <= 0f)
            {
                // Often while it's changing, now and then while only the sun moves.
                mixIn = clock.Twilight || clock.Turning ? 0.08f : 0.5f;
                Style = Mixed();
                Apply();
            }
            if (Style != null && (Style.flicker > 0f || Flash > 0f || flashed > 0f) && profile != null && profile.TryGet<ColorAdjustments>(out var light))
                light.postExposure.Override(Style.exposure + Flash + (Style.flicker > 0f ? Style.flicker * (Mathf.PerlinNoise(Mathf.Floor(Time.unscaledTime * 14f) * 0.37f, 3f) * 2f - 1f) : 0f));
            flashed = Flash;
            // The operating room has its own light and puts the world's back when you leave. Wait for that.
            if (airWaiting && GameMenu.Current != GameMenu.Screen.Surgery) Air();
        }

        void Apply()
        {
            if (look == null) return;
            var s = Style;
            Shader.SetGlobalFloat(OnId, s != null && look.useToon ? 1f : 0f);
            if (s != null)
            {
                Shader.SetGlobalVector(ShadeId, Linear(s.shade));
                Shader.SetGlobalVector(GlowId, Linear(s.edgeGlow, s.edgeGlowStrength));
                Shader.SetGlobalVector(BandId, new Vector4(s.shadeAt, s.shadeSoftness, s.brightFrom, s.brighter));
                Shader.SetGlobalVector(ColorId, new Vector4(s.vivid, s.lift, s.vividShade, s.fromAbove));
                Shader.SetGlobalVector(SurfaceId, new Vector4(s.rounded, s.painted, s.wear, s.ragged));
                Shader.SetGlobalVector(Rim2Id, new Vector4(s.rimPower, s.rimSoftness, s.rimOnStone, s.velvet));
                Shader.SetGlobalVector(MonoId, Linear(s.drainedTo, s.drained));
                Shader.SetGlobalVector(PrintId, new Vector4(s.dots, s.hatching, s.printSpacing, s.printReach));
                Shader.SetGlobalVector(PrintInkId, Linear(s.printInk, s.paper));
                Lamps(s);
                Shader.SetGlobalVector(PaintId, new Vector4(s.pastel, s.printOnBodies, s.paperOnBodies));
                Shader.SetGlobalFloat(StarsId, s.stars);
                var stone = Linear(s.stone);
                Shader.SetGlobalVector(StoneId, new Vector4(stone.x * s.stoneLift, stone.y * s.stoneLift, stone.z * s.stoneLift, s.trueColours));
                Shader.SetGlobalVector(SpecId, new Vector4(s.highlightSize, s.highlight, s.gloss, s.shadeWash));
            }
            else Shader.SetGlobalVector(MonoId, Vector4.zero);
            LookBuilder.SetOutlines(look, s);
            mats.TintWater(s);
            Finish();
            if (GameMenu.Current == GameMenu.Screen.Surgery) airWaiting = true; else Air();
        }

        static bool Indoors => GameMenu.Current == GameMenu.Screen.Surgery || MenuStage.AnyShown;

        // What a night look turns up outside would blind you at the table, so less of it comes indoors.
        void Lamps(LookStyle s)
        {
            indoors = Indoors;
            float share = indoors ? s.indoors : 1f, hue = s.worldHue * Mathf.Deg2Rad;
            Shader.SetGlobalVector(RimId, Linear(s.rim, s.rimStrength * share));
            Shader.SetGlobalVector(WorldId, new Vector4(Mathf.Cos(hue), Mathf.Sin(hue), Mathf.Lerp(1f, s.lamps, share), s.eyeGlow * share));
        }

        static Vector4 Linear(Color c, float w = 1f)
        {
            c = c.linear;
            return new Vector4(c.r, c.g, c.b, w);
        }

        // The sun, the sky and what hangs in the air.
        void Air()
        {
            airWaiting = false;
            var s = Style;
            if (sun != null) { sun.color = s != null ? s.sunColor : before.sun; sun.intensity = s != null ? s.sunIntensity : before.sunIntensity; }
            RenderSettings.ambientSkyColor = s != null ? s.ambientSky : before.ambientSky;
            RenderSettings.ambientEquatorColor = s != null ? s.ambientSides : before.ambientSides;
            RenderSettings.ambientGroundColor = s != null ? s.ambientGround : before.ambientGround;
            RenderSettings.fog = s != null ? s.airDensity > 0f : before.fogOn;
            RenderSettings.fogColor = s != null ? s.air : before.fog;
            RenderSettings.fogDensity = s != null ? s.airDensity : before.fogDensity;
            LookBuilder.SetSky(look, map, s, mats);
            if (sun == null) return;
            if (Sky)
            {
                var (round, high, light) = clock.Sun();
                sun.transform.rotation = Quaternion.Euler(high, sunYaw + round, 0f);
                sun.intensity *= light;
            }
            else sun.transform.rotation = sunWas;
            LookBuilder.PointSky(mats, -sun.transform.forward);
        }

        // Its own volume above the map's, so the map's is never changed.
        void Finish()
        {
            if (finish == null)
            {
                finish = new GameObject("Look Style").AddComponent<Volume>();
                finish.transform.SetParent(transform, false);
                finish.isGlobal = true;
                finish.priority = 200f;
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "Look Style (runtime)";
                finish.sharedProfile = profile;
            }
            var s = Style;
            finish.weight = s != null ? 1f : 0f;
            if (s == null) return;
            T On<T>() where T : VolumeComponent => profile.TryGet<T>(out var c) ? c : profile.Add<T>(true);
            On<Tonemapping>().mode.Override(s.tonemapping switch { TonemapStyle.ACES => TonemappingMode.ACES, TonemapStyle.Neutral => TonemappingMode.Neutral, _ => TonemappingMode.None });
            var color = On<ColorAdjustments>();
            color.postExposure.Override(s.exposure);
            color.contrast.Override(s.contrast);
            color.saturation.Override(s.saturation);
            color.colorFilter.Override(Color.white);
            color.hueShift.Override(0f);
            var bloom = On<Bloom>();
            bloom.intensity.Override(s.bloom);
            bloom.threshold.Override(s.bloomFrom);
            bloom.scatter.Override(s.bloomSpread);
            var vignette = On<Vignette>();
            vignette.intensity.Override(s.vignette);
            vignette.smoothness.Override(0.45f);
            var grain = On<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Thin2);
            grain.intensity.Override(s.grain);
            grain.response.Override(0.55f);
            On<ChromaticAberration>().intensity.Override(s.misprint);
            var split = On<SplitToning>();
            split.shadows.Override(s.toneShadows);
            split.highlights.Override(s.toneHighlights);
            split.balance.Override(0f);
            var white = On<WhiteBalance>();
            white.temperature.Override(s.warmth);
            white.tint.Override(s.pinkness);
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat(OnId, 0f);
            Shader.SetGlobalVector(MonoId, Vector4.zero);
            if (profile != null) Destroy(profile);
            mixer?.Dispose();
            if (Current == this) Current = null;
        }

        // Its name, for a moment after a change.
        void OnGUI()
        {
            float left = nameUntil - Time.unscaledTime;
            if (left <= 0f || Event.current.type != EventType.Repaint || GameMenu.Current == GameMenu.Screen.Settings) return;
            title ??= new GUIStyle(GUI.skin.label) { font = menu != null ? menu.titleFont : null, fontSize = 46, alignment = TextAnchor.LowerCenter };
            line ??= new GUIStyle(GUI.skin.label) { font = menu != null ? menu.bodyFont : null, fontSize = 22, alignment = TextAnchor.UpperCenter, wordWrap = true };
            float scale = Screen.height / 1080f, w = Screen.width / scale, a = Mathf.Clamp01(left / 0.5f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.depth = -10;
            void Text(Rect r, string text, GUIStyle style, Color c)
            {
                style.normal.textColor = new Color(0.05f, 0.02f, 0.08f, 0.8f * a);
                GUI.Label(new Rect(r.x + 2f, r.y + 3f, r.width, r.height), text, style);
                c.a = a;
                style.normal.textColor = c;
                GUI.Label(r, text, style);
            }
            GUI.color = new Color(0.07f, 0.04f, 0.1f, 0.62f * a);
            GUI.DrawTexture(new Rect(w * 0.5f - 620f, 800f, 1240f, 122f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            int of = styles.Count + (clock != null ? 2 : 1), at = Sky ? of : Style == null ? styles.Count + 1 : styles.IndexOf(Style) + 1;
            Text(new Rect(0f, 798f, w, 70f), StyleName, title, menu != null ? menu.gold : Color.yellow);
            Text(new Rect(w * 0.5f - 600f, 872f, 1200f, 60f), $"{(Sky ? clock.Words + "." : Style != null ? Style.summary : "The map's own look.")}   {at} of {of}, F2 for the next, Shift+F2 back", line, menu != null ? menu.cream : Color.white);
        }
    }
}
