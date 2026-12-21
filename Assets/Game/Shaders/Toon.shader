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
        CBUFFER_END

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
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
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

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                // Cel bands: half-Lambert through a narrow step. Shadows snap to the same band.
                float halfLambert = dot(n, sun.direction) * 0.5 + 0.5;
                float lit = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, halfLambert);
                lit *= smoothstep(0.4, 0.6, sun.shadowAttenuation);
                float3 shade = lerp(_ShadowTint.rgb, 1.0, lit);

                float3 ambient = albedo * SampleSH(n) * _AmbientStrength;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    // Soft contact shading where things meet: feet on sand, enemies bunched up, under the gun.
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                    shade = lerp(_ShadowTint.rgb, shade, ao.directAmbientOcclusion);
                    ambient *= ao.indirectAmbientOcclusion;
                #endif
                float3 color = albedo * shade * sun.color + ambient;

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
