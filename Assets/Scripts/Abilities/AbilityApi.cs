using System;
using MoonSharp.Interpreter;
using UnityEngine;

namespace Boxsand.Magic
{
    internal sealed partial class LuaCast
    {
        Vector3 Heading(Vector3 from){
            var d=world.Aim-from;
            return d.sqrMagnitude>.0001f?d.normalized:forward;
        }
        Vector3 GripArgs(CallbackArguments a,int start,MotionId action)
        {
            if(a.Count<=start)return default;
            if(a.Count!=start+3||action is not (MotionId.Lift or MotionId.Push))
                throw Fault("Lift, Push에만 물체 폭, 중심 높이, 앞쪽 거리(m)를 함께 지정하세요");
            return new Vector3(Num(a,start,.04f,3),Num(a,start+1,.01f,3),Num(a,start+2,.05f,3));
        }

        void Register()
        {
            Bind("cast_motion",a=>{
                if(a.Count<1||a[0].Type!=DataType.String||
                    !BodyProfile.Human.TryMotion(a[0].String,out int index)||index<0)
                    throw Fault("시전자 모션은 인간 모델의 M 번호 또는 이름을 사용하세요");
                var clip=BodyProfile.Human.Clip(index);
                float speed=Num(a,1,.25f,3,1);
                return Submit(new AbilityCommand{op=Op.CastMotion,count=index,speed=speed,size=GripArgs(a,2,clip.action),
                    duration=Mathf.Min(Lifetime-age,clip.frames/(30f*speed))});
            });
            Bind("channel_beam",a=>{
                if(!inCast||recipe.mode!="active"||beamLimit>0||a.Count is <2 or >3)
                    throw Fault("active의 on_cast에서 channel_beam(폭,속성[,최대초])을 한 번만 호출하세요");
                beamLimit=Num(a,2,BeamPeriod,Lifetime,Lifetime);
                tick=beamLimit;
                return Submit(new AbilityCommand{op=Op.ChannelBeam,at=origin,direction=forward,
                    radius=Num(a,0,.03f,1),aspect=Kind<Aspect>(a,1),duration=beamLimit});
            });
            Bind("mobile_target",a=>{
                QueryTarget();
                work+=5;
                int h=world.Target(this,Point(a),Num(a,3,.1f,60),a.Count>4?Index(a,4,1,16):1,true);
                return h==0?DynValue.Nil:N(h);
            });
            Bind("possess",a=>{
                int h=Handle(a,0);
                if(h>=0)throw Fault("조종에는 이동 가능한 적 ID 필요");
                return Submit(new AbilityCommand{op=Op.Possess,id=h,duration=Num(a,1,.1f,Lifetime-age+.001f)});
            });
            Bind("spin",a=>{
                int id=Handle(a,0);
                if(id<0||id>0&&types[id] is not (Op.Spawn or Op.Figure))throw Fault("회전에는 본체 0, 설치물 또는 모형 ID 필요");
                float rate=Num(a,1,-1080,1080);
                if(Mathf.Abs(rate)<1)throw Fault("회전 속도를 지정하세요");
                return Submit(new AbilityCommand{op=Op.Spin,id=id,spin=rate,duration=Num(a,2,.05f,Lifetime-age+.001f)});
            });
            Bind("durability",a=>N(world.Durability(this,(int)Num(a,0,1,24))));
            Bind("read_state",a=>N(world.State(StateName(a))));
            Bind("distance",a=>N(Vector3.Distance(Vec(a,0),Vec(a,3))));
            Bind("material",a=>{
                var m=Environment.MatterRules.Get(Kind<Medium>(a,0));
                return DynValue.NewTuple(N(m.density),N(m.friction),N(m.rebound),N(m.strength));
            });
            Bind("past",a=>{
                int steps=Mathf.Min(historyIndex,Mathf.RoundToInt(Num(a,0,0,5)/Step));
                return Triple(history[(historyIndex-steps)%history.Length]);
            });
            Bind("origin",a=>Triple(origin)); Bind("aim",a=>Triple(world.Aim-offset));
            Bind("player",a=>Triple(world.Player-offset)); Bind("forward",a=>Triple(age==0?forward:Heading(world.Muzzle)));
            Bind("initial_forward",a=>Triple(forward));
            Bind("muzzle",a=>{
                if(a.Count>1)throw Fault("muzzle([캐릭터 ID])");
                if(a.Count==0||Index(a,0,0,24)==0)return Triple(age==0?origin:world.Muzzle-offset);
                int id=ActorModel(a);
                return world.ModelMuzzle(this,id) is Vector3 p?Triple(p-offset):DynValue.Nil;
            });
            Bind("aim_from",a=>Triple(Heading(Point(a))));
            Bind("health",a=>N(world.Health)); Bind("now",a=>N(age)); Bind("charge",a=>N(charge));
            Bind("normalize",a=>Triple(Vec(a,0).normalized));Bind("random",a=>N((float)random.NextDouble()));
            Bind("sin",a=>N(Mathf.Sin(Num(a,0))));Bind("cos",a=>N(Mathf.Cos(Num(a,0))));
            Bind("abs",a=>N(Mathf.Abs(Num(a,0))));Bind("sqrt",a=>N(Mathf.Sqrt(Num(a,0,0))));
            Bind("min",a=>N(Mathf.Min(Num(a,0),Num(a,1))));Bind("max",a=>N(Mathf.Max(Num(a,0),Num(a,1))));
            Bind("nearest",a=>{QueryTarget();return world.Nearest(world.Player,Num(a,0,.1f,60)) is Vector3 p?Triple(p-offset):DynValue.Nil;});
            Bind("position",a=>world.Position(this,(int)Num(a,0,1,24)) is Vector3 p?Triple(p-offset):DynValue.Nil);
            Bind("sense",a=>{
                QueryTarget();
                work+=18;
                return DynValue.NewBoolean(world.Sense(Point(a),Num(a,3,.1f,3),Kind<Medium>(a,4),
                    Kind<Condition>(a,5),(int)Num(a,6,-80,1200,0)));
            });
            Bind("after",a=>Schedule(a,false));Bind("every",a=>Schedule(a,true));
            foreach(Op op in Enum.GetValues(typeof(Op))){
                if(op is Op.Move or Op.Velocity||(int)op>=(int)Op.Figure)continue;
                string name=op switch { Op.Time=>"timescale",Op.Draw=>"draw",_=>op.ToString().ToLowerInvariant() };
                Bind(name,a=>Command(op,a));
            }
            Bind("move",a=>Submit(new AbilityCommand{op=Op.Move,id=(int)Num(a,0,1,24),at=Point(a,1)}));
        }

