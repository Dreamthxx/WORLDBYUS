#ifndef BOXSAND_SUNLIGHT
#define BOXSAND_SUNLIGHT
// Project along the sun onto the horizontal plane at the middle of the forest.
float4 _SunMap;
float2 sunUV(float3 world){
    return (world.xz-_SunMap.xy-float2(.41955,-.72668)*(world.y-_SunMap.z))/96+.5;
}
TEXTURE2D(_Canopy);
SAMPLER(sampler_Canopy);
float sunVisibility(float3 world){
    if(_SunMap.w==0)return 1;
    float2 uv=sunUV(world);
    float2 edge=abs(uv-.5);
    float fade=1-smoothstep(.39,.495,max(edge.x,edge.y));
    float h=SAMPLE_TEXTURE2D_LOD(_Canopy,sampler_Canopy,uv,0).r;
    return 1-.87*fade*smoothstep(.14,.58,h-(world.y-_SunMap.z));
}
#endif
