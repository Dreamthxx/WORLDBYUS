using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    public sealed partial class SpellWorld
    {
        LuaCast pilotOwner;
        float pilotEnd;
        EntityMotor ControlTarget(LuaCast cast,int id){
            var t=Actor(cast,id);
            return wizard.InputDriver&&t&&t.Mobile&&t.TryGetComponent<EntityMotor>(out var enemy)&&
                enemy.isActiveAndEnabled&&enemy!=wizard&&!enemy.Vitals.Defeated?enemy:null;
        }
        void TakeControl(LuaCast cast,in AbilityCommand c)
        {
            var enemy=ControlTarget(cast,c.id);
            if(!enemy){
                Inform("조종할 수 있는 적이 없습니다");return;
            }
            ReleaseControl();
            pilotOwner=cast;pilotEnd=Time.time+c.duration;
            controller.Cancel();wizard.InputDriver.Transfer(enemy);
        }
        internal void ReleaseControl()
        {
            if(pilotOwner==null)return;
            pilotOwner=null;
            if(wizard&&wizard.InputDriver)wizard.InputDriver.Transfer(null);
        }

        // Visual yaw never steers the motor, collision box, muzzle or targeting AI.
        struct Turn
        {
            internal LuaCast owner;
            internal int id;
            internal float start,rate,duration;
        }
        readonly List<Turn> turns=new();
        void StartSpin(LuaCast cast,in AbilityCommand c)
        {
            for(int i=turns.Count-1;i>=0;i--){
                var old=turns[i];
                if(old.id==c.id&&(c.id==0||old.owner==cast))FinishSpin(i);
            }
            turns.Add(new Turn{owner=cast,id=c.id,start=Time.time,rate=c.spin,duration=c.duration});
        }
        void PoseSpin(Turn turn,float degrees)
        {
            if(turn.id==0&&wizard)wizard.SpellYaw=degrees;
            var rotation=Quaternion.Euler(0,degrees,0);
            if(turn.id>0&&OwnedPlacement(turn.owner,turn.id) is Construct p)p.hull.transform.localRotation=rotation;
            rigs.Spin(turn.owner,turn.id,rotation);
        }
        void FinishSpin(int index){PoseSpin(turns[index],0);turns.RemoveAt(index);}
        void ReleaseActions(LuaCast owner)
        {
            if(owner==null||pilotOwner==owner)ReleaseControl();
            for(int i=turns.Count-1;i>=0;i--)if(owner==null||turns[i].owner==owner)FinishSpin(i);
        }
        void StepActions()
        {
            if(pilotOwner!=null&&(!wizard.Piloting||Time.time>=pilotEnd||
                (player.position-wizard.Pilot.transform.position).sqrMagnitude>3600))ReleaseControl();
            for(int i=turns.Count-1;i>=0;i--){
                var t=turns[i];float age=Time.time-t.start;
                if(age>=t.duration)FinishSpin(i);
                else PoseSpin(t,t.rate*age);
            }
        }
    }
}
