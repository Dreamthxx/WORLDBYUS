Shader "Boxsand/Entity cel"
{
    Properties { [HideInInspector] _Palette("Vertex palette",Float)=0
                 [HideInInspector] _Cutaway("Cutaway",Float)=0
                 [HideInInspector] _HitTint("Hit",Float)=0
                 _BaseMap("Color map",2D)="white" {}
                 _BaseColor("Cloth or skin",Color)=(.45,.46,.5,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Palette;
            half _Cutaway;
            half _HitTint;
            float4 _BaseMap_ST;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ CHARACTER_CUTAWAY
            #pragma target 3.5
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float _EntityCave;
            float4 _GlowPosition[8],_GlowColor[8];
            int _GlowCount;
            struct V { float4 pos:SV_POSITION; half3 normal:TEXCOORD0; half3 view:TEXCOORD1; half3 bounce:TEXCOORD2; float2 uv:TEXCOORD3; half4 tint:COLOR0; };
            V Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,half4 palette:COLOR)
            {
                float3 world=TransformObjectToWorld(p);
                V o;
                o.pos=TransformWorldToHClip(world);
                o.normal=TransformObjectToWorldNormal(n);
                o.view=GetWorldSpaceNormalizeViewDir(world);
                o.tint=lerp(half4(_BaseColor.rgb,1),palette,_Palette);
                o.tint.rgb=lerp(o.tint.rgb,half3(.95,.64,.35),_HitTint);
                o.uv=TRANSFORM_TEX(uv,_BaseMap);
                o.bounce=0;
                [loop] for(int i=0;i<_GlowCount;i++){
                    float3 toLight=_GlowPosition[i].xyz-world;
                    float r=dot(toLight,toLight);
                    half weight=saturate(1-r*_GlowPosition[i].w);
                    half diffuse=saturate(.32+.68*dot(o.normal,toLight)*rsqrt(max(.001,r)));
                    o.bounce+=_GlowColor[i].rgb*(weight*weight*diffuse);
                }
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                #if defined(CHARACTER_CUTAWAY)
                uint2 p=uint2(i.pos.xy)&3u;
                const float threshold[16]={0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5};
                clip(threshold[p.y*4+p.x]+.5-16*_Cutaway);
                #endif
                half3 n=normalize(i.normal);
                half3 v=normalize(i.view);
                // Slight fill from above keeps the silhouette legible when backlit.
                half sun=dot(n,half3(.48,.76,-.44))+.14*dot(n,v);
                half penumbra=lerp(.39,clamp(fwidth(sun),.025,.11),i.tint.a);
                half band=smoothstep(-.09-penumbra,-.09+penumbra,sun);
                half light=smoothstep(.52-penumbra,.52+penumbra,sun);
                half3 tint=lerp(half3(.41,.43,.55),half3(.88,.88,.97),band);
                tint=lerp(tint,half3(1.56,1.44,1.32),light);
                tint*=lerp(half3(1,1,1),half3(.55,.68,.83),_EntityCave);
                half edge=1-smoothstep(.10,.24,abs(dot(n,v)));
                half3 color=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*i.tint.rgb*(tint+1.2*i.bounce);
                color+=edge*light*half3(.062,.065,.07);
                return half4(color,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
}
