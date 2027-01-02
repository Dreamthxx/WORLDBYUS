using System;
using MoonSharp.Interpreter;
using UnityEngine;

namespace Boxsand.Magic
{
    internal readonly struct MatterSample
    {
        internal readonly Medium kind;
        internal readonly float heat;
        internal readonly bool charged,burning;
        internal readonly Vector3 velocity;
        internal MatterSample(Medium m,float degrees,Vector3 v,bool electricity=false,bool fire=false)
        {kind=m;heat=degrees;velocity=v;charged=electricity;burning=fire;}
    }

    internal sealed partial class LuaCast
    {
        // Handles are scoped to one cast. 0 is the caster, negatives are actors,
        // positives are objects created by this program.
        internal readonly TrainingTarget[] actors=new TrainingTarget[16];
        readonly float[] cells=new float[64];
        readonly int[] models=new int[25];
        readonly Op[] types=new Op[25];
        bool watches,grounded,dashing;
        int tracked,link;
        readonly bool[] live=new bool[25];
        internal void ResetSystems(){
            Array.Clear(actors,0,actors.Length);Array.Clear(cells,0,cells.Length);
            Array.Clear(models,0,models.Length);Array.Clear(live,0,live.Length);
            Array.Clear(types,0,types.Length);tracked=link=0;watches=false;
        }
        internal int Remember(TrainingTarget t){
            for(int i=0;i<actors.Length;i++){
                if(actors[i]==t)return -i-1;
                if(ReferenceEquals(actors[i],null)){actors[i]=t;return -i-1;}
            }
            throw Fault("추적 대상 16개 제한");
        }
        void Watch(){
            watches=!vm.Globals.Get("on_land").IsNil()||!vm.Globals.Get("on_dash").IsNil()||
                !vm.Globals.Get("on_break").IsNil();
            if(!watches)return;
            grounded=world.Measure(this,0,"grounded")>0;dashing=world.Measure(this,0,"dash")>0;
        }
        void DispatchChanges(){
            if(link!=0&&world.Durability(this,link)<=0){
                // Deliver the break event once, even when the owner supplied no tick handler.
                int lost=link;
                live[lost]=false;
                Call(vm.Globals.Get("on_break"),lost);
                if(link==lost){stopping=true;return;}
            }
            if(!watches)return;
            bool down=world.Measure(this,0,"grounded")>0,dash=world.Measure(this,0,"dash")>0;
            if(down&&!grounded)Signal("on_land");
            if(dash&&!dashing)Signal("on_dash");
            dashing=dash;grounded=down;
            for(int i=1;i<=tracked;i++){
                if(!live[i]||world.Durability(this,i)>0)continue;
                live[i]=false;Call(vm.Globals.Get("on_break"),i);
            }
        }
        static Vector3 Limited(CallbackArguments a,int i,float max){
            var v=Vec(a,i);
            if(v.sqrMagnitude>max*max)throw Fault("벡터 크기 한도 "+max);
            return v;
        }
        int Handle(CallbackArguments a,int i){
            int h=Index(a,i,-16,24);
            if(h>serial)throw Fault("생성되지 않은 ID");
            return h;
        }
        void RegisterSystems(){
            Bind("put",a=>{cells[Index(a,0,1,64)-1]=Num(a,1,-1e7f,1e7f);return DynValue.Nil;});
            Bind("get",a=>N(cells[Index(a,0,1,64)-1]));
            Bind("dot",a=>N(Vector3.Dot(Vec(a,0),Vec(a,3))));
            Bind("cross",a=>Triple(Vector3.Cross(Vec(a,0),Vec(a,3))));
            Bind("turn",a=>Triple(Quaternion.AngleAxis(Num(a,6),Vec(a,3))*Vec(a,0)));
            Bind("atan2",a=>N(Mathf.Atan2(Num(a,0),Num(a,1))));
            Bind("floor",a=>N(Mathf.Floor(Num(a,0))));
            Bind("clamp",a=>N(Mathf.Clamp(Num(a,0),Num(a,1),Num(a,2))));
            Bind("lerp",a=>N(Mathf.Lerp(Num(a,0),Num(a,1),Num(a,2))));
            Bind("approach",a=>Triple(Vector3.MoveTowards(Vec(a,0),Vec(a,3),Num(a,6,0,60))));
            Bind("target",a=>{
                QueryTarget();
                work+=5;
                var id=world.Target(this,Point(a),Num(a,3,.1f,60),a.Count>4?Index(a,4,1,16):1);
                return id==0?DynValue.Nil:N(id);
            });
            Bind("locate",a=>world.Location(this,Handle(a,0),false) is Vector3 p?Triple(p-offset):DynValue.Nil);
            Bind("motion",a=>world.Location(this,Handle(a,0),true) is Vector3 v?Triple(v):DynValue.Nil);
            Bind("stat",a=>{
                int h=Handle(a,0);
                string key=a[1].String;
                if(key is not ("hp" or "grounded" or "dash" or "mana" or "stamina" or "flight" or "ice" or "shock" or "alive" or "sees" or "heat" or "charge" or "mass" or "clock" or "rate" or "blocked"))
                    throw Fault("알 수 없는 측정값");
                return N(world.Measure(this,h,key));
            });
            Bind("contact",a=>contactKind==null?DynValue.Nil:DynValue.NewTuple(DynValue.NewString(contactKind),
                contactTarget==0?DynValue.Nil:N(contactTarget),N(contactNormal.x),N(contactNormal.y),N(contactNormal.z)));
            Bind("object_type",a=>{
                int id=Handle(a,0);
                if(id==0)return DynValue.NewString("player");
                if(!world.Location(this,id,false).HasValue)return DynValue.Nil;
                if(id<0)return DynValue.NewString(world is AbilityTrial||actors[-id-1]?.Mobile==true?"actor":"board");
                return DynValue.NewString(types[id] switch{Op.Spawn=>"solid",Op.Bolt=>"bolt",Op.Figure=>"figure",_=>"shape"});
            });
            Bind("ray",a=>{
                QueryTarget();
                work+=10;
                var dir=Vec(a,3).normalized;
                if(dir.sqrMagnitude<.5f)throw Fault("광선 방향 필요");
                if(!world.Trace(this,Point(a),dir,Num(a,6,.01f,60),Num(a,7,0,2,0),out var at,out var normal,out int target,out var kind))return DynValue.Nil;
                var surface=kind is "world" or "water"?world.Sample(at-normal*.08f):null;
                at-=offset;
                return DynValue.NewTuple(N(at.x),N(at.y),N(at.z),N(normal.x),N(normal.y),N(normal.z),target==0?DynValue.Nil:N(target),DynValue.NewString(kind),
                    surface.HasValue?DynValue.NewString(surface.Value.kind.ToString()):DynValue.Nil);
            });
            Bind("sample",a=>{
                QueryTarget();
                work+=8;
                var opt=world.Sample(Point(a));
                if(!opt.HasValue)return DynValue.Nil;
                var m=opt.Value;var v=m.velocity;
                return DynValue.NewTuple(DynValue.NewString(m.kind.ToString()),N(m.heat),N(v.x),N(v.y),N(v.z),
                    N(m.charged?1:0),N(m.burning?1:0));
            });
            Bind("properties",a=>{
                var m=Environment.MatterRules.Get(Kind<Medium>(a,0));
                return DynValue.NewTuple(N(m.conductivity),N(m.ignition),N(m.melt),N(m.resistance),N(m.fuel));
            });
            Bind("affect",a=>{
                int h=Index(a,0,-16,-1);string name=a[1].String;
                if(name is not ("speed" or "time" or "sight" or "hearing" or "impact" or "damage" or "grip"))
                    throw Fault("대상 상태는 speed time sight hearing impact damage grip");
                return Submit(new AbilityCommand{op=Op.Affect,id=h,shape=name,power=Num(a,2,0,2),duration=Num(a,3,.1f,Lifetime-age+.001f)});
            });
            Bind("kick",a=>{
                int h=Handle(a,0);
                if(h>0&&types[h] is not (Op.Spawn or Op.Bolt))throw Fault("충격에는 물리 객체가 필요합니다");
                return Submit(new AbilityCommand{op=Op.Kick,id=h,direction=Limited(a,1,18)});
            });
            Bind("flow",a=>Submit(new AbilityCommand{op=Op.Flow,at=Point(a),radius=Num(a,3,.1f,3),
                direction=Limited(a,4,16),process=Process.Launch,duration=.1f}));
            Bind("field",a=>Submit(new AbilityCommand{op=Op.Field,at=Point(a),radius=Num(a,3,.1f,6),
                direction=Limited(a,4,16),power=Num(a,7,-16,16),spin=Num(a,8,-16,16),speed=Num(a,9,0,1),
                count=a.Count>10?Index(a,10,1,15):14}));
            Bind("figure",a=>Submit(new AbilityCommand{op=Op.Figure,at=Point(a),model=Index(a,3,1,4),
                duration=Num(a,4,.1f,Lifetime-age+.001f),spin=Num(a,5,-720,720,0)}));
            Bind("follow",a=>{
                int h=Index(a,0,0,24),to=Handle(a,1);
                if(h==0){
                    if(to<=0||types[to]!=Op.Spawn)throw Fault("신체 연결에는 물리 객체가 필요합니다");
                    return Submit(new AbilityCommand{op=Op.Follow,id=0,count=to,direction=Limited(a,2,3)});
                }
                if(types[h]!=Op.Figure||to==h||to>0&&types[to]==Op.Figure)throw Fault("figure는 시전자, 적, 투사체 또는 설치물만 추적합니다");
                return Submit(new AbilityCommand{op=Op.Follow,id=h,count=to,direction=Limited(a,2,5)});
            });
            Bind("offset",a=>{
                int h=Index(a,0,1,24);
                if(models[h]==0)throw Fault("모델 ID가 필요합니다");
                var model=Plan(models[h]);
                return Submit(new AbilityCommand{op=Op.Offset,id=h,count=Index(a,1,1,model.count),
                    direction=Limited(a,2,1),duration=Num(a,5,0,4,0)});
            });
            Bind("pose",a=>{
                int h=Index(a,0,1,24);
                if(models[h]==0)throw Fault("모델 ID가 필요합니다");
                int j=Index(a,1,1,Plan(models[h]).count);
                var joint=Plan(models[h]).parts[j];
                if(joint.frequency>0)throw Fault("수동 관절 주파수를 0으로 설정하세요");
                float angle=Num(a,2,joint.low,joint.high);
                if(a.Count>4){
                    if(a.Count>6)throw Fault("pose(id,j,angle,seconds[,cycles,phaseDeg])");
                    return Submit(new AbilityCommand{op=Op.Pose,id=h,count=j,power=angle,duration=Num(a,3,.1f,15),
                        speed=Index(a,4,1,32),spin=Num(a,5,-360,360,0)});
                }
                return Submit(new AbilityCommand{op=Op.Pose,id=h,count=j,power=angle,duration=Num(a,3,0,4,0)});
            });
            Bind("ribbon",a=>{
                var axis=Vec(a,3).normalized;
                if(axis.sqrMagnitude<.5f)throw Fault("리본 회전축 필요");
                string profile=a.Count>16?a[16].String:"arc";
                if(profile is not ("arc" or "wave" or "coil" or "blade" or "chain"))throw Fault("리본은 arc wave coil blade chain 중 하나입니다.");
                return Submit(new AbilityCommand{op=Op.Ribbon,shape=profile,at=Point(a),direction=axis,
                    radius=Num(a,6,.05f,4),size=new Vector3(Num(a,7,-720,720),Num(a,8,-720,720),Num(a,9,.01f,.5f)),
                    duration=Num(a,10,.1f,3),spin=Num(a,11,-1080,1080),speed=Num(a,12,-5,5),power=Num(a,13,-4,4),
                    startColor=Pigment.Get(a[14].String).linear,endColor=Pigment.Get(a[15].String).linear});
            });
            Bind("emit",a=>{
                var axis=Vec(a,3).normalized;
                if(axis.sqrMagnitude<.5f)throw Fault("입자 방향 필요");
                string kind=a[6].String;
                if(!AbilityParticles.Supports(kind))throw Fault("입자 모양 오류");
                return Submit(new AbilityCommand{op=Op.Emit,at=Point(a),direction=axis,shape=kind,
                    startColor=Pigment.Get(a[7].String).linear,endColor=Pigment.Get(a[8].String).linear,count=Index(a,9,1,48),
                    speed=Num(a,10,0,20),radius=Num(a,11,.01f,.25f),duration=Num(a,12,.08f,2.5f),
                    power=Num(a,13,0,180),size=Vector3.up*Num(a,14,-30,30),spin=Num(a,15,-1080,1080,0)});
            });
        }
    }

    internal static class FieldMath
    {
        internal static Vector3 Delta(in AbilityCommand c,Vector3 point,Vector3 velocity){
            var d=point-c.at;
            if(d.sqrMagnitude>=c.radius*c.radius)return Vector3.zero;
            float scale=1-d.magnitude/c.radius;
            var radial=d.normalized;
            return Vector3.ClampMagnitude((c.direction+radial*c.power+
                Vector3.Cross(Vector3.up,radial)*c.spin-velocity*c.speed)*scale,24);
        }
    }
}
