#ifndef BOXSAND_MEADOW
#define BOXSAND_MEADOW
float4 _Drift, _Actor, _Mist;
float hashM(float2 p){
    float3 a=frac(p.xyx*.1031);
    a+=dot(a,a.yzx+33.33);
    return frac((a.x+a.y)*a.z);
}
float grainM(float2 p){
    float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
    return lerp(lerp(hashM(i),hashM(i+float2(1,0)),f.x),
        lerp(hashM(i+float2(0,1)),hashM(i+1),f.x),f.y);
}
float wellM(float3 p){
    float2 d=p.xz-float2(6.5,23.5)+float2(.36,.19)*(p.y+10);
    float pool=1-smoothstep(6,17,length(d*float2(.68,1)));
    float second=1-smoothstep(1,12,length(p.xz-float2(6,9)));
    float rear=1-smoothstep(0,11,length(p.xz-float2(4,45)));
    return saturate(pool+second*.54+rear*.45+smoothstep(-8,4,p.y));
}
float3 litM(float3 p,float3 col,float normal,float shade){
    float sun=wellM(p);
    float3 bounce=lerp(float3(.185,.255,.33),float3(.384,.43,.41),sun);
    return col*(bounce+max(0,normal)*float3(1.12,1,.68)*sun)*shade;
}
float3 airM(float3 world,float3 p,float3 col){
    float dist=distance(world,GetCameraPositionWS());
    float f=smoothstep(13,67,dist);
    float3 air=lerp(float3(.065,.132,.154),_Mist.rgb,smoothstep(14,58,dist));
    float2 sun=(p.xz-float2(6.5,23.5))+float2(.36,.19)*(p.y+10);
    float beam=saturate(1-length(sun*float2(.69,1))*.0625);
    float veil=smoothstep(4,34,dist)*beam;
    air+=float3(.19,.175,.12)*veil;
    return lerp(col,air,saturate(f*1.12+.068*saturate(dist*.07)))+float3(.075,.064,.034)*veil;
}
#endif
