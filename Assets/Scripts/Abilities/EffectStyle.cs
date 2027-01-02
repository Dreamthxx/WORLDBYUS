using System;
using MoonSharp.Interpreter;
using UnityEngine;

namespace Boxsand.Magic
{
    // These indices only select meshes. They never reach collision or damage.
    internal enum Heart : byte { Auto, Lance, Thorn, Facet, Wing, Satellite, Drop, Husk, Rune, Shard, Flame, Crescent, Comet }
    internal enum Wake : byte { Auto, Stream, Veil, Spiral, Sparks, Fork, Plume, Beads, Bare }
    internal enum Bloom : byte { Auto, Star, Splinter, Break, Ripple, Gust, Fold, Corona, Flare, Fracture, Rise }
    internal enum RaySkin : byte { Auto, Thread, Braid, Cable, Current, Forked, Splines }
    internal enum AreaSkin : byte { Auto, Dial, Cage, Tide, Well, Lens, Crown, Bloom, Coil, Bastion, Halo }

    internal struct EffectStyle
    {
        internal Heart heart;
        internal Wake wake;
        internal Bloom bloom;
        internal RaySkin ray;
        internal AreaSkin area;
        internal Color32 light,dark;
        internal bool Painted=>light.a!=0;
        internal Color Light(Aspect a)=>Painted?(Color)light:Color.Lerp(SpellVisual.Tint(a),new Color(1,.99f,.9f),.62f);
        internal Color Dark(Aspect a)=>Painted?(Color)dark:SpellVisual.Tint(a)*.62f;
        internal void Paint(MaterialPropertyBlock block,Aspect a){
            block.SetColor("_LightInk",Light(a));
            block.SetColor("_DarkInk",Dark(a));
        }
        internal EffectStyle Resolve(Aspect a){
            var v=defaults[(int)a];
            if(heart!=0)v.heart=heart;
            if(wake!=0)v.wake=wake;
            if(bloom!=0)v.bloom=bloom;
            if(ray!=0)v.ray=ray;
            if(area!=0)v.area=area;
            if(Painted){v.light=light;v.dark=dark;}
            return v;
        }
        EffectStyle(Heart h,Wake w,Bloom b,RaySkin r,AreaSkin f,int hi,int lo){
            heart=h;wake=w;bloom=b;ray=r;area=f;light=Ink(hi);dark=Ink(lo);
        }
        static Color32 Ink(int rgb)=>new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        // Aspect ordering is checked alongside the language catalog.
        static readonly EffectStyle[] defaults={
            new(Heart.Rune,Wake.Spiral,Bloom.Fold,RaySkin.Braid,AreaSkin.Lens,0xccffec,0x287773),
            new(Heart.Flame,Wake.Plume,Bloom.Flare,RaySkin.Current,AreaSkin.Crown,0xffdf95,0xa84429),
            new(Heart.Facet,Wake.Sparks,Bloom.Splinter,RaySkin.Splines,AreaSkin.Cage,0xe1ffff,0x4476a1),
            new(Heart.Satellite,Wake.Fork,Bloom.Fracture,RaySkin.Forked,AreaSkin.Coil,0xf4edff,0x665193),
            new(Heart.Husk,Wake.Veil,Bloom.Fold,RaySkin.Cable,AreaSkin.Well,0xbea8ee,0x281936),
            new(Heart.Lance,Wake.Stream,Bloom.Star,RaySkin.Thread,AreaSkin.Dial,0xffefab,0xb5521a),
            new(Heart.Wing,Wake.Veil,Bloom.Gust,RaySkin.Braid,AreaSkin.Bloom,0xe1f5be,0x437e60),
            new(Heart.Drop,Wake.Beads,Bloom.Ripple,RaySkin.Current,AreaSkin.Tide,0xc5f6ff,0x2b6484),
            new(Heart.Thorn,Wake.Sparks,Bloom.Break,RaySkin.Cable,AreaSkin.Bastion,0xeae6d8,0x5c5b55)
        };
        // Only the finite set of supported names is cached, never arbitrary model output.
        static readonly System.Collections.Generic.Dictionary<string,EffectStyle> catalog=Catalog();
        static System.Collections.Generic.Dictionary<string,EffectStyle> Catalog(){
            var result=new System.Collections.Generic.Dictionary<string,EffectStyle>(StringComparer.OrdinalIgnoreCase);
            void Add<T>(Func<T,EffectStyle> make) where T:struct,Enum{
                foreach(T value in Enum.GetValues(typeof(T))){
                    string name=value.ToString();
                    if(name!="Auto")result.Add(name,make(value));
                }
            }
            Add<Heart>(h=>new EffectStyle{heart=h});
            Add<Wake>(w=>new EffectStyle{wake=w});
            Add<Bloom>(b=>new EffectStyle{bloom=b});
            Add<RaySkin>(r=>new EffectStyle{ray=r});
            Add<AreaSkin>(a=>new EffectStyle{area=a});
            return result;
        }
        internal static EffectStyle Read(string names){
            EffectStyle v=default;
            if(string.IsNullOrWhiteSpace(names)||names.Length>72)throw new InvalidOperationException("vfx 이름 1~5개를 공백으로 구분하세요.");
            foreach(var token in names.Split(' ',StringSplitOptions.RemoveEmptyEntries)){
                if(!catalog.TryGetValue(token,out var t))throw new InvalidOperationException("vfx에 없는 표현 · "+token);
                if(t.heart!=0&&v.heart==0)v.heart=t.heart;
                else if(t.wake!=0&&v.wake==0)v.wake=t.wake;
                else if(t.bloom!=0&&v.bloom==0)v.bloom=t.bloom;
                else if(t.ray!=0&&v.ray==0)v.ray=t.ray;
                else if(t.area!=0&&v.area==0)v.area=t.area;
                else throw new InvalidOperationException("vfx 같은 종류 중복 · "+token);
            }
            return v;
        }
    }

    internal sealed partial class LuaCast
    {
        internal Vector3? Anchor(int id)=>world.Location(this,id,false);
        EffectStyle appearance;
        int auraCount,styleCount;
        void RegisterEffects(){
            Bind("vfx",a=>{
                if(++styleCount>48)throw Fault("vfx는 시전당 48회까지입니다. 매 틱 대신 단계별로 설정하세요.");
                if(a.Count is not (0 or 1 or 3))throw Fault("vfx('이름들'[,밝은색,어두운색]) 또는 vfx()");
                appearance=a.Count==0?default:EffectStyle.Read(a[0].String);
                if(a.Count==3){
                    appearance.light=Pigment.Get(a[1].String);
                    appearance.dark=Pigment.Get(a[2].String);
                }
                return DynValue.Nil;
            });
            Bind("aura",a=>{
                if(a.Count is not (9 or 10))throw Fault("aura(x,y,z,nx,ny,nz,반경,초,속성[,대상 ID])");
                var axis=Vec(a,3).normalized;
                if(axis.sqrMagnitude<.5f)throw Fault("영역의 축이 필요합니다.");
                if(++auraCount>16)throw Fault("시전당 영역 연출 16개 제한");
                var c=new AbilityCommand{op=Op.Aura,at=Point(a),direction=axis,radius=Num(a,6,.1f,5),
                    duration=Num(a,7,.1f,10),aspect=Kind<Aspect>(a,8)};
                if(a.Count==10){
                    c.shape="track";c.count=Handle(a,9);
                    if(Anchor(c.count) is not Vector3 p)return DynValue.Nil;
                    c.size=c.at-p;
                }
                return Submit(c);
            });
        }
    }
}
