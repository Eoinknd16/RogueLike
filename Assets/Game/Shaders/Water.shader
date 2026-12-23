// Cartoon water: clear in the shallows and rich in the deep, with slow webs of light, a wobbling line of foam
// round the shore and anything standing in it, and glints of sun. Drawn after everything solid, so it can see
// how deep it is. The surface is flat; everything here is colour.
Shader "Roguelike/Water"
{
    Properties
    {
        _BaseColor ("Colour in the deep", Color) = (0.07, 0.7, 0.74, 1)
        _ShallowColor ("Colour in the shallows", Color) = (0.35, 0.92, 0.85, 1)
        _FoamColor ("Foam", Color) = (1, 1, 1, 1)
        _Clear ("Depth you can see through, metres", Float) = 0.9
        _FoamWidth ("Foam width, metres of depth", Float) = 0.16
        _Webs ("Webs of light", Range(0, 1)) = 0.35
        _Glints ("Glints of sun", Range(0, 3)) = 1
        _Sky ("Sky on it at a low angle", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _ShallowColor, _FoamColor;
                float _Clear, _FoamWidth, _Webs, _Glints, _Sky;
            CBUFFER_END
            float4 _HeightFog, _HeightFogColor;
            float _StyleOn;
            float4 _StyleShade, _StyleColor, _StyleMono;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            float2 Hash(float2 p)
            {
                p -= 1024.0 * trunc(p / 1024.0);
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            // How near a point is to the line between two drifting cells: 0 on the line.
            float Web(float2 p, float time)
            {
                float2 cell = floor(p), f = p - cell;
                float first = 9.0, second = 9.0;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y), h = Hash(cell + g);
                    float2 d = g + 0.5 + 0.42 * sin(time + 6.2831 * h) - f;
                    float r = dot(d, d);
                    if (r < first) { second = first; first = r; } else second = min(second, r);
                }
                return sqrt(second) - sqrt(first);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 v = GetWorldSpaceViewDir(i.positionWS);
                float away = length(v);
                v /= max(away, 1e-4);
                float flatness = smoothstep(0.6, 0.95, i.normalWS.y);   // falls and edges only get the colour
                float time = _Time.y;
                float2 p = i.positionWS.xz;

                // Depth of the water straight down, from how far the view goes on under the surface.
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float behind = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams), here = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float depth = max(0.0, behind - here) * max(0.12, v.y);

                float2 bend = 0.16 * float2(sin(p.y * 1.3 + time * 0.8), cos(p.x * 1.1 + time * 0.7));
                float webs = 1.0 - smoothstep(0.02, 0.11, Web(p * 0.42 + bend, time * 0.55));
                webs += 0.5 * (1.0 - smoothstep(0.02, 0.13, Web(p * 0.95 - bend + 7.0, time * 0.8)));
                webs *= flatness * exp(-away * 0.022);

                float shallow = exp(-depth / max(0.05, _Clear) * 1.6);
                float3 color = lerp(_BaseColor.rgb, _ShallowColor.rgb, shallow);
                color = lerp(color, _ShallowColor.rgb * 1.25, webs * _Webs);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float open = smoothstep(0.3, 0.7, sun.shadowAttenuation);
                float3 shade = _StyleOn > 0.5 ? _StyleShade.rgb : float3(0.72, 0.68, 0.82);
                float3 light = lerp(shade, 1.0, open) * lerp(dot(sun.color, float3(0.299, 0.587, 0.114)).xxx, sun.color, 0.4 * open);
                color *= light;
                color += _BaseColor.rgb * SampleSH(float3(0, 1, 0)) * 0.35;

                // Low angles pick up the sky.
                float grazing = pow(1.0 - saturate(v.y), 4.0) * flatness;
                color = lerp(color, unity_FogColor.rgb * 0.5 + SampleSH(float3(0, 1, 0)) * 0.55, grazing * _Sky);

                // Glints: ripples that happen to face halfway to the sun, popping on and off.
                float2 cell = floor(p * 3.0 + bend * 2.0);
                float2 h = Hash(cell);
                float3 ripple = normalize(float3((h.x - 0.5) * 0.7, 1.0, (h.y - 0.5) * 0.7));
                float nh = saturate(dot(ripple, normalize(sun.direction + v)));
                float2 inCell = frac(p * 3.0 + bend * 2.0) - 0.5;
                float star = saturate(1.0 - (abs(inCell.x) + abs(inCell.y)) * 3.2);
                float glint = smoothstep(0.965, 0.995, nh) * step(0.55, frac(h.x * 7.0 + time * 0.35)) * star * flatness * open;
                color += sun.color * (glint * _Glints * 2.0 * exp(-away * 0.02));

                // Foam where it meets something: a solid line, and a thinner one lapping outside it.
                float wobble = 0.75 + 0.5 * Web(p * 1.9 + time * 0.12, time * 0.9);
                float shore = depth / max(0.01, _FoamWidth * wobble);
                float lap = frac(time * 0.22) * 3.2 + 1.0;
                float foam = 1.0 - smoothstep(0.75, 1.0, shore);
                foam = max(foam, (1.0 - smoothstep(0.1, 0.32, abs(shore - lap))) * (1.0 - smoothstep(1.6, 4.0, lap)));
                foam *= flatness;
                color = lerp(color, _FoamColor.rgb * light * 1.05, foam);

                float alpha = lerp(0.96, 0.42, shallow * flatness);
                alpha = saturate(max(alpha, max(foam, webs * 0.4)));

                if (_StyleOn > 0.5) color = lerp(color, dot(color, float3(0.299, 0.587, 0.114)) * _StyleMono.rgb, _StyleMono.a);
                color = MixFog(color, ComputeFogFactor(TransformWorldToHClip(i.positionWS).z));
                if (_HeightFog.z > 0)
                {
                    float hz = _HeightFog.z * away * exp(-max(i.positionWS.y - _HeightFog.x, 0.0) * _HeightFog.y);
                    color = lerp(color, _HeightFogColor.rgb, (1.0 - exp(-hz)) * _HeightFog.w);
                }
                return half4(color, alpha);
            }
            ENDHLSL
        }

        // Nothing for the depth and shadow passes: it's see-through.
    }
}
