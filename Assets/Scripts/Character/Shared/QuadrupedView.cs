using UnityEngine;
using static Boxsand.RigSocket;

namespace Boxsand
{
    internal abstract partial class QuadrupedView : CharacterView
    {
        readonly SkinnedMeshRenderer skin;
        readonly ToonEntity ink;
        protected readonly Transform hips,chest,head,tail,neck;
        protected readonly Transform[] sockets=new Transform[(int)RigSocket.Count];
        protected readonly Leg[] legs=new Leg[4];
        protected struct Leg
        {
            internal Transform upper,lower,ankle,paw;
            internal FootPlant plant;
        }
        protected static readonly RigSocket[] joints={
            Head,Chest,Hips,LeftEar,RightEar,LeftShoulder,RightShoulder,LeftElbow,RightElbow,
            LeftHand,RightHand,LeftHip,RightHip,LeftKnee,RightKnee,LeftFoot,RightFoot
        };

        protected QuadrupedView(BodyProfile model,Transform parent):base(model,parent)
        {
            skin=root.GetComponent<SkinnedMeshRenderer>();
            transition=new PoseTransition(skin.bones);
            hips=sockets[(int)Hips]=root.Find("Hips");
            chest=sockets[(int)Chest]=hips.Find("Chest");
            neck=chest.Find("Neck");
            head=sockets[(int)Head]=(neck?neck:chest).Find("Head");
            tail=hips.Find("Tail");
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
        }

        internal override Transform At(RigSocket joint)=>sockets[(int)joint];
        internal override void Tint(MaterialPropertyBlock block)=>skin.SetPropertyBlock(block);
        internal override void Layer(int layer)=>root.gameObject.layer=layer;
        internal override void Dispose(){if(ink)ink.Release();}
    }
}
