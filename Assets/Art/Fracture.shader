Shader "Boxsand/Fracture"
{
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass
  {
   Tags {"LightMode"="UniversalForwardOnly"}
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   struct O {float4 pos:SV_POSITION; float3 w:TEXCOORD0; half3 n:TEXCOORD1; half4 material:COLOR;};
   O Vert(float3 p:POSITION,float3 normal:NORMAL,half4 c:COLOR)
   {
    O o;
    o.w=TransformObjectToWorld(p);
    o.pos=TransformWorldToHClip(o.w);
    o.n=TransformObjectToWorldNormal(normal);
    o.material=c;
    return o;
   }
   float seam(float d,float width)
   {
    return saturate((width-abs(frac(d+.5)-.5))/max(.001,fwidth(d))+.5);
   }
   half4 Frag(O i):SV_Target
   {
    float3 w=i.w;
    half scar=smoothstep(.06,.8,i.material.r);
    half wood=step(.5,i.material.g);
    half3 flatNormal=normalize(cross(ddy(w),ddx(w)));
    half3 n=normalize(lerp(i.n,flatNormal,scar*.83));
    float2 p=abs(n.y)>.65?w.xz:abs(n.x)>.65?w.zy:w.xy;
    half3 stone=lerp(half3(.49,.52,.55),half3(.77,.79,.8),saturate(w.y*2));
    half grid=max(seam(p.x*.5,.004),seam(p.y*.5,.004));
    stone*=1-grid*.36;
    half stripe=step(.12,w.y)*step(w.y,.31)+step(3.43,w.y)*step(w.y,3.57);
    stone=lerp(stone,half3(.95,.24,.047),stripe);
    half marker=seam((length(w.xy-float2(0,1.72))-.66)/4,.008)*step(2.92,w.z)*step(w.z,3.02)*step(abs(w.x),2);
    stone=lerp(stone,half3(.97,.22,.036),marker);
    if(i.material.a<.5)stone=half3(.81,.84,.86)*(1-grid*.12);
    half3 plank=lerp(half3(.39,.17,.066),half3(.67,.36,.145),.5+.5*sin(17*floor(p.x*4.2)+.09*sin(90*p.y)));
    plank*=1-.48*max(seam(p.x*4.2,.015),seam(p.y/1.2,.012));
    half3 surface=lerp(stone,plank,wood);
    half3 core=lerp(half3(.19,.209,.23),half3(.245,.148,.093),step(.5,i.material.b));
    core=lerp(core,half3(.224,.089,.028),wood);
    surface=lerp(surface,core,scar);
    Light sun=GetMainLight(TransformWorldToShadowCoord(w));
    half3 light=SampleSH(n)+sun.color*(saturate(dot(n,sun.direction))*sun.shadowAttenuation*.31831);
    return half4(surface*max(light,.16),1);
   }
   ENDHLSL
  }
  Pass
  {
   Name "ShadowCaster"
   Tags {"LightMode"="ShadowCaster"}
   ZWrite On
   ZTest LEqual
   ColorMask 0
   HLSLPROGRAM
   #pragma vertex ShadowPassVertex
   #pragma fragment ShadowPassFragment
   #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
   #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
   ENDHLSL
  }
 }
}
