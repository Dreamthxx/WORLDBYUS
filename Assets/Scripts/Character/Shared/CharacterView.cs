using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand
{
    // Visual input for the same procedural solvers used by live characters.
    internal struct MotionFrame
    {
        internal MotionClip clip;
        internal MotionPreset preset;
        internal Vector3 velocity,hit;
        internal float dt,time,age,yaw,pitch,up,phase,collapse;
        internal bool grounded,studio;
    }

    internal abstract class CharacterView
    {
        internal readonly Transform root;
        internal readonly BodyProfile profile;
        MotionClip current;
        Vector3 previous;
        float elapsed,speed,gaze;
        MotionPreset preset;

        protected CharacterView(BodyProfile profile,Transform parent)
        {
            this.profile=profile;
            root=profile.Spawn(parent);
        }

        internal abstract Transform At(RigSocket joint);
        internal abstract void ResetPose();
        internal abstract void Pose(in MotionFrame frame);
        internal abstract void Tint(MaterialPropertyBlock block);
        internal abstract void Layer(int layer);
        internal abstract void Dispose();

        internal virtual void Begin(bool option,bool copySource,Vector3 position)
        {
            previous=position;
            root.SetLocalPositionAndRotation(default,Quaternion.identity);
            root.gameObject.SetActive(true);
            Layer(root.parent.gameObject.layer);
            ResetPose();
            Play(0,1,0,0);
        }
        internal virtual void Play(int clip,float rate,float look,float start,MotionPreset input=MotionPreset.Normal)
        {
            current=profile.Clip(clip);
            preset=input;
            elapsed=start;speed=rate;gaze=look;
        }
        internal virtual Vector3 NominalVelocity(MotionClip clip)=>clip.action switch {
            MotionId.Walk=>Vector3.forward*profile.Stride,
            _=>default
        };

        internal void Sample(float dt,Vector3 position)
        {
            var delta=position-previous;
            previous=position;
            float step=dt*speed;
            elapsed+=step;
            var velocity=step>0?Vector3.ClampMagnitude(delta/(step*profile.Scale),8.3f):default;
            Evaluate(current,elapsed,step,velocity,gaze,Vector3.back,false,preset);
        }

        // Studio supplies a representative trajectory. Skill instances keep their owner's world transform.
        internal void Evaluate(MotionClip clip,float t,float dt,Vector3 velocity,float look,Vector3 hit,bool studio,
            MotionPreset input=MotionPreset.Normal)
        {
            var id=clip.action;
            if(id==MotionId.Turn)root.Rotate(0,190*Sin(PI*t)*dt,0);
            float phase=clip.frames>0?Clamp01(t*30/clip.frames):0;
            float delay=studio?.15f:0;
            if(id==MotionId.Hit&&input==MotionPreset.Strong)hit*=1.5f;
            var frame=new MotionFrame{
                clip=clip,preset=input,dt=dt,time=t,velocity=velocity,phase=phase,studio=studio,
                age=id==MotionId.Hit?Max(0,t-delay):t,
                yaw=id==MotionId.Look&&look==0?82*Sin(2*PI*t/3):look,
                pitch=id==MotionId.Look?18*Sin(4*PI*t/3):0,
                hit=clip.Directional&&(id!=MotionId.Hit||t>=delay)?hit:default,
                collapse=id switch {
                    MotionId.Death=>t,
                    MotionId.StandUp=>1.18f*(1-phase),
                    _=>0
                }
            };
            float y=MotionPath.Sample(profile,ref frame);
            if(studio)root.position=Vector3.ProjectOnPlane(root.position,Vector3.up)+
                frame.velocity*(dt*profile.Scale)+Vector3.up*(y*profile.Scale);
            // These motions supply their own leg rhythm, independent of travel speed.
            if(id is MotionId.Roll or MotionId.Climb or MotionId.Swim)frame.velocity=default;
            Pose(frame);
        }
    }
}
