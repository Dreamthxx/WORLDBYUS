using UnityEngine;
using static UnityEngine.Mathf;
using static Boxsand.MotionId;

namespace Boxsand
{
    internal partial struct BipedPose
    {
        // Strong hits start with the model's usual recoil, then take a recovery step.
        void CatchBalance(Vector3 hit,float age)
        {
            if(hit.sqrMagnitude==0||age>=.74f)return;
            var direction=hit.normalized;
            int side=direction.x<0?-1:1;
            float step=MotionPath.Ease(.07f,.29f,age)*(1-MotionPath.Ease(.42f,.74f,age));
            float lift=MotionPath.Ease(.07f,.18f,age)*(1-MotionPath.Ease(.18f,.32f,age));
            float catchStep=MotionPath.Ease(.18f,.36f,age)*(1-MotionPath.Ease(.39f,.74f,age));
            var foot=Point(side<0?RigSocket.LeftFoot:RigSocket.RightFoot);
            Body(catchStep,-14*direction.z,-9*side,14*direction.x,.12f,
                .11f*direction.x,.11f*direction.z);
            Foot(side,foot+leg*(.38f*direction*step+.21f*Vector3.up*lift),step);
            Pair(catchStep*.68f,.8f,-.1f,.38f,35);
        }

        void React()
        {
            float hold=W(0,.2f,.74f,1),wave=Wave(3);
            switch(id){
                case Bind:{
                    float strain=W(.19f,.38f,.63f,.82f);
                    float fight=strain*Sin(t*PI*3);
                    Body(hold,11+5*wave,17*fight,6*strain*wave,.15f,.055f*fight);
                    Face(hold,15,-21*fight);
                    Reach(1,hold,new Vector3(.26f*arm,leg*1.21f,arm*.53f),0,-48);
                    Reach(-1,hold,new Vector3(-.26f*arm,leg*1.21f,arm*.53f),0,48);
                    break;
                }
                case Intimidate:
                    Body(hold,-11+18*E(.27f,.53f),9,-6,.08f);
                    Face(hold,-9);Pair(hold,.83f,.29f+.09f*wave,.18f,27);break;
                case Fear:
                    Body(hold,-19,19,8,.22f);
                    Face(hold,6,-26);
                    Pair(hold,.04f,.29f,.44f,21);
                    Body(E(.62f,1),8,-31,0,.1f);break;
                case Cheer:{
                    float cheer=W(.09f,.26f,.77f,1);
                    Body(hold,-11+5*wave,0,0,.09f*(1+wave));
                    Pair(cheer,.42f,.79f-.18f*wave,.14f,12);
                    Face(cheer,-17);break;
                }
                case Dejected:
                    Body(hold,18,0,6,.12f);
                    Face(hold,22,-7,4);
                    Pair(hold,.12f,-.91f,.09f,73);break;
            }
        }
    }
}
