using UnityEngine;

namespace Boxsand
{
    // Bone offsets are authored in model space. Only the worker trial uses a root-relative estimate.
    internal readonly struct CastAnchor
    {
        internal readonly RigSocket joint;
        internal readonly Vector3 local,estimate;
        readonly bool paired;
        internal CastAnchor(RigSocket joint,Vector3 local,Vector3 estimate,bool paired=false)
        {
            this.joint=joint;this.local=local;this.estimate=estimate;this.paired=paired;
        }
        internal void Validate(BodyProfile profile)
        {
            if(estimate.y<=0||!profile.Supports(joint)||paired&&(!profile.Supports(RigSocket.LeftHand)||
                !profile.Supports(RigSocket.RightHand))||joint==RigSocket.Club&&!profile.Supports(RigSocket.RightHand))
                throw new System.ArgumentException("잘못된 마법 발사점 "+profile.key);
        }
        internal Vector3 Resolve(IRigJoints rig,MotionId pose)
        {
            if(paired&&pose is MotionId.Gather or MotionId.Channel or MotionId.Burst)
                return (rig.At(RigSocket.LeftHand).position+rig.At(RigSocket.RightHand).position)*.5f;
            var bone=rig.At(joint);
            // The goblin rig scales stowed equipment down, including on unarmed copies.
            if(joint==RigSocket.Club&&(bone.localScale.y<.01f||BipedPose.EmptyHands(pose)))
                return rig.At(RigSocket.RightHand).position;
            return bone.TransformPoint(local);
        }
    }
}
