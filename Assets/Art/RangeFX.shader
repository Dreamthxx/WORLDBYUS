Shader "Boxsand/Range FX"
{
 Properties {
   _Kind("Effect",Float)=0
   _Return("Return",Float)=0
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Kind, _Return;
   CBUFFER_END
   struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR;};
   V vert(float3 p:POSITION,float2 uv:TEXCOORD0,half4 c:COLOR)
   {
    V o; o.pos=TransformObjectToHClip(p);o.uv=uv;o.tint=c;return o;
   }
   float hash(float2 v)
   {
    float3 a=frac(v.xyx*.1031);
    a+=dot(a,a.yzx+33.33);
    return frac((a.x+a.y)*a.z);
   }
   float noise(float2 p)
   {
    float2 i=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
   }
   half4 frag(V i):SV_Target
   {
    float2 p=i.uv*2-1;
    if(_Kind>2.5)
    {
     float2 a=abs(p);
     float edge=max(a.x,a.y);
     float border=smoothstep(.95,.99,edge);
     float arrow=abs(p.y+.12+a.x*.8-.21*round((p.y+.12+a.x*.8)/.21));
     float glyph=(1-smoothstep(.02,.035,arrow))*step(a.x,.16)*step(abs(p.y+a.x*.8-.09),.265);
     float scan=pow(saturate(1-abs(frac(i.uv.y-_Time.y*.28)-.5)*6),4);
     half3 color=lerp(half3(.025,.53,.53),half3(.99,.32,.05),_Return);
     return half4(lerp(color*.48,color*1.7,border+scan*.75)+glyph, saturate(.23+edge*edge*.28+border+glyph+scan*.17));
    }
    if(_Kind<.5)
    {
     float y=i.uv.y;
     float t=_Time.y+19*i.tint.r;
     float2 q=i.uv*float2(4.5,3)-float2(.51*t,4*t);
     float a=noise(q),b=noise(q*2.1+float2(1.1*t,-1.3*t));
     float x=p.x+.53*(a-.5)+.19*(b-.5)+sin(6*y+4*t)*y*.27;
     float d=1-abs(x)*(1.56+2.3*y)-y*y*.97+(a-.5)*.92+(b-.5)*.46;
     float h=saturate(d-.25*y);
     half3 col=lerp(half3(.42,.088,.021),half3(1.08,.379,.066),smoothstep(.02,.59,h));
     col+=smoothstep(.55,.94,h)*half3(.28,.47,.29);
     return half4(col,(smoothstep(-.14,.26,d)+.19*saturate(d+.5))*smoothstep(0,.28,y)*(1-smoothstep(.7,1,y))*i.tint.a*.68);
    }
    float alpha=saturate(1-dot(p,p));
    return _Kind<1.5 ? half4(.065,.055,.047,alpha*noise(p*2.2-_Time.y)*i.tint.a*.48) :
     half4(1.28,.73,.27,alpha*i.tint.a);
   }
   ENDHLSL
  }
 }
}
