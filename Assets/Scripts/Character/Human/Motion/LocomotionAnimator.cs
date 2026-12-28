using UnityEngine;

namespace Boxsand
{
    // Distance drives the step cycle. The upper body and cloth sample it after the motor moves.
    public sealed class LocomotionAnimator : MonoBehaviour
    {
        [SerializeField] HumanMotor motor;
        [SerializeField] Transform pelvis;
        [SerializeField] StrideLeg left, right;
        [SerializeField, Range(2, 3.5f)] float jogStride = 2.6f;
        [SerializeField, Range(3, 4.5f)] float runStride = 3.65f;
        public float Motion { get; private set; }
        public float Sprint { get; private set; }
        public float Crouch {get;private set;}
        GroundPose ground;
        public float Air => ground.Air;
        public float Descent => ground.Descent;
        internal float Landing => ground.Landing;
        internal float Pivot => ground.Pivot;
        internal float Lift(int side)=>ground.Lift(side);
        public float Burst { get; private set; }
        public float Turn { get; private set; }
        public float Swing { get; private set; }
        public Vector3 Direction { get; private set; }
        public Vector3 Inertia { get; private set; }
        public Vector3 Dash {get;private set;}
        internal float Buckle {get;private set;}
        internal float Topple {get;private set;}
        internal float Settle {get;private set;}
        float phase, lastYaw;
        Vector3 previousSpeed;
        void OnEnable(){lastYaw=transform.eulerAngles.y;ground=default;}

        internal void ResetPose()
        {
            OnEnable();
            phase=Motion=Sprint=Burst=Turn=Swing=Buckle=Topple=Settle=0;
            Direction=Inertia=previousSpeed=Vector3.zero;
            left.ResetLeg();right.ResetLeg();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0 || motor.Suspended) return;
            Sample(dt,motor.Travel,transform.TransformDirection(motor.LocalVelocity),motor.Grounded,
                motor.Crouch,motor.Drop,motor.DashActive,motor.BurstDirection,motor.HitLean,motor.CollapseAge,motor.SpellYaw);
        }

        internal void Sample(float dt,Vector3 travel,Vector3 velocity,bool grounded,float crouch,float drop,
            bool dashing,Vector3 burstDirection,Vector3 hit,float collapse,float spellYaw)
        {
            float Ease(float speed)=>1-Mathf.Exp(-dt*speed);
            Crouch=crouch;
            Dash=transform.InverseTransformDirection(burstDirection);
            Vector3 actual = Vector3.ProjectOnPlane(travel,Vector3.up);
            float speed = Mathf.Min(actual.magnitude,8.3f);
            float yaw = transform.eulerAngles.y;
            float yawRate=Mathf.DeltaAngle(lastYaw,yaw)/dt;
            Turn = Mathf.Lerp(Turn,Mathf.Clamp(yawRate/480,-1,1),Ease(12));
            lastYaw = yaw;
            var local = transform.InverseTransformDirection(actual.normalized);
            if (speed > .15f) Direction = Vector3.Lerp(Direction,local,Ease(26));
            var acceleration = (velocity - previousSpeed) / dt;
            previousSpeed = velocity;
            Inertia = Vector3.Lerp(Inertia,Vector3.ClampMagnitude(transform.InverseTransformDirection(acceleration)/45,1),Ease(15));

            Motion = Mathf.Lerp(Motion,Mathf.Clamp01(speed / 3.6f),Ease(speed > 1 ? 24 : 16));
            Sprint = Mathf.Lerp(Sprint,Mathf.InverseLerp(5,8.3f,speed),Ease(13));
            ground.Tick(grounded,travel.y,yawRate,speed,dt);
            Burst = Mathf.Lerp(Burst,dashing ? 1 : 0,Ease(dashing ? 32 : 14));
            float stride = Mathf.Lerp(jogStride,runStride,Sprint)*Mathf.Lerp(.52f,1,Mathf.Clamp01(speed/5));
            float step = speed*dt/stride*(1-Air*.87f)*(1-Burst);
            phase = Mathf.Repeat(phase+step,1);
            float cycle = (phase-.13f)*Mathf.PI*2;
            Swing = -Mathf.Sin(cycle)*Motion;
            float gait = Motion*(1-Air)*(1-Burst);
            float bounce = -Mathf.Cos(2*cycle)*(.037f+.014f*Sprint);
            float weight=Lift(-1)-Lift(1);
            float height = .943f - drop*.86f + gait*(bounce-.033f) - (.152f*Landing + .155f*Burst)*(1-.7f*Crouch)
                - .022f*Mathf.Abs(weight);
            float roll = Mathf.Cos(cycle)*gait;
            pelvis.localPosition = new Vector3(-.027f*roll+.034f*weight,height-.105f*hit.magnitude,-.036f * Landing - .155f*Crouch);
            pelvis.localRotation = Quaternion.Euler(12*Air*Motion*Direction.z,8*Swing*Direction.z+Direction.x*15*gait,4*roll-9*Air*Motion*Direction.x);
            // The hit recoil leads. Knees yield, the left hip takes the weight,
            // and the shoulder and hood arrive a beat later.
            float age=collapse;
            Buckle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,.52f,age));
            Topple=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.88f,age));
            Settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,1.14f,age));
            if(Buckle>0){
                var hip=Vector3.Lerp(new Vector3(-.055f,.51f,-.15f),new Vector3(-.22f,.235f,-.10f),Topple);
                pelvis.localPosition=Vector3.Lerp(pelvis.localPosition,hip,Buckle);
                pelvis.localRotation=Quaternion.Slerp(pelvis.localRotation,Quaternion.Euler(5,10,12+66*Topple),Buckle);
            }
            if(spellYaw!=0)pelvis.localRotation=Quaternion.Euler(0,spellYaw*(1-Buckle),0)*pelvis.localRotation;
            left.Place(this,phase,stride,step);
            right.Place(this,Mathf.Repeat(phase+.5f,1),stride,step);
        }
    }
}
