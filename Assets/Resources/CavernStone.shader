Shader "Boxsand/CavernStone"
{
Properties { _Mist("Atmosphere",Color)=(.25,.34,.38,1) }
SubShader {
 Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma multi_compile_instancing
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct V {float4 pos:SV_POSITION; float3 w:TEXCOORD0;float3 n:TEXCOORD1;float4 state:TEXCOORD2;};
 float4 _Mist, _Drift, _Actor;
 struct CavernVertex { float3 p:POSITION; float3 normal:NORMAL; float4 data:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
 V vert(CavernVertex vi)
 {
   UNITY_SETUP_INSTANCE_ID(vi);
   float4 data=vi.data;
   V o;o.w=TransformObjectToWorld(vi.p);o.n=TransformObjectToWorldNormal(vi.normal);
   o.pos=TransformWorldToHClip(o.w);o.state=data;return o;
 }
 float hash(float2 p) {
   float3 q=frac(p.xyx*.1031);
   q+=dot(q,q.yzx+33.33);
   return frac((q.x+q.y)*q.z);
 }
 float noise(float2 p) {
   float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
   return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
 }
 half4 frag(V i):SV_Target
 {
   float3 face=normalize(cross(ddy(i.w),ddx(i.w)));
   if(dot(face,i.n)<0)face=-face;
   float3 n=normalize(lerp(i.n,face,.32));
   float3 p=i.w+_Drift.xyz;
   float range=distance(i.w,GetCameraPositionWS());
   float2 q=p.xz+float2(.42,.76)*p.y;
   float grain=noise(q*3.7), rock=noise(q*.37);
   float grit=noise(q*17.5);
   grain=lerp(grain,grit,.32);
   float cloud=noise(q*.061);
   float h=p.y+.7*rock+1.9*cloud+.14*grain;
   float beds=frac(h*.54);
   float seam=(1-smoothstep(.015,.09,beds))*(1-abs(n.y));
   float3 stone=lerp(float3(.19,.225,.245),float3(.48,.415,.33),smoothstep(.18,.85,cloud));
   stone*=.61+rock*.27+grain*.41-.26*seam+floor(frac(h*.085)*5)*.043;
   float moss=smoothstep(.37,.78,n.y)*smoothstep(.4,.64,rock*.54+cloud*.46+.21*grain);
   stone=lerp(stone,lerp(float3(.086,.134,.12),float3(.265,.325,.19),cloud)*(.65+.6*grain),moss);
   if(i.state.y>.48){
      stone=float3(.58,.58,.53)*(.82+.16*grain);
      if(i.state.x>12.5)stone=float3(.36,.175,.078)*(.6+noise(p.xz*5+.1*p.y));
      if(i.state.x<11.5)stone=float3(.28,.54,.66)+pow(1-saturate(dot(n,normalize(GetCameraPositionWS()-i.w))),3)*.3;
      if(i.state.x<10)stone=i.state.x<5?float3(.56,.39,.2):float3(.22,.26,.28);
   }
   float3 sun=normalize(float3(-.63,.78,.32));
   float side=dot(n,sun);
   float sky=smoothstep(-16,9,i.w.y+_Drift.w);
   float ambient=.27+.21*n.y+.16*side;
   float light=ambient+(.22+.58*sky)*saturate(side)+.32/(1+.012*range*range);
   float3 col=stone*max(.12,light)*lerp(float3(.79,.92,1),float3(1,.99,.94),sky);
   float3 shadow=i.w-_Actor.xyz;
   col*=1-.6*(1-smoothstep(.05,.83,length(shadow.xz*float2(1.24,.83))))*(1-smoothstep(.12,1.05,abs(shadow.y)));
   float3 well=float3(14,0,34);
   float beam=1-smoothstep(3,17,length(p.xz-well.xz+float2(-.18,.15)*(p.y+15)));
   col+=stone*beam*smoothstep(-46,-28,p.y)*(1-sky)*.87;
   col+=i.state.z*float3(1.4,.34,.045);
   col=lerp(col,_Mist.rgb,smoothstep(14,60,range));
   return half4(col,1);
 }
 ENDHLSL
 }
}
}
