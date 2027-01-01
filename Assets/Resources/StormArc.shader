Shader "Boxsand/Storm arc"
{
 Properties { _Age("Fraction",Float)=0 _Radius("Width",Float)=.12 }
 SubShader {
  Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass {
   ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Age, _Radius;
   CBUFFER_END
   struct V {float4 clip:SV_POSITION; float3 uv:TEXCOORD0;};
   V vert(float3 p:POSITION,float3 axis:NORMAL,float4 stroke:TEXCOORD0){
    V o;
    float t=_Age;
    float3 center=TransformWorldToView(TransformObjectToWorld(p));
    float2 tangent=mul((float3x3)UNITY_MATRIX_V,TransformObjectToWorldDir(axis,false)).xy;
    float2 right=normalize(float2(-tangent.y,tangent.x)+float2(.00001,0));
    float pulse=1-.38*t+.18*exp(-350*(t-.43)*(t-.43));
    center.xy+=right*stroke.x*stroke.y*_Radius*1.42*pulse;
    o.clip=mul(UNITY_MATRIX_P,float4(center,1));
    o.uv=float3(stroke.x,stroke.z,stroke.w);
    return o;
   }
   half4 frag(V i):SV_Target{
    float t=_Age;
    float d=abs(i.uv.x);
    float life=i.uv.y==0?1:.57+.39*i.uv.y;
    float fade=1-smoothstep(.21*life,life,t);
    float core=1-smoothstep(.085,.205,d);
    float rim=1-smoothstep(.15,.48,d);
    float halo=(1-d)*(1-d);
    float3 tint=lerp(float3(.24,.14,.49),float3(.33,.39,.96),rim);
    tint=lerp(tint,float3(.85,.94,1.08),core);
    return half4(tint,saturate(halo*.50+rim*.6+core)*fade);
   }
   ENDHLSL
  }
 }
}
