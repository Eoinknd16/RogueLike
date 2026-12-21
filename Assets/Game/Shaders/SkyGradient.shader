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
        _CloudColor ("Cloud Lit Color", Color) = (1, 0.93, 0.9, 1)
        _CloudShade ("Cloud Shade Color", Color) = (0.85, 0.66, 0.78, 1)
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0
        _CloudScale ("Cloud Scale", Float) = 1.4
        _CloudSpeed ("Cloud Drift", Float) = 0.004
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
                float4 _CloudColor;
                float4 _CloudShade;
                float _CloudCoverage;
                float _CloudScale;
                float _CloudSpeed;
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

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }
            float Fbm(float2 p)
            {
                return ValueNoise(p) * 0.5 + ValueNoise(p * 2.03 + 5.2) * 0.28 + ValueNoise(p * 4.1 + 9.7) * 0.14 + ValueNoise(p * 8.3 + 3.1) * 0.08;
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

                // Puffy cartoon clouds on a dome above the basin: crisp edges, lit on the sun side, drifting slowly.
                if (_CloudCoverage > 0 && up > 0)
                {
                    float2 uv = d.xz / (up + 0.12) * _CloudScale + _Time.y * _CloudSpeed * float2(1.0, 0.35);
                    float n = Fbm(uv);
                    float edge = 1.0 - _CloudCoverage;
                    float cloud = smoothstep(edge, edge + 0.06, n) * saturate(up * 9.0) * (1.0 - smoothstep(0.55, 0.9, up));
                    float sunward = saturate(dot(normalize(float3(d.x, 0, d.z)), normalize(float3(sunDir.x, 0, sunDir.z))) * 0.5 + 0.5);
                    float body = saturate((n - edge) * 6.0);
                    float3 cc = lerp(_CloudShade.rgb, _CloudColor.rgb, saturate(sunward * 0.6 + (1.0 - body) * 0.6));
                    // Fade into the horizon haze so far clouds sit in the distance.
                    cc = lerp(sky, cc, saturate(up * 5.0));
                    sky = lerp(sky, cc, cloud);
                }
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
