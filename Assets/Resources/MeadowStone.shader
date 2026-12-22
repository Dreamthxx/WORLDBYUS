Shader "Boxsand/MeadowStone"
{
 Properties { _Mist("Atmosphere",Color)=(.48,.62,.64,1) }
 SubShader{
  Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "MeadowLight.hlsl"
   struct V { float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;float4 state:TEXCOORD2; };
   V vert(float3 vertex:POSITION,float3 normal:NORMAL,float4 state:TEXCOORD0){
       V o;o.world=TransformObjectToWorld(vertex);o.n=TransformObjectToWorldNormal(normal);
       o.pos=TransformWorldToHClip(o.world);o.state=state;return o;
   }
   float4 _Crowns;
   float canopy(float2 p,float2 tree,float radius){return 1-smoothstep(radius*.6,radius,length(p-tree));}
   half4 frag(V i):SV_Target{
       float3 p=i.world+_Drift.xyz;
       float3 face=normalize(cross(ddy(i.world),ddx(i.world)));
       if(dot(face,i.n)<0)face=-face;
       float3 n=normalize(lerp(i.n,face,.56));
       float2 q=p.xz+p.y*float2(.31,.75);
       float band=grainM(q*.27);
       float fine=grainM(q*3.1);
       float small=grainM(q*19);
       float stain=grainM(q*.11);
       float h=p.y+.72*band+.19*fine+.8*stain;
       float block=frac(h*.39);
       float seam=smoothstep(.06,.13,block)*.26+.74;
       float3 limestone=lerp(float3(.27,.293,.30),float3(.64,.59,.47),smoothstep(.22,.75,stain));
       limestone*=seam*(.8+.21*band+.09*fine+.11*small+.08*floor(frac(h*.084)*3));
       float slope=smoothstep(.53,.89,n.y+.18*(fine-.54));
       float meadow=smoothstep(-34.56,-33.48,p.y)*slope;
       float trail=8.2+4.4*sin((p.z-8)*.131)+1.5*sin((p.z-8)*.259);
       float trample=1-smoothstep(.42,1.28,abs(p.x-trail)+.55*(fine-.5)+.36*(band-.5));
       trample*=smoothstep(-7,6,p.z)*(1-smoothstep(28,40,p.z));
       float3 green=lerp(float3(.068,.145,.064),float3(.32,.372,.12),smoothstep(.22,.74,band*.57+stain*.43));
       green*=.73+.23*fine+.21*small;
       float3 earth=lerp(float3(.28,.174,.084),float3(.53,.405,.247),.47*band+.29*fine+.24*small);
       float3 scatter=lerp(earth*.86,green,smoothstep(.12,.45,band+.37*fine-.14));
       float bank=slope*(1-smoothstep(-34.5,-33.6,p.y));
       float3 col=lerp(lerp(limestone,earth,bank),lerp(scatter,earth,trample*.91),meadow);
       col*=lerp(.58,1,smoothstep(-34.7,-34,p.y));
       if(i.state.y>.48){
           col=float3(.62,.56,.46)*(.83+fine*.28);
           if(i.state.x<11.5)col=float3(.31,.58,.73);
           if(i.state.x<10)col=i.state.x<5?float3(.56,.39,.2):float3(.22,.26,.28);
       }
       if(i.state.x>12.42)col=float3(.148,.084,.045)*(.73+.45*grainM(p.xz*6+p.y*.42));
       float2 u=p.xz+float2(.42,.17)*(p.y+29);
       float shadow=max(max(_Crowns.x*canopy(u,float2(3,10),4),_Crowns.y*canopy(u,float2(15,12),5)),
                     max(_Crowns.w*canopy(u,float2(15,26),4),_Crowns.z*canopy(u,float2(-8,14),5)));
       float sun=dot(n,normalize(float3(-.52,.81,-.32)));
       float shade=lerp(.8,1.04,saturate(.45+n.y*.6));
       shade*=1-.63*shadow*(1-smoothstep(-29,-25,p.y))*(.43+.73*grainM(p.xz*1.5));
       col=litM(p,col,.13+.84*sun,shade);
       float3 diff=i.world-_Actor.xyz;
       float contact=(1-smoothstep(.12,.82,length(diff.xz*float2(1.16,.9))))*(1-smoothstep(.12,.72,abs(diff.y)));
       col*=1-.77*contact;
       col+=i.state.z*float3(1.4,.34,.045);
       return half4(airM(i.world,p,col),1);
   }
   ENDHLSL
  }
 }
}
