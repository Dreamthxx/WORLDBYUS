Shader "Boxsand/Filament"
{
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Output {float4 clip:SV_POSITION;half4 color:COLOR;float2 uv:TEXCOORD0;};
   Output vert(float3 p:POSITION, half4 c:COLOR,float2 uv:TEXCOORD0) {
    Output o; o.clip=TransformObjectToHClip(p);o.color=c;o.uv=uv;return o;
   }
   half4 frag(Output i):SV_Target {
    float v=1-abs(i.uv.y*2-1);
    float core = pow(saturate(v),5);
    return half4(i.color.rgb*(.52 + .80*core),saturate(v*1.8)*i.color.a);
   }
   ENDHLSL
  }
 }
}
