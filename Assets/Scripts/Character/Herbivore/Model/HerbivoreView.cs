using UnityEngine;

namespace Boxsand
{
    internal sealed partial class HerbivoreView : QuadrupedView
    {
        readonly bool rabbit;
        readonly Vector3 rest;
        internal static BodyProfile Register(bool rabbit)
        {
            string name=rabbit?"Rabbit":"Deer";
            float height=rabbit?.58f:2.17f;
            return new BodyProfile(rabbit?"rabbit":"deer",rabbit?"토끼":"사슴","Characters/"+name,joints,
                rabbit?new CastAnchor(RigSocket.Head,new Vector3(0,-.03f,.15f),new Vector3(0,.255f,.31f)):
                    new CastAnchor(RigSocket.Head,new Vector3(0,-.095f,.31f),new Vector3(0,1.435f,.94f)),
                new Bounds(Vector3.up*(height*.5f),rabbit?new Vector3(.39f,height,.66f):new Vector3(.88f,height,1.66f)),
                rabbit?new Vector3(.27f,.38f,.51f):new Vector3(.54f,1.36f,1.38f),
                (profile,_,parent)=>new HerbivoreView(profile,parent,rabbit),1,height,rabbit?.76f:1.65f,
                hasHands:false,framing:rabbit?1.14f:1,quadruped:true);
        }

        internal HerbivoreView(BodyProfile model,Transform parent,bool rabbit):base(model,parent)
        {
            this.rabbit=rabbit;
            rest=hips.localPosition;
            ResetPose();
        }

        protected override void ResetJoints()
        {
            Tint(null);
            clock=phase=0;
            lastYaw=root.eulerAngles.y;
            gaze=default;
            ground=default;
            for(int i=0;i<4;i++)legs[i].plant=default;
            Pose(new MotionFrame{clip=profile.Clip(0),grounded=true});
        }

#if UNITY_EDITOR
        // Prefab thumbnails and direct placement also need the bent resting pose.
        internal static void RestPose(Transform root,bool rabbit)
        {
            var hips=root.Find("Hips");
            var chest=hips.Find("Chest");
            var head=chest.Find("Neck/Head");
            for(int i=0;i<4;i++){
                bool fore=i<2;
                int side=i%2*2-1;
                string suffix=side<0?" L":" R";
                if(fore)head.Find("Ear"+suffix).localRotation=Ear(rabbit,side,0,0,0);
                var upper=(fore?chest:hips).Find((fore?"Shoulder":"Hip")+suffix);
                var lower=upper.GetChild(0);
                var ankle=lower.GetChild(0);
                var leg=new Leg{upper=upper,lower=lower,ankle=ankle,paw=ankle.GetChild(0)};
                Solve(root,leg,Stand(rabbit,fore,side),fore,0,0,0,rabbit);
            }
        }
#endif
    }
}
