using UnityEngine;

namespace Boxsand
{
    internal sealed partial class WolfView : QuadrupedView
    {
        internal const float LaunchAt=.2f,LandAt=LaunchAt+4.2f/9,RecoverAt=.9f;
        readonly Transform brush;
        internal Vector3 Muzzle=>head.TransformPoint(0,-.04f,.26f);
        internal static BodyProfile Register()
        {
            var model=new BodyProfile("wolf","늑대","Characters/Wolf",joints,
                new CastAnchor(RigSocket.Head,new Vector3(0,-.04f,.29f),new Vector3(0,.81f,.83f)),
                new Bounds(Vector3.up*.55f,new Vector3(.75f,1.15f,2.3f)),new Vector3(.72f,1,1.4f),
                (profile,_,parent)=>new WolfView(profile,parent),1,1.12f,1.45f,hasHands:false,framing:1.5f,quadruped:true);
            model.Register(new MotionClip(MotionId.Pounce,"뛰어 물기",RecoverAt,1.68f));
            return model;
        }
        internal WolfView(BodyProfile model,Transform parent):base(model,parent)
        {
            brush=tail.Find("Brush");
            ResetPose();
        }
        protected override void ResetJoints()
        {
            Tint(null);
            gait=clock=0;lastYaw=root.eulerAngles.y;
            gaze=default;ground=default;
            for(int i=0;i<4;i++)legs[i].plant=default;
            Pose(new MotionFrame{grounded=true,clip=profile.Clip(0)});
        }
    }
}
