using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boxsand
{
    internal enum RigSocket
    {
        Head, Chest, Hips, LeftHand, RightHand, LeftFoot, RightFoot, LeftEar, RightEar, Club,
        LeftShoulder, RightShoulder, LeftElbow, RightElbow, LeftHip, RightHip, LeftKnee, RightKnee, Count
    }

    // Lookups also run in worker trials. Only the renderer calls the view factory.
    internal sealed class BodyProfile
    {
        static readonly Dictionary<string,RigSocket> names=new(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string,BodyProfile> profiles=new(StringComparer.Ordinal);
        internal static readonly BodyProfile Human, Goblin, Wolf, Deer, Rabbit;
        internal readonly bool Quadruped,HasHands;
        internal static readonly List<BodyProfile> Models=new();
        static readonly Dictionary<GoblinRole,BodyProfile> roles=new();
        internal readonly List<MotionClip> clips=new();
        internal readonly int requiredCount,commonCount;
        internal readonly string key,name,resource;
        internal string path=>"Assets/Resources/"+resource+".prefab";
        internal readonly float Scale,Height,Stride,Framing;
        internal static BodyProfile For(GoblinRole role)=>roles[role];
        readonly Dictionary<string,int> motions=new(StringComparer.OrdinalIgnoreCase);
        readonly bool[] available=new bool[(int)RigSocket.Count];
        readonly Func<BodyProfile,Transform,Transform,CharacterView> create;
        internal CharacterView CreateView(Transform source,Transform parent)=>create(this,source,parent);
        internal Transform Spawn(Transform parent=null)
        {
            var prefab=Resources.Load<GameObject>(resource);
            if(!prefab)throw new InvalidOperationException($"Missing {resource}. Run Boxsand > Bake character models.");
            var actor=UnityEngine.Object.Instantiate(prefab,parent,false).transform;
            actor.localScale=Vector3.one*Scale;
            return actor;
        }
        internal readonly CastAnchor cast;
        internal readonly Bounds Bounds;
        internal readonly Vector3 Collision;

        static BodyProfile()
        {
            for(int i=0;i<(int)RigSocket.Count;i++)names.Add(((RigSocket)i).ToString(),(RigSocket)i);
            Human=HumanView.Register();
            profiles.Add("player",Human);
            foreach(GoblinRole role in Enum.GetValues(typeof(GoblinRole)))roles.Add(role,GoblinView.Register(role));
            Goblin=For(GoblinRole.Brawler);
            Wolf=WolfView.Register();
            Deer=HerbivoreView.Register(false);
            Rabbit=HerbivoreView.Register(true);
        }

        internal BodyProfile(string key,string name,string resource,IEnumerable<RigSocket> joints,CastAnchor cast,Bounds bounds,Vector3 collision,
            Func<BodyProfile,Transform,Transform,CharacterView> create,float scale,float height,float stride,bool hasHands,float framing=1,bool quadruped=false)
        {
            foreach(var joint in joints)available[(int)joint]=true;
            Bounds=bounds;
            Collision=collision;
            this.create=create;
            this.key=key;this.name=name;this.resource=resource;
            Scale=scale;Height=height*scale;Stride=stride;Framing=framing;
            this.cast=cast;cast.Validate(this);
            Models.Add(this);
            Quadruped=quadruped;HasHands=hasHands;
            requiredCount=MotionCatalog.Common(this);
            if(HasHands)MotionCatalog.Hands(this);
            commonCount=clips.Count;
            profiles.Add(key,this);
        }

        internal void Register(MotionClip clip)
        {
            motions.Add(clip.key,clips.Count);
            motions.Add(clip.number,clips.Count);
            clips.Add(clip);
        }
        // Only Hold and Mirror are script-only playback modes.
        readonly List<MotionClip> modes=new();
        internal void Mode(MotionId action){
            var mode=new MotionClip(action,"",0);
            modes.Add(mode);
            motions.Add(mode.key,-modes.Count);
        }
        internal MotionClip Clip(int id)=>id<0?modes[-id-1]:clips[id];
        internal bool Supports(RigSocket joint)=>available[(int)joint];
        internal bool TryMotion(string name,out int id)
        {
            id=0;
            return name!=null&&motions.TryGetValue(name,out id);
        }
        internal static BodyProfile Find(string key)=>key!=null&&profiles.TryGetValue(key,out var profile)?profile:null;
        internal static bool Bone(string name,out RigSocket joint)
        {
            joint=default;
            return name!=null&&names.TryGetValue(name,out joint);
        }
    }
}
