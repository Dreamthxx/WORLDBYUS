using System;
using System.Collections.Generic;
using UnityEngine;
using MoonSharp.Interpreter;

namespace Boxsand.Magic
{
    internal enum RigSocket
    {
        Head, Chest, Hips, LeftHand, RightHand, LeftFoot, RightFoot, LeftEar, RightEar, Club,
        LeftShoulder, RightShoulder, LeftElbow, RightElbow, LeftHip, RightHip, LeftKnee, RightKnee, Count
    }

    // Pure data shared by the worker trial and rendering. No Transform access on the worker.
    internal sealed class BodyProfile
    {
        internal static readonly Dictionary<string,RigSocket> PlayerBones=new(){
            {"Hood",RigSocket.Head},{"Spine",RigSocket.Chest},{"Hips",RigSocket.Hips},
            {"Wrist L",RigSocket.LeftHand},{"Wrist R",RigSocket.RightHand},
            {"Ankle L",RigSocket.LeftFoot},{"Ankle R",RigSocket.RightFoot},
            {"Shoulder L",RigSocket.LeftShoulder},{"Shoulder R",RigSocket.RightShoulder},
            {"Elbow L",RigSocket.LeftElbow},{"Elbow R",RigSocket.RightElbow},
            {"Thigh L",RigSocket.LeftHip},{"Thigh R",RigSocket.RightHip},
            {"Knee L",RigSocket.LeftKnee},{"Knee R",RigSocket.RightKnee}
        };
        static readonly Dictionary<string,RigSocket> names=new(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string,BodyProfile> profiles=new(StringComparer.Ordinal);
        internal static readonly BodyProfile Player=new("player",PlayerBones.Values);
        internal static readonly BodyProfile Goblin;
        readonly Dictionary<string,int> motions=new(StringComparer.OrdinalIgnoreCase);
        readonly bool[] available=new bool[(int)RigSocket.Count];

        BodyProfile(string key,IEnumerable<RigSocket> joints){
            foreach(var joint in joints)available[(int)joint]=true;
            profiles.Add(key,this);
        }
        static BodyProfile(){
            for(int i=0;i<(int)RigSocket.Count;i++)names.Add(((RigSocket)i).ToString(),(RigSocket)i);
            Player.motions.Add("Hold",0);
            Player.motions.Add("Mirror",1);
            Goblin=new BodyProfile("goblin",names.Values);
            foreach(GoblinMove move in Enum.GetValues(typeof(GoblinMove)))Goblin.motions.Add(move.ToString(),(int)move);
        }
        internal static BodyProfile Find(string key)=>key!=null&&profiles.TryGetValue(key,out var profile)?profile:null;
        internal static bool Bone(string name,out RigSocket joint){
            joint=default;
            return name!=null&&names.TryGetValue(name,out joint);
        }
        internal static bool Motion(Blueprint plan,string name,out int id){
            id=0;
            return name!=null&&plan.profile!=null&&plan.profile.motions.TryGetValue(name,out id);
        }
        internal static bool Supports(Blueprint plan,RigSocket joint)=>plan.profile!=null?
            plan.profile.available[(int)joint]:plan.roleParts!=null&&plan.roleParts[(int)joint]!=0;
    }

