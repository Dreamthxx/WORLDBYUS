using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static Boxsand.GoblinMove;

namespace Boxsand
{
    internal sealed partial class GoblinAgent
    {
        internal int Morale {get;private set;}=60;
        internal bool Retreating {get;private set;}
        internal bool Fleeing=>Retreating&&Morale<10;

        internal void EndRally()=>ralliedUntil=0;
        void ResetMorale()
        {
            EndRally();
            dangerUntil=avoidUntil=0;rival=null;
            Retreating=false;
            Morale=60;
        }

        void AssessMorale(float now)
        {
            int courage=Role switch {
                GoblinRole.Chief=>80,GoblinRole.Shield=>68,
                GoblinRole.Slinger or GoblinRole.Scout=>55,_=>60
            };
            if(Health*3<=MaxHealth)courage-=16;
            if(now<ralliedUntil)courage+=20;
            if(Sees&&!rival){
                if(player.Vitals.Health<=player.Vitals.Stats.maxHealth*.3f)courage+=12;
                if(Dot(player.Travel,Flat(goal-Here).normalized)>3)courage+=10;
            }
            Morale=pack.Resolve(this,now,courage);
        }

        // Face the threat while yielding ground. Only a rout turns the back.
        // Keep goal as the last sensed threat, never as the escape destination.
        bool Retreat(float now,bool locked)
        {
            bool lost=!locked&&now>=memory;
            // Once safe, patrol the refuge instead of walking straight back
            // to the ambush. Practice restart keeps the original spawn point.
            if(lost&&Fleeing)home=Here;
            Retreating=false;
            if(Morale>=50||lost)return false;
            if(Morale>=30&&!pack.Reeling(now)&&now>=nextAttack)return false;
            Retreating=true;
            Move=Circle;
            var away=Flat(Here-goal);
            float distance=away.magnitude;
            away=distance>.05f?away/distance:-transform.forward;
            if(Fleeing){
                var refuge=Flat(home-Here);
                var route=refuge.sqrMagnitude>2&&Dot(refuge.normalized,away)>.4f?refuge.normalized:away;
                // At the edge of the practice arena, turn along the rim.
                if(!player.Exploring&&Flat(Here+route).sqrMagnitude>12.9f*12.9f)
                    route=Cross(up,Flat(Here).normalized)*side;
                wanted=distance<11?Steer(route)*4.2f:zero;
                return true;
            }

            float gap=Morale<30?6:3;
            var step=away*Clamp(gap-distance,0,1);
            if(Morale<30&&Role is not (GoblinRole.Chief or GoblinRole.Shield)){
                // Aim for a shoulder behind the front line, never cross the enemy.
                var cover=pack.Living(GoblinRole.Shield)??pack.Living(GoblinRole.Chief);
                if(cover&&!cover.Watching&&!cover.Directed&&!cover.Fleeing){
                    var shelter=Flat(cover.Here-Here)+away*1.6f+Cross(up,away)*side;
                    if(shelter.sqrMagnitude<81&&Dot(shelter,away)>0)step=ClampMagnitude(shelter,1);
                }
            }
            wanted=step.sqrMagnitude>.01f?Steer(step.normalized)*(step.magnitude*2.4f):zero;
            return true;
        }
    }
}
