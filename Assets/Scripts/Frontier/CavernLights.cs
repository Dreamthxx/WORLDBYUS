using Boxsand.Environment;
using Boxsand.Magic;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    internal sealed partial class CavernStream
    {
        // A fixed light budget independent of the number of decorative meshes.
        // Keep positions relative to the chunk; recentering cannot strand a light.
        const int Capacity=8;
        readonly Vector4[] positions=new Vector4[Capacity],colors=new Vector4[Capacity];
        readonly GlowKind[] kinds=new GlowKind[Capacity];
        readonly float[] distances=new float[Capacity];
        int lightCount;
        float nextEmission;
        int lastLightRevision=-1;
        Vector3 lastLightEye;
        internal int LightCount=>lightCount;
        void Consider(Glow light,Vector3 origin,Vector3 actor)
        {
            var p=origin+light.local;
            float d=(p-actor).sqrMagnitude;
            if(d>34*34)return;
            if(light.kind is GlowKind.Spore or GlowKind.Quartz)d*=1.65f;
            if(lightCount==Capacity&&distances[Capacity-1]<=d)return;
            int i=lightCount<Capacity?lightCount++:Capacity-1;
            while(i>0&&distances[i-1]>d){
                distances[i]=distances[i-1];positions[i]=positions[i-1];kinds[i]=kinds[i-1];i--;
            }
            distances[i]=d;positions[i]=p;kinds[i]=light.kind;
        }
        void SelectLights(Vector3 actor,bool emit,FlowEffects spray)
        {
            lightCount=0;
            foreach(var slot in order){
                if(slot.lights.Count==0&&!slot.lava.HasValue&&!(emit&&slot.steam.HasValue))continue;
                var pos=(Vector3)(slot.id*N-data.anchor)*Step;
                if((pos+Vector3.one*8-actor).sqrMagnitude>49*49)continue;
                if(emit&&slot.steam.HasValue){
                    var pool=pos+slot.steam.Value;
                    if((pool-actor).sqrMagnitude<22*22)spray.Cloud(pool,Medium.Steam);
                }
                foreach(var light in slot.lights)Consider(light,pos,actor);
                if(slot.lava.HasValue)Consider(slot.lava.Value,pos,actor);
            }
        }
        internal void Illuminate(Vector3 actor,ParticleSystem flames,FlowEffects spray,WorldAcoustics audio,SpellWorld world)
        {
            float now=Time.time;
            bool emit=now>=nextEmission;
            if(emit)nextEmission=now+.09f;
            if(emit||lastLightRevision!=Revision||(actor-lastLightEye).sqrMagnitude>.16f){
                lastLightRevision=Revision;lastLightEye=actor;
                SelectLights(actor,emit,spray);
            }
            for(int i=0;i<lightCount;i++){
                Vector3 p=positions[i];
                var kind=kinds[i];
                bool fire=kind is GlowKind.Camp or GlowKind.Torch or GlowKind.Boiler;
                var light=kind switch{
                    GlowKind.Spore=>new Vector4(.072f,.44f,.36f,4.5f),
                    GlowKind.Quartz=>new Vector4(.16f,.31f,.68f,5f),
                    GlowKind.Molten=>new Vector4(1.24f,.27f,.042f,10f),
                    GlowKind.Vent=>new Vector4(.9f,.22f,.041f,4.7f),
                    GlowKind.Camp=>new Vector4(1.21f,.58f,.2f,7.5f),
                    GlowKind.Boiler=>new Vector4(.84f,.33f,.102f,5f),
                    GlowKind.Torch=>new Vector4(1.05f,.46f,.116f,6.5f),
                    _=>new Vector4(1.14f,.718f,.305f,7.8f)
                };
                positions[i].w=1/(light.w*light.w);
                float fade=Mathf.Clamp01((34*34-distances[i])/400);
                if(p.y+data.anchor.y*Step>DepthBands.FirstCeiling)fade*=.39f;
                colors[i]=light*(fade*(fire?1+.083f*Mathf.Sin(13*now+i)+.044f*Mathf.Sin(21*now):1));
                if(!emit||distances[i]>24*24)continue;
                if(fire){
                    SurfaceFire.Emit(flames,p,Vector3.up*.7f,kind==GlowKind.Camp?.38f:.20f,.44f);
                    audio.Feed(Bed.Fire,p,.17f);
                    if(kind==GlowKind.Boiler){
                        var source=data.At(p);
                        var top=source;
                        for(int h=1;h<=7;h++){
                            var next=data.Get(top+Vector3Int.up);
                            if(!next.Solid||next.kind!=Medium.Metal)break;
                            top+=Vector3Int.up;
                        }
                        if(top.y-source.y>=5&&!data.Get(top+Vector3Int.up).Solid){
                            var outlet=data.Local(top)+Vector3.up*.34f;
                            spray.Cloud(outlet,Medium.Steam);
                            audio.Feed(Bed.Steam,outlet,.13f);
                        }
                    }
                }else if(kind==GlowKind.Vent){
                    spray.Cloud(p,Medium.Steam);
                    audio.Feed(Bed.Steam,p,.15f);
                }else if(kind==GlowKind.Molten)audio.Feed(Bed.Lava,p,.21f);
            }
            // Same small array for the terrain, water, vegetation and actors.
            // Borrow a spare slot without replacing a cached lamp or increasing the shader budget.
            int count=lightCount;
            if(count<Capacity&&world.TrySpellLight(actor,out positions[count],out colors[count]))count++;
            Shader.SetGlobalInt("_GlowCount",count);
            if(count==0)return;
            Shader.SetGlobalVectorArray("_GlowPosition",positions);
            Shader.SetGlobalVectorArray("_GlowColor",colors);
        }
    }
}
