using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static Boxsand.MotionId;
using static Boxsand.RigSocket;

namespace Boxsand
{
    // Targets are in the facing frame. Torso offsets use leg lengths, reaches use arm lengths.
    // Run after the model's own gait, before cloth and the caller's additive bone offsets.
    internal partial struct BipedPose
    {
        IRigJoints view;
        Transform root,hips,chest,head;
        bool human,shield,chief;
        float arm,leg,p,t;
        MotionId id;
        internal static bool EmptyHands(MotionId action)=>action is
            Punch or Toss or Gather or Fire or Burst or GroundCast or Channel or Swim or Climb
            or Lift or Push or Pull or Bind or Cheer or Roll or Eat or Drink or LieDown or Prone;

        internal static void Apply(CharacterView view,in MotionFrame f)
        {
            Apply(view,view.root,view.profile,f.clip.action,f);
        }

        internal static void Apply(IRigJoints view,Transform root,BodyProfile profile,MotionId action,in MotionFrame f)
        {
            if(f.clip?.native.HasValue==true||action is Idle or Look or Walk or Turn or Jump or Death
                or StandUp or Mirror or Hold or Aim)return;
            if(action==Hit&&f.preset!=MotionPreset.Strong)return;
            var b=new BipedPose{
                view=view,root=root,hips=view.At(Hips),chest=view.At(Chest),head=view.At(Head),
                id=action,p=f.phase,t=f.time,human=profile==BodyProfile.Human,
                chief=profile==BodyProfile.For(GoblinRole.Chief),
                shield=profile==BodyProfile.For(GoblinRole.Shield),
                arm=view.At(LeftElbow).localPosition.magnitude+view.At(LeftHand).localPosition.magnitude,
                leg=view.At(LeftKnee).localPosition.magnitude+view.At(LeftFoot).localPosition.magnitude
            };
            if(action==Roll)b.DodgeRoll();
            else if(action==Hit)b.CatchBalance(f.hit,f.age);
            else if(action is Fly or Swim or Climb)b.Travel(f);
            else if(action is Pierce or Stomp or Lift or Push or Pull)b.Interact(f);
            else if(action is Eat or Drink or LieDown or Prone)b.Rest();
            else if(action is Bind or Intimidate or Fear or Cheer or Dejected)b.React();
            else b.First(f);
        }

        float E(float a,float b)=>MotionPath.Ease(a,b,p);
        float W(float a,float b,float c,float d)=>E(a,b)*(1-E(c,d));
        float Wave(float cycles)=>Sin(2*PI*cycles*p);
        Vector3 Local(Transform node)=>root.InverseTransformPoint(node.position);
        Vector3 Point(RigSocket socket)=>Local(view.At(socket));

        // Rotate each segment from its freshly sampled direction to the solved one.
        // This retains the model's roll and avoids accumulating rotations across frames.
        void Solve(RigSocket start,RigSocket bend,RigSocket end,Vector3 goal,Vector3 pole,float weight)
        {
            var a=view.At(start);
            var b=view.At(bend);
            var c=view.At(end);
            if(weight<1){
                var old=ProjectOnPlane(Local(b)-Local(a),Local(c)-Local(a));
                if(old.sqrMagnitude>.000001f)pole=Slerp(old.normalized,pole.normalized,weight);
            }
            var mid=TwoBoneIK.Solve(goal-Local(a),pole,b.localPosition.magnitude,c.localPosition.magnitude,out var tip);
            a.rotation=Quaternion.FromToRotation(b.position-a.position,root.TransformDirection(mid))*a.rotation;
            b.rotation=Quaternion.FromToRotation(c.position-b.position,root.TransformDirection(tip-mid))*b.rotation;
        }

        void Foot(int side,Vector3 target,float amount,float pitch=0,bool preserve=false)
        {
            var socket=side<0?LeftFoot:RightFoot;
            var foot=view.At(socket);
            var rotation=foot.rotation;
            Solve(side<0?LeftHip:RightHip,side<0?LeftKnee:RightKnee,socket,
                preserve?target:Lerp(Local(foot),target,amount),new Vector3(.36f*side,0,1),amount);
            foot.rotation=preserve?rotation:Quaternion.Slerp(rotation,root.rotation*Quaternion.Euler(pitch,side*11,0),amount);
        }

