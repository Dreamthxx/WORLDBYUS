Shader "Hidden/Boxsand/StudioGrid"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Grid,_Radius,_Lift;
            struct V {float4 pos:SV_POSITION; float2 world:TEXCOORD0; float2 local:TEXCOORD1;};
            V Vert(float3 p:POSITION){
                V o;
                o.pos=TransformObjectToHClip(p);
                o.world=TransformObjectToWorld(p).xz;
                o.local=o.world-TransformObjectToWorld(float3(0,0,0)).xz;
                return o;
            }
            float gridLine(float2 uv){
                float2 d=abs(frac(uv-.5)-.5)/max(fwidth(uv),.0001);
                return 1-smoothstep(.1,1,min(d.x,d.y));
            }
            half4 Frag(V i):SV_Target{
                float r=length(i.local);
                float fade=1-smoothstep(1.2,8,r);
                float grid=(.055*gridLine(i.world*4)+.08*gridLine(i.world))*_Grid;
                float shadow=exp(-3*r*r/(_Radius*_Radius))/(1+_Lift*4);
                float3 horizon=float3(.27384,.33034,.34239);
                return half4(lerp(horizon,float3(.43,.465,.46)*(1-grid-.47*shadow),fade),1);
            }
            ENDHLSL
        }
    }
}
