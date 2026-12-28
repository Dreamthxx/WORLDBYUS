using UnityEngine;
using static UnityEngine.Mathf;
using static Boxsand.MotionId;
using static Boxsand.RigSocket;

namespace Boxsand
{
    internal partial struct BipedPose
    {
        void Interact()
        {
            float hold=W(0,.22f,.73f,1),wind=W(0,.27f,.34f,.55f),hit=W(.34f,.52f,.6f,1);
            float go=E(.3f,.65f);
            switch(id){
                case Pierce:
                    Body(wind,-7,44,0,.22f,0,-.10f);
                    Body(hit,26,-37,0,.25f,0,.22f);
                    Foot(1,leg*new Vector3(.24f,.11f,.51f),hit);
                    Hand(1,hold,.16f-.4f*go,-.24f+.26f*go,-.54f+1.51f*go,88,-6);
                    Hand(-1,hold,-.49f,-.13f,.72f-1.49f*go);break;
                case Stomp:{
                    float lift=W(0,.28f,.35f,.53f);
                    Body(lift,-9,17,5,.08f,-.12f);
                    Foot(1,leg*new Vector3(.22f,.65f,.27f),lift,11);
                    Body(W(.45f,.56f,.62f,.91f),18,-11,0,.22f,.08f);
                    Hand(1,hold,.54f,.45f-.91f*go,-.17f,31);break;
                }
                case Lift:{
                    // Reach around the load, close both hands, then stand and draw it in.
                    float squat=W(.02f,.32f,.42f,.87f);
                    float reach=E(.03f,.29f),grip=E(.26f,.36f),raise=E(.42f,.87f);
                    Body(squat,38,0,0,.42f,0,-.07f);
                    Face(squat,9);
                    HoldObject(reach,-.23f-.48f*squat,.59f-.20f*raise,.49f-.18f*grip);
                    break;
                }
                case Push:
                case Pull:{
                    bool push=id==Push;
                    float drive=push?E(.24f,.56f):E(.29f,.64f);
                    float lean=push?drive:1-drive;
                    Body(hold,-19+48*lean,push?9:-12,0,.22f,0,-.14f+.26f*lean);
                    Foot(push?1:-1,leg*new Vector3(push?.24f:-.24f,.12f,push?.34f:-.34f),hold);
                    HoldObject(hold,-.09f,.43f+.45f*lean,.39f);
                    break;
                }
            }
        }
    }
}
