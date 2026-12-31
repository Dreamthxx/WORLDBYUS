using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static Boxsand.MotionId;
using static Boxsand.RigSocket;

namespace Boxsand
{
    internal partial struct BipedPose
    {
        void Rest()
        {
            if(id is Eat or Drink){
                bool sip=id==Drink;
                float hold=W(0,.24f,.78f,1);
                float mouth=sip?W(.21f,.45f,.68f,.91f):W(.08f,.27f,.32f,.49f)+W(.49f,.64f,.69f,.86f);
                float chew=W(.28f,.4f,.82f,1)*Wave(9);
                Body(hold,9-6*mouth,0,0,.08f);
                Face(hold,12-(sip?31:9)*mouth+(sip?0:3*chew));
                var lips=Local(head)+leg*new Vector3(0,human?.015f:.08f,human?.235f:.43f);
                var bowl=(Point(LeftShoulder)+Point(RightShoulder))*.5f+arm*new Vector3(0,-.46f,.58f);
                var food=Lerp(bowl,lips,mouth);
                Reach(1,hold,food+right*arm*.08f,-34*mouth,-48);
                Reach(-1,hold,(sip?food:bowl)-right*arm*.12f,-28*mouth,48);
                return;
            }
            bool prone=id==Prone;
            float fold=E(0,.32f),lower=E(.21f,.69f),extend=E(.41f,.83f);
            float dir=prone?1:-1;
            Body(fold,dir*(18+67*lower),0,0,.42f+.34f*lower,0,-dir*.13f);
            // Rest the cheek to one side, leaving room for the hood and the goblin muzzle.
            var restingHead=Quaternion.Euler((prone?58:-73)+Wave(2),prone?38:-12,0);
            var seat=hips.localPosition;
            seat.y=Mathf.Lerp(seat.y,human?.238f:prone?.202f:.156f,lower);
            seat.z=Mathf.Lerp(seat.z,0,lower);
            hips.localPosition=seat;
            hips.localRotation=Quaternion.Slerp(hips.localRotation,Quaternion.Euler(dir*78,0,0),lower);
            chest.rotation=Quaternion.Slerp(chest.rotation,root.rotation*Quaternion.Euler(dir*(prone?77:89),0,0),lower);
            head.rotation=Quaternion.Slerp(head.rotation,root.rotation*restingHead,lower);
            for(int s=-1;s<=1;s+=2){
                var foot=new Vector3(s*.19f,.12f,-dir*(.31f+.67f*extend))*leg;
                Foot(s,foot,fold,prone?21:-25);
                var brace=new Vector3(s*.39f,.16f,dir*.32f);
                var rest=new Vector3(s*.36f,.13f,prone?.98f:-.12f);
                Reach(s,fold,Lerp(brace,rest,extend)*leg,46);
            }
        }
    }
}