    internal sealed partial class LuaCast
    {
        static RigSocket RigSocketId(CallbackArguments a,int i){
            if(a[i].Type!=DataType.String||!BodyProfile.Bone(a[i].String,out var name))
                throw Fault("알 수 없는 뼈 이름");
            return name;
        }
        int ActorModel(CallbackArguments a){
            int id=Index(a,0,1,24);
            if(models[id]==0||!Plan(models[id]).actor)throw Fault("신체가 있는 모델 ID가 필요합니다");
            return id;
        }
        void RegisterActors(){
            DesignBind("skin",a=>{
                if(drawing.actor||drawing.roleParts!=null)throw Fault("skin은 역할을 지정하지 않은 모델에 한 번만 가능합니다");
                drawing.profile=BodyProfile.Find(a[0].String)??throw Fault("등록되지 않은 기본 몸체입니다");
                bool flag=a.Count<2||Index(a,1,0,1)==1;
                if(drawing.player)drawing.mirror=flag;
                else drawing.club=flag;
            });
            DesignBind("socket",a=>{
                if(!drawing.actor||drawing.count==0)throw Fault("skin과 joint를 먼저 선언하세요");
                var joint=drawing.parts[Index(a,0,1,drawing.count)];
                if(joint.parent!=0)throw Fault("뼈 부착은 루트 바로 아래의 관절만 가능합니다");
                joint.socket=RigSocketId(a,1);joint.anchor=Limited(a,2,.75f);
                if(!BodyProfile.Supports(drawing,joint.socket.Value))throw Fault("이 골격에 없는 부착점입니다");
            });
            DesignBind("role",a=>{
                if(drawing.actor||drawing.count==0)throw Fault("직접 만든 모델의 joint를 먼저 선언하세요");
                int part=Index(a,0,1,drawing.count),key=(int)RigSocketId(a,1);
                drawing.roleParts??=new int[(int)RigSocket.Count];
                if(drawing.roleParts[key]!=0||Array.IndexOf(drawing.roleParts,part)>=0)throw Fault("이미 연결한 관절입니다");
                drawing.roleParts[key]=part;
            });
            Bind("has_bone",a=>{
                int id=Index(a,0,1,24);
                return DynValue.NewBoolean(models[id]!=0&&BodyProfile.Bone(a[1].String,out var joint)&&BodyProfile.Supports(Plan(models[id]),joint));
            });
            Bind("joint_info",a=>{
                int id=Index(a,0,1,24);
                if(models[id]==0||!BodyProfile.Bone(a[1].String,out var name))return DynValue.Nil;
                var plan=Plan(models[id]);
                int part=plan.roleParts?[(int)name]??0;
                if(part==0)return DynValue.Nil;
                var joint=plan.parts[part];
                return DynValue.NewTuple(N(part),N(joint.low),N(joint.high),N(joint.frequency),
                    N(joint.axis.x),N(joint.axis.y),N(joint.axis.z));
            });
            Bind("has_motion",a=>{
                int id=Index(a,0,1,24);
                return DynValue.NewBoolean(models[id]!=0&&BodyProfile.Motion(Plan(models[id]),a[1].String,out _));
            });
            Bind("can_lift",a=>{
                int h=Handle(a,0);
                return DynValue.NewBoolean(h<0&&world.CanLift(this,h));
            });
            Bind("solve",a=>{
                var joint=GoblinRig.Solve(Vec(a,0),Vec(a,3),Num(a,6,.03f,4),Num(a,7,.03f,4),out var end);
                return DynValue.NewTuple(N(joint.x),N(joint.y),N(joint.z),N(end.x),N(end.y),N(end.z));
            });
            Bind("animate",a=>{
                int id=ActorModel(a);
                if(a[1].Type!=DataType.String||!BodyProfile.Motion(Plan(models[id]),a[1].String,out var clip))
                    throw Fault("알 수 없는 동작");
                return Submit(new AbilityCommand{op=Op.Motion,id=id,count=(int)clip,
                    speed=Num(a,2,0,3,1),power=Num(a,3,-48,48,0),duration=Num(a,4,0,15,0)});
            });
            Bind("bone",a=>{
                int id=Index(a,0,1,24);var joint=RigSocketId(a,1);
                if(models[id]==0||!BodyProfile.Supports(Plan(models[id]),joint))throw Fault("이 모델에 없는 관절입니다");
                return Submit(new AbilityCommand{op=Op.Bone,id=id,count=(int)joint,
                    direction=new Vector3(Num(a,2,-180,180),Num(a,3,-180,180),Num(a,4,-180,180))});
            });
        }
    }
}
