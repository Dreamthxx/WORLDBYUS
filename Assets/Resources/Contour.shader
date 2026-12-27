Shader "Hidden/Boxsand/Contour"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Front ZWrite Off ZTest LEqual
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vert(float3 positionOS:POSITION,float3 normalOS:NORMAL,float3 shell:TEXCOORD2):SV_POSITION
            {
                float3 world=TransformObjectToWorld(positionOS);
                float3 normal=TransformObjectToWorldNormal(dot(shell,shell)>.5?shell:normalOS);
                float4 clip=TransformWorldToHClip(world);
                // Scale the shell with perspective, limiting its physical thickness
                // to keep a fine stroke at long range.
                float width=min(.020, .0053*max(clip.w,0)/abs(UNITY_MATRIX_P._m11));
                return TransformWorldToHClip(world+normal*width);
            }
            half4 Frag():SV_Target { return half4(.010,.008,.011,1); }
            ENDHLSL
        }
        // The mantle is an open sheet. Its bottom and two front edges have
        // no back-facing strip to expose when the shell is expanded.
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual Offset -1, -1
            ColorMask RGB
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Hem
            #pragma fragment Stitch
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _ClothGrid;
            struct V { float4 pos:SV_POSITION; float2 grid:TEXCOORD0; };
            V Hem(float3 p:POSITION,uint id:SV_VertexID)
            {
                uint cols=(uint)_ClothGrid.x;
                V o;
                o.pos=TransformObjectToHClip(p);
                o.grid=float2(id%cols,id/cols);
                return o;
            }
            half4 Stitch(V input):SV_Target
            {
                float2 edge=_ClothGrid.xy-1-input.grid;
                edge.x=min(input.grid.x,edge.x);
                float2 px=edge/max(fwidth(input.grid),.0001);
                float alpha=saturate(.5+_ScaledScreenParams.y*.00165-min(px.x,px.y));
                return half4(.010,.008,.011,.87*alpha);
            }
            ENDHLSL
        }
    }
}
