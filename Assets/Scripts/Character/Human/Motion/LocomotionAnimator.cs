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
        internal HumanView.LiveJoints Joints {get;private set;}
        PoseTransition transition;
        void OnEnable(){lastYaw=transform.eulerAngles.y;ground=default;transition?.Reset();}
        internal void FinishPose(float dt)=>transition.Finish(dt);

        internal void ResetPose()
        {
            OnEnable();
            phase=Motion=Sprint=Burst=Turn=Swing=Buckle=Topple=Settle=0;
            Direction=Inertia=previousSpeed=Vector3.zero;
            left.ResetLeg();right.ResetLeg();
        }

        internal Vector3 CastPoint=>motor.Profile.cast.Resolve(Joints,spell.clip?.action??MotionId.Idle);
        internal MotionFrame spell;
        internal bool Swimming=>motor&&(motor.Swimming||spell.clip?.action==MotionId.Swim);
        internal float RollTuck=>spell.clip?.action==MotionId.Roll?MotionPath.RollTuck(spell.phase):
            motor&&motor.Rolling?MotionPath.RollTuck(motor.ActionPhase):0;
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0 || motor.Suspended) return;
            if(Joints==null){
                Joints=new HumanView.LiveJoints(transform);
                transition=new PoseTransition(Joints.bones);
            }
            if(motor.CastFrame(out spell)){
                transition.Begin(spell.clip.action);
                SampleSpell(spell,motor.SpellYaw+spell.TurnYaw,motor.HitLean);
                return;
            }
            if(motor.ActionPose(out var action,out _))transition.Begin(action);
            else transition.Begin(motor.CollapseAge>0?MotionId.Death:motor.DashActive?MotionId.Dash:MotionId.Idle);
            float stance=motor.StanceWeight;
            bool still=motor.GroundAction||motor.Swimming||motor.Climbing;
            Sample(dt,still?Vector3.up*motor.Travel.y:motor.Travel,
                still?default:transform.TransformDirection(motor.LocalVelocity),motor.Grounded,
                motor.Crouch*stance,motor.Drop*stance,motor.DashActive,motor.BurstDirection,motor.HitLean,motor.CollapseAge,motor.SpellYaw);
        }

        internal void SampleSpell(in MotionFrame f,float yaw=0,Vector3 hit=default)
        {
            var action=f.clip.action;
            float t=f.time;
            bool dash=action==MotionId.Dash&&t>=.16f&&t<.305f;
            float crouch=action==MotionId.Crouch?Mathf.SmoothStep(0,1,Mathf.Min(t,2-t)*3):0;
            if(motor)crouch=Mathf.Max(crouch,motor.Crouch);
            var velocity=action is MotionId.Roll or MotionId.Climb or MotionId.Swim?default:
                Vector3.ProjectOnPlane(f.velocity,Vector3.up);
            bool ownsAir=action is MotionId.Jump or MotionId.Takeoff or MotionId.Fall or MotionId.Land
                or MotionId.Launch or MotionId.Swim or MotionId.Fly;
            bool liveGround=motor&&!ownsAir;
            if(action==MotionId.Hit)hit+=f.hit*HitReaction.Weight(f.age,.32f);
            Sample(f.dt,velocity+Vector3.up*(liveGround?motor.Travel.y:f.up),velocity,liveGround?motor.Grounded:f.grounded,
                crouch,crouch*.45f,dash,dash&&velocity.sqrMagnitude>.01f?velocity.normalized:transform.forward,hit,f.collapse,yaw);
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
