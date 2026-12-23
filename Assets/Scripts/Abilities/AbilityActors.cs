using System;
using UnityEngine;
using MoonSharp.Interpreter;

namespace Boxsand.Magic
{
    internal enum RigSocket
    {
        Head, Chest, Hips, LeftHand, RightHand, LeftFoot, RightFoot, LeftEar, RightEar, Club
    }

    internal sealed partial class LuaCast
    {
        static RigSocket RigSocketId(CallbackArguments a,int i){
            if(a[i].Type!=DataType.String||!Enum.TryParse(a[i].String,true,out RigSocket name)||!Enum.IsDefined(typeof(RigSocket),name))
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
                if(drawing.actor||a[0].String!="goblin")throw Fault("모델마다 skin('goblin',club) 한 번만 가능합니다");
                drawing.actor=true;
                drawing.club=a.Count<2||Index(a,1,0,1)==1;
            });
            DesignBind("socket",a=>{
                if(!drawing.actor||drawing.count==0)throw Fault("skin과 joint를 먼저 선언하세요");
                var joint=drawing.parts[Index(a,0,1,drawing.count)];
                if(joint.parent!=0)throw Fault("뼈 부착은 루트 바로 아래의 관절만 가능합니다");
                joint.socket=RigSocketId(a,1);joint.anchor=Limited(a,2,.75f);
            });
            Bind("solve",a=>{
                var joint=GoblinRig.Solve(Vec(a,0),Vec(a,3),Num(a,6,.03f,4),Num(a,7,.03f,4),out var end);
                return DynValue.NewTuple(N(joint.x),N(joint.y),N(joint.z),N(end.x),N(end.y),N(end.z));
            });
            Bind("animate",a=>{
                int id=ActorModel(a);
                if(a[1].Type!=DataType.String||!Enum.TryParse(a[1].String,true,out GoblinMove clip)||!Enum.IsDefined(typeof(GoblinMove),clip))
                    throw Fault("알 수 없는 동작");
                return Submit(new AbilityCommand{op=Op.Motion,id=id,count=(int)clip,
                    speed=Num(a,2,0,3,1),power=Num(a,3,-48,48,0),duration=Num(a,4,0,15,0)});
            });
            Bind("bone",a=>Submit(new AbilityCommand{op=Op.Bone,id=ActorModel(a),count=(int)RigSocketId(a,1),
                direction=new Vector3(Num(a,2,-180,180),Num(a,3,-180,180),Num(a,4,-180,180))}));
        }
    }
}