        static string StateName(CallbackArguments a)
        {
            if(a.Count==0||a[0].String is not ("render" or "visibility" or "noise" or "speed" or "jump" or "gravity" or "grip" or "turn" or "pace" or "air" or "impact" or "damage" or "fire" or "dash" or "flight"))throw Fault("지원하지 않는 신체 상태입니다");
            return a[0].String;
        }
        DynValue Command(Op op,CallbackArguments a)
        {
            var c=new AbilityCommand{op=op, at=world.Player, direction=forward, radius=.25f, duration=1, count=1, degrees=20};
            if(op is not (Op.State or Op.Arm or Op.Repair or Op.Harm or Op.Heal or Op.Guard or Op.Buff or Op.Dash or Op.Remove or Op.Resize or Op.Velocity or Op.Rotate or Op.Physics or Op.Impulse or Op.Shade))c.at=op==Op.Warp?TerrainPoint(Vec(a,0)+offset):Point(a);
            switch(op){
                case Op.State:
                    c.shape=StateName(a);c.power=Num(a,1,0,c.shape is "render" or "visibility" or "noise"?1:2);
                    c.duration=Num(a,2,.1f,Lifetime-age+.001f);break;
                case Op.Spawn:
                    c.shape=a[3].String;
                    if(c.shape is not ("turret" or "wall" or "pillar" or "crystal" or "decoy" or "custom"))throw Fault("지원하지 않는 설치물");
                    if(c.shape=="custom"){
                        c.model=Index(a,8,1,4);
                        var b=Plan(c.model).bounds;
                        if(b.min.y<-.15f||b.min.y>.25f||b.max.y<.2f||b.max.y>4||
                            Mathf.Max(Mathf.Abs(b.min.x),Mathf.Abs(b.min.z),b.max.x,b.max.z)>2)
                            throw Fault("설치 모델은 바닥 y=0, 높이 0.2~4m, 좌우·앞뒤 ±2m 이내로 설계하세요");
                    }
                    // An exact self-placement would overlap the character controller.
                    var planar=c.at-world.Player;planar.y=0;
                    if(c.shape!="decoy"&&planar.sqrMagnitude<.01f&&Mathf.Abs(c.at.y-world.Player.y)<2){
                        var front=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
                        c.at=world.Player+(front.sqrMagnitude>.5f?front:Vector3.forward)*(c.shape=="custom"?3:2.5f);
                    }
                    c.power=Num(a,4,1,200);c.duration=Num(a,5,0,120,0);
                    if(c.duration>0&&c.duration<.1f)throw Fault("설치 시간은 최소 0.1초입니다");
                    c.aspect=Kind<Aspect>(a,6);
                    c.spin=Num(a,7,0,3,c.shape=="decoy"?3:1);break;
                case Op.Arm:
                    c.id=(int)Num(a,0,1,24);c.radius=Num(a,1,2,30);c.duration=Num(a,2,.45f,4);
                    c.speed=Num(a,3,10,50);c.aspect=Kind<Aspect>(a,4);break;
                case Op.Harm:case Op.Repair:
                    c.id=(int)Num(a,0,1,24);c.power=Num(a,1,1,200);break;
                case Op.Lift:c.radius=Num(a,3,.1f,5);c.power=Num(a,4,.1f,12);break;
                case Op.Strike:c.radius=Num(a,3,.1f,4);c.aspect=Kind<Aspect>(a,4);break;
                case Op.Bolt:
                    c.direction=Vec(a,3).normalized;
                    if(c.direction.sqrMagnitude<.5f)throw Fault("발사 방향 벡터 필요");
                    c.speed=Num(a,6,0,60);c.radius=Num(a,7,.05f,1);
                    c.duration=Num(a,8,.1f,10);c.aspect=Kind<Aspect>(a,9);c.motion=Kind<PathMode>(a,10);
                    return Submit(c,a.Count>11?a[11]:null);
                case Op.Blast:case Op.Pop:
                    c.radius=Num(a,3,.1f,4);c.aspect=Kind<Aspect>(a,4);break;
                case Op.Sound:c.aspect=Kind<Aspect>(a,3);break;
                case Op.Line:case Op.Beam:
                    c.direction=op==Op.Line?Point(a,3):Vec(a,3).normalized;
                    c.radius=Num(a,6,.03f,1);c.aspect=Kind<Aspect>(a,7);break;
                case Op.Build:
                    c.structure=Kind<Structure>(a,3);c.radius=Num(a,4,.1f,4);c.power=Num(a,5,.2f,4);break;
                case Op.Matter:
                    c.medium=Kind<Medium>(a,3);c.count=(int)Num(a,4,1,10);c.degrees=(int)Num(a,5,-80,1200,20);
                    c.pattern=Kind<Pattern>(a,6);c.radius=Num(a,7,.1f,4,1);c.duration=Num(a,8,.1f,10,1);break;
                case Op.Alter:
                    c.radius=Num(a,3,.1f,4);c.process=Kind<Process>(a,4);
                    if(c.process is Process.Heat or Process.Cool)c.degrees=(int)Num(a,5,-80,1200);
                    else c.power=Num(a,5,-12,16);
                    c.medium=Kind<Medium>(a,6);c.product=Kind<Medium>(a,7);c.duration=Num(a,8,.05f,10,1);
                    c.aspect=c.process switch { Process.Cool=>Aspect.Frost,Process.Heat=>Aspect.Fire,Process.Charge=>Aspect.Storm,_=>Aspect.Arcane };
                    break;
                case Op.Force:case Op.Draw:case Op.Time:case Op.Stop:case Op.Reflect:
                    c.radius=Num(a,3,.1f,6);
                    if(op==Op.Time){c.power=Num(a,4,.05f,2);c.duration=Num(a,5,.05f,10);}
                    if(op==Op.Stop)c.duration=Num(a,4,.05f,10);
                    if(op is Op.Force or Op.Draw)c.power=Num(a,4,op==Op.Draw?0:-16,16);
                    break;
                case Op.Heal:case Op.Guard:case Op.Buff:
                    c.power=Num(a,0,.1f,op==Op.Buff?6:50);if(op!=Op.Heal)c.duration=Num(a,1,.1f,10);break;
                case Op.Dash:c.direction=Vec(a,0).normalized;c.power=Num(a,3,0,18);break;
                case Op.Shape:
                    c.shape=a[3].String;
                    if(c.shape is not ("sphere" or "box" or "cylinder" or "cone" or "ring" or "blade" or "gem" or "lens" or "spindle" or "shell"))throw Fault("지원하지 않는 형태");
                    c.size=Dimensions(a,4);c.aspect=Kind<Aspect>(a,7);c.duration=Num(a,8,.1f,10);c.spin=Num(a,9,-720,720,0);break;
                case Op.Physics:
                    c.id=(int)Num(a,0,1,24);c.power=Num(a,1,.1f,50);
                    c.direction=Vector3.ClampMagnitude(Vec(a,2),60);c.speed=Num(a,5,0,5);c.spin=Num(a,6,0,1);break;
                case Op.Shade:
                    c.id=(int)Num(a,0,1,24);c.direction=new Vector3(Num(a,1,0,1),Num(a,2,0,1),Num(a,3,0,1));
                    c.power=Num(a,4,0,1,1);break;
                case Op.Rotate:case Op.Impulse:
                    c.id=(int)Num(a,0,1,24);c.direction=Vec(a,1);break;
                case Op.Remove:case Op.Resize:
                    c.id=(int)Num(a,0,1,24);
                    if(op==Op.Resize)c.size=Dimensions(a,1);break;
            }
            return Submit(c);
        }
        static Vector3 Dimensions(CallbackArguments a,int i)=>new(Num(a,i,.02f,5),Num(a,i+1,.02f,5),Num(a,i+2,.02f,5));
    }
}
