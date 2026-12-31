using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static Boxsand.MotionPath;

namespace Boxsand
{
    internal sealed partial class WolfView
    {
        GroundPose ground;
        GazePose gaze;
        float gait,clock,lastYaw;

        protected override void SolvePose(in MotionFrame f)
        {
            float dt=f.dt,t=f.age;
            var id=f.clip.action;
            var v=root.InverseTransformDirection(f.velocity);
            v.y=0;
            float yaw=root.eulerAngles.y;
            float speed=v.magnitude;
            ground.Tick(f.grounded,f.up,dt>0?DeltaAngle(lastYaw,yaw)/dt:0,speed,dt);
            lastYaw=yaw;
            gaze.Track(f.yaw,f.pitch,dt);
            clock+=dt;
            float downed=Ease(.06f,.73f,f.collapse);
            float live=1-downed;
            float breath=Sin(clock*3.2f)*live;
            float fear=id==MotionId.Fear?Ease(0,.19f,t)*(1-Ease(1,1.6f,t)):0;
            float crouch=0,reach=0,bite=0,catchStep=0;
            if(id==MotionId.Pounce){
                float flight=t-LaunchAt;
                crouch=Ease(0,.14f,t)*(1-Ease(-.04f,.075f,flight));
                reach=Ease(-.035f,.125f,flight)*(1-Ease(.32f,.49f,flight));
                bite=Ease(.10f,.24f,flight)*(1-Ease(.27f,.37f,flight));
                catchStep=Ease(-.04f,.066f,t-LandAt)*(1-Ease(.075f,.225f,t-LandAt));
            }
            var recoil=f.hit*HitReaction.Weight(t,.48f);
            float air=ground.Air*live,fall=ground.Descent,land=ground.Landing*live;
            float stride=Clamp01(speed*1.8f)*(1-air)*live;
            float gallop=InverseLerp(2.9f,5.6f,speed);
            float cycle=Lerp(.75f,1.94f,InverseLerp(.7f,5.8f,speed))+.85f*InverseLerp(5.8f,10,speed);
            gait=Repeat(gait+dt*speed/cycle,1);
            float beat=Sin(4*PI*gait)*stride;
            float swing=Sin(2*PI*gait)*stride;
            // Pelvis rises as the hind legs drive. The shoulders and tail follow later.
            float bound=gallop*stride;
            float drive=Cos(2*PI*(gait-.10f))*bound;
            float tuck=.11f*catchStep+.13f*land+.19f*crouch+.075f*fear+.034f*recoil.magnitude;
            float pitch=air*Lerp(-13,10,fall)+crouch*6+land*7+recoil.z*16;
            hips.localPosition=new Vector3(0,Lerp(.63f+.006f*breath+.018f*beat+.063f*drive-.037f*bound-tuck,.16f,downed),-.31f)
                +recoil*.066f;
            hips.localRotation=Quaternion.Euler(pitch*.43f+drive*8-6*reach,0,downed*89-13*recoil.x+2*swing);
            float turn=GazePose.Chest(0,gaze.Yaw,41,37)*live;
            chest.localRotation=Quaternion.Euler(pitch*.57f+breath*.93f+10*swing*gallop-5*drive+8*catchStep+downed*7,
                turn+2*swing-5*downed,-9*recoil.x-4*swing);
            head.localRotation=Quaternion.Euler(gaze.Pitch*live+2*breath+16*crouch+11*fear+reach*20-bite*32-6*swing*gallop-5*drive+11*downed,
                gaze.Yaw*live-turn+Sin(1.6f*clock)*3*live+downed*8,4*swing-8*recoil.x);
            head.localPosition=new Vector3(0,.21f-.052f*reach-.032f*bound,.54f+.106f*reach-.055f*crouch+.043f*bound);
            tail.localRotation=Quaternion.Euler(-8+17*stride+23*reach+13*swing*gallop-12*catchStep-35*fear+9*downed,12*Sin(clock*2)*live+5*swing,0);
            brush.localRotation=Quaternion.Euler(6+4*breath-15*fear-17*drive,10*Sin(clock*2-.8f)*live,0);
            for(int i=0;i<2;i++)
                sockets[(int)RigSocket.LeftEar+i].localRotation=Quaternion.Euler(-8-39*fear-34*reach-23*bound-21*downed,
                    (i*2-1)*(12+6*Sin(3*clock+i)*live),(1-2*i)*(9+17*fear));
            float scale=root.lossyScale.x;
            var gesture=new Gesture(this,f,.63f);
            for(int i=0;i<4;i++){
                bool front=i<2;
                int side=i%2==0?-1:1;
                // Opposite diagonal pairs at a trot. At a gallop the rear pair gathers under the body.
                float phase=Repeat(gait+(i==0||i==3?0:.5f)+(i==1||i==3?.36f*gallop:0),1);
                float duty=Lerp(.58f,.255f,gallop);
                float swingTime=InverseLerp(duty,1,phase);
                float offset=.5f-Min(phase/duty,1)+SmoothStep(0,1,swingTime);
                float lift=Sin(PI*swingTime)*stride;
                var foot=new Vector3(side*.115f,.04f,front?.33f:-.35f)+v.normalized*(cycle*duty*offset*stride);
                float pivot=ground.Lift(front?side:-side);
                foot.y+=lift*(.095f+.125f*gallop)+pivot*.079f;
                foot+=up*(air*(front?.18f:.22f)*(1-.84f*fall)+reach*(front?.19f:-.05f));
                // Reach past the planted stride in suspension, fold under the body on recovery.
                foot.z+=lift*gallop*(front?-.17f:.20f)*Sin(2*PI*swingTime);
                foot.z+=air*(front?-.08f:.11f)+reach*(front?.43f:-.39f);
                float step=f.hit.magnitude>1.1f&&side>0?Ease(.09f,.26f,t)*(1-Ease(.39f,.62f,t)):0;
                foot+=f.hit.normalized*(step*.18f)+up*(Sin(PI*step)*.073f);
                foot=gesture.Paw(foot,front,side);
                ref var leg=ref legs[i];
                bool contact=f.clip.action is (MotionId.Walk or MotionId.Turn or MotionId.Idle or MotionId.Look or MotionId.Fear or MotionId.Rush)&&lift<.001f&&pivot<.02f&&air<.03f&&step==0&&downed==0;
                foot=leg.plant.Place(root,foot,contact,false,.13f,ground.Pivot,pivot);
                foot=Vector3.Lerp(foot,new Vector3(.49f+side*.06f,.164f+side*.09f,front?.44f+side*.06f:-.31f+side*.09f),downed);
                var basis=root.rotation*Quaternion.Euler(0,0,89*downed);
                var ankleRot=basis*Quaternion.Euler((front?-12:-27)+lift*30+air*(front?28:6)+(front?-72:67)*reach,0,0);
                // The shoulder blade slides with the foreleg through stance.
                if(front)leg.upper.localPosition=new Vector3(side*.11f,.02f-.024f*stride,.30f+(foot.z-.33f)*.31f*stride);
                var goal=root.TransformPoint(foot)-ankleRot*leg.paw.localPosition*scale;
                var knee=TwoBoneIK.Solve(goal-leg.upper.position,basis*(front?back:forward),
                    (front?.30f:.29f)*scale,(front?.26f:.28f)*scale,out var end);
                leg.upper.rotation=Quaternion.FromToRotation(basis*down,knee)*basis;
                leg.lower.rotation=Quaternion.FromToRotation(basis*down,end-knee)*basis;
                leg.ankle.rotation=ankleRot;
                leg.paw.rotation=basis*Quaternion.Euler(26*lift+18*air-24*reach,0,0);
            }
            gesture.Finish(this);
        }
    }
}
