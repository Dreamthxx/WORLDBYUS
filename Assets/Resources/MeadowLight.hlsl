#ifndef BOXSAND_MEADOW
#define BOXSAND_MEADOW
#include "Exploration.hlsl"
#include "Sunlight.hlsl"
float4 _Drift, _Mist, _Well;
float wellM(float3 p){
    if(p.y<=2)return 0;
    float daylight=smoothstep(2,14,p.y);
    if(_Well.z==0)return daylight*.975;
    float2 d=(p.xz-_Well.xy+float2(.36,.19)*(p.y-38))*_Well.z;
    return daylight*(.66+.29*(1-smoothstep(6,32,length(d)))+.05*grainM(p.xz*.12));
}
float3 litM(float3 world,float3 p,float3 n,float3 col,float shade,float sky){
    float sun=wellM(p);
    float3 light=normalize(_MainLightPosition.xyz+float3(0,.001,0));
    float up=saturate(n.y*.5+.5);
    float3 ambient=lerp(float3(.19,.145,.108),float3(.27,.357,.48),up);
    float direct=saturate(.075+.925*dot(n,light));
    float visibility=1;
    if(sun>.01)visibility=sunVisibility(world);
    float3 day=ambient+float3(1.36,1.13,.79)*direct*visibility;
    // Soft light from the passage and cool bounce on upward-facing planes.
    float rim=saturate(dot(n,float3(.52,.58,-.61))*.62+.41);
    float3 dark=lerp(float3(.057,.059,.068),float3(.148,.215,.285),up*up);
    dark+=float3(.098,.148,.20)*rim*rim;
    dark+=float3(.69,.81,.87)*sky*(.17+.83*up);
    return col*lerp(dark,day,sun)*shade;
}
// Wrapped diffuse keeps a sliver of reflected light behind the lit edge.
// The terrain grid is much finer than a lamp's radius. Interpolate
// diffuse and wet highlights across each triangle.
void localM(float3 world,float3 n,float wet,out half3 diffuse,out half3 gloss){
    diffuse=0;gloss=0;
    float3 delta=world-_Actor.xyz;
    if(_GlowCount==0||dot(delta,delta)>44*44)return;
    float3 view=GetWorldSpaceNormalizeViewDir(world);
    float3 highlight=reflect(-view,n);
    [loop] for(int j=0;j<_GlowCount;j++){
        float3 d=_GlowPosition[j].xyz-world;
        float r2=dot(d,d);
        float power=1-r2*_GlowPosition[j].w;
        if(power<=0)continue;
        float3 l=d*rsqrt(max(.0001,r2));
        float facing=saturate(.23+.77*dot(n,l));
        float shine=saturate(dot(l,highlight));
        shine*=shine;shine*=shine;shine*=shine;shine*=shine;
        half3 lamp=_GlowColor[j].rgb*power*power;
        diffuse+=lamp*(.13+1.59*facing);
        gloss+=lamp*((.018+.26*wet)*shine*facing);
    }
}
float3 airM(float3 world,float3 p,float3 col){
    float dist=distance(world,GetCameraPositionWS());
    return exploreAir(world,col,_Mist.rgb,dist,0);
}
#endif
