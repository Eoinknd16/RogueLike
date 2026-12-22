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
        CBUFFER_END

        // Global low-lying haze, set by LookBuilder: x = base height, y = falloff per metre, z = density, w = max opacity.
        float4 _HeightFog;
        float4 _HeightFogColor;

        // Screen-door fade for scenery close to the camera, so walls and rocks never hide the player.
        // Clipped in every pass that writes depth, so the depth prepass matches.
        void NearFadeClip(float3 positionWS, float4 positionCS)
        {
            if (_NearFade <= 0) return;
            float dist = distance(GetCameraPositionWS(), positionWS);
            float keep = saturate((dist - _NearFade * 0.6) / (_NearFade * 0.4));
            const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            uint2 p = (uint2)positionCS.xy % 4;
            clip(keep - (bayer[p.y * 4 + p.x] + 0.5) / 16.0);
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
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            // Cheap smooth value noise for the ground's colour variation.
            // Wrapped, because sin() runs out of precision a kilometre from the origin and the noise turns into checkers.
            float Hash(float2 p) { p -= 1024.0 * trunc(p / 1024.0); return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            // Value noise projected on the three world planes and blended by the normal, so it wraps cliffs without stretching.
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
                float big = TriNoise(p * s, w) * 0.65 + TriNoise(p * s * 2.7 + 11.0, w) * 0.35;
                float grain = TriNoise(p * s * 14.0, w);
                albedo *= 1.0 + (big - 0.5) * _Weather + (grain - 0.5) * _Weather * 0.35;

                float steep = 1.0 - saturate(abs(n.y) * 1.6);
                // Two warped wave trains make uneven layers of different thickness, and a patch mask lets some
                // stretches of rock show bands while others stay plain.
                float k = 6.2831853 / max(_StrataSpacing, 0.05);
                float y = p.y + big * _StrataSpacing * 1.2;
                float band = sin(y * k) + 0.7 * sin(y * k * 0.37 + big * 3.0);
                float bandPatch = smoothstep(0.3, 0.6, TriNoise(p * s * 0.35 + 51.0, w));
                albedo *= 1.0 + (smoothstep(-0.3, 0.3, band) - 0.5) * _Strata * steep * bandPatch * 0.45;

                float top = smoothstep(0.55, 0.9, n.y);
                float dustMask = smoothstep(0.38, 0.62, big + (grain - 0.5) * 0.5);
                albedo = lerp(albedo, _DustColor.rgb, top * dustMask * _DustStrength);

                albedo *= 1.0 - saturate(-n.y) * _Grime;

                // Cartoon cracks: thin lines where a noise field crosses its midpoint, only in some patches.
                if (_Cracks > 0)
                {
                    float3 q = p * s * 4.0;
                    float field = TriNoise(q, w) + (TriNoise(q * 2.3 + 7.0, w) - 0.5) * 0.35;
                    float width = fwidth(field) * 1.2 + 0.006;
                    float crack = 1.0 - smoothstep(0.0, width, abs(field - 0.5));
                    float patch = smoothstep(0.52, 0.68, TriNoise(p * s * 0.7 + 23.0, w));
                    albedo = lerp(albedo, albedo * _CrackColor.rgb * 1.4, crack * patch * _Cracks);
                }
                return albedo;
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

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                // Cel bands: half-Lambert through a narrow step. Shadows snap to the same band.
                float halfLambert = dot(n, sun.direction) * 0.5 + 0.5;
                float lit = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, halfLambert);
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
                float3 color = albedo * shade * sun.color + ambient;

                // Lamps: the same hard step as the sun, so a pool of light has a drawn edge.
                #if defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint lampCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lampCount)
                        Light lamp = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                        float lampLambert = dot(n, lamp.direction) * 0.5 + 0.5;
                        float lampLit = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, lampLambert);
                        float reach = saturate(lamp.distanceAttenuation) * smoothstep(0.4, 0.6, lamp.shadowAttenuation);
                        color += albedo * lamp.color * lampLit * reach;
                        if (_SpecStrength > 0)
                        {
                            float lampNh = saturate(dot(n, normalize(lamp.direction + v)));
                            color += lamp.color * smoothstep(1.0 - _SpecSize - 0.01, 1.0 - _SpecSize + 0.01, lampNh) * _SpecStrength * lampLit * reach;
                        }
                    LIGHT_LOOP_END
                }
                #endif

                // Hard cartoon highlight: a crisp blob, only on the lit side.
                if (_SpecStrength > 0)
                {
                    float nh = saturate(dot(n, normalize(sun.direction + v)));
                    float spec = smoothstep(1.0 - _SpecSize - 0.01, 1.0 - _SpecSize + 0.01, nh);
                    color += sun.color * spec * _SpecStrength * lit;
                }

                // Hard rim band round the silhouette, brighter on the lit side.
                float rimRaw = pow(saturate(1.0 - dot(n, v)), _RimPower);
                float rim = smoothstep(0.45, 0.55, rimRaw) * _RimStrength;
                color += _RimColor.rgb * rim * (0.35 + 0.65 * lit);

                color += _EmissionColor.rgb;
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
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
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
