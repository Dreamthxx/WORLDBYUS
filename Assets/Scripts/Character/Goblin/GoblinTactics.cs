using UnityEngine;
using static Boxsand.GoblinMove;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Boxsand
{
    internal sealed partial class GoblinAgent
    {
        float flankUntil;

        // Specialists share the contact, attack cadence and weapon collision code.
        // Only the approach and decision to commit differ.
        void Specialty(float now,float distance,Vector3 toward,Vector3 focus)
        {
            bool ready=body.isGrounded&&now>=nextAttack&&pack.Ready(now)&&Dot(transform.forward,toward)>.91f;
            bool level=Abs(goal.y-Here.y)<.94f;
            switch(Role){
                case GoblinRole.Shaman:
                    if(ready&&distance<14&&MarkGround()){
                        Change(Thorns,1.62f);
                        pack.Commit(this,index,now,.86f);
                        nextAttack=now+3.85f;
                        return;
                    }
                    Move=Circle;
                    if(distance<5)wanted=Steer(-toward)*2.95f;
                    else if(distance>9){Move=Chase;wanted=Steer(toward)*2.4f;}
                    else wanted=Steer(Cross(up,toward)*side)*1.17f;
                    break;
                case GoblinRole.Chief:
                    if(ready&&level&&distance>3.2f&&distance<8.5f&&now>=nextCharge&&!Obstacle(toward,1.35f)){
                        direction=toward;
                        rushLength=Min(6.65f,distance+.12f);
                        rushStopped=false;
                        Change(Charge,1.8f);
                        pack.Commit(this,index,now,1.18f);
                        nextAttack=now+2;nextCharge=now+6.5f;
                        return;
                    }
                    if(ready&&level&&distance<1.86f){
                        direction=toward;
                        Change(Maul,1.67f);
                        pack.Commit(this,index,now,1.02f);
                        nextAttack=now+2.42f;
                        return;
                    }
                    // Leave room for the forward step and the outer hammer head.
                    if(distance>1.75f){
                        Move=Chase;wanted=Steer(toward)*Min(3.25f,(distance-1.63f)*5);
                    }else{
                        Move=Circle;
                        wanted=Steer(Cross(up,toward)*side)*.87f;
                        if(distance<1.6f)wanted+=Steer(-toward)*Min(1.8f,(1.6f-distance)*5);
                    }
                    break;
                case GoblinRole.Shield:
                    if(ready&&level&&distance<1.72f){
                        direction=toward;
                        pack.Commit(this,index,now,.74f);
                        Change(Thrust,1.19f);nextAttack=now+2.32f;
                        return;
                    }
                    Move=Brace;
                    wanted=distance>1.4f?Steer(toward)*Min(2.16f,(distance-1.27f)*4):zero;
                    break;
                case GoblinRole.Scout:
                    var guard=pack.Living(GoblinRole.Shield);
                    bool around=guard&&now<flankUntil&&distance>1.6f&&
                        Dot(Flat(goal-guard.transform.position).normalized,toward)>.27f;
                    if(around){
                        // Traverse an arc on the outside rather than running through the guard.
                        var tangent=Cross(up,toward)*side;
                        var route=tangent+toward*Clamp((distance-2.85f)*.58f,-.8f,1.4f);
                        Move=Circle;wanted=Steer(route.normalized)*5.65f;
                    }else if(ready&&level&&distance<1.96f&&!Obstacle(toward,Min(1.12f,distance))){
                        direction=toward;
                        pack.Commit(this,index,now,.68f);
                        Change(Stab,.73f);nextAttack=now+1.98f;
                        flankUntil=now+2.1f;
                    }else if(distance>1.56f){
                        Move=Chase;wanted=Steer(toward)*Min(5.45f,(distance-1.22f)*5);
                    }else{
                        Move=Circle;wanted=Steer(Cross(up,toward)*side)*1.6f;
                    }
                    break;
                case GoblinRole.Slinger:
                    if(ready&&!flying&&distance>=4&&distance<=15.5f&&ClearShot(focus)){
                        throwAim=focus;
                        pack.Commit(this,index,now,.67f);
                        Change(Sling,1.39f);nextAttack=now+2.85f;
                        return;
                    }
                    Move=Circle;
                    if(distance<5.8f){
                        if(distance<3.1f&&now>=nextDodge&&body.isGrounded&&!Obstacle(-toward,1.65f)){
                            direction=-toward;nextDodge=now+3.2f;Change(Dodge,.5f);return;
                        }
                        wanted=Steer(-toward)*3.68f;
                    }else if(distance>10){
                        Move=Chase;wanted=Steer(toward)*3.15f;
                    }else{
                        // Prefer a higher shoulder of the slope without a navigation bake.
                        var across=Cross(up,toward)*side;
                        float Height(Vector3 dir)=>Physics.Raycast(Here+dir*1.55f+up*.7f,down,out var floor,1.65f,
                            World,QueryTriggerInteraction.Ignore)?floor.point.y:Here.y-2;
                        if(Height(-across)>Height(across)+.18f){side=-side;across=-across;}
                        wanted=Steer(across)*1.68f;
                    }
                    break;
            }
        }

        // Don't deliberately line up a teammate. Once the wind-up starts, anyone
        // crossing the real ballistic arc can still intercept the stone.
        bool ClearShot(Vector3 focus)
        {
            var ray=focus-Eye;
            if(!Physics.SphereCast(Eye,.19f,ray,out var hit,ray.magnitude,World,QueryTriggerInteraction.Ignore))return true;
            return hit.collider==body||rival&&hit.collider.TryGetComponent<WolfAgent>(out var wolf)&&wolf==rival;
        }
    }
}
