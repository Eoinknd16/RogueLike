using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Every material the game makes at runtime. Flat colours for placeholder shapes, see-through effect
    /// colours, and, when VisualConfig turns toon shading on, toon versions of imported model materials.
    /// Everything is cached, so identical things share one material and batch together.
    /// </summary>
    public sealed class MaterialFactory : IDisposable
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int ShadowTintId = Shader.PropertyToID("_ShadowTint");
        static readonly int ShadeThresholdId = Shader.PropertyToID("_ShadeThreshold");
        static readonly int ShadeSoftnessId = Shader.PropertyToID("_ShadeSoftness");
        static readonly int AmbientId = Shader.PropertyToID("_AmbientStrength");
        static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
        static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
        static readonly int NoiseColorId = Shader.PropertyToID("_NoiseColor");
        static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
        static readonly int NoiseStrengthId = Shader.PropertyToID("_NoiseStrength");
        static readonly int NearFadeId = Shader.PropertyToID("_NearFade");
        static readonly int SpecSizeId = Shader.PropertyToID("_SpecSize");
        static readonly int SpecStrengthId = Shader.PropertyToID("_SpecStrength");
        static readonly int LitGradientId = Shader.PropertyToID("_LitGradient");
        static readonly int WeatherId = Shader.PropertyToID("_Weather");
        static readonly int WeatherScaleId = Shader.PropertyToID("_WeatherScale");
        static readonly int StrataId = Shader.PropertyToID("_Strata");
        static readonly int StrataSpacingId = Shader.PropertyToID("_StrataSpacing");
        static readonly int DustColorId = Shader.PropertyToID("_DustColor");
        static readonly int DustStrengthId = Shader.PropertyToID("_DustStrength");
        static readonly int GrimeId = Shader.PropertyToID("_Grime");
        static readonly int CracksId = Shader.PropertyToID("_Cracks");
        static readonly int RipplesId = Shader.PropertyToID("_Ripples");
        static readonly int RippleSpacingId = Shader.PropertyToID("_RippleSpacing");
        static readonly int CrackColorId = Shader.PropertyToID("_CrackColor");

        readonly Shader litShader;
        readonly float smoothness;
        readonly VisualConfig look;
        readonly Dictionary<Color, Material> cache = new();
        readonly Dictionary<Color, Material> transparentCache = new();
        readonly Dictionary<Color, Material> puffCache = new(), glowCache = new();
        readonly Dictionary<(Color, float, float), Material> shinyCache = new();
        readonly Dictionary<Material, Material> toonCache = new(), waterCache = new();
        readonly Dictionary<Material, Material> sceneryCache = new();
        readonly Dictionary<Material, Material> solidSceneryCache = new();
        readonly List<Material> extra = new();
        Material groundMat, skyMat;

        /// <param name="visual">Turns on toon shading when set and enabled. Null keeps URP Lit.</param>
        public MaterialFactory(float surfaceSmoothness, VisualConfig visual = null)
        {
            litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) Debug.LogError("URP Lit shader not found. Is URP the active render pipeline?");
            smoothness = surfaceSmoothness;
            look = visual;
            if (look != null && look.useToon && look.toonShader == null)
                Debug.LogError("VisualConfig has toon shading on but no toon shader assigned. Using URP Lit.");
        }

        public bool Toon => look != null && look.useToon && look.toonShader != null;

        /// <summary>A colour that gives off its own light, like the glowing parts of models.</summary>
        public Material Glow(Color color)
        {
            if (glowCache.TryGetValue(color, out var mat)) return mat;
            mat = new Material(Get(color)) { enableInstancing = true };
            mat.EnableKeyword("_EMISSION");
            mat.SetColor(EmissionId, color * (look != null ? look.glowIntensity : 1.5f));
            extra.Add(mat);
            return glowCache[color] = Vital(mat);   // shots and warnings have to be seen in every look
        }

        readonly Dictionary<Color, Material> furniture = new();

        /// <summary>The same as Get, for things that stand about: without the edge light that picks out people and creatures.</summary>
        public Material Furniture(Color color)
        {
            if (furniture.TryGetValue(color, out var mat)) return mat;
            mat = Get(color);
            if (mat.HasProperty(RimStrengthId))
            {
                mat = new Material(mat) { name = mat.name + " (furniture)" };
                mat.SetFloat(RimStrengthId, look != null ? look.sceneryRimStrength : 0f);
                extra.Add(mat);
            }
            return furniture[color] = mat;
        }

        /// <summary>The same as Get, with a wet or polished highlight. Its own material, so the plain colour stays plain.</summary>
        public Material Shiny(Color color, float strength, float size)
        {
            if (shinyCache.TryGetValue((color, strength, size), out var mat)) return mat;
            mat = new Material(Get(color)) { enableInstancing = true };
            if (mat.HasProperty(SpecStrengthId)) { mat.SetFloat(SpecStrengthId, strength); mat.SetFloat(SpecSizeId, size); }
            extra.Add(mat);
            return shinyCache[(color, strength, size)] = mat;
        }

        /// <summary>A converted material in another colour.</summary>
        public Material Painted(Material toon, Color color)
        {
            if (toon == null) return null;
            if (paintCache.TryGetValue((toon, color), out var mat)) return mat;
            mat = new Material(toon) { name = toon.name };   // still known by its name
            mat.SetColor(BaseColorId, color);
            extra.Add(mat);
            return paintCache[(toon, color)] = mat;
        }
        readonly Dictionary<(Material, Color), Material> paintCache = new();

        /// <summary>An opaque flat colour, toon-shaded when toon shading is on.</summary>
        public Material Get(Color color)
        {
            if (cache.TryGetValue(color, out var mat)) return mat;
            if (Toon)
            {
                mat = NewToon($"Toon {ColorUtility.ToHtmlStringRGB(color)}", color);
            }
            else
            {
                mat = new Material(litShader) { name = $"Flat {ColorUtility.ToHtmlStringRGB(color)}", enableInstancing = true };
                mat.SetColor(BaseColorId, color);
                mat.SetFloat(SmoothnessId, smoothness);
            }
            cache[color] = mat;
            return mat;
        }

        /// <summary>A soft puff of this colour, for instanced spheres. Alpha is how solid it is.</summary>
        /// <param name="shaded">The side away from the sun. Null: the colour, darkened towards purple.</param>
        public Material Puff(Color color, Color? shaded = null)
        {
            if (look == null || look.puffShader == null) return GetTransparent(color);
            if (puffCache.TryGetValue(color, out var mat)) return mat;
            mat = new Material(look.puffShader) { name = $"Puff {ColorUtility.ToHtmlStringRGBA(color)}", enableInstancing = true };
            mat.SetColor(BaseColorId, color);
            Color shade = shaded ?? Color.Lerp(color, new Color(0.3f, 0.2f, 0.42f), 0.45f);
            mat.SetColor("_ShadeColor", new Color(shade.r, shade.g, shade.b, 1f));
            extra.Add(mat);
            return puffCache[color] = mat;
        }

        /// <summary>A see-through flat colour (URP Lit, alpha blended). Alpha comes from the colour.</summary>
        public Material GetTransparent(Color color)
        {
            if (transparentCache.TryGetValue(color, out var mat)) return mat;
            mat = new Material(litShader) { name = $"Fx {ColorUtility.ToHtmlStringRGBA(color)}", enableInstancing = true };
            mat.SetColor(BaseColorId, color);
            mat.SetFloat(SmoothnessId, smoothness);
            mat.SetFloat("_Surface", 1f);  // Transparent
            mat.SetFloat("_Blend", 0f);    // Alpha
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            transparentCache[color] = mat;
            return mat;
        }

        /// <summary>
        /// The toon version of an imported material, keeping its colour and texture. Materials named like
        /// "...Glow" get emission. Returns the original when toon shading is off or it's see-through.
        /// </summary>
        /// <param name="nearFade">Scenery only: dither away near the camera. Off for ground and cliffs, which the camera sits on or sweeps against.</param>
        public Material Convert(Material source, bool scenery = false, bool nearFade = true)
        {
            if (!Toon || source == null || source.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent) return source;
            if (source.shader == look.toonShader) return source;
            var cache = !scenery ? toonCache : nearFade ? sceneryCache : solidSceneryCache;
            if (cache.TryGetValue(source, out var mat)) return mat;

            Color color = source.HasProperty(BaseColorId) ? source.GetColor(BaseColorId)
                        : source.HasProperty(ColorId) ? source.GetColor(ColorId) : Color.white;
            foreach (var swap in scenery ? look.sceneryColorSwaps : look.modelColorSwaps)
                if (swap.materialName == source.name) { color = swap.color; break; }
            mat = NewToon(source.name + (scenery ? " (Scenery Toon)" : " (Toon)"), color);
            if (scenery) { mat.SetFloat(NearFadeId, nearFade ? look.sceneryNearFade : 0f); mat.SetFloat(RimStrengthId, look.sceneryRimStrength); }
            else { mat.SetFloat(SpecStrengthId, look.matteNames.Contains(source.name) ? 0f : look.highlightStrength); mat.SetFloat(NearFadeId, look.modelNearFade); }
            mat.SetFloat(LitGradientId, scenery ? look.sceneryLitGradient : look.modelLitGradient);
            bool textured = source.HasProperty(BaseMapId) && source.GetTexture(BaseMapId) != null;
            if (scenery && !nearFade && !textured)
            {
                // Solid untextured scenery (stone, ruins, cliffs) gets procedural wear. Plants are the near-fading
                // scenery and stay clean, and textured ground (the sand) already has its own detail.
                mat.SetFloat(WeatherId, look.weathering);
                mat.SetFloat(WeatherScaleId, look.weatheringScale);
                mat.SetFloat(StrataId, look.strata);
                mat.SetFloat(StrataSpacingId, look.strataSpacing);
                mat.SetColor(DustColorId, look.settledDustColor);
                mat.SetFloat(DustStrengthId, look.settledDust);
                mat.SetFloat(GrimeId, look.grime);
                mat.SetFloat(CracksId, look.cracks);
                mat.SetColor(CrackColorId, look.crackColor);
            }
            else if (scenery && textured)
            {
                mat.SetFloat(WeatherId, look.groundWeathering);
                mat.SetFloat(WeatherScaleId, look.weatheringScale * 0.25f);
                mat.SetFloat(RipplesId, look.sandRipples);
                mat.SetFloat(RippleSpacingId, look.sandRippleSpacing);
            }
            if (source.HasProperty(BaseMapId) && source.GetTexture(BaseMapId) != null)
            {
                mat.SetTexture(BaseMapId, source.GetTexture(BaseMapId));
                mat.SetTextureScale(BaseMapId, source.GetTextureScale(BaseMapId));
                mat.SetTextureOffset(BaseMapId, source.GetTextureOffset(BaseMapId));
            }
            if (!scenery) mat.SetFloat(VitalId, HasKey(source.name, look.eyeNameKeys) ? 1f : HasKey(source.name, look.vitalNameKeys) || IsGlow(source.name) ? Flesh : 0f);
            if (IsGlow(source.name))
                mat.SetColor(EmissionId, color * (look.glowIntensity * (HasKey(source.name, look.softGlowKeys) ? look.softGlow : 1f)));
            else if (source.IsKeywordEnabled("_EMISSION") && source.HasProperty(EmissionId))
                mat.SetColor(EmissionId, source.GetColor(EmissionId));
            cache[source] = mat;
            return mat;
        }

        /// <summary>
        /// Swaps every renderer under <paramref name="root"/> to toon materials. Does nothing when toon is off.
        /// Scenery also gets VisualConfig's colour swaps.
        /// </summary>
        public void Convert(GameObject root, bool scenery = false, bool nearFade = true)
        {
            if (!Toon || root == null) return;
            if (!scenery) SmoothMeshes.Swap(root);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Convert(mats[i], scenery, nearFade);
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Sand with world-space colour variation. Falls back to a flat colour without toon shading.</summary>
        public Material Ground()
        {
            if (!Toon) return Get(look != null ? look.groundColor : Color.gray);
            if (groundMat != null) return groundMat;
            var mat = groundMat = NewToon("Ground (Toon)", look.groundColor);
            mat.SetColor(NoiseColorId, look.groundNoiseColor);
            mat.SetFloat(NoiseScaleId, look.groundNoiseScale);
            mat.SetFloat(NoiseStrengthId, look.groundNoiseStrength);
            mat.SetFloat(RimStrengthId, look.sceneryRimStrength);
            extra.Add(mat);
            return mat;
        }

        static readonly int ShallowId = Shader.PropertyToID("_ShallowColor"), WebsId = Shader.PropertyToID("_Webs");
        readonly List<(Material mat, Color own)> lakes = new();

        /// <summary>Lakes in a style's colours, or their own.</summary>
        public void TintWater(LookStyle style)
        {
            foreach (var (mat, own) in lakes)
            {
                if (mat == null) continue;
                mat.SetColor(BaseColorId, style != null ? style.waterDeep : own);
                mat.SetColor(ShallowId, style != null ? style.waterShallow : Color.Lerp(own, Color.white, 0.4f));
                mat.SetFloat(WebsId, style != null ? style.waterWebs : 0.3f);
            }
        }

        /// <summary>The surface of a lake: the water shader, or without one a plain colour that stays put when the camera is close.</summary>
        public Material Water(Material source)
        {
            if (Toon && look.waterShader != null)
            {
                if (waterCache.TryGetValue(source, out var lake)) return lake;
                lake = new Material(look.waterShader) { name = source.name + " (Water)" };
                extra.Add(lake);
                lakes.Add((lake, source.HasProperty(BaseColorId) ? source.GetColor(BaseColorId) : new Color(0.07f, 0.7f, 0.74f)));
                TintWater(LookSwitcher.Current != null ? LookSwitcher.Current.Style : null);
                return waterCache[source] = lake;
            }
            var clean = Convert(source, scenery: true);
            if (clean == source || !clean.HasProperty(NearFadeId)) return clean;
            if (waterCache.TryGetValue(source, out var mat)) return mat;
            mat = new Material(clean) { name = source.name + " (Water)" };
            mat.SetFloat(NearFadeId, 0f);
            extra.Add(mat);
            return waterCache[source] = mat;
        }

        /// <summary>The gradient sky material, or null without a sky shader. Made once and reused across restarts.</summary>
        public Material Sky()
        {
            if (look == null || look.skyShader == null) return null;
            if (skyMat != null) return skyMat;
            skyMat = new Material(look.skyShader) { name = "Sky" };
            extra.Add(skyMat);
            return skyMat;
        }

        static readonly int VitalId = Shader.PropertyToID("_Vital");

        // What the shader reads as wet flesh. Eyes are 1, and shine in the dark as well.
        const float Flesh = 0.5f;

        /// <summary>Marks a material of its own as blood or a tongue: it keeps its colour when a look drains the rest.</summary>
        public static Material Vital(Material mat)
        {
            if (mat != null && mat.HasProperty(VitalId)) mat.SetFloat(VitalId, Flesh);
            return mat;
        }

        static bool HasKey(string materialName, List<string> keys)
        {
            foreach (var key in keys)
                if (!string.IsNullOrEmpty(key) && materialName.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        bool IsGlow(string materialName)
        {
            foreach (var key in look.glowNameKeys)
                if (!string.IsNullOrEmpty(key) && materialName.Contains(key)) return true;
            return false;
        }

        Material NewToon(string name, Color color)
        {
            var mat = new Material(look.toonShader) { name = name, enableInstancing = true };
            mat.SetColor(BaseColorId, color);
            mat.SetColor(ShadowTintId, look.shadowTint);
            mat.SetFloat(ShadeThresholdId, look.shadeThreshold);
            mat.SetFloat(ShadeSoftnessId, look.shadeSoftness);
            mat.SetFloat(AmbientId, look.ambientStrength);
            mat.SetColor(RimColorId, look.rimColor);
            mat.SetFloat(RimPowerId, look.rimPower);
            mat.SetFloat(RimStrengthId, look.rimStrength);
            mat.SetFloat(NoiseStrengthId, 0f);
            mat.SetFloat(SpecSizeId, look.highlightSize);
            mat.SetFloat(SpecStrengthId, 0f);
            mat.SetColor(EmissionId, Color.black);
            return mat;
        }

        /// <summary>Creates a primitive with a flat colour. Pass keepCollider=false for visual-only parts.</summary>
        public GameObject Primitive(PrimitiveType type, Color color, Transform parent, string name, bool keepCollider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.GetComponent<Renderer>().sharedMaterial = Get(color);
            // Immediate, so the collider is gone before any CharacterController moves this frame.
            if (!keepCollider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public void Dispose()
        {
            foreach (var mat in cache.Values) UnityEngine.Object.Destroy(mat);
            cache.Clear();
            foreach (var mat in transparentCache.Values) UnityEngine.Object.Destroy(mat);
            transparentCache.Clear();
            foreach (var mat in toonCache.Values) UnityEngine.Object.Destroy(mat);
            toonCache.Clear();
            foreach (var mat in sceneryCache.Values) UnityEngine.Object.Destroy(mat);
            sceneryCache.Clear();
            foreach (var mat in solidSceneryCache.Values) UnityEngine.Object.Destroy(mat);
            solidSceneryCache.Clear();
            foreach (var mat in extra) UnityEngine.Object.Destroy(mat);
            extra.Clear();
        }
    }
}
