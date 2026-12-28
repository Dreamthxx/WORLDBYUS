#if UNITY_EDITOR
using Boxsand;
using UnityEngine;
using static UnityEngine.Vector3;

public sealed partial class MotionProbe
{
    static void CheckQuadruped(CharacterView view)
    {
        const float dt=1f/30;
        var root=view.root;
        bool rabbit=view.profile==BodyProfile.Rabbit,wolf=view.profile==BodyProfile.Wolf;
        string name=view.profile.key;
        float floor=rabbit?.021f:wolf?.04f:.05f;
        float height=rabbit?.2f:wolf?.63f:1.03f;
        float unit=rabbit?.245f:1;
        var origin=root.position;
        Transform hip=view.At(RigSocket.Hips),chest=view.At(RigSocket.Chest);
        Transform front=view.At(RigSocket.LeftHand),back=view.At(RigSocket.LeftFoot);
        Transform Fore(RigSocket id)=>view.At(id==RigSocket.LeftFoot?RigSocket.LeftHand:RigSocket.RightHand);
        void Require(bool ok,string test){
            if(!ok)throw new System.Exception(name+" "+test);
            Debug.Log("MOTION_CHECK "+name+" "+test);
        }
        void Reset(){
            root.SetPositionAndRotation(zero,Quaternion.identity);
            view.ResetPose();
        }
        void Frame(MotionId id,int i,Vector3 hit=default,MotionPreset preset=MotionPreset.Normal){
            if(!view.profile.TryMotion(id.ToString(),out int n))throw new System.Exception("Missing "+name+" "+id);
            var clip=view.profile.Clip(n);
            view.Evaluate(clip,i*dt,dt,view.NominalVelocity(clip),0,hit,true,preset);
        }
        Reset();
        var rest=new IdleCheck(view.At,view.profile);
        var anchor=front.position;
        float drift=0;
        for(int i=0;i<180;i++){
            Frame(MotionId.Idle,i);rest.Sample();
            drift=Mathf.Max(drift,Distance(anchor,front.position));
        }
        rest.Verify(name);
        Require(drift<.002f,"M1001 forepaw drift "+drift);
        Reset();
        for(int i=0;i<90;i++){
            Frame(MotionId.Look,i);
            if(i==28)CheckGaze(name,view.At,1);
            if(i==62)CheckGaze(name,view.At,-1);
        }
        Reset();
        var rear=new WalkCheck(view.At,floor);
        var leading=new WalkCheck(Fore,floor);
        for(int i=0;i<78;i++){
            Frame(MotionId.Walk,i);
            leading.Sample();rear.Sample();
        }
        leading.Verify(name+" fore");rear.Verify(name+" hind");
        Reset();
        float spread=1,lift=0;
        for(int i=0;i<=60;i++){
            Frame(MotionId.Turn,i);
            spread=Mathf.Min(spread,Distance(front.position,view.At(RigSocket.RightHand).position),
                Distance(back.position,view.At(RigSocket.RightFoot).position));
            lift=Mathf.Max(lift,front.position.y);
        }
        Require(spread>.07f&&lift>floor+.045f*unit&&Mathf.Abs(hip.position.y-height)<.015f,"M2002 spacing "+spread);
        Reset();
        for(int i=0;i<=8;i++)Frame(MotionId.Jump,i);
        Require(front.position.y-root.position.y>floor+.1f*unit&&back.position.y-root.position.y>floor+.1f*unit,"M3002 tuck");
        Reset();
        for(int i=0;i<=4;i++)Frame(MotionId.Fall,i);
        float high=back.position.y-root.position.y;
        for(int i=5;i<=16;i++)Frame(MotionId.Fall,i);
        Require(back.position.y-root.position.y<high-.075f*unit,"M3003 extend");
        float Land(MotionPreset preset){
            Reset();
            float low=float.PositiveInfinity;
            for(int i=0;i<=33;i++){
                Frame(MotionId.Land,i,default,preset);
                low=Mathf.Min(low,hip.position.y);
            }
            Require(Mathf.Abs(hip.position.y-height)<.01f,"M3004 return");
            return low;
        }
        Require(Land(MotionPreset.Normal)>Land(MotionPreset.Strong)+.04f*unit,"M3004 compression");
        foreach(var dir in new[]{left,right,forward,Vector3.back}){
            Reset();
            for(int i=0;i<=9;i++)Frame(MotionId.Hit,i,dir);
            float impact=Dot(chest.up,dir);
            for(int i=10;i<=27;i++)Frame(MotionId.Hit,i,dir);
            Require(impact>.20f&&Mathf.Abs(Dot(chest.up,dir))<.04f,"M7001 "+dir);
        }
        Reset();
        var rightHind=view.At(RigSocket.RightFoot);
        float initial=rightHind.position.x;
        for(int i=0;i<=14;i++)Frame(MotionId.Hit,i,right,MotionPreset.Strong);
        Require(rightHind.position.x>initial+.12f*unit,"M7001 strong recovery step");
        Reset();
        if(wolf){
            for(int i=0;i<=Mathf.RoundToInt((WolfView.LaunchAt+WolfView.LandAt)*15);i++)Frame(MotionId.Pounce,i);
            Require(root.position.y>.4f&&front.position.z-root.position.z>.57f,"M4018 reach");
        }else{
            var ear=view.At(RigSocket.LeftEar);
            var upright=ear.localRotation;
            for(int i=0;i<=12;i++)Frame(MotionId.Fear,i);
            Require(hip.position.y<height-.08f*unit&&Quaternion.Angle(upright,ear.localRotation)>18,"M8002 crouch and ears");
            for(int i=0;i<=12;i++)Frame(MotionId.Walk,i);
        }
        root.position=zero;
        for(int i=0;i<=36;i++)Frame(MotionId.Death,i);
        var still=front.position;
        var head=view.At(RigSocket.Head);
        var facing=head.rotation;
        for(int i=37;i<=66;i++)Frame(MotionId.Death,i);
        Require(hip.position.y<(rabbit?.13f:wolf?.2f:.25f)&&Mathf.Abs(chest.up.y)<.1f&&Distance(still,front.position)<.001f&&
            Quaternion.Angle(facing,head.rotation)<.1f,"M7003 interrupted movement and held collapse");
        Reset();
        Require(Mathf.Abs(hip.position.y-height)<.01f&&chest.up.y>.99f,"M7003 reset");
        root.position=origin;view.ResetPose();
    }
}
#endif
