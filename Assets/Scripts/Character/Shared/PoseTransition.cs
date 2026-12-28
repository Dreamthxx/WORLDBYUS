using UnityEngine;

namespace Boxsand
{
    // Capture the pose actually on screen, including any earlier unfinished blend.
    // Bones only. Never interpolate the controller, actor root or gameplay clock.
    internal sealed class PoseTransition
    {
        readonly Transform[] bones;
        readonly Vector3[] positions;
        readonly Quaternion[] rotations;
        int state;
        internal bool Active=>duration>0;
        bool initialized;
        float elapsed,duration;

        internal PoseTransition(Transform[] joints)
        {
            bones=joints;
            positions=new Vector3[joints.Length];
            rotations=new Quaternion[joints.Length];
        }

        internal void Reset()
        {
            initialized=false;
            duration=0;
        }

        internal void Begin(MotionId action)
        {
            if(action is MotionId.Hold or MotionId.Mirror){
                // Exact copy/freeze on entry. The following action can blend out of it.
                initialized=true;state=(int)action;duration=0;
                return;
            }
            float seconds=action switch {
                MotionId.Hit=>.075f,
                MotionId.Roll or MotionId.Slide or MotionId.Pounce or MotionId.Takeoff or MotionId.Launch=>.09f,
                MotionId.Swim or MotionId.Climb=>.18f,
                _=>state==(int)MotionId.Swim?.2f:.125f
            };
            Begin((int)action,seconds);
        }

        internal void Begin(int next,float seconds)
        {
            if(initialized&&state==next)return;
            state=next;
            if(!initialized){initialized=true;return;}
            elapsed=0;
            duration=seconds;
            for(int i=0;i<bones.Length;i++){
                var bone=bones[i];
                if(bone)bone.GetLocalPositionAndRotation(out positions[i],out rotations[i]);
            }
        }

        internal void Finish(float dt)
        {
            if(duration<=0)return;
            elapsed+=dt;
            if(elapsed>=duration){duration=0;return;}
            float w=Mathf.SmoothStep(0,1,elapsed/duration);
            for(int i=0;i<bones.Length;i++){
                var bone=bones[i];
                if(!bone)continue;
                bone.GetLocalPositionAndRotation(out var p,out var q);
                bone.SetLocalPositionAndRotation(Vector3.LerpUnclamped(positions[i],p,w),
                    Quaternion.SlerpUnclamped(rotations[i],q,w));
            }
        }
    }
}
