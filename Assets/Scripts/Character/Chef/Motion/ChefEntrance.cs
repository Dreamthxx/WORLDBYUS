using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static Boxsand.ChefMotion;

namespace Boxsand
{
    // One clock drives the door, grip targets, footsteps and lens. Scrubbing
    // to a pose does not depend on delta time or the preceding camera shot.
    internal static class ChefEntrance
    {
        internal const float Land=1.72f, Duration=13.1f;
        internal static float Drop(float t){
            float u=Clamp01(t/Land);
            return 39*(1-u*(.16f+.84f*u));
        }
        internal static Vector3 Handle(int side)=>new(side*8,13,6.6f);
        internal static Vector3 Door(int side,float t){
            float u=t-(side>0?.14f:0);
            float open=.1f*S(3.13f,3.76f,u)+.9f*S(3.85f,5.36f,u);
            return new Vector3(side*49*open,0,82);
        }
        static float Walk(float t)=>S(5,5.85f,t)*(1-S(8.84f,9.8f,t));
        static float Phase(float t)=>(t-5.08f)*PI/1.12f;
        internal static Vector3 Position(float t){
            float phase=Phase(t);
            float weight=Walk(t);
            float advance=.19f*S(5.02f,6.34f,t)+.3f*S(6.02f,7.42f,t)
                +.3f*S(7.14f,8.54f,t)+.21f*S(8.26f,9.8f,t);
            return Station+new Vector3(.75f*Sin(phase)*weight,
                -.79f*Cos(2*phase)*weight-2.2f*Span(3.48f,4.52f,5.57f,6.58f,t),
                80.4f*(1-advance));
        }
        internal static Tool Blade(int side,float t){
            float u=S(side==1?10.05f:10.29f,side==1?11.65f:11.98f,t);
            return Knife(side,0,0,zero,new Exchange(1.27f*(1-u),Mood.Calm));
        }
        internal static float Open(int side,float t)=>
            Span(4.24f+(side<0?.14f:0),4.47f+(side<0?.14f:0),side==1?9.54f:9.78f,side==1?10.04f:10.28f,t);

        internal static void Enter(ChefRig rig,Transform leftDoor,Transform rightDoor,
            Transform rightKnife,Transform leftKnife,float t)
        {
            leftDoor.localPosition=Door(-1,t);rightDoor.localPosition=Door(1,t);
            rig.chest.parent.parent.localPosition=Position(t);
            var r=Blade(1,t);var l=Blade(-1,t);
            rightKnife.SetLocalPositionAndRotation(r.position,r.rotation);
            leftKnife.SetLocalPositionAndRotation(l.position,l.rotation);
            Pose(rig,0,0,0,zero,0,0,0,t-Duration,default,r,l,t);
        }

        internal static void Body(ChefRig rig,float t){
            float weight=Walk(t),phase=Phase(t);
            float push=Span(3.25f,4.46f,4.72f,5.7f,t);
            float notice=Span(8.54f,9.72f,10.27f,12.85f,t);
            rig.chest.localRotation*=Quaternion.Euler(4*push-3*weight+4*notice,
                -3.2f*weight*Sin(phase),.9f*weight*Cos(phase)+1.65f*push);
            rig.head.localRotation*=Quaternion.Euler(-15*(1-S(7.65f,9.46f,t))
                +5*notice-4*push,13*Span(4.27f,5.42f,7.21f,8.86f,t),-7*notice);
        }
        internal static void Reach(int side,float t,ref Vector3 grip,ref Quaternion q){
            float local=t-(side<0?.14f:0);
            // Hook the fingers behind each pull, release before the heavy
            // leaves coast into their stops, then swing opposite the stride.
            var handle=Door(-side,Min(t,4.75f+(side<0?.14f:0)))+Handle(-side);
            float swing=side*Sin(Phase(t))*Walk(t);
            // Long, relaxed arms trail each step. Lift the hands above the
            // stored blades before reaching across the edge of the counter.
            float carry=S(7.48f,8.5f,t);
            var arm=Position(t)-Station+new Vector3(-side*(24.5f+3.5f*carry),
                -12.8f+.85f*swing*swing+10*carry,24+5*swing-6*carry);
            var away=handle+forward*(8.6f*S(4.4f,4.75f,local));
            var hand=Vector3.Lerp(away,arm,S(4.76f,5.63f,local));
            float u=S(8.32f,9.93f,t-(side<0?.24f:0));
            float lift=Span(7.7f,8.61f,9.16f,9.91f,t-(side<0?.24f:0));
            grip=Vector3.Lerp(hand,grip,u)+up*(10*lift+4*Sin(PI*u));
            grip.x-=side*1.7f*Span(9.5f,9.79f,9.84f,10.04f,t-(side<0?.24f:0));
            var hanging=Quaternion.Euler(-51,0,0);
            q=Quaternion.Slerp(hanging,q,u);
        }
    }
}
