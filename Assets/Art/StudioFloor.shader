Shader "Boxsand/Studio Floor"
{
    Properties
    {
        _Floor ("Concrete", Color) = (.77,.79,.8,1)
        _Mark ("Markings", Color) = (.42,.46,.49,1)
        _Paint ("White paint", Color) = (1,1,1,1)
        _Spacing ("Tile width", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Floor, _Mark, _Paint;
                float _Spacing;
            CBUFFER_END
            struct Output { float4 clip:SV_POSITION; float3 worldPos:TEXCOORD0; float fog:TEXCOORD1; };
            Output Vert(float3 p:POSITION)
            {
                Output o;
                o.worldPos = TransformObjectToWorld(p);
                o.clip = TransformWorldToHClip(o.worldPos);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            float stroke(float d, float radius, float aa)
            {
                return saturate((radius-abs(d))/aa+.5) * saturate(2*radius/aa);
            }
            half4 Frag(Output i):SV_Target
            {
                float2 p = i.worldPos.xz;
                float r = length(p);
                float aa = max(fwidth(r),.001);
                float2 seam = abs(frac(p/max(_Spacing,.1)+.5)-.5)*_Spacing;
                float grid = max(stroke(seam.x,.006,max(fwidth(p.x),.001)),stroke(seam.y,.006,max(fwidth(p.y),.001)));
                half3 surface = lerp(_Floor.rgb, _Mark.rgb, grid*.59);
                float border = smoothstep(10.98,11.02,r);
                surface *= 1-.19*border;
                float rad = atan2(p.x,p.y)/6.2831853;
                float sectors = abs(frac(rad*8+.5)-.5);
                float ticks = abs(frac(rad*96+.5)-.5);
                float mark = stroke(r-8.3,.023,aa) + stroke(r-3.1,.026,aa);
                mark += stroke(r-8.51,.12,aa)*stroke(ticks,.051,aa*2);
                mark += stroke(r-8.65,.26,aa)*stroke(sectors,.009,aa*.18);
                mark += stroke(r-11,.075,aa);
                surface = lerp(surface, _Mark.rgb, saturate(mark)*.84);
                float lines = stroke(r-8.15,.061,aa) + stroke(r-3.24,.037,aa);
                lines += stroke(r-5.95,.037,aa)*step(.19,abs(frac(rad*56)-.5));
                lines += stroke(r-.74,.05,aa);
                lines += stroke(min(abs(p.x),abs(p.y)),.048,aa)*stroke(r,.39,aa);
                surface = lerp(surface, _Paint.rgb, saturate(lines));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.worldPos));
                half3 lit = SampleSH(half3(0,1,0)) + sun.color * saturate(sun.direction.y)*sun.shadowAttenuation*.31831;
                return half4(MixFog(surface*lit,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
