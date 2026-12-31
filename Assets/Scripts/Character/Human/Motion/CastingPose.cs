using Boxsand.Magic;
using UnityEngine;

namespace Boxsand
{
    [DefaultExecutionOrder(10)]
    public sealed class CastingPose : MonoBehaviour
    {
        [SerializeField] LocomotionAnimator gait;
        [SerializeField] HumanMotor motor;
        [SerializeField] SpellCaster caster;
        [SerializeField] Transform hood;
        [SerializeField] Transform leftArm, leftElbow, rightArm, rightElbow, wrist;
        float ready, cast, recoil;
        Vector3 spine;
        GazePose gaze;
        StunOrbit stun;

        void LateUpdate()
        {
            if (Time.deltaTime <= 0 || motor.Suspended) return;
            var joints=gait.Joints;
            if(joints==null)return;
            joints.At(RigSocket.LeftHand).localRotation=Quaternion.identity;
            var spell=gait.spell;
            if(spell.clip!=null){
                var id=spell.clip.action;
                var hit=id==MotionId.Hit?spell.hit*HitReaction.Weight(spell.age,.32f):motor.HitLean;
                Sample(Time.deltaTime,Time.time,10,id==MotionId.Aim,
                    id==MotionId.Look?Quaternion.Euler(spell.pitch,spell.yaw,0)*Vector3.forward:
                    motor.transform.InverseTransformDirection(caster.AimDirection),id==MotionId.Death,motor.SpellYaw+spell.TurnYaw,hit);
                BipedPose.Apply(joints,gait.transform,BodyProfile.Human,id,spell);
                gait.FinishPose(Time.deltaTime);
                if(id==MotionId.Stun)stun.Sample(gait.transform,hood,BodyProfile.Human,spell.time,spell.phase);
                else stun.Hide();
                return;
            }
            Sample(Time.deltaTime,Time.time,caster.ShotAge,motor.Aiming,
                motor.transform.InverseTransformDirection(caster.AimDirection),
                motor.Vitals.Defeated||motor.Piloting||motor.Linked,motor.SpellYaw,motor.HitLean);
            if(motor.ActionPose(out var action,out var phase))
                BipedPose.Apply(joints,gait.transform,BodyProfile.Human,action,motor.LiveFrame(phase,gait.Turn));
            gait.FinishPose(Time.deltaTime);
            if(action==MotionId.Stun)stun.Sample(gait.transform,hood,BodyProfile.Human,Time.time,phase);
            else stun.Hide();
        }

        internal void ResetPose(){ready=cast=recoil=0;spine=default;gaze=default;}

