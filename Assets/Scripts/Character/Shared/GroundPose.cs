using static UnityEngine.Mathf;

namespace Boxsand
{
    // Observes the motor. Never drives a collider or starts an attack.
    internal struct GroundPose
    {
        internal float Air {get;private set;}
        internal float Descent {get;private set;}
        internal float Landing {get;private set;}
        internal float Pivot {get;private set;}
        float dropSpeed,impact,age,phase;
        bool airborne;

        internal void Tick(bool grounded,float vertical,float yawRate,float speed,float dt)
        {
            if(dt<=0)return;
            if(!grounded){
                airborne=true;
                dropSpeed=Max(0,-vertical);
                impact=Landing=0;
                Descent=SmoothStep(0,1,InverseLerp(2,-7,vertical));
            }else{
                if(airborne){
                    impact=SmoothStep(0,1,InverseLerp(3.2f,9.2f,Max(dropSpeed,-vertical)));
                    age=0;airborne=false;
                }
                if(impact>0){
                    age+=dt;
                    Landing=impact*SmoothStep(0,1,age/.065f)*(1-SmoothStep(0,1,(age-.065f)/.19f));
                    if(age>=.255f)impact=0;
                }
            }
            Air=Lerp(Air,grounded?0:1,1-Exp(-dt*(grounded?39:16)));
            float turn=grounded?Clamp(yawRate/210,-1,1)*(1-InverseLerp(.12f,.95f,speed)):0;
            Pivot=MoveTowards(Pivot,turn,dt*10);
            phase=Repeat(phase+Min(Abs(yawRate)/86,3)*dt,1);
        }

        // Positive side is the right foot. The inside foot steps first.
        internal float Lift(int side)=>SmoothStep(0,1,Max(0,side*Pivot*Sin(2*PI*phase)));
    }
}
