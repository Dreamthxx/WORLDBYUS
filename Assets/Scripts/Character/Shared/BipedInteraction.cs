using UnityEngine;
using static UnityEngine.Mathf;
using static Boxsand.MotionId;
using static Boxsand.RigSocket;

namespace Boxsand
{
    // Model-space width, centre height and forward distance. The studio uses the same targets.
    internal struct GripTarget
    {
        internal Vector3 center;
        internal float radius;
        internal bool round;
        internal static GripTarget For(MotionId id,MotionPreset preset,float leg,float arm,Vector3 target=default)
        {
            bool round=preset==MotionPreset.Large;
            float r=arm*(preset==MotionPreset.Small?.13f:round?.53f:.30f);
            float height=preset==MotionPreset.Raised?leg*1.16f:id==Push?leg*.98f:round?r:r*.72f;
            float depth=arm*(id==Push?.82f:.89f)+(round?r*.39f:0);
            if(target.x>0){r=target.x*.5f;height=target.y;depth=target.z;}
            return new GripTarget{center=new Vector3(0,height,depth),radius=r,round=round};
        }
    }

    internal partial struct BipedPose
    {
        void Interact(in MotionFrame f)
        {
            float hold=W(0,.22f,.73f,1),wind=W(0,.27f,.34f,.55f),hit=W(.34f,.52f,.6f,1);
            float go=E(.3f,.65f);
            switch(id){
                case Pierce:
                    Body(wind,-7,44,0,.22f,0,-.10f);
                    Body(hit,26,-37,0,.25f,0,.22f);
                    Foot(1,leg*new Vector3(.24f,.11f,.51f),hit);
                    Hand(1,hold,.28f-.49f*go,-.36f+.38f*go,.14f+.83f*go,88,-6);
                    Hand(-1,hold,-.44f,-.39f,.23f-.34f*go);break;
                case Stomp:{
                    float lift=W(0,.28f,.35f,.53f);
                    Body(lift,-9,17,5,.08f,-.12f);
                    Foot(1,leg*new Vector3(.22f,.65f,.27f),lift,11);
                    Body(W(.45f,.56f,.62f,.91f),18,-11,0,.22f,.08f);
                    Pair(hold,.08f,-.18f+.045f*lift,.57f,19);break;
                }
                case Lift:case Push:{
                    var load=GripTarget.For(id,f.preset,leg,arm,f.target);
                    bool lift=id==Lift;
                    float low=1-InverseLerp(.22f*leg,1.34f*leg,load.center.y);
                    float squat=lift?W(.02f,.32f,.42f,.87f):hold;
                    float raise=E(.42f,.87f);
                    float close=lift?E(.26f,.36f):E(.1f,.23f);
                    float reach=lift?E(.03f,.29f):hold;
                    Body(squat,lift?39*low:12+15*go+22*low,0,0,.49f*low+.06f,0,lift?0:.10f*go);
                    Face(squat,6*low);
                    var goal=load.center;
                    if(lift)goal=Vector3.Lerp(goal,new Vector3(0,leg*1.26f,arm*.49f+load.radius*.36f),raise);
                    else goal.z+=go*arm*.48f;
                    float half=load.radius*(lift?1:.68f)+arm*(.06f+.21f*(1-close));
                    if(!lift)goal.z-=load.radius*(load.round?.73f:.72f);
                    for(int s=-1;s<=1;s+=2)
                        Reach(s,reach,goal+Vector3.right*(half*s),0,lift?-75*s:0);
                    break;
                }
                case Pull:{
                    float lean=1-E(.29f,.64f);
                    Body(hold,-19+48*lean,-12,0,.22f,0,-.14f+.26f*lean);
                    Foot(-1,leg*new Vector3(-.24f,.12f,-.34f),hold);
                    HoldObject(hold,-.09f,.43f+.45f*lean,.39f);
                    break;
                }
            }
        }
    }
}
