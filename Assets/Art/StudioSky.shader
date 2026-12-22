Shader "Boxsand/Studio Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (.95,.96,.97,1)
        _Zenith ("Zenith", Color) = (.64,.7,.75,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half4 _Horizon, _Zenith;
            struct Output {float4 clip:SV_POSITION;float3 direction:TEXCOORD0;};
            Output Vert(float3 p:POSITION)
            {
                Output o;
                o.clip=TransformObjectToHClip(p);
                o.direction=p;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                return lerp(_Horizon,_Zenith,smoothstep(0,.68,normalize(i.direction).y));
            }
            ENDHLSL
        }
    }
}
