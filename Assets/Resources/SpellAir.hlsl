#ifndef BOXSAND_SPELL_AIR
#define BOXSAND_SPELL_AIR
// The workshop has an orthographic camera and a separate environment.
// In the field, let the horizon soften distant light without a screen pass.
float4 _SpellAir;
float _EntityCave;
float spellVeil(float depth){
    return _SpellAir.w*(1-unity_OrthoParams.w)*(.085+.76*smoothstep(17,59,depth));
}
half3 spellAtmosphere(half3 ink,float veil){
    half3 air=_SpellAir.rgb;
    float luminance=dot(ink,half3(.24,.65,.11));
    float shade=1-saturate(luminance*1.7);
    half3 local=ink*lerp(half3(1,1,1),half3(.65,.77,.93),shade*_EntityCave);
    return lerp(ink,lerp(local,air,veil*(.73+.27*shade)),saturate(veil*14));
}
#endif
