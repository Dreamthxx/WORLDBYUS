using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static Boxsand.MotionId;
using static Boxsand.MotionPath;

namespace Boxsand
{
    internal abstract partial class QuadrupedView
    {
        // Express intent through the spine, muzzle and ears before solving the four contacts.
        // All offsets use the standing hip height of the species.
        protected readonly struct Gesture
        {
            readonly MotionId action;
            readonly float p,h,w,beat,drive;
            internal Gesture(QuadrupedView v,in MotionFrame f,float height)
            {
                action=f.clip.action;p=f.phase;h=height;
                w=Ease(0,.22f,p)*(1-Ease(.74f,1,p));
                beat=Sin(6*PI*p);
                drive=Ease(.24f,.58f,p);
                float drop=0,lean=0,bow=0,bank=0,look=0,ears=0,wag=0,advance=0,side=0;
                float a=w;
                switch(action){
                    case Alert: lean=-8;bow=-10;ears=18;look=14*beat;break;
                    case Eat: drop=.21f;lean=26;bow=41+7*Sin(14*PI*p);look=6*beat;break;
                    case Drink: drop=.27f;lean=27;bow=37+3*Sin(22*PI*p)-33*Ease(.56f,.76f,p);ears=-14;break;
                    case LieDown: case Prone:
                        a=Ease(0,.4f,p);
                        drop=v.profile==BodyProfile.Rabbit?.44f:v.neck?.79f:.69f;
                        bow=action==Prone?13:26;ears=-32;look=action==Prone?0:27;break;
                    case Crouch: drop=.36f;lean=7;bow=-9;ears=-22;advance=.09f;break;
                    case Dash: drop=.18f;bank=-22;look=26;side=.14f;ears=-38;break;
                    case Roll: a=RollTuck(p);drop=.43f;lean=13;bow=34;ears=-55;break;
                    case Slide: drop=.49f;lean=-10;bow=12;bank=9;ears=-43;break;
                    case Rush: drop=.13f;lean=8;bow=-6;ears=-36;advance=.09f;break;
                    case Swim: a=1;drop=.42f+.04f*beat;bank=7*beat;lean=-7;bow=-15;wag=22*beat;break;
                    case Climb: drop=.21f;lean=-38+57*drive;bow=12-20*drive;advance=.1f;break;
                    case Takeoff: a=Ease(0,.07f,p)*(1-Ease(.07f,.19f,p));drop=.31f;lean=-17;ears=-29;break;
                    case Fly: a=1;bank=-16*Sin(2*PI*p);lean=-8+6*beat;ears=-27;wag=13*beat;break;
                    case Stomp: drop=-.13f+.35f*drive;lean=-16+32*drive;side=-.07f;bow=13*drive;break;
                    case Block: drop=.26f;lean=11;bow=27;bank=-10;look=-24;ears=-32;break;
                    case Push: drop=.16f+.06f*drive;lean=20;bow=21;advance=.26f*drive;break;
                    case Pull: drop=.24f;lean=12;bow=32;advance=.19f-.45f*drive;ears=-27;break;
                    case Gather: drop=.26f*drive;bow=23*drive;ears=19;wag=12*beat;break;
                    case Fire: lean=-16+30*drive;bow=9-21*drive;advance=.38f*drive-.14f;ears=-29;break;
                    case Burst: drop=.32f-.40f*drive;lean=17-35*drive;bow=24-52*drive;ears=24;break;
                    case GroundCast: drop=.27f*drive;lean=-14+38*drive;bow=-16+49*drive;break;
                    case Channel: a=Ease(0,.17f,p)*(f.studio?1-Ease(.85f,1,p):1);
                        drop=.14f;lean=6;bow=-6;advance=.15f;ears=-19;wag=14*beat;break;
                    case Launch: lean=31*f.hit.z;bank=-35*f.hit.x;bow=14;ears=-43;break;
                    case Stun: drop=.15f;bank=11*beat;bow=19+8*beat;look=18*Sin(4*PI*p);ears=-27;break;
                    case Bind: drop=.22f;side=.11f*beat;ears=-36;break;
                    case Intimidate: drop=.14f;lean=12;bow=-25+5*beat;ears=-26;advance=.17f;break;
                    case Cheer: drop=-.09f*Max(0,beat);lean=-13;bow=-21+10*beat;ears=18;wag=38*beat;break;
                    case Dejected: drop=.19f;bow=32;ears=-47;look=-8;break;
                    default:return;
                }
                v.hips.localPosition+=a*h*new Vector3(side,-drop,advance);
                v.hips.localRotation*=Quaternion.Euler(.6f*lean*a,0,bank*a);
                v.chest.localRotation*=Quaternion.Euler(.4f*lean*a,0,0);
                if(v.neck)v.neck.localRotation*=Quaternion.Euler(.85f*bow*a,look*a*.4f,0);
                v.head.localRotation*=Quaternion.Euler((v.neck?.46f:1)*bow*a,look*a,0);
                if(action is Eat or Drink or LieDown or Prone){
                    // Prevent short muzzles from passing through the support surface.
                    float nose=v.root.InverseTransformPoint(v.CastPoint).y;
                    v.hips.localPosition+=up*Max(0,h*.042f-nose);
                }
                v.tail.localRotation*=Quaternion.Euler(ears*a*.65f,wag*a,0);
                for(int i=0;i<2;i++)v.sockets[(int)RigSocket.LeftEar+i].localRotation*=Quaternion.Euler(ears*a,0,0);
            }

            internal Vector3 Paw(Vector3 foot,bool fore,int side)
            {
                float z=0,y=0,x=0;
                switch(action){
                    case Crouch:x=.06f;z=fore?.09f:-.08f;break;
                    case LieDown:case Prone:
                        return foot+forward*h*(fore?.69f:.58f)*Ease(.04f,.42f,p);
                    case Slide:z=fore?.51f:.18f;break;
                    case Roll:return foot+h*RollTuck(p)*new Vector3(0,.32f,fore?-.16f:.24f);
                    case Swim:{
                        float stroke=4*PI*p+(fore?0:PI*.82f)+(side<0?PI:0);
                        return foot+h*new Vector3(.07f*side,-.27f+.16f*Sin(stroke),.42f*Cos(stroke));
                    }
                    case Climb:{
                        float step=Ease((fore?.01f:.41f)+(side<0?.08f:0),(fore?.34f:.85f)+(side<0?.07f:0),p);
                        float rise=ClimbHeight(p);
                        return foot+up*(h*1.2f*(step-rise)+.12f*h*Sin(PI*step))+forward*(h*.22f*w);
                    }
                    case Fly:return foot+h*new Vector3(.09f*side,.12f,fore?.54f:-.5f);
                    case Stomp:if(fore&&side>0){y=.56f*(1-drive);z=.23f;}break;
                    case Push:case Pull:case Block:x=.12f;z=fore?.09f:-.21f;break;
                    case Burst:x=.14f*drive;y=.21f*drive;break;
                    case Cheer:y=fore?.31f*Max(0,beat):0;break;
                    default:return foot;
                }
                return foot+w*h*new Vector3(side*x,y,z);
            }

            internal void Finish(QuadrupedView v)
            {
                if(action!=Roll&&action!=LieDown)return;
                float angle=action==Roll?360*Ease(.12f,.84f,p):79*Ease(.27f,.64f,p);
                var q=Quaternion.Euler(0,0,angle);
                v.hips.localRotation=q*v.hips.localRotation;
                float floor=v.hips.localPosition.y-.28f*h;
                float Bottom(Transform bone,float radius)=>v.root.InverseTransformPoint(bone.position).y-radius;
                floor=Min(floor,Bottom(v.head,h*.26f));
                if(v.profile==BodyProfile.Deer){
                    // Turn the crown with the neck as the shoulder rolls over.
                    v.head.localRotation*=Quaternion.AngleAxis(-46*Sin(angle*Deg2Rad),Vector3.forward);
                    for(int i=-1;i<=1;i+=2)
                        floor=Min(floor,v.root.InverseTransformPoint(v.head.TransformPoint(i*.30f,.54f,-.20f)).y);
                }
                foreach(var leg in v.legs){
                    floor=Min(floor,Bottom(leg.upper,h*.18f));
                    floor=Min(floor,Bottom(leg.lower,h*.06f));
                    floor=Min(floor,Bottom(leg.paw,h*.055f));
                }
                v.hips.localPosition-=up*floor*(action==Roll?w:Ease(.2f,.55f,p));
            }
        }
    }
}
