using System;
using MoonSharp.Interpreter;
using UnityEngine;

namespace Boxsand.Magic
{
    // Shared by the worker arena and live bodies. No scene objects or Lua references.
    internal struct Dynamics
    {
        internal AbilityCommand forces;
        internal Vector3 velocity;
        internal float yawRate,rate,remaining,time,charge,heat;
        internal bool free,blocked,mobile,grounded;
        internal float fallSpeed;
        internal Vector3 Travel=>!free&&velocity.y==0?velocity+Vector3.up*fallSpeed:velocity;
        internal float VerticalSpeed(float dt){
            if(free||Mathf.Abs(velocity.y)>=.001f){fallSpeed=0;return velocity.y;}
            fallSpeed=grounded?0:Mathf.Max(-26,fallSpeed-30*dt);
            return fallSpeed;
        }
        internal float Tick(float dt){
            float step=remaining>0?Mathf.Min(dt,remaining):0;
            remaining-=step;dt+=step*(rate-1);time+=dt;
            if(forces.power>0)velocity=Vector3.ClampMagnitude(forces.BodyStep(velocity,dt),16);
            return dt;
        }
        internal void Set(in AbilityCommand c){
            switch(c.op){
                case Op.Physics:forces=c;free=true;grounded=false;break;
                case Op.Velocity:mobile=true;velocity=Vector3.ClampMagnitude(c.direction,16);break;
                case Op.Angular:yawRate=c.spin;break;
                case Op.Impulse:case Op.Kick:
                    mobile=true;
                    var impulse=c.direction/(forces.power>0?forces.power:1);
                    // Ground-controlled bodies can keep receiving horizontal commands
                    // while a vertical impulse follows gravity independently.
                    if(!free&&impulse.y!=0){
                        fallSpeed=Mathf.Clamp(Travel.y+impulse.y,-16,16);
                        velocity.y=impulse.y=0;grounded=false;
                    }
                    velocity=Vector3.ClampMagnitude(velocity+impulse,16);break;
                case Op.Rate:rate=c.power;remaining=c.duration;break;
                case Op.Delta:
                    if(c.shape=="charge")charge=Mathf.Clamp(charge+c.power,-100,100);
                    if(c.shape=="heat")heat=Mathf.Clamp(heat+c.power,-100,1200);
                    break;
            }
        }
        internal float Read(string key)=>key switch{
            "clock"=>time,"charge"=>charge,"heat"=>heat,"blocked"=>blocked?1:0,"grounded"=>grounded?1:0,
            "mass"=>forces.power>0?forces.power:1,"rate"=>remaining>0?rate:1,_=>0
        };
    }

    internal sealed partial class LuaCast
    {
        bool stopping;
        int writes;
        void RegisterPrimitives(){
            Bind("input",a=>{
                string key=a[0].String;
                if(key is not ("x" or "z" or "primary" or "secondary" or "jump" or "sprint"))throw Fault("지원하지 않는 게임 입력");
                return N(world.Axis(key));
            });
            Bind("capture",a=>{
                string key=a[0].String;
                if(key is not ("move" or "primary"))throw Fault("입력 경로는 move 또는 primary");
                return Submit(new AbilityCommand{op=Op.Capture,shape=key,power=Index(a,1,0,1)});
            });
            Bind("basis",a=>{
                var basis=a[0].Type==DataType.String&&a[0].String=="view"?world.ViewYaw:world.Rotation(this,Handle(a,0));
                return Triple(basis*Vec(a,1));
            });
            Bind("focus",a=>Submit(new AbilityCommand{op=Op.Focus,id=Handle(a,0),direction=Limited(a,1,6)}));
            Bind("detach",a=>Submit(new AbilityCommand{op=Op.Detach,id=Index(a,0,0,0)}));
            Bind("finish",a=>{stopping=true;return DynValue.Nil;});
            Bind("angular",a=>{
                int id=Handle(a,0);
                if(id<=0||types[id]!=Op.Spawn)throw Fault("각속도에는 물리 객체가 필요합니다");
                return Submit(new AbilityCommand{op=Op.Angular,id=id,spin=Num(a,1,-360,360)});
            });
            Bind("rate",a=>{
                int id=Handle(a,0);
                float value=Num(a,1,0,2),seconds=Num(a,2,.05f,Lifetime-age+.001f);
                if(id>0&&types[id] is not (Op.Bolt or Op.Spawn))throw Fault("시간 배율에는 물리 객체가 필요합니다");
                return Submit(new AbilityCommand{op=Op.Rate,id=id,power=value,duration=seconds});
            });
            Bind("delta",a=>{
                int id=Handle(a,0);string key=a[1].String;
                if(id>0&&types[id]!=Op.Spawn||key!="hp"&&!(key=="stamina"&&id==0)&&
                    !(id>0&&key is "charge" or "heat"))throw Fault("이 대상에 없는 상태입니다");
                float limit=key=="heat"?300:50;
                return Submit(new AbilityCommand{op=Op.Delta,id=id,shape=key,power=Num(a,2,-limit,limit)});
            });
            Bind("tint",a=>{
                int id=Handle(a,0);
                if(id<=0||types[id] is not (Op.Spawn or Op.Figure or Op.Shape)||types[id]==Op.Spawn&&models[id]==0)throw Fault("색을 바꿀 수 없는 대상입니다");
                return Submit(new AbilityCommand{op=Op.Shade,id=id,
                    direction=new Vector3(Num(a,1,0,1),Num(a,2,0,1),Num(a,3,0,1)),power=1});
            });
            Bind("velocity",a=>{
                int id=Handle(a,0);
                if(id>0&&types[id] is not (Op.Bolt or Op.Spawn))throw Fault("속도에는 물리 객체가 필요합니다");
                return Submit(new AbilityCommand{op=Op.Velocity,id=id,
                    direction=Vector3.ClampMagnitude(Vec(a,1),id>0&&types[id]==Op.Bolt?60:16)});
            });
        }
    }
}
