using System;
using UnityEngine;
using MoonSharp.Interpreter;

namespace Boxsand.Magic
{
    // Value snapshots only. A subscriber never gets another VM, recipe or mutable body.
    internal struct SpellEvent
    {
        internal string key,title,kind;
        internal int slot,serial;
        internal float power;
        internal Vector3 origin,direction;
        internal AbilityCommand effect;
        internal bool HasEffect=>kind!=null;
    }
    internal struct SkillView
    {
        internal string key,title,mode;
        internal int slot;
        internal float cooldown;
        internal bool active;
    }
    internal struct ShotView
    {
        internal Vector3 position,velocity;
        internal float radius;
        internal Aspect aspect;
        internal int serial;
        internal string key;
    }

    internal sealed partial class LuaCast
    {
        SpellEvent[] inbox;
        int pending,head;
        bool reaction;
        int reactionShots;
        internal bool Responding=>reaction||Receiving;
        SpellEvent current;
        DynValue onSpell,onEffect;
        internal bool Listening=>!onSpell.IsNil()||!onEffect.IsNil();
        internal bool Receiving=>current.key!=null;
        internal int eventId,eventSlot;
        internal void Enqueue(in SpellEvent notice){
            if(ended||stopping||pending>=12||(notice.HasEffect?onEffect:onSpell).IsNil())return;
            inbox??=new SpellEvent[12];
            var item=notice;
            item.origin-=offset;
            inbox[(head+pending++)%inbox.Length]=item;
        }
        void Deliver(){
            // Deferred delivery avoids re-entering a running MoonSharp coroutine.
            // Spread bursts across ticks so several large blasts cannot drain one tick.
            int count=Math.Min(pending,2);
            for(int i=0;i<count&&!stopping&&callbacks<18&&work<64;i++){
                current=inbox[head];inbox[head]=default;
                head=(head+1)%inbox.Length;pending--;
                try{Call(current.HasEffect?onEffect:onSpell,current.slot,current.serial,current.power);}
                finally{current=default;}
            }
        }
        static DynValue Str(string s)=>s==null?DynValue.Nil:DynValue.NewString(s);
        void RegisterEvents(){
            Bind("skill",a=>{
                var info=world.Skill(a.Count==0?0:Index(a,0,0,5));
                return info.key==null?DynValue.Nil:DynValue.NewTuple(N(info.slot),Str(info.key),Str(info.title),Str(info.mode),N(info.cooldown),N(info.active?1:0));
            });
            Bind("event_info",a=>!Receiving?DynValue.Nil:DynValue.NewTuple(Str(current.key),Str(current.title),Str(current.kind??"cast"),Str(current.effect.aspect.ToString())));
            Bind("event_origin",a=>!Receiving?DynValue.Nil:Triple(current.origin));
            Bind("event_direction",a=>!Receiving?DynValue.Nil:Triple(current.direction));
            Bind("effect_info",a=>!current.HasEffect?DynValue.Nil:DynValue.NewTuple(N(current.effect.speed),N(current.effect.radius),N(current.effect.duration),Str(current.effect.motion.ToString())));
            Bind("replay",a=>{
                if(!current.HasEffect)throw Fault("on_effect 안에서만 재현할 수 있습니다");
                if(a.Count is not (3 or 6))throw Fault("replay(x,y,z[,dx,dy,dz])");
                var c=current.effect;
                c.at=Point(a);c.direction=a.Count==6?Vec(a,3).normalized:current.direction;
                if(c.op is Op.Beam or Op.Bolt&&c.direction.sqrMagnitude<.5f)throw Fault("방향 벡터 필요");
                // Imported rune effects obey exactly the same bounds as a new Lua command.
                if(c.op==Op.Bolt){
                    c.radius=Mathf.Clamp(c.radius,.05f,1);c.speed=Mathf.Clamp(c.speed,0,60);
                    c.duration=Mathf.Clamp(c.duration,.1f,10);
                }else c.radius=c.op==Op.Beam?Mathf.Clamp(c.radius,.03f,1):Mathf.Clamp(c.radius,.1f,4);
                return Submit(c);
            });
            Bind("projectile",a=>{
                work+=8;
                if(!world.FindShot(Point(a),Num(a,3,.1f,60),out var shot))return DynValue.Nil;
                var p=shot.position-offset;var v=shot.velocity;
                return DynValue.NewTuple(N(p.x),N(p.y),N(p.z),N(v.x),N(v.y),N(v.z),N(shot.radius),Str(shot.aspect.ToString()),N(shot.serial),Str(shot.key));
            });
        }
    }