        void Body(float w,float pitch=0,float yaw=0,float roll=0,float sink=0,float side=0,float forwardShift=0)
        {
            if(w<=0)return;
            if(sink!=0||side!=0||forwardShift!=0){
                var l=Point(LeftFoot);var r=Point(RightFoot);
                hips.localPosition+=leg*w*new Vector3(side,-sink,forwardShift);
                Foot(-1,l,w,preserve:true);Foot(1,r,w,preserve:true);
            }
            var q=root.rotation*Quaternion.Euler(w*pitch,w*yaw,w*roll)*Quaternion.Inverse(root.rotation);
            var old=head.rotation;
            chest.rotation=q*chest.rotation;
            head.rotation=Quaternion.Slerp(old,q*old,.44f);
        }
        void Face(float w,float pitch,float yaw=0,float tilt=0)
        {
            head.rotation=root.rotation*Quaternion.Euler(w*pitch,w*yaw,w*tilt)*Quaternion.Inverse(root.rotation)*head.rotation;
        }

        void Reach(int s,float w,Vector3 target,float angle=0,float yaw=0,float twist=0)
        {
            if(w<=0)return;
            var end=s<0?LeftHand:RightHand;
            var hand=view.At(end);
            var old=hand.rotation;
            if(shield&&s<0&&id is (Lift or Push or Bind or Channel or Eat or Drink or Prone or LieDown)){
                // Follow the grip with both hands. Tip the shield away from the floor.
                yaw=id==Lift?-90:yaw;
                angle=-65*(1-SmoothStep(0,1,InverseLerp(.13f,.34f,target.y)));
            }else if(shield&&s<0&&id!=Block){
                // Keep the shield outside the chest when the right hand is occupied.
                bool inward=id is Gather or Burst;
                target.x=Min(target.x,inward?-.09f:-.32f);
                target.y=Max(target.y,.31f);
                yaw=inward?-86:-55;angle=0;
            }
            var shoulder=s<0?LeftShoulder:RightShoulder;
            var basePoint=Point(shoulder);
            var offset=Lerp(Local(hand),target,w)-basePoint;
            // Keep some room between wrist and shoulder even halfway through a wind-up.
            if(offset.sqrMagnitude<arm*arm*.14f)
                offset=(offset.sqrMagnitude<1e-6f?Vector3.down:offset.normalized)*(.375f*arm);
            var pole=new Vector3(s*.78f,-1,-.48f);
            Solve(shoulder,s<0?LeftElbow:RightElbow,end,basePoint+offset,pole,w);
            if(human){
                // The glove extends along local -Y, in line with the forearm.
                // Roll the forearm about that axis without moving the solved wrist.
                var forearm=hand.parent;
                if(twist!=0)forearm.localRotation*=Quaternion.AngleAxis(w*Clamp(twist,-32,32),down);
                var aim=root.TransformDirection(Quaternion.Euler(angle,yaw,0)*forward);
                var local=forearm.InverseTransformDirection(aim);
                // Bias the palm toward the gesture. Keeping -Y dominant also avoids
                // flipping the hand when a wind-up points away from the target.
                var direction=new Vector3(.30f*local.x,-1,.18f*local.z);
                var bend=Quaternion.FromToRotation(down,direction);
                hand.localRotation=Quaternion.Slerp(hand.localRotation,bend,w);
            }else{
                // Goblin hands are weapon grips with their own authored facing.
                hand.rotation=Quaternion.Slerp(old,root.rotation*Quaternion.Euler(angle,yaw,twist),w);
            }
        }
        void Hand(int s,float w,float x,float y,float z,float angle=0,float yaw=0,float twist=0)
        {
            Reach(s,w,Point(s<0?LeftShoulder:RightShoulder)+arm*new Vector3(x,y,z),angle,yaw,twist);
        }
        void Pair(float w,float spread,float y,float z,float angle=0)
        {
            Hand(-1,w,-spread,y,z,angle);Hand(1,w,spread,y,z,angle);
        }
        void HoldObject(float w,float y,float z,float halfWidth)
        {
            var center=(Point(LeftShoulder)+Point(RightShoulder))*.5f;
            var offset=arm*new Vector3(0,y,z);
            Reach(-1,w,center+offset+left*(halfWidth*arm),0,75);
            Reach(1,w,center+offset+right*(halfWidth*arm),0,-75);
        }
    }
}
