using UnityEngine;
using static UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static Boxsand.MotionPath;

namespace Boxsand
{
    internal sealed partial class HerbivoreView
    {
        GroundPose ground;
        GazePose gaze;
        float clock,phase,lastYaw;

        static Quaternion Ear(bool rabbit,int side,float twitch,float flat,float tilt)=>
            Quaternion.Euler((rabbit?-13:-18)-flat*(rabbit?58:25)+twitch,
                side*(rabbit?9:21)+tilt,-side*((rabbit?14:59)+twitch*.6f+flat*8));
        static Vector3 Stand(bool rabbit,bool fore,int side)=>rabbit?
            new Vector3(side*(fore?.054f:.085f),.021f,fore?.125f:-.092f):
            new Vector3(side*.137f,.05f,fore?.385f:-.402f);

        static void Solve(Transform root,Leg leg,Vector3 foot,bool fore,float lift,float air,float collapse,bool rabbit)
        {
            var basis=root.rotation*Quaternion.Euler(0,0,collapse*88);
            float pitch=rabbit?(fore?-24:-71):(fore?-6:-17);
            var ankle=basis*Quaternion.Euler(pitch+lift*(fore?32:17)+air*(fore?34:5),0,0);
            float scale=root.lossyScale.x;
            var goal=root.TransformPoint(foot)-ankle*leg.paw.localPosition*scale;
            var knee=TwoBoneIK.Solve(goal-leg.upper.position,basis*(fore?back:forward),
                -leg.lower.localPosition.y*scale,-leg.ankle.localPosition.y*scale,out var end);
            leg.upper.rotation=Quaternion.FromToRotation(basis*down,knee)*basis;
            leg.lower.rotation=Quaternion.FromToRotation(basis*down,end-knee)*basis;
            leg.ankle.rotation=ankle;
            leg.paw.rotation=basis*Quaternion.Euler(27*lift+19*air,0,0);
        }

