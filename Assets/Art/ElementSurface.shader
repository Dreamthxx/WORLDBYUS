Shader "Boxsand/Element surface"
{
 Properties
 {
  [HideInInspector] _DepthWrite("Write depth",Float)=0
  [HideInInspector] _Faces("Cull",Float)=0
  [HideInInspector] _Cavern("Cavern",Float)=0
  [HideInInspector] _Mist("Mist",Color)=(.3,.4,.45,1)
 }
 SubShader
 {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass
  {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite [_DepthWrite] Cull [_Faces]
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   struct V {float4 pos:SV_POSITION; float3 w:TEXCOORD0; float4 state:TEXCOORD1; float4 flow:TEXCOORD2; float3 normal:TEXCOORD3;};
   V vert(float3 p:POSITION,float3 normal:NORMAL,float4 data:TEXCOORD0,float4 flow:TEXCOORD1)
   {
    V o;
    o.w=TransformObjectToWorld(p);
    o.normal=normal;
    o.pos=TransformWorldToHClip(o.w);
    o.state=data;o.flow=flow;
    return o;
   }
   float2 hash2(float2 p)
   {
    float3 p3=frac(p.xyx*float3(.1031,.1030,.0973));
    p3+=dot(p3,p3.yzx+33.33);
    return frac((p3.xx+p3.yz)*p3.zy);
   }
   float2 facets(float2 p)
   {
    float2 cell=floor(p);
    float2 f=frac(p);
    float2 best=3;
    [unroll] for(int x=-1;x<=1;x++)
    [unroll] for(int z=-1;z<=1;z++)
    {
     float2 stepTo=float2(x,z);
     float2 diff=stepTo+hash2(cell+stepTo)-f;
     float d=dot(diff,diff);
     best=float2(min(best.x,d),min(best.y,max(best.x,d)));
    }
    return float2(best.y-best.x,best.x);
   }
   float hash(float2 v)
   {
    float3 a=frac(v.xyx*.1031);
    a+=dot(a,a.yzx+33.33);
    return frac((a.x+a.y)*a.z);
   }
   #include "../Resources/Exploration.hlsl"
   float _Cavern;
   float noise(float2 p)
   {
    [branch] if(_Cavern>.5)return grainM(p);
    float2 i=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
   }

   #include "../Resources/Sunlight.hlsl"
   float4 _Mist, _Drift, _Well;
   half4 frag(V i, FRONT_FACE_TYPE side : FRONT_FACE_SEMANTIC):SV_Target
   {
    float t=_Time.y;
    float m=i.state.y;
    bool inside=IS_FRONT_VFACE(side,false,true);
    if(inside&&m<19&&(m>.5||i.normal.y<-.35))discard;
    float2 uv=i.flow.xy;
    if(m>19)
    {
     float f=i.state.z, r=length(uv);
     if(m<21.5)return half4(lerp(half3(.17,.42,.56),half3(.91,1.05,1.14),saturate(.75-uv.x)),saturate(f*4)*step(m<20.5?r:abs(uv.x)+abs(uv.y),1));
     if(m<22.5){
      float wave=noise(uv*3+t*.31);
      float edge=abs(r-.91-.053*wave);
      return half4(.57,.81,.89,f*(.34+.58*wave)*(1-smoothstep(0,.062,edge)));
     }
     if(m<23.5)
     {
      float l=abs(uv.x);
      float core=1-smoothstep(.05,.24,l);
      return half4(half3(.28,.51,.92)+core*half3(.82,.78,.87),saturate((1-l)*1.35)*saturate(f*2.7));
     }
     float cloud=saturate(1-r*r)*noise(uv*2+t*.8);
     return half4(m<24.5?half3(.92,.99,1):m<25.5?half3(.065,.075,.09):half3(.72,.8,.12),smoothstep(0,.24,1-f)*f*cloud*.73);
    }
    float3 w=i.w;
    float2 p=w.xz+float2(.61,1)*w.y*(m<3.5?1:i.flow.w);
    float shore=smoothstep(.18,.98,i.flow.z);
    float depth=saturate(i.state.z*.34);
    float3 view=normalize(GetCameraPositionWS()-w);
    float2 q=p*2;
    float slide=frac(t*.78);
    float2 q1=q-uv*slide;
    float2 q2=q-uv*frac(slide+.5);
    float2 drift=float2(t*.31,-t*.46);
    float a=lerp(noise(q1+drift),noise(q2+drift),abs(slide*2-1));
    float b=noise(q*2.34+float2(-t*.42,t*.51)+a);
    float c=noise(q*5.23+float2(t*.6,t*.213)+b-uv*.8);
    float2 slope=float2(a-b,b-c)*.32+.042*sin(22*p.yx+float2(t*2,-t*3)+b*5);
    float3 n=normalize(float3(slope.x,1,slope.y));
    if(m<3.5)
    {
     float3 face=i.normal;
     face*=rsqrt(max(dot(face,face),1e-14));
     if(dot(face,view)<0)face=-face;
     n=normalize(face+float3(slope.x,0,slope.y)*.65);
    }
    float3 reflected=reflect(-view,n);
    float fres=pow(saturate(1-dot(view,n)),3);
    float spec=pow(saturate(dot(reflected,normalize(float3(.4,.74,.61)))),86);
    float streak=smoothstep(.94,.99,sin(reflected.x*12+reflected.z*5+a*4))*smoothstep(.3,.76,b);
    float current=saturate(length(uv));
    float froth=noise(float2(p.x*12,p.y*4)+float2(1,1)*noise(p*4)-uv*slide*1.6);
    float foam=shore*smoothstep(.43,.96,c*.7+b*.6)+smoothstep(.83,.94,b*.55+c*.45);
    foam+=current*.65*smoothstep(.38,.82,froth+.17*b);
    half3 col=lerp(half3(.082,.33,.385),half3(.021,.092,.151),sqrt(depth));
    col+=half3(.035,.13,.15)*(a+b-.8)+half3(.115,.228,.274)*fres;
    col+=current*half3(.047,.098,.13)+streak*.12+spec*.56;
    col=lerp(col,half3(.57,.76,.8),saturate(foam*.76));
    float alpha=1;
    if(_Cavern>.5 && m<.5){
      half3 still=lerp(half3(.032,.087,.108),half3(.085,.198,.185),noise(p*.21+.03*t));
      still+=half3(.08,.165,.18)*fres+spec*.18+.035*streak;
      col=lerp(still,col,saturate(.14+.4*current));
      float2 d=(w.xz+_Drift.xz-_Well.xy)*_Well.z;
      float daylight=smoothstep(2,14,w.y+_Drift.y);
      float direct=daylight>0?daylight*sunVisibility(w):0;
      float light=direct*(1-smoothstep(1,13,length(d*float2(.76,1))));
      spec=direct*pow(saturate(dot(reflected,_MainLightPosition.xyz)),82);
      float glint=smoothstep(.72,.94,noise(w.xz*float2(1.63,7)+float2(a,t*.33)+b*.6));
      glint*=smoothstep(.24,.65,a);
      half3 jade=lerp(half3(.037,.124,.145),half3(.115,.36,.334),light+.24*(b-.5));
      jade+=half3(.17,.21,.19)*fres+glint*(.08+.27*light)+spec*.34;
      col=lerp(jade,col,saturate(.09+current*.49+foam*.28));
      col*=lerp(half3(.28,.39,.52),half3(1,1,1),.33*daylight+.67*direct);
    }
    if(m<.5){
      if(inside){
        // Looking up, the sky is visible through the centre. At glancing
        // angles the surface reflects light back into the water.
        float rim=1-smoothstep(.51,.78,saturate(dot(view,n)));
        float ripple=smoothstep(.39,.72,.55*a+.45*b);
        float crest=smoothstep(.78,.96,sin(18*p.y+4*a+6*b+t*.8))*ripple;
        col=lerp(half3(.12,.31,.32),half3(.03,.135,.16),rim);
        col+=half3(.18,.24,.226)*(.47*ripple+.68*crest+.37*streak+.55*foam);
        alpha=.23+.52*rim+.12*ripple;
      }else{
        float bed=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)),_ZBufferParams);
        float deep=1-exp2(-.36*max(0,bed-i.pos.w));
        col=lerp(col,half3(.036,.15,.177),deep*.34);
        alpha=min(.91,.13+.49*deep+.34*fres+.24*foam+.18*spec);
      }
    }
    if(m>.5 && m<1.5){col=lerp(half3(.032,.017,.035),half3(.29,.15,.031),b)+spec+sin(float3(1,2,3)+a*14)*.047;alpha=.9;}
    if(m>1.5 && m<2.5){col=lerp(half3(.14,.018,.009),half3(2,.24,.012),smoothstep(.25,.6,b)) + smoothstep(.63,.84,c)*half3(1.8,.91,.1);alpha=1;}
    if(_Cavern>.5&&m>1.5&&m<2.5){
      // Broad rafts of cooling crust. The exposed seams drift slowly beneath them.
      float2 bed=(w.xz+_Drift.xz)*.83+float2(.014,-.021)*t;
      float heat=noise(bed*.78+.08*t);
      float fracture=facets(bed+.27*noise(bed*2.1+.062*t)).x;
      float seam=1-smoothstep(.012,.046+.115*heat,fracture);
      float molten=smoothstep(.43,.74,heat+.11*a-.067*c);
      half3 crust=lerp(half3(.032,.018,.017),half3(.23,.041,.013),b*b);
      half3 ember=lerp(half3(.51,.044,.012),half3(1.25,.29,.031),a);
      col=lerp(crust,ember,molten)+seam*half3(1.12,.263,.034)*(.52+.67*heat);
    }
    if(m>2.5 && m<3.5){col=half3(.21,.68,.013)+foam*.65+spec;alpha=.79;}
    if(m>3.5 && m<10.5)
    {
     alpha=1;
     col=half3(.78,.49,.19)*(.65+.35*hash(floor(p*150)));
     if(m>4.5){col=half3(.37,.64,.68)+spec+.15*streak;alpha=.26+fres*.5+shore*.21;}
     if(m>5.5){col=half3(.28,.32,.37)+fres*.32+spec;alpha=1;}
     if(m>6.5)col=half3(.064,.052,.06)*(.55+hash(floor(p*150)));
    }
    if(m>10.5 && m<11.5)
    {
     float2 cell=facets(p*2.6+.07*noise(p*8));
     float crack=1-smoothstep(.003,.028,cell.x);
     float glaze=smoothstep(-.08,0,t-i.state.w);
     col=lerp(col,half3(.16,.48,.78)+half3(.53,.6,.62)*(cell.y*.45+shore*.44+noise(p*9)*.44+crack*.75)+spec,glaze);
     alpha=.92;
    }
    if(m>11.5){col=m<12.5?half3(.28,.27,.26):half3(.54,.24,.095);alpha=1;}
    if(i.state.x>t)col+=half3(.025,.18,.52)*(.65+.43*sin(t*22+p.x*4));
    if(_Cavern>.5&&m<.5)col+=poolsOfLight(w)*(.055+.10*fres);
    if(_Cavern>.5)col=exploreAir(w,col,_Mist.rgb,distance(w,GetCameraPositionWS()),.72);
    return half4(col,alpha);
   }
   ENDHLSL
  }
  Pass
  {
   Name "Underwater"
   Tags { "LightMode"="BoxsandUnderwater" }
   ZTest Always ZWrite Off Cull Off
   Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex screen
   #pragma fragment fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   float4 _WaterEye;
   float4 screen(uint id:SV_VertexID):SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }
   half4 fog(float4 pos:SV_POSITION):SV_Target
   {
     float2 uv=GetNormalizedScreenSpaceUV(pos);
     float eyeZ=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
     float3 ray=ComputeWorldSpacePosition(uv,.5,UNITY_MATRIX_I_VP)-GetCameraPositionWS();
     ray=normalize(ray);
     float path=eyeZ/max(.1,dot(ray,GetViewForwardDir()));
     if(ray.y>0)path=min(path,_WaterEye.y/ray.y);
     half3 tint=lerp(half3(.032,.12,.145),half3(.095,.244,.251),saturate(.55+ray.y));
     return half4(tint,_WaterEye.x*(1-exp2(-.145*path))*.91);
   }
   ENDHLSL
  }
 }
}
