Shader "Boxsand/Daylight"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (.86,.95,1,1)
        _Sky ("Sky", Color) = (.19,.59,.92,1)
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
            struct Varyings { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };
            half4 _Horizon, _Sky;
            Varyings Vert(float4 pos : POSITION)
            {
                Varyings output;
                output.position = TransformObjectToHClip(pos.xyz);
                output.direction = pos.xyz;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                half t = saturate(1 - exp(-4 * max(0, direction.y + .045)));
                half3 color = lerp(_Horizon.rgb, _Sky.rgb, t);
                float sun = saturate(dot(direction, normalize(float3(-.5,.52,.85))));
                color += half3(1,.84,.48) * (.35 * pow(sun, 22) + 4 * smoothstep(.997,.9976,sun));
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
