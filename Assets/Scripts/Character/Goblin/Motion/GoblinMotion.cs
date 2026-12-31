using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Boxsand
{
    internal enum GoblinMove
    {
        Idle,Patrol,Listen,Search,Alarm,Chase,Circle,Threat,
        Swing,Smash,Leap,Throw,Dodge,Flinch,Down,Rise,Dead,Brace,Thrust,Stab,Withdraw,Sling,Thorns,Mend,Charge,Maul
    }

    internal sealed partial class GoblinRig
    {
        float stride,breathe,motion,earTilt,resolve,guard,previousYaw,lastFall,fallStart,lastSlump,slumpStart;
        GazePose attention;
        GroundPose ground;
        FootPlant leftPlant,rightPlant;
        GoblinMove previous;
        Vector3 facing=forward;
        static float Ease(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
        static float Pulse(float a,float b,float c,float d,float t)=>Ease(a,b,t)*(1-Ease(c,d,t));

        // Joint lengths are the same in the bind pose and in the solver.
        void Reach(Transform upper,Transform lower,Vector3 target,Vector3 pole)
        {
            // Keep bone lengths in rig units even when Lua resizes a figure.
            Vector3 delta=root.TransformDirection(target-root.InverseTransformPoint(upper.position));
            float d=delta.magnitude;
            if(d<.001f)return;
            float a=-lower.localPosition.y;
            var joint=TwoBoneIK.Solve(delta,pole,a,.45f-a,out var end);
            upper.rotation=Quaternion.FromToRotation(down,joint);
            lower.rotation=Quaternion.FromToRotation(down,end-joint);
        }

        internal void ResetPose(float phase=0)
        {
            transition.Reset();
            stride=motion=earTilt=resolve=guard=lastFall=fallStart=lastSlump=slumpStart=0; breathe=phase;facing=forward;
            attention=default;ground=default;leftPlant=rightPlant=default;
            previousYaw=root.eulerAngles.y;
            Pose(GoblinMove.Idle,0,zero,0,0);
        }

        // All authored hand and boot targets are relative to the facing of the
        // actor. The clip clock is also used for commitment and damage windows.
        internal void Pose(GoblinMove move,float t,Vector3 velocity,float gaze,float dt,bool missed=false,
            float targetPitch=0,bool tracking=false,bool grounded=true,float verticalSpeed=0,Vector3 recoil=default,int morale=60,Vector3 fallDirection=default)
        {
            float speed=velocity.magnitude;
            float yawNow=root.eulerAngles.y;
            float pivot=dt>0?DeltaAngle(previousYaw,yawNow)/dt:0;
            previousYaw=yawNow;
            ground.Tick(grounded,verticalSpeed,pivot,speed,dt);
            motion=MoveTowards(motion,Clamp01(speed/1.6f)*(1-ground.Air),dt*8);
            guard=MoveTowards(guard,move==GoblinMove.Circle?1:0,dt*7);
            if(speed>.12f)facing=root.InverseTransformDirection(velocity/speed);
            float running=InverseLerp(1.5f,4.6f,speed);
            bool travel=move is GoblinMove.Idle or GoblinMove.Patrol or GoblinMove.Search or GoblinMove.Chase or GoblinMove.Circle or GoblinMove.Brace;
            // Shorten the cycle and the reach together so the stance travels exactly
            // as far back as the body moves forward, including a chief's slower patrol.
            float length=Lerp(.84f,1.52f,running);
            if(travel)length*=Lerp(.55f,1,Clamp01(speed/1.5f));
            float advance=dt*speed/length*(1-ground.Air);
            stride=Repeat(stride+advance,1);
            breathe=Repeat(breathe+dt,30);
            attention.Track(gaze,targetPitch,dt);
            float breath=Sin(breathe*3.7f),step=Sin(stride*2*PI)*motion;
            float bob=Cos(stride*4*PI)*motion;
            float height=43+.65f*breath+bob*(1.6f+1.6f*running);
            float tilt=14+breath*1.7f+motion*6+running*10,yaw=-9+step*13,bank=-3+step*4;
            float pitch=0,look=attention.Yaw,earAngle=breath*3,feetApart=14,plant=0;
            float scan=tracking?0:1-InverseLerp(0,24,Abs(look));
            Vector3 grip=V(28,39-bob,16+step*17),free=V(-27,43+bob,19-step*20);
            float swing=64+5*breath+step*18,arc=43,brace=0;
            height-=3*guard;grip+=V(0,18,10)*guard;swing-=30*guard;free+=V(0,11,13)*guard;
            float fall=0,attack=0;
            float air=0,slump=0;
            void Strike(float wind,float hit,float recover)
            {
                // Set the shoulders before the cut. The feet and club hold their
                // line for a short beat without delaying contact or recovery.
                float pause=move==GoblinMove.Smash?.15f:move==GoblinMove.Swing?.09f:.085f;
                float load=Ease(0,wind-pause,t),cut=Ease(wind,hit,t);
                attack=load*(1-Ease(hit,recover,t));
                float w=attack*(1-cut),h=attack*cut;
                if(move==GoblinMove.Swing){
                    tilt+=-7*w+14*h;
                    yaw+=72*w-67*h;
                    bank+=-15*w+13*h;
                    height-=4*w+6*h;
                    plant=12*attack;
                    grip=Lerp(grip,Lerp(V(57,89,-9),V(-46,54,26),cut)+V(0,0,63*Sin(PI*cut)),attack);
                    free=Lerp(free,Lerp(V(-13,76,45),V(-46,50,-6),cut),attack);
                    arc=Lerp(arc,Lerp(112,-73,cut),attack);
                    swing=Lerp(swing,Lerp(63,107,cut),attack);
                    yaw-=missed?19*Pulse(hit,hit+.11f,hit+.15f,recover,t):0;
                }else{
                    bool heavy=move==GoblinMove.Smash;
                    tilt+=(heavy?-24:-28)*w+37*h;
                    yaw+=(heavy?11:21)*w-16*h;
                    bank+=heavy?10*w:0;
                    height+=(heavy?6:4)*w-11*h;
                    plant=10*attack;
                    float side=heavy?3:22;
                    Vector3 ready=heavy?V(14,109,25):V(34,106,-3);
                    grip=Lerp(grip,Lerp(ready,V(side,36,55),cut)+V(0,15,18)*Sin(PI*cut),attack);
                    arc=Lerp(arc,heavy?Lerp(72,-10,cut):-21,attack);
                    swing=Lerp(swing,Lerp(heavy?18:-58,114,cut),attack);
                    if(heavy){
                        brace=Pulse(.12f,.46f,.95f,1.24f,t);
                        grip.z+=7*Sin(PI*load);
                    }
                    else{
                        free=Lerp(free,Lerp(V(-50,84,24),V(-40,22,41),cut),attack);
                        air=Pulse(.21f,.35f,.57f,.79f,t);
                        height-=9*Sin(PI*load);
                    }
                    if(missed){
                        float stumble=Pulse(hit,hit+.11f,hit+.19f,recover,t);
                        tilt+=14*stumble;height-=5*stumble;
                        grip.y-=6*stumble;
                        if(!heavy)free=Lerp(free,V(-21,6,44),stumble);
                    }
                }
                pitch+=w*9+h*18;
            }
            if(role==GoblinRole.Chief){
                height-=3;feetApart=22;tilt-=4;bank-=4;
                grip=V(42,53,27+step*9);free=V(-44,42,21-step*11);
                swing=41+step*7;arc=30;
            }else if(role==GoblinRole.Shaman){
                tilt-=10;bank+=3;
                grip=V(36,57,22+step*7);free=V(-23,64,27-step*5);
                swing=9+step*6;arc=44;
            }else if(role==GoblinRole.Shield){
                grip=V(30,61,19+step*6);
                free=V(-24,63,31+step*4);
                swing=35+breath*2;arc=8;
                feetApart=17;tilt-=6;
            }else if(role==GoblinRole.Scout){
                height-=5;tilt+=13;
                grip=V(32,35,12+step*12);
                swing=81;arc=119;bank-=6;
                free=V(-28,50,30-step*12);
            }else if(role==GoblinRole.Slinger){
                grip=V(35,59,22+10*step);
                swing=158+step*12;arc=45;
                tilt-=6;free=V(-22,52,17-step*8);
            }
            switch(move){
                case GoblinMove.Idle:
                    look+=Sin(t*2)*30*scan;pitch=6*Sin(t*4)*scan;
                    swing+=Sin(3*t)*6;
                    break;
                case GoblinMove.Patrol:
                    look+=Sin(t*2.7f)*24*scan;pitch=4*Sin(t*3)*scan;break;
                case GoblinMove.Search:
                    look+=Sin(t*5)*34*scan;earAngle=9;break;
                case GoblinMove.Listen:
                case GoblinMove.Alarm:
                case GoblinMove.Threat:{
                    bool warn=move==GoblinMove.Threat;
                    float alert=Pulse(0,.13f,warn?.72f:.32f,warn?.96f:.55f,t);
                    float wave=warn?Sin(t*15)*alert:0;
                    height+=4*alert;tilt-=15*alert;earAngle+=alert*19;
                    pitch-=6*alert;bank+=9*alert;
                    if(move!=GoblinMove.Listen){
                        free=Lerp(free,V(-27,75+10*wave,55),alert);
                        grip=Lerp(grip,V(41,90+wave*11,11),alert);
                        swing=Lerp(swing,23+wave*26,alert);
                    }
                    break;
                }
                case GoblinMove.Thorns:
                case GoblinMove.Mend:{
                    bool heal=move==GoblinMove.Mend;
                    float raise=Pulse(0,.53f,.81f,1.08f,t);
                    float release=Pulse(.78f,1.01f,1.16f,1.57f,t);
                    tilt+=-17*raise+(heal?11:36)*release;
                    yaw+=24*raise-29*release;earAngle+=17*raise;
                    height+=4*raise-(heal?3:11)*release;
                    grip=Lerp(grip,V(30,115,-7),raise);
                    grip=Lerp(grip,heal?V(26,87,48):V(24,49,51),release);
                    free=Lerp(free,V(-41,93,22),raise);
                    free=Lerp(free,heal?V(-11,88,55):V(-37,39,52),release);
                    swing+=-32*raise+(heal?37:5)*release;
                    arc=Lerp(arc,-7,release);plant=10*release;
                    break;
                }
                case GoblinMove.Charge:{
                    float signal=Pulse(0,.28f,.43f,.68f,t);
                    float rush=Pulse(.41f,.68f,1.28f,1.72f,t);
                    tilt+=-21*signal+28*rush;bank-=9*rush;
                    yaw+=24*rush;pitch-=10*signal;height-=7*rush;
                    grip=Lerp(grip,V(36,109,0),signal);
                    grip=Lerp(grip,V(43,46,-11+step*8),rush);
                    free=Lerp(free,V(-40,86,28),signal);
                    free=Lerp(free,V(-13,72,45),rush);
                    swing-=31*signal;swing+=34*rush;arc+=113*rush;
                    break;
                }
                case GoblinMove.Maul:{
                    float load=Pulse(0,.47f,.59f,.88f,t);
                    float through=Pulse(.58f,.91f,1.06f,1.62f,t);
                    attack=Max(load,through);brace=Pulse(.12f,.4f,.96f,1.43f,t);
                    height-=9*load+5*through;plant=13*through;
                    yaw+=79*load-65*through;tilt+=10*through;
                    grip=Lerp(grip,V(52,91,-11),load);
                    grip=Lerp(grip,V(-35,61,23),through);
                    grip.z+=46*Sin(PI*Ease(.58f,.92f,t));
                    swing=Lerp(swing,83,attack);
                    arc=Lerp(arc,115,load);arc=Lerp(arc,-83,through);
                    break;
                }
                case GoblinMove.Brace:
                    height-=4;feetApart=18;plant=9;
                    grip=V(32,61,17+4*step);
                    free=V(-7,78+breath,46);
                    swing=71+breath*3;arc=3;
                    yaw=12;tilt=11;bank=-1;
                    break;
                case GoblinMove.Thrust:{
                    float pull=Pulse(0,.29f,.36f,.52f,t);
                    float push=Pulse(.35f,.55f,.66f,1.14f,t);
                    attack=Max(pull,push);
                    height-=7*attack;plant=-12*push;
                    yaw+=32*pull-23*push;tilt+=21*push;
                    free=Lerp(V(-7,78,46),V(-41,58,18),attack);
                    grip=Lerp(grip,V(30,72,-19),pull);
                    grip=Lerp(grip,V(6,74,68),push);
                    swing=Lerp(71,91,attack);arc=Lerp(7,-6,attack);
                    break;
                }
                case GoblinMove.Stab:{
                    float load=Pulse(0,.16f,.22f,.39f,t);
                    float cut=Pulse(.22f,.39f,.45f,.71f,t);
                    attack=Max(load,cut);
                    height-=9*load+5*cut;plant=-16*cut;
                    yaw+=42*load-38*cut;bank+=14*cut;tilt+=16*cut;
                    grip=Lerp(grip,V(44,70,-12),load);
                    grip=Lerp(grip,V(0,65,71),cut);
                    free=Lerp(free,V(-46,48,-14),cut);
                    arc=Lerp(arc,47,load);arc=Lerp(arc,-12,cut);
                    swing=Lerp(swing,88,attack);break;
                }
                case GoblinMove.Withdraw:{
                    float retreat=Pulse(0,.1f,.24f,.46f,t);
                    height-=6*retreat;tilt-=22*retreat;
                    free=Lerp(free,V(-9,81,47),retreat);
                    grip+=V(6,18,-20)*retreat;
                    break;
                }
                case GoblinMove.Sling:{
                    float draw=Pulse(0,.27f,.74f,.98f,t);
                    float cast=Pulse(.75f,.98f,1.04f,1.37f,t);
                    attack=Max(draw,cast);
                    yaw+=38*draw-49*cast;tilt+=23*cast-12*draw;
                    height-=6*cast;plant=10*cast;
                    free=Lerp(free,V(-19,79,61),draw);
                    grip=Lerp(grip,V(37,112,-7),draw);
                    grip=Lerp(grip,V(26,103,49),cast);
                    // Spin beside the shoulder. At release the pouch travels forward.
                    swing=158+720*Ease(.09f,1.31f,t);
                    arc=Lerp(45,0,Pulse(0,.2f,1.06f,1.38f,t));
                    break;
                }
                case GoblinMove.Swing:Strike(.34f,.58f,.95f);break;
                case GoblinMove.Smash:Strike(.63f,.86f,1.39f);break;
                case GoblinMove.Leap:Strike(.53f,.79f,1.25f);break;
                case GoblinMove.Throw:{
                    float scoop=Pulse(0,.24f,.29f,.61f,t);
                    float draw=Pulse(.26f,.65f,.69f,.89f,t);
                    float toss=Pulse(.68f,.89f,.95f,1.27f,t);
                    tilt+=51*scoop-25*draw+26*toss;
                    height-=16*scoop+6*toss;
                    yaw-=42*draw-44*toss;
                    free=Lerp(free,V(-16,5,42),scoop);
                    free=Lerp(free,V(-34,103,-15),draw);
                    free=Lerp(free,V(9,94,62),toss);
                    grip+=V(0,8,-22)*scoop;arc+=47*scoop;
                    plant=-9*toss;break;
                }
                case GoblinMove.Dodge:{
                    float lean=Pulse(0,.12f,.26f,.5f,t);
                    bank-=lean*facing.x*27;tilt+=24*lean;
                    height-=12*lean;feetApart+=7*lean;earAngle-=26*lean;break;
                }
                case GoblinMove.Flinch:
                    // A standalone Lua clip has no impact vector. Assume a frontal blow.
                    if(recoil.sqrMagnitude<.001f)recoil=back;
                    recoil*=HitReaction.Weight(t,.37f);
                    break;
                case GoblinMove.Down:
                case GoblinMove.Dead:
                case GoblinMove.Rise:
                    bool rise=move==GoblinMove.Rise;
                    // Down and Dead share the same impact and resting pose. A lethal
                    // hit while down must not restart the fall or lift the head.
                    if(previous!=move){fallStart=lastFall;slumpStart=lastSlump;}
                    fall=rise?1-Ease(0,.56f,t):Lerp(fallStart,1,Ease(0,.44f,t));
                    slump=rise?1-Ease(0,.28f,t):Lerp(slumpStart,1,Ease(.07f,.44f,t));
                    float crouch=rise?Sin(PI*fall):0;
                    height=Lerp(height,14,fall)-8*crouch;
                    tilt=Lerp(tilt,-86,fall)+38*crouch;
                    yaw*=1-fall;bank*=1-fall;
                    pitch=-76*fall;look*=1-fall;earAngle=-17*fall-10*slump;
                    grip=Lerp(grip,V(47,8,-25),fall);
                    free=Lerp(free,V(-50,7,-12),fall);
                    free=Lerp(free,V(-29,8,6),slump);
                    swing=Lerp(swing,90,fall);
                    arc=Lerp(arc,124-42*slump,fall);
                    break;
            }

            // Layer attitude on locomotion only. Never move a committed weapon.
            float attitude=morale>=80?1:morale<50?-InverseLerp(55,10,morale):0;
            resolve=MoveTowards(resolve,travel?attitude:0,dt*5);
            if(travel){
                float fear=Max(0,-resolve);
                earAngle+=resolve*26;
                tilt+=-6*resolve;
                height+=2*resolve;
                pitch+=fear*7;
                free+=V(7,17,7)*fear*(1-running);
                grip+=V(-5,9,-4)*fear*(1-running);
                if(morale<10)look+=Sin(breathe*5)*23*fear;
            }
            lastFall=fall;lastSlump=slump;previous=move;
            float headYaw=look+yaw*.25f;
            if(travel||move is GoblinMove.Listen or GoblinMove.Alarm or GoblinMove.Threat){
                headYaw=look;
                yaw=GazePose.Chest(yaw,headYaw,40,38);
                tilt+=attention.Pitch*.18f;
                pitch+=attention.Pitch;
            }
            // Live hits and rehearsal share the same local-space response. Keep the
            // underlying stride, movement authority and damage timing independent.
            if(recoil.sqrMagnitude>0){
                float strength=recoil.magnitude*(1-fall);
                float side=recoil.x*(1-fall),fore=recoil.z*(1-fall);
                tilt+=29*fore;bank-=26*side;yaw+=12*side;
                headYaw-=7*side;pitch+=21*fore;
                height-=6*strength;earAngle-=30*strength;
                free+=V(-12,18,3)*strength+V(8*side,0,9*fore);
                grip+=V(10,13,-4)*strength+V(11*side,0,7*fore);
            }
            // Keep attack clips (especially Leap) on their original hit clock.
            float floating=travel?ground.Air:0;
            float descent=ground.Descent;
            float weight=0;
            if(travel){
                weight=ground.Lift(-1)-ground.Lift(1);
                height-=1.8f*Abs(weight)+10*ground.Landing;
                tilt+=Lerp(-9,8,descent)*floating+18*ground.Landing;
                pitch+=Lerp(-6,12,descent)*floating+6*ground.Landing;
                free+=V(-12,12+13*descent,-8)*floating;
                grip+=V(8,10+7*descent,-5)*floating;
                swing-=22*floating;
                earAngle+=12*floating-19*ground.Landing;
            }
            step*=1-slump;
            hips.localPosition=V(1.7f*step+2.6f*weight,height,plant*.28f)*.01f;
            hips.localRotation=Turn(0,-step*9,0);
            chest.rotation=root.rotation*Turn(tilt,yaw,bank);
            head.rotation=root.rotation*Turn(pitch+2*breath*(1-slump),headYaw,bank*.54f-52*slump);
            earTilt=Lerp(earTilt,earAngle,Max(slump,1-Exp(-dt*18)));
            knot.localRotation=Turn((motion*47+bob*7)*(1-slump),step*21,breath*9*(1-slump));
            club.localRotation=Quaternion.identity;
            Quaternion weapon=Turn(swing,arc);
            if(role==GoblinRole.Chief)club.localRotation=Turn(0,90,0);
            if(brace>0){
                // Constrain both grip points to arm reach before solving elbows.
                var offset=weapon*down*(role==GoblinRole.Chief?16:11);
                var rightShoulder=root.InverseTransformPoint(arms[1].position)*100;
                var leftShoulder=root.InverseTransformPoint(arms[0].position)*100;
                var held=rightShoulder+ClampMagnitude(grip-rightShoulder,44.7f);
                held=leftShoulder+ClampMagnitude(held+offset-leftShoulder,44.7f)-offset;
                grip=Lerp(grip,held,brace);
                free=Lerp(free,held+offset,brace);
            }
            for(int i=0;i<2;i++){
                int s=2*i-1;
                ears[i].localRotation=Turn(0,4*step,s*(earTilt+3*step+Max(0,Sin(6*breathe+i)-.89f)*65*(1-slump)));
                float phase=Repeat(stride+i*.5f,1);
                float stance=Lerp(.42f,.27f,running);
                float flight=InverseLerp(stance,1,phase);
                float reach=length*stance*50;
                float along=phase<stance?1-2*phase/stance:2*SmoothStep(0,1,flight)-1;
                // Match foot velocity at lift-off and touchdown instead of snapping
                // from a planted foot to a forward-moving swing.
                if(travel&&flight>0)along-=Sin(2*PI*flight)*(1-stance)/(PI*stance);
                float lift=Sin(flight*PI)*motion*(1-attack)*(1-fall);
                float drive=travel?Max(motion,InverseLerp(.1f,.65f,speed)):motion;
                float stagger=travel?5*(1-drive):5;
                Vector3 ankle=V(s*feetApart,6+lift*(10+running*10),-s*(stagger+plant));
                ankle+=facing*(drive*reach*along*(1-attack));
                float pivotLift=travel?ground.Lift(s):0;
                ankle+=V(0,7,-s*ground.Pivot*5)*pivotLift;
                if(floating>0){
                    var tucked=V(s*feetApart,i==0?24:17,i==0?17:-18);
                    var extended=V(s*feetApart,9,-s*9);
                    ankle=Lerp(ankle,Lerp(tucked,extended,descent),floating);
                }
                ankle=Lerp(ankle,V(s*14,i==0?17:25,i==0?19:-24),air);
                ankle=Lerp(ankle,V(s*16,8,40),fall);
                if(i==0)ankle=Lerp(ankle,V(-26,8,25),slump);
                bool contact=travel&&grounded&&floating<.08f&&phase<stance&&speed>.25f&&Abs(ground.Pivot)<.2f&&advance>0;
                ref var support=ref (i==0?ref leftPlant:ref rightPlant);
                var foot=support.Place(root,ankle*.01f,contact,phase<advance,.14f,travel?ground.Pivot:0,pivotLift);
                Reach(legs[i],knees[i],foot,root.TransformDirection(V(s*.32f,fall,1-fall)));
                feet[i].rotation=root.rotation*Turn(25*lift-77*fall+floating*Lerp(28,6,descent),s*(11+22*fall)+18*ground.Pivot*pivotLift);
                Reach(arms[i],wrists[i],(i==0?free:grip)*.01f,
                    root.TransformDirection(V(s*(.74f+brace),-.67f,-.86f)));
                var left=role==GoblinRole.Shield?Turn(-5+90*fall,move==GoblinMove.Brace?0:-24,-10):
                    Quaternion.Slerp(Turn(-26,0,-17),weapon,brace);
                hands[i].rotation=root.rotation*(i==1?weapon:left);
            }
            if(fall>0)FallPose.Align(hips,fallDirection,back,fall);
        }
    }
}
