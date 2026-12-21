Shader "Sunfall/Afterglow"
{
 Properties {
  _Horizon ("Horizon", Color) = (1,.64,.48,1)
  _Mid ("Rose", Color) = (.99,.59,.69,1)
  _Top ("Twilight", Color) = (.4,.46,.91,1)
  _Disc ("Sun position", Vector) = (-.324,.319,-1,0)
 }
 SubShader {
 Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
 Cull Off ZWrite Off
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct ray { float4 pos:SV_POSITION; float3 d:TEXCOORD0; };
 float4 _Horizon,_Mid,_Top,_Disc;
 ray vert(float4 vertex:POSITION) {
  ray o;
  o.pos=UnityObjectToClipPos(vertex);
  o.d=vertex.xyz;
  return o;
 }
 float4 frag(ray i):SV_Target {
  float3 d=normalize(i.d);
  float h=saturate(d.y);
  float3 col=lerp(_Horizon.rgb,_Mid.rgb,smoothstep(0,.22,h));
  col=lerp(col,_Top.rgb,smoothstep(.15,.43,h));
  float r=length(d-normalize(_Disc.xyz));
  col+=float3(.88,.34,.04)*exp(-r*r*50);
  return float4(lerp(col,float3(3,1.9,.55),1-smoothstep(.044,.046,r)),1);
 }
 ENDCG
 }
 }
}
