Shader "Boxsand/Local spell light"
{
 Properties { _Ink("Colour", Color)=(1,1,1,1) _Front("Wave", Float)=0 }
 SubShader {
  Tags {"Queue"="Transparent+4" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent"}
  Pass {
   Cull Off ZWrite Off Blend One One
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "SpellAir.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Ink;
    float _Front;
   CBUFFER_END
   struct V {float4 clip:SV_POSITION;float2 xy:TEXCOORD0;half intensity:COLOR;};
   V vert(float3 p:POSITION){
    V o;
    float3 c=TransformWorldToView(TransformObjectToWorld(0));
    float scale=length(TransformObjectToWorldDir(float3(1,0,0),false));
    o.intensity=(1-spellVeil(-c.z))*saturate((-c.z-.24)/max(scale,.15));
    o.xy=p.xy;
    c.xy+=p.xy*scale;
    o.clip=mul(UNITY_MATRIX_P,float4(c,1));
    return o;
   }
   half4 frag(V i):SV_Target{
    float d=length(i.xy);
    float rim=saturate(1-abs(d-.66)*12);
    float fade=saturate(1-d);
    return half4(_Ink.rgb*_Ink.a*i.intensity*(fade*fade*fade+rim*rim*_Front),0);
   }
   ENDHLSL
  }
 }
}
