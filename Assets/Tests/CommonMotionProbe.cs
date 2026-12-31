#if UNITY_EDITOR
using System;
using Boxsand;
using Boxsand.Magic;
using UnityEngine;
using static Boxsand.RigSocket;
using static Boxsand.MotionId;
using static UnityEngine.Mathf;

// Play mode, using a pooled skill model with no motor. Separately exercise the
// owner's displacement path and the isolated paths used for visual review.
public sealed partial class MotionProbe
{
    struct SamplePose
    {
        internal Vector3 hip,head,left,right,shoulder,foot,other,position;
        internal Quaternion spine,gaze,pelvis;
        internal SamplePose(CharacterView view)
        {
            Vector3 Local(RigSocket socket)=>view.root.InverseTransformPoint(view.At(socket).position);
            hip=Local(Hips);head=Local(Head);left=Local(LeftHand);right=Local(RightHand);
            shoulder=Local(RightShoulder);
            foot=Local(LeftFoot);other=Local(RightFoot);position=view.root.position;
            pelvis=view.At(Hips).localRotation;spine=view.At(Chest).rotation;gaze=view.At(Head).rotation;
        }
        internal float Tilt=>(spine*Vector3.up).z;
        internal float Aim=>(gaze*Vector3.forward).x;
    }

    static int CheckCommon(AbilityRigs.Rig copy)
    {
        var view=copy.view;
        var model=view.profile;
        var frames=new SamplePose[160];
        var root=view.root;
        var origin=root.position;
        int errors=0;
        float standing=0,landing=0,walkSpan=0,walkLean=0;
        float maxWrist=0;
        void CheckWrist(Transform hand,string name,int frame)
        {
            float angle=Vector3.Angle(hand.position-hand.parent.position,-hand.up);
            if(!float.IsFinite(angle)||angle>18)
                throw new Exception($"{name} {hand.name} bent {angle:F1} degrees on frame {frame}");
            maxWrist=Max(maxWrist,angle);
        }
        const float dt=1f/30;
        for(int i=0;i<model.commonCount;i++){
            var clip=model.Clip(i);
            CheckClip(clip.action,clip.number);
        }
        foreach(var variant in new[]{MotionPreset.Fast,MotionPreset.Slow,MotionPreset.Side,MotionPreset.Backward})
            CheckClip(Walk,"Walk",variant);
        CheckClip(Jump,"Jump",MotionPreset.Strong);
        CheckClip(Hit,"Hit",MotionPreset.Strong);
        CheckClip(Fire,"Fire",yaw:28);
        CheckClip(Fire,"Fire",yaw:-28);
        if(model==BodyProfile.Human){
            CheckClip(Aim,nameof(Aim));
            Debug.Log($"MOTION_CHECK human wrist peak {maxWrist:F2} degrees");
        }
        root.position=origin;view.ResetPose();
        Debug.Log($"MOTION_CHECK common playback, studio variants, paths and joints {model.key} errors={errors}");
        return errors;

        void CheckClip(MotionId action,string number,MotionPreset preset=MotionPreset.Normal,float yaw=0)
        {
            if(!model.TryMotion(number,out int index))throw new Exception(model.key+" missing "+number);
            var clip=model.Clip(index);
            string label=model.key+" "+number+" "+clip.key;
            if(clip.action!=action||!model.TryMotion(clip.key,out int direct)||direct!=index)
                throw new Exception("Bad motion lookup "+label);
            root.SetPositionAndRotation(origin,Quaternion.identity);
            view.ResetPose();
            copy.Animate(new AbilityCommand{count=index,speed=1,preset=preset});
            copy.Tick(dt);
            if(action==Hit&&preset==MotionPreset.Strong){
                var ankle=new SamplePose(view).other;
                for(int n=1;n<10;n++)copy.Tick(dt);
                if(new SamplePose(view).other.z>=ankle.z-.12f)throw new Exception("No recovery step "+label);
            }
            if(root.position!=origin)throw new Exception("Moved owner "+label);
            root.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            view.ResetPose();
            for(int i=0;i<=clip.frames;i++){
                view.Evaluate(clip,i*dt,dt,view.NominalVelocity(clip),yaw,Vector3.right,true,preset);
                if(model==BodyProfile.Human){
                    CheckWrist(view.At(LeftHand),label,i);
                    CheckWrist(view.At(RightHand),label,i);
                }
                var s=frames[i]=new SamplePose(view);
                float radius=s.hip.sqrMagnitude+s.head.sqrMagnitude+s.left.sqrMagnitude+s.right.sqrMagnitude
                    +s.foot.sqrMagnitude+s.other.sqrMagnitude;
                if(!float.IsFinite(radius)||radius>28||!float.IsFinite(s.Tilt+s.Aim))
                    throw new Exception("Invalid joint "+label+" frame "+i);
            }
            SamplePose At(float p)=>frames[RoundToInt(p*clip.frames)];
            var a=At(0);var mid=At(.5f);var end=At(1);
            float Drop(float p)=>standing-At(p).hip.y;
            float Angle(float x,float y)=>Quaternion.Angle(At(x).spine,At(y).spine);
            float Reach(float p)=>Vector3.Distance(At(p).left,At(p).right);
            bool failed=false;
            void Require(bool ok){
                if(ok||failed)return;
                failed=true;errors++;
                Debug.LogError($"{label} hip {a.hip:F3}/{mid.hip:F3}/{end.hip:F3} tilt {a.Tilt:F3}/{mid.Tilt:F3}/{end.Tilt:F3} hand {mid.right:F3}");
            }
            switch(clip.action){
                case Idle:standing=a.hip.y;break;
                case Walk when preset==MotionPreset.Slow:
                    Require(end.position.z>1&&At(.25f).position.z<mid.position.z&&
                        Vector3.Distance(At(.28f).foot,At(.44f).foot)>.04f);break;
                case Walk when preset is MotionPreset.Backward or MotionPreset.Side:
                    Require((preset==MotionPreset.Side?end.position.x:-end.position.z)>1&&Abs(mid.Aim)<.2f);break;
                case Walk:{
                    float span=0,lean=0;
                    for(int j=12;j<=clip.frames;j++){
                        span=Max(span,Abs(frames[j].foot.z-frames[j].other.z));
                        lean+=frames[j].Tilt;
                    }
                    lean/=clip.frames-11;
                    if(preset==MotionPreset.Normal){walkSpan=span;walkLean=lean;}
                    else Require(span>walkSpan+.04f&&lean>walkLean+.04f);
                    break;
                }
                case Alert:case Block:case Stun:case Dejected:
                    Require(Drop(.5f)>.034f&&Abs(Drop(1))<.03f&&Angle(.5f,1)>5);break;
                case Crouch:Require(Drop(.5f)>.13f&&Abs(Drop(1))<.03f);break;
                case Takeoff:Require(Drop(.1f)>.05f&&mid.position.y>.55f&&end.position.y==0);break;
                case Jump:{
                    float peak=0;
                    for(int i=0;i<=clip.frames;i++)peak=Max(peak,standing-frames[i].hip.y);
                    if(preset==MotionPreset.Normal)landing=peak;
                    else Require(peak>landing+.045f&&Abs(Drop(1))<.03f);
                    break;
                }
                case Dash:Require(end.position.x>1.6f&&Abs(end.position.z)<.01f);break;
                case Roll:{
                    float angle=0;
                    for(int i=1;i<=clip.frames;i++){
                        var step=frames[i].pelvis*Quaternion.Inverse(frames[i-1].pelvis);
                        angle+=Mathf.DeltaAngle(0,step.eulerAngles.x);
                        if(i>=6&&i<=12)Require(Abs(frames[i].hip.y-frames[i-1].hip.y)<.32f);
                        Require(frames[i].position.z>=frames[i-1].position.z&&frames[i].head.y>.04f);
                    }
                    var brace=At(1f/3);
                    Require(brace.right.y<brace.head.y&&At(.46f).shoulder.y<At(.46f).head.y);
                    Require(Abs(mid.other.z-mid.foot.z)>.13f);
                    Require(clip.frames==(model==BodyProfile.Human?32:24)&&Abs(angle-360)<5&&Drop(.17f)>.08f&&mid.head.y<mid.hip.y&&
                        end.position.z>1.5f&&Abs(Drop(1))<.03f&&Angle(0,1)<5);
                    Debug.Log($"MOTION_CHECK roll {model.key} pitch={angle:F1} travel={end.position.z:F2}m drop={Drop(.17f):F3} head={mid.head.y:F3} recovery={Angle(0,1):F1}");
                    break;
                }
                case Slide:Require(Drop(.45f)>.16f&&Abs(Drop(1))<.03f&&At(.75f).position.z>end.position.z-.06f);break;
                case Rush:Require(mid.position.z>1&&At(.8f).position==end.position);break;
                case Punch:case Fire:case Pierce:{
                    var contact=At(.6f);
                    Require(contact.right.z>At(.27f).right.z+.26f);
                    if(action==Fire){
                        var point=contact.right-contact.shoulder;
                        Require(contact.Tilt<.04f&&contact.left.x<contact.hip.x&&
                            Abs(Atan2(point.x,point.z)*Rad2Deg-yaw)<5);
                    }
                    if(action==Punch)Require(contact.Tilt>.17f&&contact.left.y>contact.hip.y);
                    if(action==Pierce)Require(contact.other.z>a.other.z+.15f&&contact.Tilt>.28f);
                    break;
                }
                case Sweep:Require(At(.25f).right.x>At(.63f).right.x+.27f);break;
                case Slam:case GroundCast:Require(At(.24f).right.y>At(.61f).right.y+.45f);break;
                case Toss:Require(At(.65f).right.z>At(.32f).right.z+.32f);break;
                case Gather:Require(Drop(.73f)>Drop(.23f)+.065f&&Abs(Drop(.85f)-Drop(.73f))<.02f);break;
                case Burst:Require(Reach(.65f)>Reach(.25f)+.22f);break;
                case Channel:Require(mid.right.z>Max(a.right.z,end.right.z)+.12f);break;
                case Launch:Require(mid.position.y>.45f&&end.position.x>1&&end.position.y==0);break;
                case Death:Require(Drop(1)>.23f&&Abs((end.spine*Vector3.up).y)<.32f);break;
                case StandUp:Require(Drop(0)>.21f&&Abs(Drop(1))<.03f);break;
                case Fly:Require(mid.position.y>a.position.y+.3f&&mid.position.y>end.position.y+.3f);break;
                case Swim:{
                    var left=At(.125f);var right=At(.375f);
                    Require(mid.Tilt>.76f&&Vector3.Distance(At(.22f).right,mid.right)>.18f);
                    Require((left.spine*Vector3.right).y<-.45f&&(right.spine*Vector3.right).y>.45f&&
                        (left.pelvis*Vector3.right).y<-.17f&&(right.pelvis*Vector3.right).y>.17f);
                    Require(left.foot.y>left.other.y+.10f&&right.other.y>right.foot.y+.10f&&
                        Angle(0,.5f)<1&&Vector3.Distance(a.right,mid.right)<.01f);
                    for(int i=0;i<=clip.frames;i++)Require(Min(frames[i].right.y,frames[i].left.y)>0);
                    break;
                }
                case Bind:
                    Require(Angle(.35f,.53f)<5&&Abs(At(.35f).hip.x-At(.53f).hip.x)>.018f);
                    for(int i=clip.frames/4;i<=clip.frames*3/4;i++)
                        Require(Vector3.Distance(frames[i].right,mid.right)<.006f&&Vector3.Distance(frames[i].left,mid.left)<.006f);
                    break;
                case Climb:{
                    float top=MotionPath.LedgeHeight(model==BodyProfile.Human)*model.Scale;
                    Require(end.position.y>.55f&&end.position.z>.1f&&Abs(end.position.y-top)<.001f);
                    Require(At(.31f).hip.x-At(.12f).hip.x>.10f);
                    // A stationary grip in stage space while the pelvis rises.
                    var grip=At(.375f);
                    Require(At(.58f).position.y-grip.position.y>.25f);
                    for(int i=RoundToInt(.375f*clip.frames);i<=RoundToInt(.58f*clip.frames);i++){
                        var delta=(frames[i].position-grip.position)/model.Scale;
                        Require((frames[i].left+delta-grip.left).magnitude<.006f&&
                            (frames[i].right+delta-grip.right).magnitude<.006f);
                    }
                    break;
                }
                case Stomp:Require(At(.3f).other.y>At(.56f).other.y+.15f);break;
                case Lift:
                    Require(Reach(.26f)>Reach(.38f)+.07f&&end.right.y>At(.38f).right.y+.23f&&
                        end.left.y>At(.38f).left.y+.23f&&At(.38f).right.z>end.right.z+.07f);
                    break;
                case Push:case Pull:Require((At(.75f).right.z-At(.24f).right.z)*(clip.action==Push?1:-1)>.15f);break;
                case Cheer:Require(At(.65f).right.y>At(.65f).head.y+.09f);break;
                case Fear:Require(end.position.z<-.2f&&At(.25f).hip.y<standing-.06f);break;
                case Hit when preset==MotionPreset.Strong:
                    Require(Angle(0,.27f)>26&&Angle(0,1)<4&&At(.5f).other.x>a.other.x+.13f&&
                        At(.4f).other.y>a.other.y+.025f&&Vector3.Distance(a.other,end.other)<.04f);
                    break;
                case Intimidate:
                    Require(Quaternion.Angle(mid.gaze,a.gaze)>4&&Angle(0,1)<4);break;
            }
        }
    }
}
#endif
