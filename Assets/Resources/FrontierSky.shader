Shader "Boxsand/Frontier Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (.73,.835,.87,1)
        _Daylight ("Daylight", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half4 _Horizon;
            half _Daylight;
            struct Output { float4 clip:SV_POSITION; float3 direction:TEXCOORD0; };
            Output Vert(float3 p:POSITION)
            {
                Output o;
                o.clip=TransformObjectToHClip(p);
                o.direction=p;
                return o;
            }
            float hashSky(float2 p)
            {
                float3 a=frac(p.xyx*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float skyNoise(float2 p)
            {
                float2 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hashSky(i),hashSky(i+float2(1,0)),f.x),
                            lerp(hashSky(i+float2(0,1)),hashSky(i+1),f.x),f.y);
            }
            half4 Frag(Output i):SV_Target
            {
                float3 d=normalize(i.direction);
                float y=saturate(d.y);
                if(_Daylight<=0 || y<=0)return _Horizon;
                float3 blue=lerp(float3(.19,.48,.72),float3(.064,.226,.455),smoothstep(.13,1,y));
                float3 sky=lerp(_Horizon.rgb,blue,1-exp2(-9*y));
                float sun=saturate(dot(d,normalize(_MainLightPosition.xyz+float3(0,.001,0))));
                sky+=float3(1,.88,.65)*(.10*pow(sun,9)+.32*pow(sun,116));
                sky=lerp(sky,float3(.99,.945,.79),smoothstep(.99918,.99939,sun));

                // A thin bank of high clouds, projected in direction space so
                // crossing a chunk or rebasing the world never moves the sky.
                float2 p=d.xz/(y+.11)*float2(1.65,2.65)+float2(12.4,6.9);
                float a=skyNoise(p);
                float b=skyNoise(p*2.35+5.7);
                float c=skyNoise(p*5.55-3.1);
                float detail=skyNoise(p*13.4+8.7);
                float density=.54*a+.25*b+.14*c+.07*detail;
                // Sunlit tops, a cooler underside and a thin, broken edge.
                float rim=smoothstep(.568,.604,density);
                float body=smoothstep(.60,.615,density);
                float height=skyNoise(p*2.35+5.7+float2(-.10,.18));
                float light=smoothstep(.53,.70,density+.34*(height-b)+.08*(detail-.5));
                float3 white=lerp(float3(.54,.677,.76),float3(.97,.946,.87),light);
                float clouds=(.30*rim+.70*body)*smoothstep(.06,.23,y)*(1-smoothstep(.53,.90,y));
                sky=lerp(sky,white,clouds*.93);
                return half4(lerp(_Horizon.rgb,sky,_Daylight),1);
            }
            ENDHLSL
        }
    }
}
