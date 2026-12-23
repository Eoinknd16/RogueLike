// A sheet of light: see-through, giving off its own colour, shaded by nothing. For beams, pools and marks on the floor.
Shader "Roguelike/Light Sheet"
{
    Properties
    {
        [HDR] _BaseColor ("Colour", Color) = (1, 0.85, 0.45, 0.5)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
            CBUFFER_END
            float _StyleOn;
            float4 _StyleMono;   // a look that drains colour: rgb what grey becomes, a how much

            struct Varyings { float4 positionCS : SV_POSITION; float fog : TEXCOORD0; };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 c = _BaseColor.rgb;
                // Half drained: it still has to be seen for what it is.
                if (_StyleOn > 0.5) c = lerp(c, dot(c, float3(0.299, 0.587, 0.114)) * _StyleMono.rgb, _StyleMono.a * 0.5);
                return half4(MixFog(c, i.fog), _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
