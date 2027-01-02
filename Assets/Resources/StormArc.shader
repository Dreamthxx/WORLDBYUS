Shader "Boxsand/Storm arc"
{
 Properties { _LightInk("Spine",Color)=(.9,.94,1,1) _DarkInk("Branches",Color)=(.4,.33,.64,1) _Age("Fraction",Float)=0 _Radius("Width",Float)=.12 }
 SubShader {
  Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass {
   ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "SpellAir.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Age, _Radius;
    half4 _LightInk,_DarkInk;
   CBUFFER_END
   struct V {float4 clip:SV_POSITION; float3 uv:TEXCOORD0;};
   V vert(float3 p:POSITION,float3 axis:NORMAL,float4 stroke:TEXCOORD0){
    V o;
    float t=_Age;
    float3 center=TransformWorldToView(TransformObjectToWorld(p));
    float2 tangent=mul((float3x3)UNITY_MATRIX_V,TransformObjectToWorldDir(axis,false)).xy;
    float2 right=normalize(float2(-tangent.y,tangent.x)+float2(.00001,0));
    float branch=step(.001,stroke.z);
    float wave=sin(stroke.w*PI);
    center.xy+=right*wave*_Radius*(.44+branch)*sin(43*stroke.w+t*19+stroke.z*17);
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
    float branch=step(.001,i.uv.y);
    fade*=lerp(1,smoothstep(0,.07,t+.07-.13*i.uv.y-.06*i.uv.z),branch);
    fade*=1-.19*sin(t*21-i.uv.z*9)*sin(i.uv.z*PI);
    float core=1-smoothstep(.085,.205,d);
    float rim=1-smoothstep(.15,.48,d);
    float halo=(1-d)*(1-d);
    float3 tint=lerp(_DarkInk.rgb,_LightInk.rgb,.51*rim);
    tint=lerp(tint,_LightInk.rgb*1.23,core);
    return half4(spellAtmosphere(tint,spellVeil(rcp(max(.00001,i.clip.w)))),saturate(halo*.50+rim*.6+core)*fade);
   }
   ENDHLSL
  }
 }
}