        protected override void SolvePose(in MotionFrame f)
        {
            float dt=f.dt,t=f.age;
            var v=root.InverseTransformDirection(f.velocity);
            v.y=0;
            float speed=v.magnitude,yaw=root.eulerAngles.y;
            ground.Tick(f.grounded,f.up,dt>0?DeltaAngle(lastYaw,yaw)/dt:0,speed,dt);
            lastYaw=yaw;
            gaze.Track(f.yaw,f.pitch,dt);
            clock+=dt;
            float roll=Ease(.13f,.78f,f.collapse),live=1-roll;
            float breath=Sin(clock*(rabbit?5.1f:2.85f))*live;
            float fear=f.clip.action==MotionId.Fear?Ease(0,.19f,t)*(1-Ease(.9f,1.56f,t)):0;
            float air=ground.Air*live,fall=ground.Descent;
            float stride=Clamp01(speed*(rabbit?3:1.8f))*(1-air)*live;
            float fast=InverseLerp(rabbit?.95f:2.1f,rabbit?3.2f:6.6f,speed);
            float cycle=rabbit?Lerp(.31f,.8f,fast):Lerp(1.03f,2.48f,fast);
            phase=Repeat(phase+dt*speed/cycle,1);
            float beat=Sin(4*PI*phase)*stride;
            float hop=Max(0,Sin((phase-.35f)*2*PI))*stride;
            float bob=rabbit?hop*.037f-.015f*stride:beat*.015f+.042f*hop*fast;
            var recoil=f.hit*HitReaction.Weight(t,.49f);
            float size=rabbit?.245f:1;
            float sink=(.184f*ground.Landing+.12f*fear+.055f*recoil.magnitude)*live;
            float drop=Ease(.01f,.61f,f.collapse);
            hips.localPosition=rest+up*Lerp(bob+size*(.008f*breath-sink), (rabbit?.115f:.22f)-rest.y,drop)
                +recoil*(size*.07f);
            float pitch=air*Lerp(-12,12,fall)+ground.Landing*8+recoil.z*16;
            hips.localRotation=Quaternion.Euler(pitch*.42f,0,88*roll-14*recoil.x+beat*1.4f);
            float turn=GazePose.Chest(0,gaze.Yaw,40,38)*live;
            chest.localRotation=Quaternion.Euler(breath+pitch*.58f+(rabbit?5:2)*beat,
                turn-6*roll,-9*recoil.x-beat*2.4f);
            neck.localRotation=Quaternion.Euler(breath*1.8f+fear*19+fast*stride*14+roll*39,
                (gaze.Yaw*live-turn)*.4f+roll*16,0);
            head.localRotation=Quaternion.Euler(gaze.Pitch*live-breath*.7f-fear*10-roll*29,
                (gaze.Yaw*live-turn)*.6f+Sin(clock*1.7f)*2*live,beat-8*recoil.x-roll*(rabbit?24:42));
            tail.localRotation=Quaternion.Euler((rabbit?-14:29)*stride+23*fear,Sin(clock*3)*7*live,0);
            for(int i=0;i<2;i++){
                float twitch=Sin(clock*4+i)*3+Sin(clock*13)*Max(0,Sin(clock*2.1f+i*2)-.75f)*22;
                sockets[(int)RigSocket.LeftEar+i].localRotation=Ear(rabbit,i*2-1,twitch*live,
                    Max(roll,Max(fear,fast*stride*.7f)),gaze.Yaw*.18f*live);
            }

            var gesture=new Gesture(this,f,rest.y);
            for(int i=0;i<4;i++){
                bool fore=i<2;
                int side=i%2*2-1;
                // Deer walk in four beats then gather into a bound. Rabbits push off together behind.
                float lag=rabbit?(fore?.18f+.025f*side:0):Lerp(i==0?.25f:i==1?.75f:i==2?.5f:0,
                    (fore?.29f:0)+side*.035f,fast);
                float p=Repeat(phase+lag,1);
                float duty=rabbit?Lerp(.37f,.21f,fast):Lerp(.59f,.28f,fast);
                float swing=InverseLerp(duty,1,p);
                float lift=Sin(PI*swing)*stride;
                float pivot=ground.Lift(fore?side:-side);
                var home=Stand(rabbit,fore,side);
                var foot=home+v.normalized*(cycle*duty*stride*(.5f-Min(p/duty,1)+SmoothStep(0,1,swing)));
                float tuck=air*(1-.84f*fall);
                foot.y+=size*(lift*(.12f+fast*.086f)+pivot*.105f+tuck*(fore?.26f:.3f));
                foot.z+=size*tuck*(fore?-.11f:.13f);
                float step=f.hit.magnitude>1.1f&&side>0?Ease(.09f,.26f,t)*(1-Ease(.39f,.62f,t)):0;
                foot+=size*(f.hit.normalized*(step*.2f)+up*(Sin(PI*step)*.088f));
                foot=gesture.Paw(foot,fore,side);
                ref var leg=ref legs[i];
                bool contact=f.clip.action is (MotionId.Walk or MotionId.Turn or MotionId.Idle or MotionId.Look or MotionId.Fear or MotionId.Rush)&&lift<.001f&&pivot<.02f&&air<.03f&&step==0&&drop==0;
                foot=leg.plant.Place(root,foot,contact,false,(rabbit?.115f:.17f)*size,ground.Pivot,pivot);
                var folded=rabbit?new Vector3(.135f,.11f+side*.055f,home.z+side*.032f):
                    new Vector3(.77f+side*.06f,.21f+side*.127f,home.z+side*.075f);
                foot=Vector3.Lerp(foot,folded,roll);
                if(fore){
                    var shoulder=leg.upper.localPosition;
                    shoulder.z=(rabbit?.10f:.35f)+(foot.z-home.z)*.36f*stride;
                    shoulder.y=(rabbit?0:-.01f)-stride*.042f*size;
                    leg.upper.localPosition=shoulder;
                }
                Solve(root,leg,foot,fore,lift,tuck,roll,rabbit);
            }
            gesture.Finish(this);
        }
    }
}
