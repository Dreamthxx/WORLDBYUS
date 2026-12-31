using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static Boxsand.MotionId;
using static Boxsand.RigSocket;

namespace Boxsand
{
    internal partial struct BipedPose
    {
        // Crouch, lead with one shoulder, tuck the trailing leg, then plant the
        // opposite foot. Pitch is unwrapped so the middle never takes a shortcut.
        void DodgeRoll()
        {
            float load=W(0,.135f,.195f,.32f);
            float drive=W(.165f,.255f,.27f,.405f);
            float side=W(.10f,.31f,.39f,.64f);
            float curl=W(.21f,.37f,.47f,.63f);
            float split=W(.335f,.47f,.50f,.63f);
            float leadTurn=W(.12f,.285f,.374f,.478f);
            float catchStep=W(.50f,.685f,.745f,1);
            float w=W(0,.15f,.74f,1);
            if(w<=0)return;
            float scale=human?1:.68f;
            float turn=360*E(.125f,.81f);
            // Push off while the rear leg is still long. The lead shoulder
            // crosses the body, then the hips unwind into a staggered stance.
            hips.localRotation=Quaternion.AngleAxis(turn,right)*Quaternion.Euler(0,16*side-29*leadTurn-9*catchStep,14*side);
            hips.localPosition+=scale*new Vector3(.10f*side-.08f*catchStep,0,-.13f*load+.11f*drive-.16f*catchStep);
            void Bend(Transform joint,float x,float y=0,float z=0)=>
                joint.localRotation=Quaternion.Slerp(joint.localRotation,Quaternion.Euler(x,y,z),w);
            var shoulder=Quaternion.AngleAxis(36*side+12*W(.33f,.395f,.455f,.56f),forward)
                *Quaternion.Euler(20+14*load+22*curl+22*catchStep,16*load-21*catchStep,0)
                *Quaternion.AngleAxis(-44*leadTurn,up);
            chest.localRotation=Quaternion.Slerp(chest.localRotation,shoulder,w);
            Bend(head,-12+56*W(.185f,.30f,.46f,.63f)+16*side-15*catchStep,-23*side+30*leadTurn,12*side+18*leadTurn);
            for(int s=-1;s<=1;s+=2){
                bool lead=s>0;
                // One foot sweeps over before the second leaves the ground.
                float fold=lead?W(.18f,.36f,.46f,.67f):W(.35f,.51f,.60f,.76f);
                float trail=lead?0:drive;
                float plant=lead?W(.51f,.63f,.73f,.93f):0;
                float thigh=-35-32*load-37*fold+49*trail-37*plant-9*s*drive+26*s*split;
                float knee=68+65*load+39*fold-50*trail+17*plant+28*catchStep-11*s*split;
                Bend(view.At(lead?RightHip:LeftHip),thigh,9*s,(9+10*fold)*s);
                Bend(view.At(lead?RightKnee:LeftKnee),knee);
                Bend(view.At(lead?RightFoot:LeftFoot),-29-38*load+39*trail-10*catchStep,7*s);
                float brace=lead?W(.085f,.215f,.23f,.385f):W(.27f,.42f,.46f,.60f);
                float swing=(lead?1:-1)*(drive-catchStep);
                Bend(view.At(lead?RightShoulder:LeftShoulder),-17-28*swing-65*brace,-18*s,(22+31*catchStep)*s);
                Bend(view.At(lead?RightElbow:LeftElbow),-63-36*curl+40*drive+12*catchStep);
                Bend(view.At(lead?RightHand:LeftHand),-8*brace);
            }
            // Lift the pelvis only as far as the lowest support requires.
            var actor=root;
            float floor=Local(hips).y-.17f*scale;
            void Contact(Transform joint,Vector3 offset,float radius){
                floor=Min(floor,actor.InverseTransformPoint(joint.TransformPoint(offset)).y-radius);
            }
            Contact(head,up*.13f,human?.195f:.19f);
            for(int s=-1;s<=1;s+=2){
                Contact(view.At(s<0?LeftShoulder:RightShoulder),zero,.145f*scale);
                Contact(view.At(s<0?LeftElbow:RightElbow),zero,.078f*scale);
                Contact(view.At(s<0?LeftHand:RightHand),down*(human?.10f:.02f),.064f*scale);
                Contact(view.At(s<0?LeftKnee:RightKnee),zero,.095f*scale);
                var boot=view.At(s<0?LeftFoot:RightFoot);
                Contact(boot,zero,.092f*scale);
                Contact(boot,forward*(.14f*scale),.078f*scale);
            }
            hips.localPosition-=up*floor;
        }

