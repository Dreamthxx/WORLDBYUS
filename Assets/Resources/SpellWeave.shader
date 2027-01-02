Shader "Boxsand/Spell weave"
{
 Properties { _WriteDepth("Depth",Float)=1 _Progress("Lifetime",Float)=0  _Thin("Taper",Float)=1 _Phase("Age", Float)=0 _LightInk("Light", Color)=(1,.9,.6,1) _DarkInk("Shade",Color)=(.74,.35,.12,1) }
 SubShader {
  Tags { "Queue"="Geometry+6" "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
   Cull Off ZWrite [_WriteDepth] Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "SpellAir.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Phase, _Thin, _Progress;
    half4 _LightInk, _DarkInk;
   CBUFFER_END
   struct V { float4 pos:SV_POSITION; half4 ink:COLOR; float3 world:TEXCOORD0; };
   float2 radial(float a){return float2(cos(a),sin(a));}
   float2 turn(float2 p,float a){float2 r=radial(a);return p.x*r+p.y*float2(-r.y,r.x);}
   V vert(float3 p:POSITION,float4 ink:TEXCOORD0,float4 motion:TEXCOORD1,float3 centre:TEXCOORD2){
    V o;
    float t=_Phase,seed=motion.z,f=ink.w;
    float light=ink.x+ink.y*(.38*ink.z+.23-.4*f+.14*sin(f*6.28+t*7+seed));
    p=lerp(centre,p,_Thin);
    p.xy=turn(p.xy,t*motion.x);
    p.xy+=radial(seed*13+f*10-t*9)*motion.y*sin(f*PI);
    float opacity=1;
    if(motion.w<0){
     // Independent launch delays and drag. Erase the root of each
     // strand first so the expanding front breaks into loose fragments.
     float u=saturate((_Progress-.12*seed)/(.54+.44*frac(seed*17)));
     float reach=1-pow(1-u,3);
     float ring=motion.w==-3?1:0;
     float inward=motion.w==-2?1:0;
     float spread=lerp(.12+.88*reach,1-u*u,inward);
     float cut=lerp(1,smoothstep(-.13,.18,f-u*1.04),1-ring);
     opacity=smoothstep(0,.105,u)*(1-smoothstep(.24,.99,u))*cut;
     float3 centreFlow=centre;
     centreFlow.xy=turn(centre.xy,t*motion.x);
     p=lerp(centreFlow,p,(1-.64*u)*cut);
     p.xy*=spread*(.8+.2*seed);
     p.z*=reach;
     p.z+=(motion.w==-4?.62*u*u:.19*u*(1-u))*(.62+seed);
     p.xy+=radial(seed*57)*u*u*.22*(1-ring)*(1-inward);
     light+=.42-.75*u;
    }else if(motion.w==6){
     float beat=sin(t*12-2.1*f+seed*.23);
     p.y+=f*f*(.46*beat+.23);
     p.z+=.17*beat*f;
     p.xy=turn(p.xy,.19*sin(4*t));
    }else if(motion.w==5){
     float a=frac(seed+t*(.63+.46*frac(seed*13)));
     float pulse=sin(a*PI);
     p.xy*=.89+.14*a;
     p.z+=a*.48-.19;
     opacity=pulse*pulse*.82;
    }else if(motion.w==4){
     // Packets travel down the beam while both endpoints stay fixed.
     float ramp=sin(f*PI);
     float u=frac(f*2.4-t*3.3+seed);
     float energy=pow(saturate(1-abs(u-.5)*2),2);
     p.xy*=.78+.21*sin(f*14-t*6+seed*7)+energy*.34;
     p.xy+=radial(seed*15+f*12-t*8)*ramp*.17;
     light+=energy*.43;
     opacity=(.12+.74*energy)*(.64+.36*sin(f*13-t*6+seed*29));
    }else if(motion.w==3){
     // A quiet boundary, with light passing between independently timed sections.
     float a=t*(2.2+seed)+seed*18-f*4.2;
     float wave=.5+.5*sin(a);
     p.xy*=.973+.027*wave;
     p.z+=.043*cos(a);
     float start=smoothstep(0,.12,t-.062*seed);
     opacity=start*(.34+.52*wave)*_Thin;
     light+=.24*wave;
    }else if(motion.w>1.5){
     float a=frac(seed+t*.92);
     p.xy*=sin(a*PI);
     p.z=p.z*sin(a*PI)+a;opacity=.65*sin(a*PI);
    }
    o.world=TransformObjectToWorld(p);
    o.pos=TransformWorldToHClip(o.world);
    o.ink.a=opacity;
    o.ink.rgb=lerp(_DarkInk.rgb,_LightInk.rgb,saturate(light))*(.69+.58*saturate(light));
    o.ink.rgb=spellAtmosphere(o.ink.rgb,spellVeil(o.pos.w));
    return o;
   }
   half4 frag(V i):SV_Target{
    float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
    float rim=1-abs(dot(n,GetWorldSpaceNormalizeViewDir(i.world)));
    return half4(i.ink.rgb*(.83+.2*n.y+.17*rim)+_LightInk.rgb*(.13*rim*rim),i.ink.a);
   }
   ENDHLSL
  }
 }
}
