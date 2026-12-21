Shader "Sunfall/Motes" {
 SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" }
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct attr { float4 v:POSITION; float4 c:COLOR; float2 uv:TEXCOORD0; };
 struct vary { float4 pos:SV_POSITION; float4 c:COLOR; float2 uv:TEXCOORD0; };
 vary vert(attr i){
    vary o;
    o.pos=UnityObjectToClipPos(i.v);
    o.uv=i.uv*2-1;
    o.c=i.c;
    o.c.a*=smoothstep(.6,3,o.pos.w);
    return o;
 }
 float4 frag(vary i):SV_Target {
    float a=saturate(1-dot(i.uv,i.uv));
    return float4(i.c.rgb,i.c.a*a*a);
 }
 ENDCG
 }
 }
}
