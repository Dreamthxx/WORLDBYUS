Shader "Boxsand/Midnight"
{
 SubShader
 {
  Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Varyings{float4 pos:SV_POSITION;float3 d:TEXCOORD0;};
   Varyings vert(float3 p:POSITION){ Varyings o; o.pos=TransformObjectToHClip(p); o.d=p; return o; }
   half4 frag(Varyings i):SV_Target
   {
    float3 d=normalize(i.d);
    float y=abs(d.y+.045);
    float3 c=lerp(float3(.008,.009,.045),float3(.15,.079,.236),exp(-y*6.8));
    c+=float3(.025,.085,.13)*exp(-y*8)*(1+sin(d.x*5+d.z*6))*.5;
    float3 axis=normalize(float3(.29,.157,1));
    float a=distance(d,axis);
    float crescent=(1-smoothstep(.073,.075,a))*smoothstep(.061,.063,distance(d,normalize(axis+float3(.022,.023,0))));
    c+=float3(.37,.78,1)*(crescent*2.7+.24*exp(-a*11));
    float3 grid=d*106;
    float s=frac(sin(dot(floor(grid),float3(39.33,22.76,66.19)))*415.179);
    c+=float3(.57,.76,1)*smoothstep(.91,.98,s)*(1-smoothstep(.035,.126,length(frac(grid)-.5)));
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}
