using UnityEngine;
using static UnityEngine.Mathf;
using static Boxsand.MotionId;
using static Boxsand.RigSocket;

namespace Boxsand
{
    internal partial struct BipedPose
    {
        void First(in MotionFrame f)
        {
            float hold=W(0,.22f,.7f,1),load=W(0,.28f,.32f,.55f),strike=W(.32f,.54f,.62f,1);
            float swing=E(.29f,.6f),beat=Wave(3);
            switch(id){
                case Alert:
                    Body(hold,12,12,-4,.14f,0,-.035f);
                    Face(hold,-6,14*Wave(1));
                    Hand(-1,hold,.12f,-.12f,.73f);Hand(1,hold,.23f,-.42f,.32f,28);
                    break;
                case Crouch:
                    if(!human){
                        Body(hold,24,0,0,.35f,0,-.09f);
                        Face(hold,-9);Pair(hold,.18f,-.27f,.64f,35);
                    }
                    break;
                case Takeoff:{
                    float coil=W(0,.09f,.1f,.18f);
                    Body(coil,21,0,0,.23f,0,-.06f);
                    Pair(coil,.22f,-.61f,-.6f,45);
                    Pair(W(.1f,.19f,.26f,.48f),.45f,.26f,.68f,16);
                    break;
                }
                case Dash:
                    if(!human){
                        float evade=W(.05f,.19f,.36f,.65f);
                        Body(evade,16,9,-24,.24f,.09f);
                        Hand(-1,evade,-.9f,.04f,-.32f);
                        Hand(1,evade,.32f,-.46f,.5f,61);
                    }
                    break;
                case Slide:{
                    float low=E(0,.18f)*(1-MotionPath.SlideRecovery(p));
                    Body(low,-34,23,8,.53f,0,-.1f);
                    Foot(-1,leg*new Vector3(-.22f,.135f,.68f),low,-24);
                    Foot(1,leg*new Vector3(.3f,.15f,-.27f),low);
                    Hand(-1,low,-.43f,-.68f,-.46f);Hand(1,low,.2f,-.28f,.61f,55);
                    break;
                }
                case Rush:{
                    float rush=W(.12f,.29f,.72f,1);
                    Body(rush,human?6:17,human?7:18,human?-2:-8,human?.03f:.12f,0,.06f);Face(rush,human?-5:-11,-9);
                    Hand(-1,rush,-.04f,0,.75f);Hand(1,rush,.18f,-.44f,-.69f,73,132);
                    break;
                }
                case Punch:
                    Body(load,5,36,-6,.12f);Body(strike,18,-38,5,.10f,0,.11f);
                    Hand(1,load,.23f,-.33f,.25f);
                    Hand(1,strike,-.24f,.04f,.99f,0,0,-22);
                    Hand(-1,hold,.24f,.16f,.44f);
                    break;
                case Sweep:{
                    float cut=W(0,.27f,.65f,1);
                    Body(cut,6+8*swing,51-102*swing,18*swing-10,.18f);
                    Hand(1,cut,.71f-1.61f*swing,.29f-.56f*swing,.08f+.86f*Sin(PI*swing),
                        63+35*swing,85-163*swing);
                    Hand(-1,cut,-.28f,-.3f,.52f-.94f*swing);
                    break;
                }
                case Slam:
                    Body(load,-11,15);Body(strike,43,-14,4,.33f,0,.07f);
                    Hand(1,hold,-.16f,.59f-1.24f*swing,.37f+.44f*Sin(PI*swing)+.22f*swing,chief?-12+102*swing:-17+87*swing);
                    // The chief normally carries the hammer crosswise for Maul.
                    // During an overhead blow the broad +Z face must point down.
                    if(chief)view.At(Club).localRotation=Quaternion.Euler(0,90*(1-hold),0);
                    Hand(-1,hold,-.35f,.25f-.69f*swing,.39f);
                    break;
                case Toss:{
                    float toss=E(.4f,.64f),w=W(0,.28f,.69f,1);
                    Body(w,-15+39*toss,42-84*toss,-8+18*toss,.12f);
                    Hand(1,w,.47f-.59f*toss,.43f+.2f*Sin(PI*toss)-.36f*toss,-.13f+1.09f*toss,-24+24*toss);
                    Hand(-1,w,-.39f,-.42f,.22f-.29f*toss);break;
                }
                case Block:
                    Body(hold,14,28,0,.23f,0,-.06f);
                    Hand(-1,hold,.32f,.24f,.65f);Hand(1,hold,-.26f,.02f,.56f,21,-52);
                    break;
                case Gather:{
                    float charge=E(0,.71f)*(f.studio?1-E(.89f,1):1);
                    Body(charge,22,0,0,.29f);
                    Pair(E(0,.19f)*(f.studio?1-E(.89f,1):1),.45f-.62f*charge,-.64f+.44f*charge,.47f);
                    break;
                }
                case Fire:{
                    Body(load,7,32,0,.16f);Body(strike,0,0,0,.09f,0,-.07f);
                    // Neutralize the scout's forward hunch before the release.
                    chest.localRotation=Quaternion.Slerp(chest.localRotation,Quaternion.Euler(-12,-27,-6),strike);
                    Hand(1,load,.39f,.24f,.16f);
                    var aim=Quaternion.Euler(0,f.yaw,0);
                    var release=aim*new Vector3(0,.19f,.96f);
                    Reach(1,strike,Point(RightShoulder)+arm*release,0,f.yaw);
                    Hand(-1,hold,-.73f,-.35f,-.22f);
                    break;
                }
                case Burst:
                    Body(load,28,0,0,.31f);Body(strike,-18);
                    HoldObject(load,-.22f,.39f,.12f);Pair(strike,.91f,.38f,.07f);break;
                case GroundCast:{
                    float down=W(.28f,.53f,.73f,1);
                    Body(load,-12,22);Hand(1,load,.04f,.85f,.3f);
                    Body(down,human?66:51,-11,13,.5f,0,.06f);
                    Reach(1,down,new Vector3(.14f,.065f,leg*.83f),75);
                    float recoil=W(.45f,.59f,.61f,.84f);
                    Hand(-1,down,-.43f-.26f*recoil,-.43f+.52f*recoil,-.17f-.17f*recoil);break;
                }
                case Channel:{
                    float channel=E(0,.17f)*(f.studio?1-E(.85f,1):1);
                    Body(channel,8+2*Sin(2*PI*t),0,0,.12f);
                    HoldObject(channel,-.025f+.016f*Sin(2*PI*t),.81f,human?.09f:.13f);
                    break;
                }
                case Launch:{
                    float w=W(.04f,.19f,.47f,.78f);
                    Body(w,35*f.hit.z,14*f.hit.x,-35*f.hit.x);
                    Face(w,18*f.hit.z,0,-17*f.hit.x);
                    Pair(w,.81f,-.37f,-.35f*f.hit.z,49);
                    break;
                }
                case Stun:
                    Body(hold,19+4*beat,9*Wave(2),11*Wave(2),.18f);
                    Face(hold,15,12*beat,15);
                    Pair(hold,.14f,-.93f,.11f,68);break;
            }
        }
    }
}