        // Wrist path in arm lengths. The catch, underwater pull and elbow-led
        // recovery occupy different parts of the cycle. Interpolate across the seam.
        static readonly Vector3[] stroke={
            new(.01f,-.14f,.97f), new(-.07f,-.42f,.78f),
            new(-.23f,-.74f,.18f), new(-.14f,-.62f,-.50f),
            new(.06f,-.18f,-.96f), new(.43f,.16f,-.58f),
            new(.66f,.25f,.12f), new(.33f,.17f,.77f)
        };
        static Vector3 Stroke(float phase)
        {
            float u=phase*stroke.Length;
            int i=FloorToInt(u);
            u-=i;
            Vector3 At(int offset)=>stroke[(i+offset+stroke.Length)%stroke.Length];
            var a=At(-1);var b=At(0);var c=At(1);var d=At(2);
            return b+.5f*u*(c-a+u*(2*a-5*b+4*c-d+u*(3*(b-c)+d-a)));
        }

        void TravelArm(int side,Vector3 target,Vector3 pole,float weight,float wrist)
        {
            var hand=side<0?LeftHand:RightHand;
            Solve(side<0?LeftShoulder:RightShoulder,side<0?LeftElbow:RightElbow,hand,
                Lerp(Point(hand),target,weight),pole,weight);
            var grip=view.At(hand);
            grip.localRotation=Quaternion.Slerp(grip.localRotation,Quaternion.Euler(wrist,0,0),weight);
        }

        void FrontCrawl()
        {
            // Turn about the direction of travel, not the vertical axis. The
            // waist follows the shoulders a fraction of a stroke later.
            float cycle=t/1.2f;
            float a=cycle*2*PI;
            float bank=-Sin(a);
            float breath=Pow(Max(0,bank),3);
            float scale=human?1:.66f;
            float height=(human?.67f:.55f)+scale*(.026f*Cos(2*a)+.03f*breath);
            hips.localPosition=new Vector3(.038f*scale*Cos(a),height,0);
            hips.localRotation=Quaternion.AngleAxis(-19*Sin(a-.62f),forward)*Quaternion.Euler(82,4*Cos(a),0);
            chest.rotation=root.rotation*Quaternion.AngleAxis(36*bank,forward)*Quaternion.Euler(81-6*breath,6*Cos(a),0);
            head.localRotation=Quaternion.Euler(-22-9*breath,48*breath-13*bank,-6*Cos(a));
            for(int s=-1;s<=1;s+=2){
                float phase=Repeat(cycle+(s<0?.5f:0),1);
                float recovery=MotionPath.Ease(.48f,.65f,phase)*(1-MotionPath.Ease(.83f,1,phase));
                var hand=Stroke(phase);
                hand.x*=s;
                var pole=new Vector3(s*(.82f-.49f*recovery),.26f+.95f*recovery,-.38f);
                TravelArm(s,Point(s<0?LeftShoulder:RightShoulder)+arm*hand,pole,1,7-18*recovery);
                float kick=s*Sin(a*3-.5f);
                float bend=Max(0,s*Sin(a*3-1.38f));
                view.At(s<0?LeftHip:RightHip).localRotation=Quaternion.Euler(15*kick-5,0,5*s);
                view.At(s<0?LeftKnee:RightKnee).localRotation=Quaternion.Euler(7+24*bend,0,0);
                view.At(s<0?LeftFoot:RightFoot).localRotation=Quaternion.Euler(46-12*kick,5*s,0);
            }
        }

