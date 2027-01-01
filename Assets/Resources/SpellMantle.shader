Shader "Boxsand/Spell mantle"
{
 Properties { _Phase("Age",Float)=0 _Style("Aspect",Float)=1 _Charge("Charge",Float)=0 _Pulse("Pulse",Float)=0 }
 SubShader {
  Tags { "Queue"="Geometry+5" "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Phase, _Style, _Charge, _Pulse;
   CBUFFER_END
   struct V {float4 pos:SV_POSITION; half3 tint:COLOR; float3 world:TEXCOORD0; float3 coord:TEXCOORD1;};
   float2 axis(float a){return float2(cos(a),sin(a));}
   float3 fire(float3 sphere,float4 part,out half3 col){
    float f=part.z,s=part.y,seed=frac(s*27.31),t=_Phase;
    float3 p=sphere;
    if(part.x<.5){
     float flow=sin(dot(p,float3(4,6,3))+8*t)+sin(dot(p,float3(-6,4,5))+11*t);
     p*=.90+.045*flow;
     p.z-=.24*max(0,-p.z);
     float heat=saturate(.58+.18*p.y+.14*flow+.16*p.z);
     col=lerp(float3(.97,.28,.064),float3(1.44,1.03,.51),heat);
    }else if(part.x<1.5){
     float angle=s*6.283+sin(f*6+s*33+t*5)*.28;
     float2 radial=axis(angle),side=float2(-radial.y,radial.x);
     float length=2.05+2.8*seed+.55*sin(s*17+t*9);
     float size=(.34+.15*seed)*sin(f*3.14159)*(1.2-.7*f);
     float wave=sin(f*9-t*12+s*51);
     p.xy=radial*(.61+.19*wave+.18*sphere.x-.42*f*f)+
          side*(size*sin(part.w)+.32*f*cos(f*7-t*8+s*39));
     p.y+=.6*f*f;
     p.z=.53-f*length;
     float k=saturate(.44+.23*wave+.18*cos(part.w)+.38*f);
     col=lerp(float3(1.25,.64,.18),float3(.65,.115,.027),k);
    }else{
     float life=frac(seed+t*(1.45+frac(s*11)*1.5));
     float angle=s*54.9+life*.52;
     p=sphere*float3(.055,.055,.18)*(1-life*life);
     p.xy+=axis(angle)*(.68+life*(.44+frac(s*21)*1.7));
     p.y+=life*life*.88;
     p.z-=life*(2.74+seed*3.35);
     col=lerp(float3(1.24,.64,.23),float3(.19,.071,.027),life);
    }
    return p;
   }
   float3 voidField(float3 sphere,float4 part,out half3 col){
    float f=part.z,s=part.y,seed=frac(s*27.31),t=_Phase;
    float3 p;
    float radius=.24+.13*_Charge-.054*_Pulse;
    if(part.x<.5){
     p=sphere*radius;
     col=float3(.013,.009,.032);
    }else if(part.x<1.5){
     float a=s*6.283+f*3.7+t*(1.22+seed*.24);
     float2 radial=axis(a);
     float w=sin(f*3.14159)*(.019+seed*.033);
     float r=lerp(radius*.94,1,f*f)+w*cos(part.w);
     p.xz=radial*r;
     p.y=sin(part.w)*w*.63+r*(.16*cos(a+s*12)+.1*sin(2*a+t))*(1-f);
     col=lerp(float3(.62,.46,.79),float3(.095,.055,.16),f*.74+seed*.24);
     col*=.75+_Charge*.38+_Pulse*.63;
    }else{
     float life=frac(seed+.47*t),a=6.283*s+life*3.65+t;
     bool held=s*24+.5<_Charge*24;
     float r=held?radius+.09:lerp(1,radius,life);
     p=sphere*(held?.039:.026*(1-life));
     p.xz+=axis(a)*r;
     p.y+=sin(s*40+a)*r*(held?.7:.32);
     col=held?float3(1,.64,.33):float3(.49,.44,.69);
    }
    return p;
   }
   V vert(float3 v:POSITION,float4 uv:TEXCOORD0){
    V o;
    float3 p;
    if(_Style==4)p=voidField(v,uv,o.tint);
    else p=fire(v,uv,o.tint);
    o.world=TransformObjectToWorld(p);
    o.pos=TransformWorldToHClip(o.world);
    o.coord=float3(uv.x,v.xy);
    return o;
   }
   half4 frag(V i):SV_Target{
    float3 normal=normalize(cross(ddy(i.world),ddx(i.world)));
    float facing=abs(dot(normal,GetWorldSpaceNormalizeViewDir(i.world)));
    float edge=1-smoothstep(.05,.67,facing);
    half3 col=i.tint;
    if(_Style==4){
     if(i.coord.x<.5)col+=edge*edge*half3(.39,.24,.61)*(.84+_Pulse);
     else col*=.77+.29*facing;
    }else{
     col*=.92+.14*facing+.06*normal.y;
     if(i.coord.x<.5)col=lerp(col,half3(.98,.29,.072),edge*.85);
    }
    return half4(col,1);
   }
   ENDHLSL
  }
 }
}
