#ifndef BOXSAND_EXPLORATION
#define BOXSAND_EXPLORATION
TEXTURE2D(_WorldGrain);
SAMPLER(sampler_WorldGrain);
float grainM(float2 p){
    float2 f=frac(p);
    float2 coord=floor(p)+f*f*(3-2*f);
    return SAMPLE_TEXTURE2D_LOD(_WorldGrain,sampler_WorldGrain,(coord+.5)/256,0).r;
}
TEXTURE3D(_Survey);
SAMPLER(sampler_Survey);
float4 _SurveyOrigin, _Actor;
float4 _GlowPosition[8],_GlowColor[8];
int _GlowCount;
float3 poolsOfLight(float3 world){
    float3 light=0;
    float3 delta=world-_Actor.xyz;
    if(dot(delta,delta)>44*44)return 0;
    [loop] for(int j=0;j<_GlowCount;j++){
        float3 d=world-_GlowPosition[j].xyz;
        float power=saturate(1-dot(d,d)*_GlowPosition[j].w);
        light+=_GlowColor[j].rgb*power*power;
    }
    return light;
}
float3 exploreAir(float3 world,float3 col,float3 mist,float dist,float preserve){
    float3 uv=(world-_SurveyOrigin.xyz)*_SurveyOrigin.w;
    float memory=SAMPLE_TEXTURE3D_LOD(_Survey,sampler_Survey,saturate(uv),0).r;
    float away=distance(world,_Actor.xyz);
    // Observing a distant slope is not a visit. The fade also hides the outer
    // edge of the rolling 3D texture before the next streaming boundary.
    float visited=smoothstep(.06,.93,memory)*(1-smoothstep(48,57,away));
    // Visibility only. Keep survey memory and simulation in real metres.
    float sight=away/1.9;
    float veil=(1-visited)*smoothstep(10,25,sight);
    float luma=dot(col,float3(.24,.65,.11));
    float3 cool=lerp(col,luma*float3(.88,.94,1),.50);
    float3 haze=lerp(float3(.047,.095,.115),mist*.29,.44);
    // Keep the far silhouettes of an unvisited vaulted room readable.
    float3 veiled=lerp(cool,haze,lerp(.32,.60,_Actor.w));
    col=lerp(col,veiled,veil*(1-.40*max(preserve,smoothstep(.34,.73,luma))));
    // Light scattering itself must recede along familiar routes. A shared
    // near-distance fog would wash them out again, regardless of the veil.
    float surface=_Actor.w;
    // Converge to opaque air before the existing terrain streaming boundary.
    dist=lerp(dist/1.9,dist,smoothstep(48,64,dist));
    float caveFog=.4*smoothstep(19,53,dist)+.6*smoothstep(46,64,dist);
    float unfamiliar=lerp(caveFog,smoothstep(14,53,dist),surface)*smoothstep(10,15,sight);
    float familiar=.09*smoothstep(17,38,dist)+.91*smoothstep(39,63,dist);
    float3 air=lerp(mist*float3(.54,.66,.72),mist,smoothstep(23,55,dist));
    // Keep the last metres of the fade behind the familiar part of a gallery.
    familiar=lerp(min(familiar,caveFog*.68+.32*smoothstep(48,64,dist)),familiar,surface);
    return lerp(col,air,lerp(unfamiliar,familiar,visited));
}
#endif
