Shader "Boxsand/Body impact"
{
    Properties { _Size("Size",Float)=1 _Phase("Phase",Float)=0 _Accent("Accent",Color)=(1,.5,.25,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SpellAir.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Size, _Phase;
                half4 _Accent;
            CBUFFER_END
            struct V { float4 clip:SV_POSITION; half4 color:COLOR; half3 uv:TEXCOORD0; };
            V Vert(float3 drift:POSITION,float2 corner:TEXCOORD0,float2 kind:TEXCOORD1)
            {
                V o;
                float r=kind.y;
                float delay=kind.x<.5?.085+.11*r:kind.x>2.5?.09*r:0;
                float t=saturate((_Phase-delay)/(1-delay));
                float3 velocity=TransformObjectToWorldDir(drift,false);
                float3 origin=TransformObjectToWorld(float3(0,0,0));
                float3 delta=velocity*_Size*(.012+.46*t*(1-.55*t));
                float2 extent;
                half3 warm=half3(.94,.82,.60);
                half3 tint=lerp(warm,_Accent.rgb,.44);
                half alpha,hardness=0;
                if(kind.x<.5){
                    delta.y+=.14*t;
                    extent=float2(.16,.124)*(.72+r+t*1.8);
                    tint=lerp(half3(.24,.19,.145),tint,.26);
                    alpha=.31*(1-smoothstep(.05,.88,t));
                }else if(kind.x<1.5){
                    extent=float2(.34,.28)*(1+t);
                    alpha=.74*(1-smoothstep(0,.31,t));
                }else if(kind.x<2.5){
                    extent=float2(.25,.048)*(1-t);
                    tint=lerp(warm,tint,.34);
                    alpha=.88*(1-smoothstep(0,.22,t));
                }else{
                    delta.y+=.28*t-.68*t*t;
                    velocity.y+=.56-2.3*t;
                    float life=saturate(t*(1.02+r*.78));
                    extent=float2(.024+.095*max(0,1-4*t),.012)*(1-.63*life)*(.75+r*.58);
                    hardness=.58;
                    tint=lerp(tint,warm,r*.86);
                    alpha=.92*(1-smoothstep(.23,1,life));
                }
                float3 center=TransformWorldToView(origin+delta);
                center+=normalize(-center)*.43*(1-smoothstep(.04,.78,t));
                float2 axis=mul((float3x3)UNITY_MATRIX_V,velocity).xy;
                axis=dot(axis,axis)>.0001?normalize(axis):float2(1,0);
                center.xy+=_Size*(axis*extent.x*corner.x+float2(-axis.y,axis.x)*extent.y*corner.y);
                o.clip=mul(UNITY_MATRIX_P,float4(center,1));
                o.uv=half3(corner,hardness);
                if(delay>0)alpha*=smoothstep(0,.085,t);
                o.color=half4(spellAtmosphere(tint,spellVeil(-center.z)),alpha);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                half d=dot(i.uv.xy,i.uv.xy);
                half falloff=saturate(1-d);
                half opacity=lerp(falloff*falloff,smoothstep(0,.54h,falloff),i.uv.z);
                return half4(i.color.rgb,i.color.a*opacity);
            }
            ENDHLSL
        }
    }
}
