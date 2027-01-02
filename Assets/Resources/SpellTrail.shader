Shader "Boxsand/Spell trail"
{
 SubShader {
  Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" }
  Pass {
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "SpellAir.hlsl"
   struct V {float4 pos:SV_POSITION;half4 color:COLOR;float2 uv:TEXCOORD0;float fog:TEXCOORD1;};
   V vert(float3 p:POSITION,half4 color:COLOR,float2 width:TEXCOORD0,float3 tangent:TEXCOORD1){
    V o;
    float3 v=TransformWorldToView(p);
    float2 d=mul((float3x3)UNITY_MATRIX_V,tangent).xy;
    float2 side=dot(d,d)>1e-10?float2(-d.y,d.x)*rsqrt(max(1e-10,dot(d,d))):float2(1,0);
    v.xy+=side*width.x+float2(0,width.y);
    o.uv=sign(width);
    // Looking along a path stacks many layers on the same pixels.
    // Attenuate compressed ribbons, while keeping free motes readable.
    if(width.y==0){
     float3 eye=unity_OrthoParams.w>.5?UNITY_MATRIX_V[2].xyz:GetWorldSpaceNormalizeViewDir(p);
     float along=dot(tangent,eye);
     float projected=saturate(1-along*along/max(1e-9,dot(tangent,tangent)));
     color.a*=.23+.77*smoothstep(.015,.45,projected);
    }
    o.color=half4(spellAtmosphere(color.rgb,spellVeil(-v.z)),color.a);
    o.pos=mul(UNITY_MATRIX_P,float4(v,1));
    o.fog=ComputeFogFactor(o.pos.z);
    return o;
   }
   half4 frag(V i):SV_Target{
    float edge=saturate(1-dot(i.uv,i.uv));
    return half4(MixFog(i.color.rgb,i.fog),i.color.a*edge);
   }
   ENDHLSL
  }
 }
}
