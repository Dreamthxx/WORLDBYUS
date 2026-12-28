using UnityEngine;
using static Boxsand.GoblinMove;

namespace Boxsand
{
    internal sealed partial class GoblinAgent
    {
        // The AI keeps its own sensing cadence when it owns this body.
        sealed class GoblinController : IEntityController
        {
            readonly GoblinAgent agent;
            internal GoblinController(GoblinAgent agent)=>this.agent=agent;
            public EntityInput Read()=>agent.Decide(Time.time);
        }

        EntityInput Decide(float now)
        {
            if(now>=nextSense){
                nextSense=now+.1f;
                Observe(now);
                if(Free&&pack.members.Length>1){
                    wanted=Vector3.ClampMagnitude(wanted+pack.Separate(this,Here),Role==GoblinRole.Scout?5.65f:4.2f);
                    if(!Retreating&&Move is Chase or Circle or Brace){
                        if(now<ralliedUntil)wanted*=1.25f;
                        else if(Morale>=80&&Move==Chase)wanted*=1.12f;
                        else if(Morale<50)wanted*=.78f;
                    }
                }
            }
            return new EntityInput{velocity=wanted};
        }
    }
}
