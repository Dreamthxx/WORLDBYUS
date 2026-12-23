Shader "Boxsand/Club wake"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; };
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                o.clip=TransformObjectToHClip(p);
                o.uv=uv;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                half t=saturate(i.uv.x), y=i.uv.y;
                half ridge=smoothstep(.52,.82,y);
                half edge=1-smoothstep(.84,1,y);
                half3 clay=lerp(half3(.23,.16,.12),half3(.94,.79,.54),ridge);
                half alpha=t*edge*(.39*y+.52*ridge);
                return half4(clay,alpha);
            }
            ENDHLSL
        }
    }
}
