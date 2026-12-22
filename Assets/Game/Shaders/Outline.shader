// Screen-space ink outlines, run by a Full Screen Pass renderer feature before transparents.
// Edges come from depth (silhouettes) and normals (sharp creases). Works on the instanced horde
// and on flat-shaded low-poly models, where an inverted-hull outline would crack.
// Values are globals set by LookBuilder from VisualConfig; strength 0 (the default) draws nothing.
Shader "Roguelike/Outline"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "Outline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float _OutlineStrength;
            float _OutlineThickness;
            float4 _OutlineColor;
            float _OutlineDepthThreshold;
            float _OutlineNormalThreshold;
            float _OutlineFadeStart;
            float _OutlineFadeEnd;

            float InvDepth(float2 uv)
            {
                return 1.0 / LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            // How strongly there's an edge here, looking this far to each side.
            float Edge(float2 uv, float2 px)
            {
                float2 uvL = uv - float2(px.x, 0), uvR = uv + float2(px.x, 0);
                float2 uvD = uv - float2(0, px.y), uvU = uv + float2(0, px.y);

                // 1/depth is linear across a flat surface on screen, so its second difference
                // is zero on planes (no lines on the ground) and spikes at silhouettes.
                float i0 = InvDepth(uv);
                float iL = InvDepth(uvL), iR = InvDepth(uvR), iD = InvDepth(uvD), iU = InvDepth(uvU);
                float lap = abs(iL + iR - 2.0 * i0) + abs(iD + iU - 2.0 * i0);
                // Lines only on the nearer side of a silhouette, so they sit on the object, not the background.
                float nearest = max(max(iL, iR), max(iD, iU));
                // Soft thresholds instead of a hard step, so lines fade in at their edges instead of stair-stepping.
                float depthEdge = smoothstep(_OutlineDepthThreshold * 0.5, _OutlineDepthThreshold * 1.5, lap / i0) * step(nearest, i0 * 1.02);

                float3 n0 = SampleSceneNormals(uv);
                float crease = max(max(1.0 - dot(n0, SampleSceneNormals(uvL)), 1.0 - dot(n0, SampleSceneNormals(uvR))),
                                   max(1.0 - dot(n0, SampleSceneNormals(uvD)), 1.0 - dot(n0, SampleSceneNormals(uvU))));
                return max(depthEdge, smoothstep(_OutlineNormalThreshold * 0.7, _OutlineNormalThreshold * 1.3, crease));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                if (_OutlineStrength <= 0) return col;

                // The same width on any screen, and finer further off.
                float far = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float2 px = max(1.0, _OutlineThickness * (_ScreenParams.y / 1080.0) * lerp(1.0, 0.6, saturate(far / max(1.0, _OutlineFadeStart)))) / _ScreenParams.xy;
                // A real edge is still there a little further out. A hairline gap between two faces isn't, and got inked as specks.
                float edge = Edge(uv, px);
                if (edge > 0.01) edge = min(edge, Edge(uv, px * 1.7));
                float depth0 = far;
                // Far edges thin out, so distant scenery doesn't turn into scribble. The sky never gets lines.
                edge *= 1.0 - smoothstep(_OutlineFadeStart, max(_OutlineFadeStart + 0.01, _OutlineFadeEnd), depth0);

                col.rgb = lerp(col.rgb, col.rgb * _OutlineColor.rgb, saturate(edge * _OutlineStrength));
                return col;
            }
            ENDHLSL
        }
    }
}
