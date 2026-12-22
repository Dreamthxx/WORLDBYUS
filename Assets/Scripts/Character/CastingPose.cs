using Boxsand.Magic;
using UnityEngine;
using static Boxsand.LocomotionAnimator;

namespace Boxsand
{
    [DefaultExecutionOrder(10)]
    public sealed class CastingPose : MonoBehaviour
    {
        [SerializeField] LocomotionAnimator gait;
        [SerializeField] PlayerMotor motor;
        [SerializeField] SpellCaster caster;
        [SerializeField] Transform hood;
        [SerializeField] Transform leftArm, leftElbow, rightArm, rightElbow, wrist;
        float ready, cast, recoil;
        Vector3 spine;

        void LateUpdate()
        {
            if (Time.deltaTime <= 0 || motor.Suspended) return;
            float age = caster.ShotAge;
            cast = Mathf.Lerp(cast,1-Mathf.SmoothStep(0,1,(age-.13f)/.22f),Ease(age<.1f ? 55 : 15));
            ready = Mathf.Lerp(ready,motor.Aiming ? 1 : 0,Ease(16));
            recoil = Mathf.Lerp(recoil,Mathf.Exp(-age*20),Ease(39));
            float air = gait.Air, dash = gait.Burst;
            float gaitWeight = gait.Motion*(1-air)*(1-dash);
            float stride = gait.Swing*(1-air)*(1-dash);
            float breath = Mathf.Sin(Time.time*2.35f);
            float pitch = -Mathf.Asin(Mathf.Clamp(caster.AimDirection.y,-.92f,.92f))*Mathf.Rad2Deg;
            float aim = Mathf.Max(ready,cast);
            float lean = (9+7*gait.Sprint)*gaitWeight;
            Vector3 d = gait.Direction*lean + gait.Inertia*13 + gait.Dash*32*dash;
            Vector3 target = new Vector3(d.z+22*motor.Crouch+17*motor.Landing-10*recoil+breath*1.1f + aim*pitch*.22f,
                -stride*10*(1-aim)-aim*19-8*recoil-4+gait.Turn*10,
                -d.x-gait.Turn*8-3*cast);
            spine = Vector3.Lerp(spine,target,Ease(25));
            transform.localRotation = Quaternion.Inverse(transform.parent.localRotation)*Quaternion.Euler(spine);
            hood.localRotation = Quaternion.Euler(-spine.x*.72f + aim*pitch*.66f, -spine.y*.85f + gait.Turn*12, -spine.z*.58f);
            float bend = 16+motor.Crouch*46+gaitWeight*(49+gait.Sprint*18);
            float swing = stride*(35+13*gait.Sprint)*gait.Direction.z;
            float back = gaitWeight*22 + 8 + 1.6f*breath;
            // Opposite arm leads the stepping foot. The off hand opens for balance in a cast.
            float brace = Mathf.Max(air,dash);
            float spread = 14+motor.Crouch*8+gaitWeight*4+air*(41+gait.Descent*17);
            leftArm.localRotation = Quaternion.Euler(Mathf.Lerp(back+swing,-22,air)+51*dash+aim*23,12,-spread-aim*17);
            leftElbow.localRotation = Quaternion.Euler(-bend-aim*23+brace*6,0,0);
            var swingPose = Quaternion.Euler(Mathf.Lerp(back-swing,37,brace)+27*dash,-14,spread);
            var throwPose = Quaternion.Euler(-43-37*cast+pitch-spine.x-16*recoil,-spine.y,14-9*cast);
            rightArm.localRotation = Quaternion.Slerp(swingPose,throwPose,aim);
            rightElbow.localRotation = Quaternion.Euler(-Mathf.Lerp(bend,61-51*cast+19*recoil,aim),0,0);
            wrist.localRotation = Quaternion.Euler(-15*cast-23*recoil,0,cast*33);
        }
    }
}
