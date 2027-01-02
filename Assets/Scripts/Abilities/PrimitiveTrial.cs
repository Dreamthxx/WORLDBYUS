using System;
using UnityEngine;

namespace Boxsand.Magic
{
    internal sealed partial class AbilityTrial
    {
        int parent;
        bool driveTest;
        float driveYaw;
        Vector3 driveTravel;
        Quaternion IAbilityWorld.ViewYaw=>Quaternion.Euler(0,driveYaw,0);
        Vector3 DriveSample(SpellRecipe recipe,float yaw,System.Threading.CancellationToken cancel){
            driveTest=true;driveYaw=yaw;driveTravel=Vector3.zero;
            Test(recipe,0,cancel,previewOnly:true);
            return driveTravel;
        }
        float stamina;
        Vector3 anchorOffset;
        bool takesMove,takesFire,readMove,readFire,noInput;
        int activeShots,quietShots;
        float moved,quietMove,steering,quietSteering;

        // Pair the first input trace with an otherwise identical no-input run.
        // A decorative object or autonomous weapon cannot pass as player control.
        float IAbilityWorld.Axis(string key){
            if(key=="primary")readFire=true;
            if(key=="x"||key=="z")readMove=true;
            if(driveTest)return key=="z"?1:0;
            if(noInput)return 0;
            return key switch{
                "x"=>scenario==8?.6f:clock<.35f?.35f:0,
                "z"=>scenario==8?1:clock<.55f?.8f:clock>1.6f&&clock<2.1f?-.6f:0,
                "primary"=>clock>.2f&&(scenario==8||clock%2<1.6f)?1:0,
                "secondary"=>scenario==1?1:0,
                "jump"=>clock>.6f&&clock<.8f?1:0,"sprint"=>scenario==2?1:0,_=>0
            };
        }
        Quaternion IAbilityWorld.Rotation(LuaCast cast,int id)=>id>0?Quaternion.Euler(0,bodies[id].yaw,0):id==0?Quaternion.Euler(0,driveYaw,0):Quaternion.identity;
        void ResetBindings(){
            parent=0;takesMove=takesFire=readMove=readFire=false;
            stamina=scenario==7?12:90;
        }
        void StepBody(ref Body b,float step){
            float dt=b.motion.Tick(step);
            if(dt<=0)return;
            var velocity=b.motion.velocity;
            if(b.motion.mobile)velocity.y=b.motion.VerticalSpeed(dt);
            if(velocity.sqrMagnitude>0||b.motion.yawRate!=0){
                b.yaw+=b.motion.yawRate*dt;
                var displacement=velocity*dt;
                b.spec.at+=displacement;
                if(b.spec.at.y<0){b.spec.at.y=0;b.motion.blocked=true;}
                b.motion.grounded=!b.motion.free&&b.spec.at.y<=.001f;
                if(b.motion.grounded)b.motion.fallSpeed=0;
                r.distance+=displacement.magnitude;
                if(takesMove&&readMove&&parent==b.spec.id){
                    if(driveTest)driveTravel+=displacement;
                    else if(noInput)quietMove+=displacement.magnitude;
                    else if(scenario==0)moved+=displacement.magnitude;
                }
                if(recording){
                    Record(new AbilityCommand{op=Op.Move,id=b.spec.id,at=b.spec.at},clock);
                    Record(new AbilityCommand{op=Op.Rotate,id=b.spec.id,direction=Vector3.up*b.yaw},clock);
                }
            }
            if(parent==b.spec.id)Player=b.spec.at+Quaternion.Euler(0,b.yaw,0)*anchorOffset;
        }
        bool ApplyPrimitive(in AbilityCommand c){
            int id=c.id;
            switch(c.op){
                case Op.Capture:
                    if(c.shape=="move")takesMove=c.power>0;else takesFire=c.power>0;
                    return true;
                case Op.Focus:return true;
                case Op.Follow when id==0:
                    var b=bodies[c.count];
                    if(b.left<=0||b.spec.shape=="decoy"||(b.spec.at-Player).sqrMagnitude>36)
                        throw new InvalidOperationException("신체 연결 범위 또는 대상 오류");
                    parent=c.count;anchorOffset=c.direction;Player=b.spec.at+Quaternion.Euler(0,b.yaw,0)*anchorOffset;r.linked=true;return true;
                case Op.Detach:parent=0;return true;
                case Op.Bolt:case Op.Beam:case Op.Strike:case Op.Blast:
                    if(takesFire&&readFire){
                        if(noInput)quietShots++;else if(scenario==0)activeShots++;
                    }
                    return false;
                case Op.Velocity when id<=0:
                    if(id==0)travel=c.direction;
                    else if(-id<=targets){
                        drift[-id-1]=Vector3.ClampMagnitude(c.direction,7);
                        if(takesMove&&readMove){
                            if(noInput)quietSteering+=drift[-id-1].magnitude;
                            else if(scenario==0)steering+=drift[-id-1].magnitude;
                        }
                    }
                    return true;
                case Op.Delta:
                    if(id==0){
                        if(c.shape=="stamina"){stamina=Mathf.Clamp(stamina+c.power,0,100);return true;}
                        float next=Mathf.Clamp(Health+c.power,0,100);r.healing+=Mathf.Max(0,next-Health);Health=next;
                    }else if(id<0&&-id<=targets){
                        if(c.power<0)HitSample(-id-1,-c.power);else hurt[-id-1]=Mathf.Max(0,hurt[-id-1]-c.power);
                    }else if(id>0&&bodies[id].left>0){
                        ref var obj=ref bodies[id];
                        if(c.shape=="hp"){
                            obj.hp=Mathf.Clamp(obj.hp+c.power,0,obj.spec.power);
                            if(obj.hp<=0)obj.left=0;
                        }else obj.motion.Set(c);
                    }
                    return true;
                case Op.Rate:
                    if(id==0)states["pace"]=(c.power,clock+c.duration);
                    else if(id<0)effects[(-id-1,"time")]=(c.power,clock+c.duration);
                    else if(bodies[id].spec.op==Op.Spawn)bodies[id].motion.Set(c);
                    else{bodies[id].slow=c.duration;bodies[id].scale=c.power;}
                    r.control+=c.duration*Mathf.Abs(c.power-1);
                    return true;
                case Op.Physics:case Op.Impulse:case Op.Velocity:case Op.Angular:case Op.Kick:
                    if(id<=0||bodies[id].spec.op!=Op.Spawn)return false;
                    bodies[id].motion.Set(c);
                    return true;
            }
            return false;
        }
    }
}
