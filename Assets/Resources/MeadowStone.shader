Shader "Boxsand/MeadowStone"
{
 Properties { _Mist("Atmosphere",Color)=(.48,.62,.64,1) }
 SubShader{
  Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
  Pass {
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "MeadowLight.hlsl"
   struct V { float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;float4 state:TEXCOORD2;half4 bed:TEXCOORD3; half3 diffuse:TEXCOORD4; half3 gloss:TEXCOORD5; };
   struct Vertex { float3 p:POSITION; float3 n:NORMAL; float4 state:TEXCOORD0;float4 bed:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
   V vert(Vertex v){
       UNITY_SETUP_INSTANCE_ID(v);
       V o;o.world=TransformObjectToWorld(v.p);o.n=TransformObjectToWorldNormal(v.n);
       o.pos=TransformWorldToHClip(o.world);o.state=v.state;o.bed=v.bed;
       localM(o.world,o.n,saturate(v.bed.x),o.diffuse,o.gloss);return o;
   }
   // Use the surface grain to keep glowing embers inside a patch of scorched soil.
   float3 scorch(float3 surface,float heat,float grain,float fine){
       float ember=smoothstep(.45,.73,.61*grain+.39*fine);
       return surface*(1-heat*(.49-.25*grain))+heat*(float3(.17,.044,.012)+float3(.58,.165,.034)*ember);
   }
   float4 _DepthEdges;
   half4 frag(V i):SV_Target{
       float3 p=i.world+_Drift.xyz;
       float3 face=normalize(cross(ddy(i.world),ddx(i.world)));
       if(dot(face,i.n)<0)face=-face;
       float3 n=normalize(lerp(i.n,face,.56));
       float2 q=p.xz+p.y*float2(.31,.75);
       // Built faces and trunks do not need the terrain's grass, strata,
       // snow and trail noise. Keep the ink inside the silhouette.
       [branch] if(i.state.w<-.5||i.state.x>12.42){
           float grain=grainM(q*2.7);
           float3 base=i.state.w<-.5?i.state.rgb:float3(.148,.084,.045);
           if(i.state.y<-2.65&&i.state.w>=-.5){
               float mark=grainM(float2(dot(p.xz,float2(3,2)),p.y*14));
               base=lerp(float3(.098,.078,.047),float3(.60,.56,.45),smoothstep(.22,.36,mark));
           }
           float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
           float edge=smoothstep(.035,.23,abs(dot(eye,n)));
           float sun=dot(n,_MainLightPosition.xyz);
           float band=.76+.21*smoothstep(-.16,-.055,sun)+.14*smoothstep(.42,.54,sun);
           float3 albedo=base*(.91+.16*grain)*lerp(.56,1,edge);
           float3 paint=litM(i.world,p,n,albedo,band,0)+i.diffuse*albedo+i.gloss;
           if(i.state.w>=0&&i.state.z>0)paint=scorch(paint,saturate(i.state.z),grain,grainM(q*14));
           return half4(airM(i.world,p,paint),1);
       }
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
       float meadow=smoothstep(13.44,14.52,p.y)*slope;
       float trail=8.2+4.4*sin((p.z-8)*.131)+1.5*sin((p.z-8)*.259);
       float trample=1-smoothstep(.42,1.28,abs(p.x-trail)+.55*(fine-.5)+.36*(band-.5));
       trample*=smoothstep(-7,6,p.z)*(1-smoothstep(28,40,p.z));
       trample=max(i.state.w,trample*_Well.w);
       float3 green=lerp(float3(.068,.145,.064),float3(.32,.372,.12),smoothstep(.22,.74,band*.57+stain*.43));
       if(i.state.y<-.5 && i.state.w>-.5){
           float wet=saturate(-i.state.y-1);
           float stone=saturate(-i.state.z-1);
           float3 straw=lerp(float3(.226,.166,.071),float3(.45,.38,.192),stain);
           green=lerp(straw,green,smoothstep(.02,.52,wet+.16*(band-.5)));
           green*=lerp(float3(1,1,1),float3(.58,.87,1.08),smoothstep(.49,.97,wet));
           meadow*=1-smoothstep(.34,.97,stone+.43*(band-.52));
       }
       green*=.73+.23*fine+.21*small;
       float3 earth=lerp(float3(.28,.174,.084),float3(.53,.405,.247),.47*band+.29*fine+.24*small);
       float3 scatter=lerp(earth*.86,green,smoothstep(.12,.45,band+.37*fine-.14));
       float bank=slope*(1-smoothstep(13.5,14.4,p.y));
       float3 col=lerp(lerp(limestone,earth,bank),lerp(scatter,earth,trample*.91),meadow);
       col*=lerp(.58,1,smoothstep(13.3,14,p.y));
       // Transitions follow absolute height, including walls across chunk
       // seams. Placed materials and tree trunks keep their own colours.
       if(p.y<_DepthEdges.x+9){
           float3 depth=1-smoothstep(_DepthEdges.xyz-9,_DepthEdges.xyz+9,p.y);
           float3 vault=lerp(limestone*float3(.46,.61,.52),float3(.054,.129,.102),slope*stain);
           float vein=1-smoothstep(.025,.13,abs(band+.15*fine-.53));
           float3 quartz=limestone*float3(.65,.58,.88)+vein*float3(.13,.24,.30);
           float3 basalt=lerp(float3(.095,.079,.076),float3(.22,.148,.10),seam*stain);
           basalt*=.68+.25*fine+.23*band;
           col=lerp(col,vault,depth.x);
           col=lerp(col,quartz,depth.y);
           col=lerp(col,basalt,depth.z);
       }
       if(i.state.y>.48){
           col=float3(.62,.56,.46)*(.83+fine*.28);
           if(i.state.x<11.5)col=float3(.31,.58,.73);
           if(i.state.x<10)col=i.state.x<5?float3(.56,.39,.2):float3(.22,.26,.28);
       }
       if(i.state.y<-.5 && i.state.x<12.42){
           float rime=smoothstep(.046,.39,-i.state.w+.095*(fine-.5))*slope;
           col=lerp(col,float3(.56,.617,.64)*(.82+.24*small),rime);
       }
       float wet=saturate(i.bed.x);
       if(p.y<3&&i.state.y==0&&i.state.w>=0){
           float moss=smoothstep(.48,.89,wet+.29*(stain-.5))*slope;
           col=lerp(col,float3(.055,.128,.087)*(.7+.52*fine),moss*(1-i.bed.y));
           col*=lerp(float3(1,1,1),float3(1.17,.79,.59),i.bed.y);
           col*=1-.21*wet;
       }
       float sky=saturate(i.bed.w)*(.34+.66*smoothstep(-43,1,p.y))*(1-smoothstep(0,3,p.y));
       float shade=(.86+.19*stain+.08*fine)*lerp(.79,1.04,saturate(n.y+.66));
       col=litM(i.world,p,n,col,shade,sky)+i.diffuse*col+i.gloss;
       float3 diff=i.world-_Actor.xyz;
       float contact=(1-smoothstep(.12,.82,length(diff.xz*float2(1.16,.9))))*(1-smoothstep(.12,.72,abs(diff.y)));
       col*=1-.77*contact;
       if(i.state.w>=0&&i.state.z>0)col=scorch(col,saturate(i.state.z),fine,small);
       return half4(airM(i.world,p,col),1);
   }
   ENDHLSL
  }
 }
}
