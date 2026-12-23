Shader "Boxsand/MeadowFlora"
{
 Properties { _Mist("Atmosphere",Color)=(.48,.62,.64,1) }
 SubShader{
  Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Cull Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "MeadowLight.hlsl"
   struct V { float4 pos:SV_POSITION;half3 tint:TEXCOORD0; };
   V vert(float3 vertex:POSITION,float4 data:TEXCOORD0){
       V o;float3 world=TransformObjectToWorld(vertex);float3 p=world+_Drift.xyz;
       float phase=_Time.y*1.82+dot(p.xz,float2(1.13,.53));
       world.xz+=float2(.085,.033)*max(0,data.w)*(sin(phase)+.42*sin(phase*2.13));
       if(data.w< -1.5)world.xz+=float2(.035,.012)*sin(phase*4+.9*p.y);
       float shade=.91+.09*sin(p.z*.41+p.x*.51);
       float3 col=litM(world,p,float3(0,1,0),data.xyz,shade,0)+data.xyz*poolsOfLight(world);
       if(data.w<0)col=lerp(col,data.xyz,saturate(-data.w));
       float3 d=world-_Actor.xyz;
       col*=1-.63*(1-smoothstep(.3,1.1,length(d)));
       o.pos=TransformWorldToHClip(world);o.tint=airM(world,p,col);return o;
   }
   half4 frag(V i):SV_Target{return half4(i.tint,1);}
   ENDHLSL
  }
 }
}