        internal void Sample(float dt,float time,float age,bool aiming,Vector3 sight,bool ignoreLook,float spellYaw,Vector3 flinch)
        {
            float Ease(float speed)=>1-Mathf.Exp(-dt*speed);
            cast = Mathf.Lerp(cast,1-Mathf.SmoothStep(0,1,(age-.13f)/.22f),Ease(age<.1f ? 55 : 15));
            ready = Mathf.Lerp(ready,aiming ? 1 : 0,Ease(16));
            recoil = Mathf.Lerp(recoil,Mathf.Exp(-age*20),Ease(39));
            float air = gait.Air, dash = gait.Burst;
            float gaitWeight = gait.Motion*(1-air)*(1-dash);
            float stride = gait.Swing*(1-air)*(1-dash);
            float breath = Mathf.Sin(time*2.35f);
            float pitch = -Mathf.Asin(Mathf.Clamp(sight.y,-.92f,.92f))*Mathf.Rad2Deg;
            float yaw=Mathf.Atan2(sight.x,sight.z)*Mathf.Rad2Deg;
            // Looking back at the character with the orbit camera should relax the neck.
            float follow=1-Mathf.InverseLerp(98,145,Mathf.Abs(yaw));
            if(ignoreLook)follow=0;
            gaze.Track(yaw*follow,pitch*follow,dt);
            float aim = Mathf.Max(ready,cast);
            float lean = (5+6*gait.Sprint)*gaitWeight;
            Vector3 d = gait.Direction*lean + gait.Inertia*13 + gait.Dash*32*dash;
            Vector3 target = new Vector3(d.z+22*gait.Crouch+17*gait.Landing-10*recoil+breath*1.1f + aim*pitch*.22f,
                -stride*10*(1-aim)-aim*19-8*recoil-4+gait.Turn*10,
                -d.x-gait.Turn*8-3*cast);
            spine = Vector3.Lerp(spine,target,Ease(25));
            float braceHit=flinch.magnitude;
            var bendBack=new Vector3(24*flinch.z,12*flinch.x-9*flinch.z,-26*flinch.x);
            var torso=spine;
            float free=(1-aim)*(1-dash)*(1-gait.Buckle);
            torso.y=Mathf.Lerp(spine.y,GazePose.Chest(spine.y,gaze.Yaw,42,36),free);
            torso.x+=free*gaze.Pitch*.18f;
            float neck=Mathf.Lerp(gaze.Yaw-torso.y,-spine.y*.85f+gait.Turn*12,1-free);
            transform.localRotation = Quaternion.Inverse(transform.parent.localRotation)*Quaternion.Euler(0,spellYaw,0)*Quaternion.Euler(torso+bendBack);
            hood.localRotation = Quaternion.Euler(-spine.x*.72f + aim*pitch*.66f+free*gaze.Pitch*.82f+7*flinch.z,
                Mathf.Clamp(neck-8*flinch.x,-42,42),-spine.z*.58f-7*flinch.x);
            float bend = 16+gait.Crouch*46+gaitWeight*(49+gait.Sprint*18)+braceHit*32;
            float swing = stride*(26+12*gait.Sprint)*gait.Direction.z;
            float back = gaitWeight*22 + 8 + 1.6f*breath;
            // Opposite arm leads the stepping foot. The off hand opens for balance in a cast.
            float brace = Mathf.Max(air,dash);
            float spread = 14+gait.Crouch*8+gaitWeight*4+air*(41+gait.Descent*17)+braceHit*29;
            leftArm.localRotation = Quaternion.Euler(Mathf.Lerp(back+swing,-22,air)+51*dash+aim*23,12,-spread-aim*17);
            leftElbow.localRotation = Quaternion.Euler(-bend-aim*23+brace*6,0,0);
            var swingPose = Quaternion.Euler(Mathf.Lerp(back-swing,37,brace)+27*dash,-14,spread);
            var throwPose = Quaternion.Euler(-43-37*cast+pitch-spine.x-16*recoil,-spine.y,14-9*cast);
            rightArm.localRotation = Quaternion.Slerp(swingPose,throwPose,aim);
            // Turn the palm with the forearm. The wrist only absorbs the release.
            rightElbow.localRotation = Quaternion.Euler(-Mathf.Lerp(bend,61-51*cast+19*recoil,aim),0,0)
                *Quaternion.AngleAxis(27*cast,Vector3.down);
            wrist.localRotation = Quaternion.Euler(-7*cast-9*recoil,0,cast*6);
            if(gait.Buckle>0){
                float fold=gait.Buckle,fall=gait.Topple,rest=gait.Settle;
                var pose=Quaternion.AngleAxis(14+74*fall+3*rest,Vector3.forward)*
                    Quaternion.Euler(26-14*fall,12+15*fall,0);
                transform.localRotation=Quaternion.Slerp(transform.localRotation,
                    Quaternion.Inverse(transform.parent.localRotation)*pose,fold);
                hood.localRotation=Quaternion.Slerp(hood.localRotation,Quaternion.Euler(19-9*rest,-12,8-10*fall+6*rest),fold);
                leftArm.localRotation=Quaternion.Slerp(leftArm.localRotation,Quaternion.Euler(-40-54*fall,0,-22+37*fall),fold);
                leftElbow.localRotation=Quaternion.Slerp(leftElbow.localRotation,Quaternion.Euler(-48-12*fall,0,0),fold);
                rightArm.localRotation=Quaternion.Slerp(rightArm.localRotation,Quaternion.Euler(-18+9*rest,0,23-47*fall),fold);
                rightElbow.localRotation=Quaternion.Slerp(rightElbow.localRotation,Quaternion.Euler(-53-24*fall,0,0),fold);
                wrist.localRotation=Quaternion.Slerp(wrist.localRotation,Quaternion.Euler(-9,0,13),fold);
                var direction=gait.spell.clip!=null?gait.spell.fallDirection:motor?motor.FallDirection:default;
                FallPose.Align(transform.parent,direction,Vector3.left,fold);
            }
        }
    }
}
