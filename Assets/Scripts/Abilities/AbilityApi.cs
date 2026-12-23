using System;
using MoonSharp.Interpreter;
using UnityEngine;

namespace Boxsand.Magic
{
    internal sealed partial class LuaCast
    {
        internal const string Manual=@"Use scalar MoonSharp Lua. Define function on_cast() end. No libraries, tables, concatenation, varargs, require, escapes, userdata or top-level calls. Use local state and named or anonymous functions. Coordinates are 3 numeric arguments, never vectors. Unpack returns into locals before calling another function. 15s max lifetime, 24 spawned items total, max 4 expensive calls per tick. Distances in metres, time seconds. All calls within 60m of player. Avoid continuous expensive effects.
Optional callbacks on_tick(dt,age) at 20Hz, on_move(), on_signal() (F), on_hurt(), on_hit(x,y,z,id), on_expire(x,y,z,id).
after(seconds,fn), every(interval,count,fn) callbacks receive age,remaining. Min delay 0.05. now(), health(), charge() 0..1.
origin(), player(), aim(), forward(), nearest(radius), position(id) return x,y,z (test first value for nil when missing). normalize(x,y,z), sin(a), cos(a), sqrt(a), abs(a), min(a,b), max(a,b), random() 0..1.
sense(x,y,z,radius,medium,condition,degrees) returns boolean. condition Touch,Fire,Cold,Hot,Freeze,Shock,Destroy. Last 2 optional.
bolt(x,y,z,dx,dy,dz,speed,radius,lifetime,aspect,trajectory,hitFunction) returns id. speed 0..60 radius .05..1 lifetime .1..10 trajectory Straight,Seek,Orbit,Ricochet,Pierce,Accelerate,Falling. Last callback optional, once per projectile. Hits cause damage and elemental contact.
blast(x,y,z,radius,aspect) damages and excavates. beam(x,y,z,dx,dy,dz,width,aspect).
alter(x,y,z,radius,process,strength,medium,product,duration) strength is degrees for Heat/Cool (-80..1200), otherwise -12..16. Last 3 optional. Process Heat,Cool,Charge,Push,Pull,Invert,Convert,Absorb,Release,Thicken,Ignite,Shock,Thin,Flammable,Fireproof,Halt,Accelerate,Reflect,Launch,Gravity. Acts on world matter.
matter(x,y,z,medium,count,degrees,pattern,radius,duration) count 1..10, Pool/Stream/Rain/Sphere.
build(x,y,z,structure,radius,height) StoneWall,TimberWall,Platform,Pillar. Height .2..4.
force(x,y,z,radius,signedImpulse) positive pushes, negative pulls enemies, rigidbodies and projectiles. draw(x,y,z,radius,strength) also pulls liquids. reflect(x,y,z,radius). stop(x,y,z,radius,seconds) freezes projectiles and goblin. timescale(x,y,z,radius,scale,seconds) scale .05..2.
warp(x,y,z), dash(dx,dy,dz,power), heal(amount), guard(amount,seconds), buff(staminaRecovery,seconds).
state('visibility',0,seconds) makes player invisible to sight. state('noise',0,seconds) silences footsteps and dashes. Values 0..1. state('speed',factor,seconds) 0..2. read_state(name) returns current factor. For stealth use visibility 0, not visual substitutes. For knockup use lift(x,y,z,radius,impulse); unsupported rigs only get a horizontal push. strike(x,y,z,radius,aspect) hits nearby enemies without excavating.
spawn(x,y,z,form,hp,seconds,aspect,threat) returns a physical construct id, snaps to ground, form 'turret','wall','pillar','crystal','decoy'. Use player() plus horizontal forward*2.5. hp 1..200. seconds 0 until destroyed (default for towers), or .1..120. threat 0..3 controls enemy attention. Decoy is passable. arm(id,range,interval,speed,aspect) auto-aims and fires from the object until destroyed. range 2..30 interval .45..4 speed 10..50. durability(id), repair(id,amount), harm(id,amount), remove(id). Max 4 constructs per world. Never simulate a turret with shapes or timers. Use spawn + arm. Script limit 15s does not limit autonomous objects.
shape(x,y,z,form,width,height,depth,aspect,seconds,spin) creates visual, returns id. form sphere,box,cylinder,cone,ring,blade. move(id,x,y,z), resize(id,width,height,depth), velocity(id,vx,vy,vz) for bolt, remove(id).
physics(id,mass,ax,ay,az,drag,restitution) sets bolt mass 0.1..50, acceleration including gravity, drag 0..5, bounce retention 0..1. impulse(id,ix,iy,iz). rotate(id,pitch,yaw,roll) or shade(id,r,g,b,alpha) for shapes (0..1). past(seconds) returns player xyz up to 5s ago during this cast. distance(x,y,z,x2,y2,z2), material(medium) returns density,friction,rebound,strength.
pop(x,y,z,radius,aspect), line(x,y,z,x2,y2,z2,width,aspect), sound(x,y,z,aspect).
radius .1..4 (sense max 3, force/draw/reflect/stop/timescale max 6, beam/line width .03..1). Duration <=10. Aspect Arcane,Fire,Frost,Storm,Void,Sun,Wind,Water. Medium Water,Oil,Lava,Acid,Sand,Glass,Metal,Powder,Gas,Steam,Smoke,Ice,Rock,Wood. Use quoted strings for names. No other functions.";
        void Register()
        {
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
            Bind("player",a=>Triple(world.Player-offset)); Bind("forward",a=>Triple(forward));
            Bind("health",a=>N(world.Health)); Bind("now",a=>N(age)); Bind("charge",a=>N(charge));
            Bind("normalize",a=>Triple(Vec(a,0).normalized));Bind("random",a=>N((float)random.NextDouble()));
            Bind("sin",a=>N(Mathf.Sin(Num(a,0))));Bind("cos",a=>N(Mathf.Cos(Num(a,0))));
            Bind("abs",a=>N(Mathf.Abs(Num(a,0))));Bind("sqrt",a=>N(Mathf.Sqrt(Num(a,0,0))));
            Bind("min",a=>N(Mathf.Min(Num(a,0),Num(a,1))));Bind("max",a=>N(Mathf.Max(Num(a,0),Num(a,1))));
            Bind("nearest",a=>world.Nearest(world.Player,Num(a,0,.1f,60)) is Vector3 p?Triple(p-offset):DynValue.Nil);
            Bind("position",a=>world.Position(this,(int)Num(a,0,1,24)) is Vector3 p?Triple(p-offset):DynValue.Nil);
            Bind("sense",a=>{
                work+=18;
                return DynValue.NewBoolean(world.Sense(Point(a),Num(a,3,.1f,3),Kind<Medium>(a,4),
                    Kind<Condition>(a,5),(int)Num(a,6,-80,1200,0)));
            });
            Bind("after",a=>Schedule(a,false));Bind("every",a=>Schedule(a,true));
            foreach(Op op in Enum.GetValues(typeof(Op))){
                if(op==Op.Move)continue;
                string name=op switch { Op.Time=>"timescale",Op.Draw=>"draw",_=>op.ToString().ToLowerInvariant() };
                Bind(name,a=>Command(op,a));
            }
            Bind("move",a=>Submit(new AbilityCommand{op=Op.Move,id=(int)Num(a,0,1,24),at=Point(a,1)}));
        }

