using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static Boxsand.MotionId;

namespace Boxsand
{
    // A figure follows its owner. Only the isolated preview integrates these example paths.
    internal static class MotionPath
    {
        internal static float Ease(float a,float b,float p)=>SmoothStep(0,1,InverseLerp(a,b,p));
        internal static float LedgeHeight(bool human)=>human?1.76f:1.06f;
        internal static float LedgeHeight(BodyProfile body)=>body.Quadruped?
            1.2f*(body==BodyProfile.Rabbit?.20f:body==BodyProfile.Wolf?.63f:1.03f):LedgeHeight(body==BodyProfile.Human);
        internal static float LedgeDepth(bool human)=>human?.34f:.24f;
        internal static float ClimbHeight(float p)=>
            .085f*Ease(.12f,.26f,p)+.09f*Ease(.29f,.405f,p)+.52f*Ease(.39f,.625f,p)+.305f*Ease(.66f,.925f,p);
        internal static float ClimbDepth(float p)=>.22f*Ease(.49f,.66f,p)+.49f*Ease(.67f,.91f,p);
        internal static float SlideRecovery(float p)=>Ease(.64f,.97f,p);
        internal static float RollTuck(float p)=>Ease(.14f,.32f,p)*(1-Ease(.54f,.83f,p));
        internal static float RollDepth(float p)=>2.86f*Ease(.075f,.795f,p);

        internal static float Sample(BodyProfile body,ref MotionFrame f)
        {
            var id=f.clip.action;
            float p=f.phase,t=f.time;
            float previous=p-1f/Max(1,f.clip.frames);
            float size=body==BodyProfile.Human?1:body==BodyProfile.Rabbit?.28f:body==BodyProfile.Deer?1:.62f;
            float run=body==BodyProfile.Human?8.3f:body==BodyProfile.Wolf?9.8f:body==BodyProfile.Deer?6.6f:body==BodyProfile.Rabbit?3.2f:3.85f;
            if(f.studio){
                f.velocity=id switch {
                    Pounce=>forward*(t>=WolfView.LaunchAt&&t<WolfView.LandAt?7.5f:0),
                    Dash=>right*size*(t>=.16f&&t<.305f?23:0),
                    Roll=>forward*size*(RollDepth(p)-RollDepth(previous))*30,
                    Slide=>forward*run*Ease(0,.09f,p)*(1-Ease(.11f,.8f,p)),
                    Rush=>forward*run*Ease(.19f,.31f,p)*(1-Ease(.67f,.72f,p)),
                    Launch=>f.hit*(4*size*Ease(0,.08f,p)*(1-Ease(.45f,.77f,p))),
                    Crouch when f.preset==MotionPreset.Slow=>forward*size*1.15f*Ease(0,.3f,p),
                    Walk=>f.preset switch {
                        MotionPreset.Fast=>forward*run,
                        MotionPreset.Slow=>forward*(body==BodyProfile.Human?1.2f:.68f),
                        MotionPreset.Backward=>back*size*2,
                        MotionPreset.Side=>right*size*2.35f,
                        _=>f.velocity
                    },
                    Fly=>new Vector3(Sin(2*PI*p),0,1)*size*Ease(.1f,.35f,p),
                    Swim=>forward*size*(1.36f-.28f*Cos(2*PI*t/.6f)),
                    Climb=>forward*size*(ClimbDepth(p)-ClimbDepth(previous))*30,
                    Fear=>back*size*2*Ease(.43f,.82f,p),
                    _=>f.velocity
                };
            }

            f.grounded=false;
            switch(id){
                case Fly:
                    f.up=1.6f*Sin(2*PI*p);
                    return size*(.28f+.62f*Pow(Sin(PI*p),2));
                case Swim:return body.Quadruped?size*.52f:0;
                case Climb:
                    f.grounded=true;
                    return LedgeHeight(body)*ClimbHeight(p);
            }
            if(id==Pounce){
                float flight=t-WolfView.LaunchAt;
                f.grounded=flight<0||t>=WolfView.LandAt;
                f.up=4.2f-18*flight;
                return f.grounded?0:flight*(4.2f-9*flight);
            }
            float age=t-(id==Takeoff?.2333333f:id==Launch?.1f:0);
            float air=id switch {
                Jump=>f.preset==MotionPreset.Strong?1.12f:.8f,Takeoff=>.8f,Launch=>.86f,
                _=>0
            };
            f.grounded=age<0||age>=air;
            if(f.grounded)return 0;
            f.up=air*8-16*age;
            return 8*(air-age)*age*(body==BodyProfile.Rabbit?size:id==Jump?1:size);
        }
    }
}
