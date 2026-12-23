Shader "Boxsand/Rift"
{
 Properties { _Tint("Tint",Color)=(1,1,1,1) _Style("Style",Float)=0 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Output {float4 clip:SV_POSITION;float3 normal:TEXCOORD0;float3 world:TEXCOORD1;float3 pos:TEXCOORD2;};
   CBUFFER_START(UnityPerMaterial)
   float4 _Tint;
   float _Style;
   CBUFFER_END
   Output vert(float3 p:POSITION,float3 n:NORMAL) {
    Output o; o.world=TransformObjectToWorld(p); o.clip=TransformWorldToHClip(o.world);
    o.normal=TransformObjectToWorldNormal(n);o.pos=p;return o;
   }
   half4 frag(Output i):SV_Target {
    float3 n=normalize(i.normal);
    float facing=saturate(dot(n,normalize(GetWorldSpaceViewDir(i.world))));
    float edge=pow(1-facing,1.7);
    float t=_Time.y*5;
    float3 p=i.pos*13;
    float waves=sin(p.y*2+t+sin(p.z*1.3-t)+cos(p.x+t));
    float band=smoothstep(.68,.98,waves);
    float3 color=_Tint.rgb;
    float key=dot(n,float3(.48,.76,-.44))+.14*facing;
    float light=.46+.36*smoothstep(-.18,0,key)+.39*smoothstep(.48,.58,key);
    if(_Style==4)light*=.45;
    if(_Style==3)band=pow(abs(waves),25);
    float seam=smoothstep(.67,.91,edge);
    return half4(color*(light+.18*band+.44*seam)+.08*pow(facing,8),1);
   }
   ENDHLSL
  }
 }
}
