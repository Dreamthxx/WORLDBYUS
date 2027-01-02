using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Boxsand
{
    // The boss owns its joints and poses. Nothing here enters the spell skin catalogue.
    internal sealed class ChefRig
    {
        internal readonly Transform chest,head;
        internal readonly Arm left,right;
        internal sealed class Arm
        {
            internal readonly Transform shoulder,elbow,wrist;
            internal readonly Renderer glove;
            internal Arm(Transform joint){
                shoulder=joint;
                elbow=joint.Find("Elbow");
                wrist=elbow.Find("Wrist");
                glove=wrist.GetComponent<Renderer>();
            }
        }
        internal ChefRig(Transform root){
            chest=root.Find("Waist/Chest");
            head=chest.Find("Head");
            left=new Arm(chest.Find("Shoulder L"));
            right=new Arm(chest.Find("Shoulder R"));
        }
    }
    internal static class ChefMotion
    {
        internal const float Scale=54, ChopDuration=6.4f, SwapDuration=14, Contact=2.76f;
        internal const float FenceDuration=10.4f, RailLength=43, First=3.08f, Second=4.24f;
        internal static readonly Vector3 Station=new(0,-47.3f,33.8f);
        internal static readonly Vector3 BoardGrip=new(0,3.7f,15.85f);
        internal static readonly Vector3 PanGrip=new(0,6.9f,14.6f);
        // The wrist sits behind the little finger along the haft.
        internal static Vector3 GripOffset(int side)=>new(-side*.055f,.036f,.064f);
        internal static float S(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
        internal static float Span(float a,float b,float c,float d,float t)=>S(a,b,t)*(1-S(c,d,t));
        static float Ring(float t)=>t<=0?0:Sin(t*32)*Exp(-t*6);
        internal static float Heat(float t)=>Span(4.66f,5.12f,8.9f,9.34f,t);
        internal static float ChoppingView(float t)=>.19f*Span(.46f,2.27f,Contact,3.3f,t);
        internal enum Mood { Calm, Brisk, Angry, Furious }

        // Each gesture has its own timing within the same demonstration slot.
        // The board moves first. The stove can follow only after there is room.
        internal readonly struct Exchange
        {
            internal readonly Vector3 board,pan;
            internal readonly Quaternion rotation;
            internal readonly float push,pull,throwing,stow,hold,anger;
            internal readonly bool seated;
            internal Exchange(float t,Mood mood)
            {
                float u=Min(t,SwapDuration-t);
                bool toss=mood==Mood.Furious&&t<7;
                anger=mood switch{Mood.Furious=>1,Mood.Angry=>.72f,Mood.Brisk=>.24f,_=>0};
                float snap=mood switch{Mood.Calm=>0,Mood.Brisk=>.36f,_=>1};
                float start=2.24f+snap*.34f;
                float b=S(start,4.18f-.62f*snap,u);
                float p=S(start+.34f,4.44f-.3f*snap,u);
                if(mood==Mood.Brisk){
                    b=.39f*S(2.34f,2.93f,u)+.61f*S(3.01f,3.96f,u);
                    p=.34f*S(2.75f,3.29f,u)+.66f*S(3.37f,4.36f,u);
                }
                if(toss){
                    // The hand accelerates through release. The wooden sled
                    // flies independently, then drops onto the far end stop.
                    float v=InverseLerp(2.57f,3.72f,u);
                    b=v<.4f?1.5625f*v*v:1-2.083333f*(1-v)*(1-v);
                    p=S(3.12f,4.16f,u);
                }
                push=b;pull=p;
                float flight=toss?InverseLerp(2.96f,3.72f,t):0;
                throwing=4*flight*(1-flight);
                float bounce=toss?Ring(t-3.72f):0;
                board=new Vector3(RailLength*b,5.6f*throwing+.42f*Abs(bounce),-5*throwing);
                rotation=Quaternion.Euler(0,0,throwing*14+1.3f*bounce);
                float lift=S(4.08f,4.65f,u);
                pan=new Vector3((p-1)*RailLength,-3.9f*(1-lift),0);
                seated=u>=4.65f;
                stow=S(.06f,1.26f,u);
                hold=Span(1.28f,2.23f,4.65f,5.57f,u);
            }
        }
        internal static float Release(float swap,Exchange ex,bool rightHand)
        {
            float u=Min(swap,SwapDuration-swap);
            float open=Max(Span(1.16f,1.52f,1.97f,2.27f,u),S(4.61f,4.92f,u));
            if(!rightHand&&ex.anger==1&&swap<7)open=Max(open,S(2.92f,3.16f,swap));
            return open;
        }
        // Fingers uncurl before the palms lift off. On return they close only
        // once the centres of the grips are back on their stationary handles.
        internal static float WallRelease(float t,bool rightHand)=>
            Span(4.34f,4.63f,7.16f,7.46f,t-(rightHand?0:.12f));
        internal static float WallAway(float t,bool rightHand)=>
            Span(4.63f,5.53f,6.15f,7.16f,t-(rightHand?0:.12f));
        internal static float OpenHand(float swap,Exchange ex,float fence,bool rightHand){
            float away=WallAway(fence,rightHand);
            float relax=S(.65f,1,away)*(rightHand?.77f:.56f);
            return Max(Release(swap,ex,rightHand),WallRelease(fence,rightHand)*(1-relax));
        }
        internal readonly struct Tool
        {
            internal readonly Vector3 position;
            internal readonly Quaternion rotation;
            internal Tool(Vector3 p,Quaternion q){
                position=p;rotation=q;
            }
        }
        internal static Vector3 Rack(int side)=>new(-side*43,1.85f,22.2f);
        static float Descent(float since,float duration)=>Pow(InverseLerp(-duration,0,since),2.35f);

        // Resolve a grip upstream of the edge midpoint. The angle comes from
        // the working shoulder and the locked mark, with room behind the haft.
        internal static Tool Knife(int side,float chop,float fence,Vector3 mark,Exchange exchange,float life=0)
        {
            bool rightArm=side>0;
            float strike=rightArm?First:Second;
            var park=new Vector3(-side*26,8.1f,6);
            float idleYaw=rightArm?56:124;
            Vector3 pos=park;
            float yaw=idleYaw,tilt=0;
            float restless=1-exchange.stow;
            if(fence>0){
                float ready=Span(rightArm?.24f:.48f,rightArm?2.09f:2.4f,8.27f,10.31f,fence);
                float downstroke=Descent(fence-strike,.73f);
                float pull=S(rightArm?7.65f:7.99f,rightArm?8.54f:8.88f,fence);
                float thrust=downstroke*(1-pull);
                float swing=Span(strike-1.1f,strike-.51f,strike-.5f,strike,fence);
                float align=Span(.24f,strike,8.73f,10.36f,fence);
                float curl=ready*(1-thrust);
                float wallYaw=(rightArm?79:102)+side*mark.y;
                var at=new Vector3(rightArm?-8.25f+mark.x:8.65f+mark.z,6.43f,
                    rightArm?11.1f+.43f*mark.z:10.35f-.43f*mark.x);
                float ring=Ring(fence-strike);
                pos=Vector3.Lerp(park,at,align);
                pos+=new Vector3(-side*(4+2*swing),12.6f+1.7f*swing,-4.2f+1.8f*swing)*curl;
                pos.y+=.07f*ring;
                yaw=Lerp(idleYaw,wallYaw,align)-side*7*curl;
                tilt=(17*ready+2.5f*Sin(PI*ready)+6*swing)*(1-thrust)+.32f*ring;
                restless*=1-align;
            }else if(chop>0&&rightArm==(mark.x<=0)){
                float wind=Span(.06f,.47f,.52f,1.46f,chop);
                float drive=Descent(chop-Contact,.72f);
                float lift=S(.39f,2.14f,chop)*(1-drive);
                float pull=Span(3.88f,4.7f,4.86f,6.28f,chop);
                float ring=Ring(chop-Contact);
                float angle=Atan2(19-mark.z,24-Abs(mark.x))*Rad2Deg;
                angle=Min(angle,Asin(Clamp01((12.64f-mark.z)/12))*Rad2Deg);
                float heading=rightArm?angle:180-angle;
                var goal=mark-Quaternion.Euler(0,heading,0)*right*12;
                goal.y=6.36f;
                // The upper body starts the turn. Leave part of the reach
                // and the wrist roll for the stroke, not the top of the lift.
                float close=(.63f*S(.36f,2.13f,chop)+.37f*S(1.98f,Contact,chop))*(1-S(4.48f,6.34f,chop));
                float whip=Sin(PI*drive);
                pos=Vector3.Lerp(park,goal,close)+new Vector3(-side*(2*wind+3.4f*lift-1.1f*whip),
                    13.3f*lift+5.8f*pull+.075f*ring-.44f*wind,2*wind+1.8f*lift-2.4f*whip-1.2f*pull);
                yaw=Lerp(idleYaw,heading,close)-side*(11*lift-4*pull);
                tilt=19*lift+8*pull+.48f*ring-1.6f*wind;
                restless*=1-close;
            }else if(chop>0){
                float balance=Span(.55f,2.38f,2.48f,3.7f,chop);
                pos+=new Vector3(-side*2,1.5f,-1.8f)*balance;
                tilt=4*balance;
            }
            float breath=Sin(life*1.19f)*restless;
            pos+=new Vector3(-side*.28f,.32f,.24f)*breath;
            tilt+=breath*.64f;
            float rack=exchange.stow;
            var slot=Rack(side);
            float travel=S(0,.72f,rack);
            pos=Vector3.Lerp(pos,slot+up*9,travel)+up*(4*Sin(PI*travel)-9*S(.72f,1,rack));
            yaw=Lerp(yaw,rightArm?0:180,travel);
            return new Tool(pos,Quaternion.Euler(0,yaw,tilt));
        }

        internal static void Pose(ChefRig joints,float chop,float swap,float fence,Vector3 mark,
            float yaw,float pitch,float curiosity,float breath,Exchange ex,Tool rightKnife,Tool leftKnife,float entrance=-1)
        {
            float sideOfCut=mark.x<=0?1:-1;
            float load=Span(.12f,1.94f,2.05f,2.72f,chop);
            float lean=Span(2.14f,3.02f,3.78f,5.37f,chop);
            float effort=Span(3.58f,4.12f,4.25f,4.9f,chop);
            float brace=Span(.12f,2.28f,2.65f,4.7f,fence);
            float first=Span(2.52f,3.29f,3.59f,4.5f,fence);
            float second=Span(3.69f,4.44f,5.05f,6.39f,fence);
            float forwardLean=Span(2.48f,3.42f,5.44f,6.93f,fence);
            float survey=Span(4.53f,5.74f,6.05f,7.29f,fence);
            float recoil=Span(2.7f,2.96f,3.03f,3.56f,chop);
            float turn=sideOfCut*(9*load-4*lean)+7*(second-first)-4*survey;
            float breathWave=Sin(breath*1.18f);
            var chest=joints.chest;
            var root=chest.parent.parent;
            float reach=ex.hold*(1+.26f*ex.anger);
            float extend=lean*Clamp01((3-mark.z)/12);
            float throwLean=ex.anger*Span(2.38f,3.22f,3.42f,4.53f,swap);
            chest.localPosition=new(.035f*load*sideOfCut-.058f*throwLean+.024f*(first-second),-.021f*lean+.008f*load-.008f*recoil,
                -.026f*ex.stow);
            chest.localRotation=Quaternion.Euler(12-4*load+7*lean+2*effort+curiosity*2+reach*2
                +.68f*breathWave-3*brace+4*forwardLean-4*survey,yaw*.09f+turn-6*throwLean,
                sideOfCut*(4*load-4*lean)+4*(second-first)+4*throwLean-2*survey);
            float nod=Span(2.48f,3.21f,3.6f,5.32f,chop);
            // Lead with the gaze, then absorb the blow through neck and chest.
            float glance=Span(1.27f,2.44f,2.97f,3.72f,fence)-Span(3.18f,3.94f,4.35f,5.34f,fence);
            float snap=Span(First-.14f,First+.11f,First+.13f,First+.56f,fence)
                +Span(Second-.14f,Second+.11f,Second+.13f,Second+.56f,fence);
            float panLook=Span(1.37f,2.23f,2.69f,3.59f,swap)-Span(3.13f,4.04f,4.6f,5.62f,swap);
            float focus=Max(Abs(glance),Abs(panLook));
            joints.head.localRotation=Quaternion.Euler(26+.75f*pitch-3*load-4*nod+6*recoil+5*snap
                +.85f*Sin(breath*1.22f)+4*survey-4*throwLean,
                yaw*.91f*(1-focus)-.73f*turn+12*glance-14*panLook-10*throwLean,
                curiosity*(4+1.4f*Sin(.86f*breath))+sideOfCut*(4*nod-5*load)+6*survey-4*glance+5*throwLean);
            if(entrance>=0)ChefEntrance.Body(joints,entrance);
            Arm(1,rightKnife);
            Arm(-1,leftKnife);

            void Arm(int side,Tool blade)
            {
                bool tool=side>0;
                var arm=tool?joints.right:joints.left;
                var shoulder=arm.shoulder;
                var elbow=arm.elbow;
                var wrist=arm.wrist;
                float cut=side==sideOfCut?1:0;
                float stroke=tool?first:second;
                float raise=load*cut+brace*(1-stroke);
                float press=lean*cut+stroke;
                float shrug=.019f*raise-.017f*press+.012f*effort*cut;
                float pullBack=tool?throwLean:0;
                shoulder.localPosition=new(side*.410f+.028f*pullBack,.402f+shrug,
                    .043f*extend*cut-.018f*raise+.021f*pullBack);
                // Both hands curl around transverse handles. Roll the palm
                // over the haft without rotating the cutting edge off its mark.
                var q=blade.rotation*Quaternion.Euler(0,tool?0:180,0)*Quaternion.Euler(-51,0,0);
                var grip=blade.position;
                if(fence>0){
                    float away=WallAway(fence,tool);
                    // Peel the palms off, then let the elbows sink. The first
                    // hand retreats to the hip while the second hovers longer.
                    float clear=S(.19f,1,away);
                    float arc=Sin(PI*away);
                    grip+=new Vector3(-side*(tool?19:16)*clear,(tool?1:4)*clear+6*arc,
                        (tool?2:-2)*clear+.82f*arc);
                    q=Quaternion.Slerp(q,Quaternion.Euler(tool?-9:-23,side*22,-side*16),clear);
                }
                if(swap>0){
                    var to=tool?ex.pan+PanGrip:ex.board+ex.rotation*BoardGrip;
                    float transfer=ex.hold;
                    if(!tool&&ex.anger==1&&swap<7){
                        // Follow through above the trailing brass post as the board rolls away.
                        // Stay centred between the posts until the fingers clear the crossbar.
                        to+=ex.rotation*up*(8.3f*S(3.04f,3.32f,swap));
                        to=Vector3.Lerp(to,new Vector3(32,14,17.8f),S(3.32f,3.78f,swap));
                    }
                    float parked=S(4.65f,5.57f,Min(swap,SwapDuration-swap));
                    // Draw the thumb away from the bolster before crossing the blade.
                    float slide=InverseLerp(.14f,.98f,transfer);
                    var approach=Vector3.Lerp(blade.position,to,Clamp01(slide+parked));
                    grip=Vector3.Lerp(approach,new Vector3(-side*24,9,4),parked);
                    float arc=Pow(Max(0,Sin(PI*transfer)),.78f);
                    grip+=new Vector3(0,7.1f,-6)*arc;
                    grip.x-=side*1.65f*Span(1.26f,1.41f,1.54f,1.81f,Min(swap,SwapDuration-swap));
                    var bar=Quaternion.Euler(0,0,tool?0:ex.rotation.eulerAngles.z)*Quaternion.Euler(-53,0,0);
                    q=Quaternion.Slerp(q,bar,Clamp01(transfer+parked));
                }
                if(entrance>=0)ChefEntrance.Reach(side,entrance,ref grip,ref q);
                var relative=grip+q*GripOffset(side)*Scale-root.localPosition;
                Vector3 target=new(-relative.x,relative.y,-relative.z);
                var origin=root.InverseTransformPoint(shoulder.position);
                var delta=target/Scale-origin;
                float a=elbow.localPosition.magnitude,b=wrist.localPosition.magnitude;
                float d=Clamp(delta.magnitude,Abs(a-b)+.001f,a+b-.001f);
                float along=(a*a-b*b+d*d)/(2*d);
                var axis=delta.normalized;
                // Work below the shoulder, with the elbow tucked behind the
                // forearm. The upper arm only abducts as its own knife rises.
                float high=S(10,19,grip.y);
                // Each elbow trails its blade through the last part of the
                // downswing so the pommel clears the cuff before settling.
                float contact=tool?First:Second;
                high=Max(high,Span(1.3f,2.34f,contact-.2f,contact+.2f,fence));
                float door=entrance<0?0:1-S(4.82f,5.6f,entrance);
                float reachAcross=1-S(6,21,Abs(grip.x));
                float flare=.44f+.65f*high+.83f*reachAcross;
                var pole=new Vector3(side*flare,-1+1.49f*high+.42f*reachAcross,-.79f);
                float planted=Span(contact-.27f,contact+.28f,tool?7.86f:8.2f,tool?8.57f:8.91f,fence);
                pole=Vector3.Lerp(pole,new Vector3(side*1.62f,.19f,-.24f),planted*(1-S(.32f,.92f,WallAway(fence,tool))));
                // Keep the forearm above the parked blades while crossing
                // the counter for either of the two rear handles.
                pole=Vector3.Lerp(pole,new Vector3(side*1.55f,.56f,-.24f),ex.hold);
                // Brace against the door, then let the arms drop as it clears.
                pole=Vector3.Lerp(pole,new Vector3(side*1.3f,.3f,-.57f),door);
                var bend=ProjectOnPlane(pole,axis).normalized;
                var upper=axis*along+bend*Sqrt(Max(0,a*a-along*along));
                shoulder.rotation=root.rotation*Quaternion.FromToRotation(down,upper);
                elbow.rotation=root.rotation*Quaternion.FromToRotation(down,axis*d-upper);
                wrist.rotation=root.rotation*Quaternion.Euler(0,180,0)*q;
            }
        }
    }
}
