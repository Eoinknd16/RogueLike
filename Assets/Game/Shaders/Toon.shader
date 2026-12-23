// Stylised toon shading for everything opaque in the game (characters, gun, enemies, scenery, ground).
// Soft two-tone ramp from the sun with a tinted shadow side, ambient from the sky, a rim light,
// optional emission (glowing sacs, fuses) and an optional world-space noise tint for the sand.
// Supports GPU instancing (the horde) and the SRP Batcher. Values are set from VisualConfig at runtime.
Shader "Roguelike/Toon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)

        _ShadowTint ("Shadow Tint", Color) = (0.55, 0.45, 0.6, 1)
        _ShadeThreshold ("Shade Threshold", Range(0, 1)) = 0.45
        _ShadeSoftness ("Shade Softness", Range(0.001, 0.5)) = 0.12
        _AmbientStrength ("Ambient Strength", Range(0, 2)) = 0.6

        _RimColor ("Rim Color", Color) = (1, 0.85, 0.7, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.35

        _NoiseColor ("Noise Color", Color) = (0.8, 0.55, 0.35, 1)
        _NoiseScale ("Noise Scale (1/m)", Float) = 0.08
        _NoiseStrength ("Noise Strength", Range(0, 1)) = 0

        _SpecSize ("Highlight Size", Range(0, 0.5)) = 0.06
        _SpecStrength ("Highlight Strength", Range(0, 2)) = 0
        _NearFade ("Near Camera Fade (m, 0 = off)", Float) = 0

        _LitGradient ("Lit Gradient (faces shade by angle)", Range(0, 1)) = 0
        _Weather ("Weathering (stone mottling + grain)", Range(0, 1)) = 0
        _WeatherScale ("Weathering Scale (1/m)", Float) = 0.15
        _Strata ("Strata Bands (steep faces)", Range(0, 1)) = 0
        _StrataSpacing ("Strata Spacing (m)", Float) = 1.6
        _DustColor ("Dust Color (settles on tops)", Color) = (0.95, 0.75, 0.62, 1)
        _DustStrength ("Dust Strength", Range(0, 1)) = 0
        _Grime ("Grime (darkens undersides)", Range(0, 1)) = 0
        _Cracks ("Cracks (thin dark lines)", Range(0, 1)) = 0
        _CrackColor ("Crack Color", Color) = (0.35, 0.2, 0.22, 1)
        _Ripples ("Sand Ripples", Range(0, 1)) = 0
        [HideInInspector] _Vital ("Blood, eyes, tongues: keeps its colour when a look drains the rest", Range(0, 1)) = 0
        _RippleSpacing ("Ripple Spacing (m)", Float) = 0.7
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _EmissionColor;
            float4 _ShadowTint;
            float _ShadeThreshold;
            float _ShadeSoftness;
            float _AmbientStrength;
            float4 _RimColor;
            float _RimPower;
            float _RimStrength;
            float4 _NoiseColor;
            float _NoiseScale;
            float _NoiseStrength;
            float _NearFade;
            float _SpecSize;
            float _SpecStrength;
            float _LitGradient;
            float _Weather;
            float _WeatherScale;
            float _Strata;
            float _StrataSpacing;
            float4 _DustColor;
            float _DustStrength;
            float _Grime;
            float _Cracks;
            float4 _CrackColor;
            float _Ripples;
            float _RippleSpacing;
            float _Vital;
        CBUFFER_END

        // Global low-lying haze, set by LookBuilder: x = base height, y = falloff per metre, z = density, w = max opacity.
        float4 _HeightFog;
        float4 _HeightFogColor;

        // The look style (LookStyle, set by LookSwitcher). _StyleOn 0: the plain look, and none of this is used.
        float _StyleOn;
        float4 _StyleShade;     // rgb: colour of the shaded side
        float4 _StyleGlow;      // rgb: colour along the edge of the light, a: how strong
        float4 _StyleBand;      // x: where light turns to shade, y: how softly, z: how far on the brightest tone starts, w: how much brighter
        float4 _StyleColor;     // x: vividness, y: brightness, z: vividness in shade, w: lighter from above
        float4 _StyleSurface;   // x: rounded normals, y: painted variation, z: wear and tear kept, w: how ragged the edge of the light is on stone
        float4 _StyleRim;       // rgb: rim colour, a: strength
        float4 _StyleRim2;      // x: narrowness, y: softness, z: share of it scenery gets, w: velvet glow round the edges of models
        float4 _StyleStone;     // rgb: what stone and sand are multiplied by, a: how much of the shade's colour models keep out of
        float4 _StyleSpec;      // x: highlight size, y: highlight strength, z: soft gloss, w: wash of the shade's colour on stone

        float4 _StyleMono;      // rgb: what grey becomes, a: how much colour is drained
        float4 _StylePrint;     // x: comic dots, y: hatching, z: their spacing in pixels at 1080p, w: how far they reach into the light
        float4 _StylePrintInk;  // rgb: what the print multiplies by, a: how far everything is lifted to paper white first
        float4 _StylePaint;     // x: how far scenery's colours are softened to pastel, y: how much of the print lands on characters, z: how much of the paper white does
        float4 _StyleWorld;     // xy: cosine and sine of the turn in stone, sand and plants' hue, z: strength of lamps and glowing things, w: glow of eyes

        // Low-poly models carry a rounded normal beside their flat one (SmoothMeshes), marked by w = 2.
        float3 Rounded(float3 flatNormal, float4 tangentOS)
        {
            if (_StyleOn < 0.5 || tangentOS.w < 1.5) return flatNormal;
            return normalize(lerp(flatNormal, tangentOS.xyz, _StyleSurface.x));
        }

        // Screen-door fade for scenery close to the camera, so walls and rocks never hide the player.
        // Clipped in every pass that writes depth, so the depth prepass matches.
        void NearFadeClip(float3 positionWS, float4 positionCS)
        {
            if (_NearFade <= 0) return;
            float dist = distance(GetCameraPositionWS(), positionWS);
            float keep = saturate((dist - _NearFade * 0.6) / (_NearFade * 0.4));
            // Interleaved gradient noise: finer and more even than a grid, and the anti-aliasing smooths it.
            clip(keep - frac(52.9829189 * frac(dot(floor(positionCS.xy), float2(0.06711056, 0.00583715)))) - 0.001);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(Rounded(input.normalOS, input.tangentOS));
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            // Gradient noise, 0 to 1: round blobs at any size. (Plain value noise shows its grid, and looked like pixels.)
            float2 Hash(float2 p)
            {
                p -= 1024.0 * trunc(p / 1024.0);   // precision runs out a kilometre from the origin
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy) * 2.0 - 1.0;
            }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float n = lerp(lerp(dot(Hash(i), f), dot(Hash(i + float2(1, 0)), f - float2(1, 0)), u.x),
                               lerp(dot(Hash(i + float2(0, 1)), f - float2(0, 1)), dot(Hash(i + float2(1, 1)), f - float2(1, 1)), u.x), u.y);
                return saturate(n * 0.95 + 0.5);
            }

            // Noise projected on the three world planes and blended by the normal, so it wraps cliffs without stretching.
            float TriNoise(float3 p, float3 w)
            {
                return ValueNoise(p.yz) * w.x + ValueNoise(p.xz + 31.7) * w.y + ValueNoise(p.xy + 63.1) * w.z;
            }

            // Ancient stone: big mottled patches, fine grain, sediment bands on steep faces, sand settled on
            // the tops and grime under overhangs. All in world space, so huge faces never read as one flat fill.
            float3 Weathered(float3 albedo, float3 p, float3 n)
            {
                float3 w = abs(n); w /= (w.x + w.y + w.z);
                float s = _WeatherScale;
                float wear = _StyleOn > 0.5 ? _StyleSurface.z : 1.0;
                float big = TriNoise(p * s, w) * 0.65 + TriNoise(p * s * 2.7 + 11.0, w) * 0.35;
                float grain = TriNoise(p * s * 14.0, w);
                albedo *= 1.0 + ((big - 0.5) * _Weather + (grain - 0.5) * _Weather * 0.35) * wear;

                float steep = 1.0 - saturate(abs(n.y) * 1.6);
                // Two warped wave trains make uneven layers of different thickness, and a patch mask lets some
                // stretches of rock show bands while others stay plain.
                float k = 6.2831853 / max(_StrataSpacing, 0.05);
                float y = p.y + big * _StrataSpacing * 1.2;
                float band = sin(y * k) + 0.7 * sin(y * k * 0.37 + big * 3.0);
                float bandPatch = smoothstep(0.3, 0.6, TriNoise(p * s * 0.35 + 51.0, w));
                albedo *= 1.0 + (smoothstep(-0.3, 0.3, band) - 0.5) * _Strata * steep * bandPatch * 0.45 * lerp(1.0, wear, 0.5);

                float top = smoothstep(0.55, 0.9, n.y);
                float dustMask = smoothstep(0.38, 0.62, big + (grain - 0.5) * 0.5);
                albedo = lerp(albedo, _DustColor.rgb, top * dustMask * _DustStrength * wear);

                albedo *= 1.0 - saturate(-n.y) * _Grime;

                // Cartoon cracks: thin lines where a noise field crosses its midpoint, only in some patches.
                if (_Cracks * wear > 0.05)
                {
                    float3 q = p * s * 4.0;
                    float field = TriNoise(q, w) + (TriNoise(q * 2.3 + 7.0, w) - 0.5) * 0.35;
                    float width = fwidth(field) * 1.2 + 0.006;
                    float crack = 1.0 - smoothstep(0.0, width, abs(field - 0.5));
                    float patch = smoothstep(0.52, 0.68, TriNoise(p * s * 0.7 + 23.0, w));
                    albedo = lerp(albedo, albedo * _CrackColor.rgb * 1.4, crack * patch * _Cracks * wear);
                }
                return albedo;
            }

            // More colour where there's little. What's rich already stays as it is, so nothing goes neon.
            float3 Vivid(float3 c, float amount)
            {
                float grey = dot(c, float3(0.299, 0.587, 0.114));
                float hi = max(c.r, max(c.g, c.b)), lo = min(c.r, min(c.g, c.b));
                return max(0.0, lerp(grey.xxx, c, 1.0 + amount * saturate(1.0 - 1.05 * (hi - lo) / (hi + 1e-4))));
            }

            // Turns a colour round the wheel, keeping how light it is.
            float3 Turned(float3 c, float2 turn)
            {
                float3 k = 0.57735.xxx;
                return max(0.0, c * turn.x + cross(k, c) * turn.y + k * dot(k, c) * (1.0 - turn.x));
            }

            // Towards white without getting darker, so magenta turns candy pink.
            float3 Pastel(float3 c, float amount) { return lerp(c, max(c.r, max(c.g, c.b)).xxx, amount); }

            // Shade drawn with a pen: comic dots that swell in the dark, or strokes that cross in the darkest places.
            float Printed(float dark, float2 pixel)
            {
                float2 p = pixel * (1080.0 / _ScreenParams.y);
                float cell = max(2.0, _StylePrint.z), soft = 1.1 / cell * (1080.0 / _ScreenParams.y);
                float ink = 0;
                if (_StylePrint.x > 0)
                {
                    float2 q = float2(p.x + p.y, p.y - p.x) * (0.70711 / cell);
                    float r = length(frac(q) - 0.5), size = sqrt(saturate(dark)) * 0.72;
                    ink = smoothstep(size + soft, size - soft, r) * step(0.02, dark) * _StylePrint.x;
                }
                if (_StylePrint.y > 0)
                {
                    // Three passes of the pen, each a bit wavy, each only where it's darker still.
                    // The hand presses harder in some patches than others, so big shadows aren't one even screen of lines.
                    float wave = ValueNoise(p * 0.013) * 5.0 + ValueNoise(p * 0.05 + 40.0) * 0.8, lines = 0;
                    float press = 0.25 + 0.95 * smoothstep(0.2, 0.8, ValueNoise(p * 0.006 + 70.0));
                    const float2 way[3] = { float2(0.8, 0.6), float2(0.75, -0.66), float2(0.1, 0.995) };
                    for (int k = 0; k < 3; k++)
                    {
                        float need = 0.12 + k * 0.29, thick = saturate((dark - need) * 1.7) * 0.62 * press;
                        float d = abs(frac(dot(p, way[k]) / cell + wave * (k + 1) * 0.21) - 0.5) * 2.0;
                        lines = max(lines, smoothstep(thick + soft * 1.6, thick - soft * 1.6, d) * step(need, dark));
                    }
                    ink = max(ink, lines * _StylePrint.y);
                }
                return ink;
            }

            // Everything the sun and sky do in a look style.
            float3 Styled(float3 albedo, float3 p, float3 n, float3 v, Light sun, float2 screenUV, out float lit)
            {
                bool stone = _Weather > 0, model = _RimStrength > 0;
                albedo = Vivid(albedo, _StyleColor.x) * _StyleColor.y;
                if (stone) albedo *= _StyleStone.rgb;
                // Characters and creatures take less of the shade's colour, so a teal hood stays teal in the dark.
                float3 shadeColor = model ? lerp(_StyleShade.rgb, dot(_StyleShade.rgb, float3(0.35, 0.45, 0.2)).xxx, _StyleStone.a) : _StyleShade.rgb;
                float ragged = 0;
                if (stone && _StyleSurface.y + _StyleSurface.w > 0)
                {
                    // Brushed on: broad drifts of warmer and cooler colour, and strokes across them.
                    float3 w = abs(n); w /= (w.x + w.y + w.z);
                    float drift = TriNoise(p * 0.11 + 3.0, w), stroke = TriNoise(p * float3(0.7, 2.1, 0.7) + 17.0, w);
                    albedo *= lerp(1.0, lerp(float3(0.86, 0.94, 1.12), float3(1.14, 1.04, 0.88), smoothstep(0.25, 0.75, drift)), _StyleSurface.y);
                    albedo *= 1.0 + (stroke - 0.5) * 0.5 * _StyleSurface.y;
                    ragged = (stroke - 0.5) * _StyleSurface.w * 0.5;
                }

                float halfLambert = dot(n, sun.direction) * 0.5 + 0.5 + ragged;
                float soft = max(_StyleBand.y, fwidth(halfLambert) * 0.75);   // never narrower than a pixel, so the edge isn't jagged
                float facing = smoothstep(_StyleBand.x - soft, _StyleBand.x + soft, halfLambert);
                float open = smoothstep(0.3, 0.7, sun.shadowAttenuation);
                lit = facing * open;
                float bright = smoothstep(_StyleBand.x + _StyleBand.z - soft, _StyleBand.x + _StyleBand.z + soft, halfLambert) * open;
                // Light bleeds into the shade in a band of rich colour, the way it does through skin and in paintings.
                float edge = saturate(4.0 * facing * (1.0 - facing) * open + 4.0 * open * (1.0 - open) * facing);

                float power = dot(sun.color, float3(0.299, 0.587, 0.114));
                float3 shaded = Vivid(albedo, _StyleColor.z) * shadeColor * power;
                // Shade on stone is washed with its own colour as well, so orange sand goes violet in the dark and not brown.
                if (stone) shaded = lerp(shaded, shadeColor * (dot(albedo, float3(0.35, 0.45, 0.2)) * 1.15 * power), _StyleSpec.w);
                float3 color = lerp(shaded, albedo * sun.color * (1.0 + bright * _StyleBand.w), lit);
                color += Vivid(albedo, 0.6) * _StyleGlow.rgb * (_StyleGlow.a * edge * power);
                color *= lerp(1.0, 0.8 + 0.4 * saturate(n.y * 0.5 + 0.5), _StyleColor.w);

                float3 sky = SampleSH(n);
                if (model) sky = lerp(sky, dot(sky, float3(0.35, 0.45, 0.2)).xxx, _StyleStone.a);
                float3 ambient = albedo * sky * _AmbientStrength;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
                    color *= lerp(shadeColor, 1.0, ao.directAmbientOcclusion);
                    ambient *= ao.indirectAmbientOcclusion;
                #endif
                color += ambient;

                float grazing = saturate(1.0 - dot(n, v)), share = model ? 1.0 : _StyleRim2.z;
                if (model) color += Vivid(albedo, 0.5) * (grazing * grazing * _StyleRim2.w * (0.4 + 0.6 * lit) * power);
                float rim = smoothstep(0.5 - _StyleRim2.y, 0.5 + _StyleRim2.y, pow(grazing, _StyleRim2.x)) * _StyleRim.a * share;
                rim *= 1.0 - 0.9 * saturate(1.0 - abs(_Vital * 2.0 - 1.0));   // a pool of blood lies flat, so it would be all rim
                color += _StyleRim.rgb * (rim * (0.3 + 0.7 * lit) * saturate(n.y * 0.6 + 0.6));

                if (_SpecStrength > 0)
                {
                    float nh = saturate(dot(n, normalize(sun.direction + v))), size = saturate(_SpecSize * _StyleSpec.x);
                    float aa = max(0.012, fwidth(nh));
                    color += sun.color * (smoothstep(1.0 - size - aa, 1.0 - size + aa, nh) * _SpecStrength * _StyleSpec.y * lit);
                    color += sun.color * (pow(nh, 10.0) * _SpecStrength * _StyleSpec.z * lit);
                }
                return color;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                NearFadeClip(i.positionWS, i.positionCS);
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));

                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                if (_NoiseStrength > 0)
                {
                    float2 p = i.positionWS.xz * _NoiseScale;
                    float noise = ValueNoise(p) * 0.6 + ValueNoise(p * 3.1 + 17.0) * 0.3 + ValueNoise(p * 9.7 + 41.0) * 0.1;
                    albedo = lerp(albedo, _NoiseColor.rgb, saturate(noise) * _NoiseStrength);
                }
                if (_Weather > 0 || _DustStrength > 0 || _Strata > 0 || _Grime > 0 || _Cracks > 0) albedo = Weathered(albedo, i.positionWS, n);
                // Wind ripples on open sand: thin brighter crests with darker troughs, wavering along their length.
                // They fade out where they'd get finer than a few pixels, so distant dunes don't shimmer.
                if (_Ripples > 0)
                {
                    float2 xz = i.positionWS.xz;
                    float2 wind = float2(0.8, 0.6);
                    float waver = ValueNoise(xz * 0.35) * 2.2 + ValueNoise(xz * 1.3 + 9.0) * 0.5;
                    float phase = (dot(xz, wind) + waver) / max(_RippleSpacing, 0.05);
                    float fade = saturate(1.5 - fwidth(phase) * 4.0);
                    float wave = frac(phase);
                    float crest = smoothstep(0.75, 0.9, wave) * (1.0 - smoothstep(0.93, 1.0, wave));
                    float trough = smoothstep(0.0, 0.35, wave) * (1.0 - smoothstep(0.35, 0.75, wave));
                    float flatMask = smoothstep(0.75, 0.95, n.y) * smoothstep(0.35, 0.6, ValueNoise(xz * 0.08 + 3.0));
                    albedo *= 1.0 + (crest * 0.35 - trough * 0.1) * _Ripples * fade * flatMask;
                }

                bool styled = _StyleOn > 0.5;
                if (styled)
                {
                    // Models are the ones with a rim. The world's colours can be turned; theirs are left alone.
                    if (_RimStrength <= 0) albedo = Pastel(Turned(albedo, _StyleWorld.xy), _StylePaint.x);
                    albedo = lerp(albedo, 1.0, _StylePrintInk.a * (1.0 - saturate(_Vital * 2.0)) * (_RimStrength > 0 ? _StylePaint.z : 1.0));
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float lit;
                float3 color;
                if (_StyleOn > 0.5) color = Styled(albedo, i.positionWS, n, v, sun, GetNormalizedScreenSpaceUV(i.positionCS), lit);
                else {
                // Cel bands: half-Lambert through a narrow step. Shadows snap to the same band.
                float halfLambert = dot(n, sun.direction) * 0.5 + 0.5;
                lit = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, halfLambert);
                lit *= smoothstep(0.4, 0.6, sun.shadowAttenuation);
                float3 shade = lerp(_ShadowTint.rgb, 1.0, lit);
                // Faces shade gently by angle inside each band, so a cliff's facets read as form, not one flat fill.
                float ndl = saturate(dot(n, sun.direction));
                float litSide = lerp(1.0 - _LitGradient, 1.0, ndl);
                float darkSide = lerp(1.0 - _LitGradient * 0.5, 1.0, saturate(halfLambert * 2.0));
                shade *= lerp(darkSide, litSide, lit);

                float3 ambient = albedo * SampleSH(n) * _AmbientStrength;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    // Soft contact shading where things meet: feet on sand, enemies bunched up, under the gun.
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                    shade = lerp(_ShadowTint.rgb, shade, ao.directAmbientOcclusion);
                    ambient *= ao.indirectAmbientOcclusion;
                #endif
                color = albedo * shade * sun.color + ambient;
                }

                // Lamps: the same hard step as the sun, so a pool of light has a drawn edge.
                #if defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    float lampPower = styled ? _StyleWorld.z : 1.0;
                    uint lampCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lampCount)
                        Light lamp = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                        float lampLambert = dot(n, lamp.direction) * 0.5 + 0.5;
                        float lampLit = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, lampLambert);
                        float reach = lampPower * saturate(lamp.distanceAttenuation) * smoothstep(0.4, 0.6, lamp.shadowAttenuation);
                        color += albedo * lamp.color * lampLit * reach;
                        if (_SpecStrength > 0)
                        {
                            float lampNh = saturate(dot(n, normalize(lamp.direction + v)));
                            color += lamp.color * smoothstep(1.0 - _SpecSize - 0.01, 1.0 - _SpecSize + 0.01, lampNh) * _SpecStrength * lampLit * reach / max(1.0, lampPower);
                        }
                    LIGHT_LOOP_END
                }
                #endif

                // Hard cartoon highlight: a crisp blob, only on the lit side.
                if (_SpecStrength > 0 && _StyleOn < 0.5)
                {
                    float nh = saturate(dot(n, normalize(sun.direction + v)));
                    float spec = smoothstep(1.0 - _SpecSize - 0.01, 1.0 - _SpecSize + 0.01, nh);
                    color += sun.color * spec * _SpecStrength * lit;
                }

                // Hard rim band round the silhouette, brighter on the lit side.
                if (_StyleOn < 0.5)
                {
                float rimRaw = pow(saturate(1.0 - dot(n, v)), _RimPower);
                float rim = smoothstep(0.45, 0.55, rimRaw) * _RimStrength;
                color += _RimColor.rgb * rim * (0.35 + 0.65 * lit);
                }

                color += _EmissionColor.rgb * (styled ? _StyleWorld.z : 1.0);
                if (styled)
                {
                    // Half is blood and tongues, whole is eyes. Both keep their colour, only eyes shine in the dark.
                    float keeps = saturate(_Vital * 2.0), eye = saturate(_Vital * 2.0 - 1.0);
                    color += albedo * (_StyleWorld.w * lerp(0.1 * keeps, 1.0, eye));
                    // Drained of colour, all but what's vital.
                    float grey = dot(color, float3(0.299, 0.587, 0.114));
                    color = lerp(color, grey * _StyleMono.rgb, _StyleMono.a * (1.0 - keeps));
                    if (_StylePrint.x + _StylePrint.y > 0)
                    {
                        // How lit it is for what it is, so white snow and black iron both get their shade drawn.
                        float light01 = dot(color, float3(0.299, 0.587, 0.114)) / max(0.02, dot(albedo, float3(0.299, 0.587, 0.114)));
                        float dark = saturate((_StylePrint.w - light01) / max(0.01, _StylePrint.w));
                        dark *= (1.0 - 0.6 * keeps) * (_RimStrength > 0 ? _StylePaint.y : 1.0);
                        color *= lerp(1.0, _StylePrintInk.rgb, Printed(dark, i.positionCS.xy));
                    }
                }
                // Fog per pixel: the ground is one huge slab, and per-vertex fog smeared its far corners over the whole floor.
                color = MixFog(color, ComputeFogFactor(TransformWorldToHClip(i.positionWS).z));
                // Low-lying haze: thick on the canyon floor, thinning with height, so depth reads in layers.
                if (_HeightFog.z > 0)
                {
                    float dist = distance(GetCameraPositionWS(), i.positionWS);
                    float h = _HeightFog.z * dist * exp(-max(i.positionWS.y - _HeightFog.x, 0.0) * _HeightFog.y);
                    color = lerp(color, _HeightFogColor.rgb, (1.0 - exp(-h)) * _HeightFog.w);
                }
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings DepthVert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half DepthFrag(Varyings i) : SV_Target
            {
                NearFadeClip(i.positionWS, i.positionCS);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings NormalsVert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(Rounded(input.normalOS, input.tangentOS));
                return o;
            }

            half4 NormalsFrag(Varyings i) : SV_Target
            {
                NearFadeClip(i.positionWS, i.positionCS);
                return half4(NormalizeNormalPerPixel(i.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
