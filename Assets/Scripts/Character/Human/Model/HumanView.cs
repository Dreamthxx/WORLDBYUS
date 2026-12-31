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

        // The player already owns this skeleton. Never spawn a second model for actions.
        internal sealed class LiveJoints : IRigJoints
        {
            internal readonly Transform[] bones=new Transform[(int)RigSocket.Count];
            internal LiveJoints(Transform root)
            {
                foreach(var node in root.GetComponentsInChildren<Transform>(true))
                    if(Joints.TryGetValue(node.name,out var socket))bones[(int)socket]=node;
            }
            public Transform At(RigSocket joint)=>bones[(int)joint];
        }

        internal const string Resource="Characters/Human";
        internal static BodyProfile Register()
        {
            var profile=new BodyProfile("human","인간 마법사",Resource,Joints.Values,
                new CastAnchor(RigSocket.RightHand,new Vector3(0,-.075f,0),new Vector3(.24f,1.24f,.53f),true),
                new Bounds(Vector3.up,Vector3.one*2),new Vector3(.65f,1.8f,.65f),
                (model,source,parent)=>new HumanView(model,source,parent),1,1.96f,5,hasHands:true);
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
            transition=new PoseTransition(bones);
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
        protected override void ResetJoints()
        {
            fabric.sharedMesh=cloth;
            At(RigSocket.LeftHand).localRotation=Quaternion.identity;
            gait.ResetPose();arms.ResetPose();
            gait.Sample(1f/30,default,default,true,0,0,false,default,default,0,0);
            arms.Sample(1f/30,0,10,false,Vector3.forward,false,0,default);
            mantle.ResetCloth(rest);
        }
        protected override void SolvePose(in MotionFrame f)
        {
            var action=f.clip.action;
            if(action==MotionId.Mirror&&nodes.Count>0){Copy();return;}
            if(action==MotionId.Hold){
                for(int i=0;i<bones.Length;i++)if(bones[i])bones[i].localRotation=held[i];
                return;
            }
            if(fabric.sharedMesh!=cloth)ResetJoints();
            float t=f.time,dt=f.dt;
            if(dt<=0)return;
            var lean=action==MotionId.Hit?f.hit*HitReaction.Weight(f.age,.32f):default;
            bool aim=action==MotionId.Aim;
            At(RigSocket.LeftHand).localRotation=Quaternion.identity;
            gait.SampleSpell(f);
            arms.Sample(dt,t,10,aim,
                Quaternion.Euler(f.pitch,f.yaw,0)*Vector3.forward,action==MotionId.Death,0,lean);
            if(f.collapse>0)FallPose.Align(At(RigSocket.Hips),f.fallDirection,Vector3.left,gait.Buckle);
            BipedPose.Apply(this,f);
        }
        protected override void AfterPose(in MotionFrame f)
        {
            var action=f.clip.action;
            if(f.dt<=0||action is MotionId.Hold or MotionId.Mirror)return;
            float tuck=action==MotionId.Roll?MotionPath.RollTuck(f.phase):0;
            mantle.Sample(f.dt,f.time,tuck,action==MotionId.Swim);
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