        void LedgeClimb(in MotionFrame frame)
        {
            float rise=MotionPath.ClimbHeight(p),advance=MotionPath.ClimbDepth(p);
            bool live=frame.clip==null;
            float height=live?frame.ledgeHeight:MotionPath.LedgeHeight(human),wall=live?frame.ledgeDepth:MotionPath.LedgeDepth(human);
            float scale=human?1:.62f;
            float hang=1-E(.805f,.995f);
            if(hang==0)return;
            float shift=-W(0,.10f,.18f,.30f)+W(.18f,.30f,.39f,.49f)-W(.49f,.62f,.70f,.85f);
            float press=W(.465f,.61f,.685f,.93f);
            float pull=W(.39f,.51f,.56f,.66f);
            float coil=W(.02f,.12f,.16f,.28f)+.65f*W(.27f,.36f,.39f,.48f);
            // Shift weight onto the planted side before reaching with the other.
            var offset=new Vector3(.125f*shift,
                -.042f*coil-.22f*press+(human?0:.13f)*pull,
                -.045f-.042f*coil-.08f*press-(human?.056f:.17f)*pull);
            hips.localPosition+=scale*hang*offset;
            hips.localRotation=Quaternion.Euler(8*press,-13*shift,8*shift);
            chest.localRotation=Quaternion.Slerp(chest.localRotation,
                Quaternion.Euler(15+40*press-7*coil,21*shift,-17*shift),hang);
            head.localRotation=Quaternion.Slerp(head.localRotation,
                Quaternion.Euler(-29+16*press,-25*shift,5*shift),hang);
            var path=live?frame.climbOffset:new Vector3(0,rise*height,advance*scale);
            for(int s=-1;s<=1;s+=2){
                bool first=s>0;
                float reach=first?E(.06f,.215f):E(.225f,.365f);
                float arc=Sin(PI*reach);
                float grip=1-(first?E(.59f,.77f):E(.65f,.86f));
                if(grip>0){
                    var hold=new Vector3(s*arm*(.46f+.12f*reach+.23f*arc),
                        height*(1-(first?.18f:.12f)*(1-reach))+(chief?.008f:.03f*scale)+.085f*arc*scale,
                        wall-(.04f+.12f*arc)*scale);
                    TravelArm(s,hold-path,new Vector3(.85f*s,-.76f,-1),grip,-10);
                }
                float step=first?E(.39f,.765f):E(.63f,.90f);
                float knee=Sin(PI*step);
                float high=first?E(.21f,.38f):E(.06f,.23f);
                float start=first?.20f:.10f;
                float ledge=height+(human?.092f:.06f);
                var boot=new Vector3(s*leg*(.24f+.24f*knee),
                    Lerp(height*(start+.20f*high),ledge,step)+.16f*scale*knee,
                    wall+scale*(Lerp(-.21f,first?.39f:.20f,MotionPath.Ease(.54f,1,step))-.19f*knee));
                // Open the hip beside the wall before stepping over the lip.
                var foot=s<0?LeftFoot:RightFoot;
                var ankle=view.At(foot);
                var rest=ankle.rotation;
                var pole=new Vector3(s*(1.13f+.63f*knee),.16f,.46f+.6f*step);
                Solve(s<0?LeftHip:RightHip,s<0?LeftKnee:RightKnee,foot,
                    Lerp(Point(foot),boot-path,hang),pole,hang);
                ankle.rotation=Quaternion.Slerp(rest,root.rotation*Quaternion.Euler(22*(1-step),s*16,0),hang);
            }
        }

        void Travel(in MotionFrame frame)
        {
            switch(id){
                case Fly:{
                    // Studio and scripted clips bank through a curve. The live rig follows real steering.
                    bool live=frame.clip==null;
                    float turn=live?frame.yaw:Wave(1);
                    float weight=live?MotionPath.Ease(0,.14f,frame.age):1;
                    Body(weight,11-7*turn,20*turn,-18*turn);
                    Face(weight,-7,15*turn);
                    Pair(weight,.82f,-.19f+.15f*turn,-.39f,55);
                    for(int s=-1;s<=1;s+=2)
                        Foot(s,leg*new Vector3(.21f*s,.21f+.07f*s*turn,-.28f+.15f*s),weight,29);
                    break;
                }
                case Swim:FrontCrawl();break;
                case Climb:LedgeClimb(frame);break;
            }
        }
    }
}
