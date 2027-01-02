Shader "Boxsand/Giant kitchen"
{
    Properties {
        _Surface("Surface",Float)=0
        _Cut("Cut origin and axis",Vector)=(0,0,1,0)
        _Feet("Feet",Vector)=(0,0,0,0)
        _Blade("Blade",Vector)=(0,0,0,0)
        _Tip("Tip",Vector)=(0,0,0,0)
        _Other("Left heel",Vector)=(0,0,0,0)
        _End("Left tip",Vector)=(0,0,0,0)
        _Heat("Burner",Float)=0
        _Windup("Raised blade",Float)=0
        _Age("Chip flight",Float)=0
        _Release("Release grip",Float)=0
        _Scowl("Brow tension",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Feet,_Blade,_Tip,_Other,_End,_Cut;
                float _Surface,_Heat,_Windup,_Age,_Scowl,_Release;
            CBUFFER_END
            struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half3 tint:COLOR; float3 local:TEXCOORD2; };
            V Vert(float3 p:POSITION,float3 n:NORMAL,half4 colour:COLOR,float3 relaxed:TEXCOORD1,float3 normal:TEXCOORD2)
            {
                V o;
                if(_Release>0){
                    p=lerp(p,relaxed,_Release);
                    n=lerp(n,normal,_Release);
                }
                if(_Scowl>0){
                    float brow=saturate(1-abs(p.y-.13)*32)*saturate(1-abs(p.x)*9);
                    float tension=brow*_Scowl*smoothstep(.09,.146,p.z);
                    p.y-=.017*tension;
                    p.z+=.013*tension;
                    n.y-=.24*tension;
                    colour.rgb*=1-.21*tension;
                }
                if(_Surface==6){
                    float speed=frac(colour.r*17.8);
                    p.y+=_Age*(4+speed*7-18*_Age);
                    p.z+=sign(p.z)*_Age*(2+speed*5);
                    p.x+=_Age*(speed-.45)*4;
                }
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.tint=colour.rgb;
                o.local=p;
                return o;
            }
            float EdgeLight(float3 p,float3 heel,float3 tip)
            {
                float2 axis=tip.xz-heel.xz;
                float a=saturate(dot(p.xz-heel.xz,axis)/max(.01,dot(axis,axis)));
                float d=length(p.xz-heel.xz-axis*a);
                float gap=max(0,lerp(heel.y,tip.y,a)-p.y);
                float edge=(1-smoothstep(.19,1.18+.14*gap,d))/(1+.13*gap);
                return (1-.7*edge)*(1-.46*_Windup*(1-smoothstep(.6,4.7,d)));
            }
            half4 Frag(V i):SV_Target
            {
                float3 v=_WorldSpaceCameraPos-i.world;
                float dist=length(v);
                v/=max(.001,dist);
                half3 n=normalize(i.normal);
                if(dot(n,v)<0)n=-n;
                half sun=dot(n,half3(-.52,.74,-.42))+.09*dot(n,v);
                half3 lum=lerp(half3(.33,.395,.51),half3(.85,.85,.89),smoothstep(-.19,.09,sun));
                lum=lerp(lum,half3(1.4,1.29,1.13),smoothstep(.46,.6,sun));
                half rim=1-smoothstep(.03,.33,abs(dot(n,v)));
                half3 c=i.tint*lum+.027*rim;
                if(_Surface==6)clip(i.local.y);
                if(_Surface==9){
                    float2 plank=abs(_Cut.xy+i.local.x*_Cut.zw+i.local.z*float2(-_Cut.w,_Cut.z));
                    clip(float2(plank.y>10?17.56:17.96,11.97)-plank);
                    c=i.tint*.39;
                }
                if(_Surface>0.5 && _Surface<2.5){
                    float2 p=i.local.xz;
                    float2 d=i.world.xz-_Feet.xz;
                    float h=max(0,_Feet.y-i.world.y);
                    float shadow=saturate(1-dot(d,d*float2(1.5,2.6))/(.33+.19*h));
                    c*=1-.62*shadow/(1+.4*h);
                    if(_Surface<1.5){
                        c*=EdgeLight(i.world,_Blade.xyz,_Tip.xyz)*EdgeLight(i.world,_Other.xyz,_End.xyz);
                        float grain=p.y*11.0+.67*sin(.91*p.x+p.y)+.56*sin(p.x*.37+2*p.y);
                        c*=.92+.044*sin(grain)+.019*sin(grain*3.7)+.015*cos(9*p.x+grain*18);
                        c*=1-.32*smoothstep(6,18,length(p*float2(.92,1.3)));
                        // Cool patches of shade from the high window mullions.
                        float stripe=p.x-.51*p.y;
                        c*=lerp(half3(.73,.79,.91),half3(1.04,1,.97),smoothstep(.02,.37,sin(stripe*.42)+.35));
                    }else{
                        float r=length(p);
                        c+=half3(.12,.047,.011)*_Heat*smoothstep(10,16,r);
                        c+=.002*sin(r*18);
                        c+=half3(.104,.085,.066)*(1-smoothstep(0,12,r));
                        c+=half3(.055,.056,.042)*smoothstep(.37,.99,n.x-.74*n.z);
                    }
                }
                if(_Surface==0)c*=half3(.084,.116,.15);
                if(_Surface==5){
                    float hot=saturate((i.tint.r-i.tint.b)*5)*_Heat;
                    c=c*.19+half3(.78,.219,.032)*hot*(.86+.14*sin(i.local.x*4+_Time.y*12));
                }
                if(_Surface==3){
                    c+=half3(.07,.089,.105)*smoothstep(.27,.9,sin(i.local.x*.79+.35*i.local.y));
                }
                // A cold light from high on the left separates the cook from the recess.
                float fog=.79*smoothstep(23,99,dist);
                half3 air=lerp(half3(.006,.01,.021),half3(.034,.052,.083),saturate(.24-v.y));
                if(_Surface==0){
                    float2 lightWell=(i.local.xy-float2(-9,41))*float2(.024,.033);
                    air+=half3(.047,.074,.097)*saturate(1-dot(lightWell,lightWell));
                }
                if(_Surface==7){
                    float glow=smoothstep(.48,.75,i.tint.r);
                    c=lerp(.18*c,i.tint*.85,glow);
                    fog*=lerp(.71,.38,glow);
                }else if(_Surface==8){
                    float seam=1-smoothstep(0,14,abs(i.local.x));
                    c*=half3(.38,.36,.39)+.14*seam;
                    c+=half3(.21,.105,.045)*seam*max(0,-n.z)*.23;
                    fog*=.51;
                }
                if(_Surface==4){
                    float3 at=i.world-_Feet.xyz;
                    half key=dot(n,half3(-.72,.64,-.28));
                    half band=smoothstep(-.20,.12,key);
                    half3 cloth=lerp(half3(.117,.141,.21),half3(.33,.396,.493),band);
                    cloth=lerp(cloth,half3(.72,.8,.86),smoothstep(.51,.62,key));
                    float under=saturate(1-abs(at.x)*.06)*smoothstep(5,14,at.y)*(1-smoothstep(14,19,at.y));
                    float embers=saturate((19-at.y)*.052);
                    float edgeLight=saturate(.5+.5*n.x)*smoothstep(.24,.76,n.x);
                    float shade=smoothstep(-12,14,at.x-.34*at.y);
                    // Less abrupt terminator on the continuous facial planes.
                    half skin=smoothstep(.07,.12,i.tint.r-i.tint.b)*smoothstep(16,21,at.y);
                    cloth=lerp(cloth,half3(.154,.161,.20)+half3(.54,.55,.57)*smoothstep(-.29,.78,key),skin*.71);
                    c=i.tint*cloth*(1-.57*under)*(1-.47*shade);
                    c+=half3(.022,.034,.05)*edgeLight*saturate(1-at.z*.018);
                    c+=half3(.038,.017,.008)*embers*saturate(.15-n.y);
                    c+=half3(.07,.103,.13)*rim*saturate(.21+key);
                    float backlit=smoothstep(47,96,i.world.z);
                    c=c*(1-.72*backlit)+half3(.44,.24,.11)*rim*backlit;
                    fog*=.32;
                }else if(_Surface==1){
                    // Keep a pool of warmer light around the robe and the cutting edge.
                    float pool=1-smoothstep(1,16,length(i.local.xz*float2(.95,1.1)+float2(1,3)));
                    c*=lerp(half3(.145,.18,.235),half3(.49,.49,.51),pool);
                }else if(_Surface==2){
                    c*=half3(.62,.58,.57);
                }else if(_Surface==3){
                    c*=half3(.42,.54,.7);
                    c+=half3(.19,.24,.29)*smoothstep(6.3,6.95,-i.local.y);
                }
                return half4(lerp(c,air,fog),1);
            }
            ENDHLSL
        }
    }
}
