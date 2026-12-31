using System;
using UnityEngine;
using MoonSharp.Interpreter;

namespace Boxsand.Magic
{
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
                drawing.copySource=a[0].String=="player";
                drawing.skinOption=a.Count<2||Index(a,1,0,1)==1;
            });
            DesignBind("socket",a=>{
                if(!drawing.actor||drawing.count==0)throw Fault("skin과 joint를 먼저 선언하세요");
                var joint=drawing.parts[Index(a,0,1,drawing.count)];
                if(joint.parent!=0)throw Fault("뼈 부착은 루트 바로 아래의 관절만 가능합니다");
                joint.socket=RigSocketId(a,1);joint.anchor=Limited(a,2,.75f);
                if(!drawing.Supports(joint.socket.Value))throw Fault("이 골격에 없는 부착점입니다");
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
                return DynValue.NewBoolean(models[id]!=0&&BodyProfile.Bone(a[1].String,out var joint)&&Plan(models[id]).Supports(joint));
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
                int id=Index(a,0,0,24);
                if(id==0)return DynValue.NewBoolean(BodyProfile.Human.TryMotion(a[1].String,out int index)&&index>=0);
                return DynValue.NewBoolean(models[id]!=0&&Plan(models[id]).TryMotion(a[1].String,out _));
            });
            Bind("can_lift",a=>{
                int h=Handle(a,0);
                return DynValue.NewBoolean(h<0&&world.CanLift(this,h));
            });
            Bind("solve",a=>{
                var joint=TwoBoneIK.Solve(Vec(a,0),Vec(a,3),Num(a,6,.03f,4),Num(a,7,.03f,4),out var end);
                return DynValue.NewTuple(N(joint.x),N(joint.y),N(joint.z),N(end.x),N(end.y),N(end.z));
            });
            Bind("animate",a=>{
                int id=ActorModel(a);
                if(a[1].Type!=DataType.String||!Plan(models[id]).TryMotion(a[1].String,out var clip))
                    throw Fault("알 수 없는 동작");
                bool strong=a.Count>5&&Index(a,5,0,1)==1;
                if(strong&&Plan(models[id]).profile.Clip(clip).action!=MotionId.Hit)
                    throw Fault("강한 피격 설정은 Hit에서만 지원합니다");
                return Submit(new AbilityCommand{op=Op.Motion,id=id,count=clip,size=GripArgs(a,6,Plan(models[id]).profile.Clip(clip).action),
                    preset=strong?MotionPreset.Strong:MotionPreset.Normal,
                    speed=Num(a,2,0,3,1),power=Num(a,3,-48,48,0),duration=Num(a,4,0,15,0)});
            });
            Bind("bone",a=>{
                int id=Index(a,0,1,24);var joint=RigSocketId(a,1);
                if(models[id]==0||!Plan(models[id]).Supports(joint))throw Fault("이 모델에 없는 관절입니다");
                return Submit(new AbilityCommand{op=Op.Bone,id=id,count=(int)joint,
                    direction=new Vector3(Num(a,2,-180,180),Num(a,3,-180,180),Num(a,4,-180,180))});
            });
        }
    }
}