        static string StateName(CallbackArguments a)
        {
            if(a.Count==0||a[0].String is not ("visibility" or "noise" or "speed"))throw Fault("지원하는 신체 상태는 visibility, noise, speed입니다");
            return a[0].String;
        }
        DynValue Command(Op op,CallbackArguments a)
        {
            var c=new AbilityCommand{op=op, at=world.Player, direction=forward, radius=.25f, duration=1, count=1, degrees=20};
            if(op is not (Op.State or Op.Arm or Op.Repair or Op.Harm or Op.Heal or Op.Guard or Op.Buff or Op.Dash or Op.Remove or Op.Resize or Op.Velocity))c.at=Point(a);
            switch(op){
                case Op.State:
                    c.shape=StateName(a);c.power=Num(a,1,0,c.shape=="speed"?2:1);
                    c.duration=Num(a,2,.1f,Lifetime-age+.001f);break;
                case Op.Spawn:
                    c.shape=a[3].String;
                    if(c.shape is not ("turret" or "wall" or "pillar" or "crystal" or "decoy"))throw Fault("지원하지 않는 설치물");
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
                    c.direction=Vec(a,3).normalized;c.speed=Num(a,6,0,60);c.radius=Num(a,7,.05f,1);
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
                    if(c.shape is not ("sphere" or "box" or "cylinder" or "cone" or "ring" or "blade"))throw Fault("지원하지 않는 형태");
                    c.size=Dimensions(a,4);c.aspect=Kind<Aspect>(a,7);c.duration=Num(a,8,.1f,10);c.spin=Num(a,9,-720,720,0);break;
                case Op.Physics:
                    c.id=(int)Num(a,0,1,24);c.power=Num(a,1,.1f,50);
                    c.direction=Vector3.ClampMagnitude(Vec(a,2),60);c.speed=Num(a,5,0,5);c.spin=Num(a,6,0,1);break;
                case Op.Shade:
                    c.id=(int)Num(a,0,1,24);c.direction=new Vector3(Num(a,1,0,1),Num(a,2,0,1),Num(a,3,0,1));
                    c.power=Num(a,4,0,1,1);break;
                case Op.Rotate:case Op.Impulse:
                    c.id=(int)Num(a,0,1,24);c.direction=Vec(a,1);break;
                case Op.Velocity:case Op.Remove:case Op.Resize:
                    c.id=(int)Num(a,0,1,24);
                    if(op==Op.Velocity)c.direction=Vector3.ClampMagnitude(Vec(a,1),60);
                    if(op==Op.Resize)c.size=Dimensions(a,1);break;
            }
            return Submit(c);
        }
        static Vector3 Dimensions(CallbackArguments a,int i)=>new(Num(a,i,.02f,5),Num(a,i+1,.02f,5),Num(a,i+2,.02f,5));
    }
}
