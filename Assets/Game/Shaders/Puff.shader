// A soft puff of cloud, drawn on instanced spheres: solid in the middle, curdled and see-through at
// the edge, two tones from the sun, and fading out where it meets the ground or the camera.
Shader "Roguelike/Puff"
{
    Properties
    {
        [HDR] _BaseColor ("Colour", Color) = (0.6, 0.9, 0.3, 0.6)
        _ShadeColor ("Shaded side", Color) = (0.3, 0.55, 0.2, 1)
        _Curdle ("Curdled edge", Range(0, 1)) = 0.5
        _Soft ("Fade where it meets something, metres", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        Cull Back
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Puff"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShadeColor;
                half _Curdle;
                float _Soft;
            CBUFFER_END

            float4 _StyleMono;   // a look that drains colour: rgb what grey becomes, a how much

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 noiseAt : TEXCOORD2;   // xyz where in the noise, w fog
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                // Noise rides on the puff, so it doesn't swim and stays small far from the origin.
                float id = 0;
                #if defined(UNITY_INSTANCING_ENABLED)
                id = v.instanceID % 64;
                #endif
                o.noiseAt = float4(v.positionOS.xyz * 5.0 + id * 3.7 + float3(0, -_Time.y * 0.35 % 64.0, 0), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1) * 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float lumps = Noise(i.noiseAt.xyz) - 0.5;

                float facing = saturate(dot(n, view) + lumps * _Curdle);
                float alpha = smoothstep(0.1, 0.8, facing) * _BaseColor.a;

                float eye = LinearEyeDepth(i.positionWS, UNITY_MATRIX_V);
                float behind = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                alpha *= saturate((behind - eye) / max(0.01, _Soft)) * saturate((eye - 0.6) / 1.5);

                Light sun = GetMainLight();
                float lit = smoothstep(0.35, 0.65, dot(n, sun.direction) * 0.5 + 0.5 + lumps * 0.5);
                half3 color = lerp(_ShadeColor.rgb, _BaseColor.rgb, lit) * lerp(half3(1, 1, 1), sun.color, 0.4);
                // Dust and smoke lose their colour in a drained look. Fire, venom and spores are rich enough to keep it.
                half hi = max(_BaseColor.r, max(_BaseColor.g, _BaseColor.b)), lo = min(_BaseColor.r, min(_BaseColor.g, _BaseColor.b));
                half plain = 1.0 - smoothstep(0.6, 0.8, (hi - lo) / (hi + 0.001));
                color = lerp(color, dot(color, half3(0.299, 0.587, 0.114)) * _StyleMono.rgb, _StyleMono.a * plain);
                return half4(MixFog(color, i.noiseAt.w), alpha);
            }
            ENDHLSL
        }
    }
}
