using UnityEngine;
using static Boxsand.RigSocket;

namespace Boxsand
{
    internal sealed partial class WolfView : CharacterView
    {
        internal const float LaunchAt=.3f,LandAt=LaunchAt+4.2f/9;
        readonly SkinnedMeshRenderer skin;
        readonly ToonEntity ink;
        readonly Transform hips,chest,head,tail,brush;
        readonly Transform[] sockets=new Transform[(int)RigSocket.Count];
        readonly Leg[] legs=new Leg[4];
        internal Vector3 Muzzle=>head.TransformPoint(0,-.04f,.26f);
        internal static BodyProfile Register()
        {
            var model=new BodyProfile("wolf","늑대","Characters/Wolf",new[]{
                Head,Chest,Hips,LeftEar,RightEar,LeftShoulder,RightShoulder,LeftElbow,RightElbow,
                LeftHand,RightHand,LeftHip,RightHip,LeftKnee,RightKnee,LeftFoot,RightFoot
            },new Bounds(Vector3.up*.55f,new Vector3(.75f,1.15f,2.3f)),new Vector3(.72f,1,1.4f),
                (profile,_,parent)=>new WolfView(profile,parent),1,1.12f,1.45f,1.5f,MotionId.Fear);
            model.Register(new MotionClip(MotionId.Pounce,"뛰어 물기",1.13f,1.68f));
            return model;
        }
        internal WolfView(BodyProfile model,Transform parent):base(model,parent)
        {
            skin=root.GetComponent<SkinnedMeshRenderer>();
            hips=sockets[(int)Hips]=root.Find("Hips");
            chest=sockets[(int)Chest]=hips.Find("Chest");
            head=sockets[(int)Head]=chest.Find("Head");
            tail=hips.Find("Tail");brush=tail.Find("Brush");
            for(int i=0;i<4;i++){
                bool fore=i<2,left=i%2==0;
                string side=left?" L":" R";
                var upper=(fore?chest:hips).Find((fore?"Shoulder":"Hip")+side);
                var lower=upper.GetChild(0);
                var ankle=lower.GetChild(0);
                var paw=ankle.GetChild(0);
                legs[i]=new Leg{upper=upper,lower=lower,ankle=ankle,paw=paw};
                sockets[(int)(fore?LeftShoulder:LeftHip)+i%2]=upper;
                sockets[(int)(fore?LeftElbow:LeftKnee)+i%2]=lower;
                sockets[(int)(fore?LeftHand:LeftFoot)+i%2]=paw;
                if(fore)sockets[(int)LeftEar+i]=head.Find("Ear"+side);
            }
            if(!Application.isPlaying){
                skin.updateWhenOffscreen=true;
                ink=ToonEntity.Palette(root);
                ink.pieces.Add((skin,1,false));
            }
            ResetPose();
        }

        internal override Transform At(RigSocket joint)=>sockets[(int)joint];
        internal override void Tint(MaterialPropertyBlock block)=>skin.SetPropertyBlock(block);
        internal override void Layer(int layer)=>root.gameObject.layer=layer;
        internal override void Dispose(){if(ink)ink.Release();}
        internal override void ResetPose()
        {
            Tint(null);
            gait=clock=0;lastYaw=root.eulerAngles.y;
            gaze=default;ground=default;
            for(int i=0;i<4;i++)legs[i].plant=default;
            Pose(new MotionFrame{grounded=true,clip=profile.Clip(0)});
        }
    }
}
