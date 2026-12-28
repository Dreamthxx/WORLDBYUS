using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand
{
    internal sealed class HumanView : CharacterView
    {
        static readonly Dictionary<string,RigSocket> Joints=new(){
            {"Hood",RigSocket.Head},{"Spine",RigSocket.Chest},{"Hips",RigSocket.Hips},
            {"Wrist L",RigSocket.LeftHand},{"Wrist R",RigSocket.RightHand},
            {"Ankle L",RigSocket.LeftFoot},{"Ankle R",RigSocket.RightFoot},
            {"Shoulder L",RigSocket.LeftShoulder},{"Shoulder R",RigSocket.RightShoulder},
            {"Elbow L",RigSocket.LeftElbow},{"Elbow R",RigSocket.RightElbow},
            {"Thigh L",RigSocket.LeftHip},{"Thigh R",RigSocket.RightHip},
            {"Knee L",RigSocket.LeftKnee},{"Knee R",RigSocket.RightKnee}
        };

        internal const string Resource="Characters/Human";
        internal static BodyProfile Register()
        {
            var profile=new BodyProfile("human","인간 마법사",Resource,Joints.Values,
                new Bounds(Vector3.up,Vector3.one*2),new Vector3(.65f,1.8f,.65f),
                (model,source,parent)=>new HumanView(model,source,parent),1,1.96f,5);
            profile.Register(new MotionClip(MotionId.Aim,"조준",2));
            profile.Mode(MotionId.Hold);
            profile.Mode(MotionId.Mirror);
            return profile;
        }

        readonly Transform[] bones=new Transform[(int)RigSocket.Count];
        readonly List<(Transform source,Transform view)> nodes=new();
        readonly Quaternion[] held=new Quaternion[(int)RigSocket.Count];
        readonly LocomotionAnimator gait;
        readonly CastingPose arms;
        readonly MantleMotion mantle;
        readonly MeshFilter fabric,sourceFabric;
        readonly Mesh cloth;
        readonly Vector3[] rest;
        readonly ToonEntity ink;
        readonly Renderer[] renderers;
        internal override Transform At(RigSocket socket)=>bones[(int)socket];

        internal HumanView(BodyProfile profile,Transform source,Transform parent):base(profile,parent)
        {
            gait=root.GetComponent<LocomotionAnimator>();
            arms=root.GetComponentInChildren<CastingPose>();
            mantle=root.GetComponentInChildren<MantleMotion>();
            ink=root.GetComponent<ToonEntity>();
            renderers=root.GetComponentsInChildren<Renderer>(true);
            var model=source?source.Find("Model"):null;
            if(model)sourceFabric=model.GetComponentInChildren<MantleMotion>()?.GetComponent<MeshFilter>();
            Bind(root,model);
            fabric=mantle.GetComponent<MeshFilter>();
            cloth=mantle.EnsureCloth();
            if(!Application.isPlaying)ink.Dress();
            rest=cloth.vertices;
        }
        void Bind(Transform node,Transform source)
        {
            if(Joints.TryGetValue(node.name,out var socket))bones[(int)socket]=node;
            if(source)nodes.Add((source,node));
            foreach(Transform child in node)Bind(child,source?source.Find(child.name):null);
        }
        void Copy()
        {
            foreach(var (from,to) in nodes)if(from){
                to.SetLocalPositionAndRotation(from.localPosition,from.localRotation);
                to.localScale=from.localScale;
            }
            if(sourceFabric)fabric.sharedMesh=sourceFabric.sharedMesh;
        }
        internal override void Play(int clip,float rate,float look,float start,MotionPreset input=MotionPreset.Normal)
        {
            base.Play(clip,rate,look,start,input);
            if(profile.Clip(clip).action!=MotionId.Hold)return;
            for(int i=0;i<bones.Length;i++)if(bones[i])held[i]=bones[i].localRotation;
            if(fabric.sharedMesh!=cloth){
                cloth.vertices=fabric.sharedMesh.vertices;
                cloth.RecalculateNormals();
                cloth.RecalculateBounds();
                fabric.sharedMesh=cloth;
            }
        }
        internal override void Begin(bool mirror,bool copySource,Vector3 position)
        {
            Tint(null);
            base.Begin(mirror,copySource,position);
            if(copySource&&nodes.Count>0){
                Copy();
                profile.TryMotion(mirror?"Mirror":"Hold",out int id);
                Play(id,1,0,0);
            }
        }
        internal override void ResetPose()
        {
            fabric.sharedMesh=cloth;
            At(RigSocket.LeftHand).localRotation=Quaternion.identity;
            gait.ResetPose();arms.ResetPose();
            gait.Sample(1f/30,default,default,true,0,0,false,default,default,0,0);
            arms.Sample(1f/30,0,10,false,Vector3.forward,false,0,default);
            mantle.ResetCloth(rest);
        }
        internal override void Pose(in MotionFrame f)
        {
            var action=f.clip.action;
            if(action==MotionId.Mirror&&nodes.Count>0){Copy();return;}
            if(action==MotionId.Hold){
                for(int i=0;i<bones.Length;i++)if(bones[i])bones[i].localRotation=held[i];
                return;
            }
            if(fabric.sharedMesh!=cloth)ResetPose();
            float t=f.time,dt=f.dt;
            if(dt<=0)return;
            var lean=action==MotionId.Hit?f.hit*HitReaction.Weight(f.age,.32f):default;
            float crouch=action==MotionId.Crouch?SmoothStep(0,1,Min(t,2-t)*3):0;
            bool dash=action==MotionId.Dash&&t>=.16f&&t<.305f;
            bool aim=action==MotionId.Aim;
            At(RigSocket.LeftHand).localRotation=Quaternion.identity;
            gait.Sample(dt,f.velocity+Vector3.up*f.up,f.velocity,f.grounded,crouch,crouch*.45f,dash,
                dash&&f.velocity.sqrMagnitude>.01f?f.velocity.normalized:root.forward,lean,f.collapse,0);
            arms.Sample(dt,t,10,aim,
                Quaternion.Euler(f.pitch,f.yaw,0)*Vector3.forward,action==MotionId.Death,0,lean);
            BipedPose.Apply(this,f);
            float tuck=action==MotionId.Roll?MotionPath.Ease(.14f,.32f,f.phase)*(1-MotionPath.Ease(.54f,.83f,f.phase)):0;
            mantle.Sample(dt,t,tuck,action==MotionId.Swim);
        }
        internal override void Tint(MaterialPropertyBlock block){
            foreach(var item in renderers)item.SetPropertyBlock(block);
        }
        internal override void Layer(int layer){
            root.gameObject.layer=layer;
            foreach(var item in renderers)item.gameObject.layer=layer;
        }
        internal override void Dispose()
        {
            if(!Application.isPlaying){ink.Release();Object.DestroyImmediate(cloth);}
        }
    }
}
