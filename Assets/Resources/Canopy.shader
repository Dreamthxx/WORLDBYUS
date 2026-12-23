Shader "Hidden/Boxsand/Canopy"
{
 SubShader{
  Pass{
   Cull Off ZWrite Off ZTest Always
   Blend One One
   BlendOp Max
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Sunlight.hlsl"
   struct V {float4 pos:SV_POSITION;float height:TEXCOORD0;};
   V vert(float3 vertex:POSITION){
       float3 world=TransformObjectToWorld(vertex);
       float2 clip=sunUV(world)*2-1;
       #if UNITY_UV_STARTS_AT_TOP
           clip.y=-clip.y;
       #endif
       V o;o.pos=float4(clip,.5,1);o.height=world.y-_SunMap.z;return o;
   }
   float frag(V i):SV_Target{return i.height;}
   ENDHLSL
  }
 }
}