    public sealed partial class SpellWorld
    {
        internal Transform AvatarRoot=>player;
        int noticeSerial;
        int EquippedSlot(SpellRecipe s){
            if(book.Current?.key==s.key)return book.Slot+1;
            for(int i=0;i<SpellBook.SlotCount;i++)if(book.Equipped(i)?.key==s.key)return i+1;
            return 0;
        }
        SkillView IAbilityWorld.Skill(int slot){
            if(slot==0)slot=book.Slot+1;
            var s=book.Equipped(slot-1);
            if(s==null)return default;
            bool running=false;
            foreach(var cast in casts)if(!cast.ended&&cast.recipe.key==s.key){running=true;break;}
            if(!running)foreach(var b in active)if(!b.dead&&b.recipe.key==s.key){running=true;break;}
            return new SkillView{slot=slot,key=s.key,title=s.title,mode=s.Scripted?s.mode:"rune",
                cooldown=s.Scripted?Remaining(s):controller.RecoverySeconds,active=running};
        }
        bool IAbilityWorld.FindShot(Vector3 at,float range,out ShotView view){
            view=default;float best=range*range;bool found=false;
            foreach(var b in active){
                if(!b||b.dead||b.Field||(b.Position-player.position).sqrMagnitude>3600)continue;
                float d=(b.Position-at).sqrMagnitude;if(d>best)continue;
                best=d;found=true;
                view=new ShotView{position=b.Position,velocity=b.frozen>0?Vector3.zero:b.direction*b.speed*b.rate,
                    radius=b.radius,aspect=b.ColorKey,serial=b.serial,key=b.recipe.key};
            }
            return found;
        }
        void Publish(SpellRecipe recipe,int serial,int slot,Vector3 at,Vector3 direction,float power,LuaCast owner=null,AbilityCommand? effect=null){
            if(casts.Count==0||owner?.Responding==true)return;
            var notice=new SpellEvent{serial=serial,slot=slot,key=recipe.key,title=recipe.title,origin=at,direction=direction,
                power=power,effect=effect??new AbilityCommand{aspect=SpellVisual.First(recipe)}};
            if(effect.HasValue)notice.kind=effect.Value.op switch{Op.Bolt=>"bolt",Op.Beam=>"beam",Op.Strike=>"strike",_=>"blast"};
            foreach(var c in casts)if(c!=owner&&c.recipe.key!=recipe.key)c.Enqueue(notice);
        }
        void RuneAttack(SpellRecipe recipe,Inscription node,CastFrame frame,Op op){
            if(casts.Count==0||recipe.Scripted)return;
            Publish(recipe,-frame.castId,EquippedSlot(recipe),frame.at,frame.forward,1,null,
                new AbilityCommand{op=op,aspect=node.aspect,radius=node.Radius,speed=node.Speed,duration=node.Lifetime,motion=node.motion});
        }
    }

    internal sealed partial class AbilityTrial
    {
        SkillView IAbilityWorld.Skill(int slot){
            if(slot==0)slot=clock>=.25f?2:1;
            if(slot==1)return new SkillView{slot=1,key=session.recipe.key,title=session.recipe.title,mode=session.recipe.mode,active=true};
            return new SkillView{slot=slot,key="trial-"+slot,title="실험 마법",mode="rune",active=slot==2&&clock>=.25f&&clock<.65f,
                cooldown=slot==2?Mathf.Clamp(.41f-clock,0,.16f):0};
        }
        bool IAbilityWorld.FindShot(Vector3 at,float range,out ShotView view){
            view=default;float best=range*range;bool found=false;
            for(int i=1;i<bodies.Length;i++){
                ref var b=ref bodies[i];if(b.left<=0||b.spec.op!=Op.Bolt)continue;
                float d=(b.spec.at-at).sqrMagnitude;if(d>best)continue;
                found=true;best=d;
                view=new ShotView{position=b.spec.at,velocity=b.v,radius=b.spec.radius,aspect=b.spec.aspect,serial=i,key=session.recipe.key};
            }
            if(scenario!=3&&clock>=.25f&&clock<.65f){
                var p=Vector3.up+Vector3.forward*((clock-.25f)*20);
                if((p-at).sqrMagnitude<=best){
                    view=new ShotView{position=p,velocity=Vector3.forward*20,radius=.15f,aspect=Aspect.Fire,serial=100,key="trial-2"};
                    return true;
                }
            }
            return found;
        }
        void SampleSpell(int t){
            if(!session.Listening||scenario==3||t!=5&&t!=25&&t!=45&&t!=65)return;
            var op=t==5?Op.Bolt:t==25?Op.Beam:t==45?Op.Strike:Op.Blast;
            var a=new AbilityCommand{op=op,aspect=t==5?Aspect.Fire:Aspect.Wind,speed=20,radius=t<=25?.15f:1.5f,duration=1};
            var e=new SpellEvent{key="trial-2",title="실험 마법",slot=2,serial=t,origin=Muzzle,direction=Vector3.forward,power=1,effect=a};
            session.Enqueue(e);
            e.kind=t==5?"bolt":t==25?"beam":t==45?"strike":"blast";
            session.Enqueue(e);
        }
    }
}
