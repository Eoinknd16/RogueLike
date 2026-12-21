// Golden-hour sky: purple overhead fading to a warm horizon, with a soft sun glow. Values come from VisualConfig.
Shader "Roguelike/SkyGradient"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.45, 0.4, 0.75, 1)
        _HorizonColor ("Horizon", Color) = (1, 0.72, 0.6, 1)
        _BottomColor ("Below Horizon", Color) = (0.85, 0.6, 0.45, 1)
        _HorizonSharpness ("Horizon Sharpness", Range(0.1, 8)) = 1.6
        _SunDirection ("Sun Direction (towards sun)", Vector) = (0, 0.2, 1, 0)
        [HDR] _SunColor ("Sun Color", Color) = (2, 1.6, 1, 1)
        _SunSize ("Sun Disc Size", Range(0.0001, 0.1)) = 0.004
        _SunGlow ("Sun Glow Size", Range(1, 64)) = 8
        _SunGlowStrength ("Sun Glow Strength", Range(0, 2)) = 0.5
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TopColor;
                float4 _HorizonColor;
                float4 _BottomColor;
                float _HorizonSharpness;
                float4 _SunDirection;
                float4 _SunColor;
                float _SunSize;
                float _SunGlow;
                float _SunGlowStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = d.y;
                // Blend in a rough perceptual space: a linear blend of peach and blue goes muddy mauve.
                float3 horizon = sqrt(_HorizonColor.rgb);
                float3 sky = up >= 0
                    ? lerp(horizon, sqrt(_TopColor.rgb), pow(saturate(up), 1.0 / _HorizonSharpness))
                    : lerp(horizon, sqrt(_BottomColor.rgb), saturate(-up * 6.0));
                sky *= sky;

                float3 sunDir = normalize(_SunDirection.xyz);
                float c = saturate(dot(d, sunDir));
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.6, c);
                float glow = pow(c, _SunGlow * 8.0) * _SunGlowStrength + pow(c, _SunGlow) * _SunGlowStrength * 0.35;
                sky += _SunColor.rgb * (disc + glow);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
