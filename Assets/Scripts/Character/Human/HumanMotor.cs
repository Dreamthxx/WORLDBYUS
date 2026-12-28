using UnityEngine;

namespace Boxsand
{
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(CharacterController))]
    public sealed class HumanMotor : EntityMotor
    {
        [Header("Locomotion")]
        [SerializeField, Min(0)] float walkSpeed = 5;
        [SerializeField, Min(0)] float runSpeed = 8.3f;
        [SerializeField, Min(1)] float acceleration = 74;
        [SerializeField, Min(1)] float braking = 98;
        [SerializeField, Min(1)] float turnSpeed = 1260;
        [SerializeField, Min(0)] float jumpHeight = 1.48f;
        [SerializeField, Min(1)] float gravity = 30;
        [SerializeField, Range(0, 1)] float airControl = .75f;
        [SerializeField, Min(0)] float jumpBuffer = .13f;
        [SerializeField, Min(0)] float coyoteTime = .1f;

        [Header("Resources")]
        [SerializeField] EntityStats baseStats=EntityStats.Default;
        [SerializeField,Min(0)] float fireDamagePerSecond=20;
        [Header("Levitation")]
        [SerializeField] float liftSpeed=5.6f, liftAcceleration=34;
        public bool LimitPracticeFlight { get; set; }=true;
        internal bool Dueling;
        internal bool Linked,MoveCaptured;
        internal Vector3? ViewAnchor;
        internal Vector2 Axes=>InputDriver?InputDriver.Axes:default;
        internal bool JumpHeld=>InputDriver&&InputDriver.JumpHeld;
        internal bool SprintHeld=>InputDriver&&InputDriver.SprintHeld;
        internal void LinkBody(bool on,Vector3 position){
            Linked=on;
            controller.enabled=false;
            transform.position=position;
            controller.enabled=!on;
            velocity=shove=Vector3.zero;
            vertical=Speed=dashLeft=hold=glide=0;
            Flying=Sprinting=false;
            lastJumpPressed=float.NegativeInfinity;
        }
        internal void SetMotion(Vector3 v){
            velocity=Vector3.ProjectOnPlane(v,Vector3.up);vertical=v.y;
        }
        internal bool EmptyAt(Vector3 foot){
            var half=Vector3.up*(standingHeight*.5f-controller.radius);
            return !Physics.CheckCapsule(foot+standingCenter-half,foot+standingCenter+half,controller.radius,
                1|(1<<6),QueryTriggerInteraction.Ignore);
        }
        internal float SpellYaw;
        public bool LimitedFlight=>Exploring||Dueling||LimitPracticeFlight;
        bool releaseThrust;
        public bool Flying { get; private set; }
        float hold, glide;

        [Header("Crouching")]
        [SerializeField] float crouchDepth = .45f;
        [SerializeField] float crouchSpeed = 2.35f;
        public float Crouch { get; private set; }
        public float Drop => Crouch * crouchDepth;
        float standingHeight;
        Vector3 standingCenter;

        [Header("Quick step")]
        [SerializeField, Min(.05f)] float dashTime = .145f;
        [SerializeField, Min(0)] float dashDistance = 3.35f;
        [SerializeField, Min(.2f)] float dashCooldown = .8f;
        public bool DashActive => dashLeft > 0;
        public float DashReady => Mathf.Clamp01(1 - (nextDash - Time.time) / dashCooldown);
        public float Speed { get; private set; }
        public override bool Grounded => controller.isGrounded;
        public bool Sprinting { get; private set; }
        public bool OnIce { get; set; }
        public bool Shocked { get; set; }
        public bool Suspended { get; set; }
        internal bool Exploring,WaitingForGround;
        internal void Shift(Vector3 delta)
        {
            controller.enabled=false;transform.position+=delta;controller.enabled=!Linked;
            if(ViewAnchor.HasValue)ViewAnchor+=delta;
        }
        public float Landing { get; private set; }
        public Vector3 LocalVelocity => transform.InverseTransformDirection(velocity);
        public override Vector3 Travel => controller.velocity;
        public bool Aiming => Time.time < faceUntil;
        public Vector3 BurstDirection => dashDirection;
        public event System.Action Dashed;

        CharacterController controller;
        Vector3 velocity, dashDirection, facing, shove;
        internal event System.Action<Vector3,Vector3,float,Vector3> Struck;
        float hitAt=-1;
        Vector3 hitDirection;
#if UNITY_EDITOR
        float reviewHit=-1,reviewDeath=-1;
        Vector3 reviewDirection;
        internal void PreviewHit(Vector3 direction)
        {
            reviewDeath=-1;
            reviewHit=Time.time;
            reviewDirection=direction;
        }
        internal void PreviewDeath()
        {
            reviewHit=-1;
            reviewDeath=reviewDeath>=0?-1:Time.time;
        }
        internal void ClearPreview()=>reviewDeath=reviewHit=-1;
#endif
        internal Vector3 HitLean {
            get {
#if UNITY_EDITOR
                if(reviewHit>=0&&!Vitals.Defeated)return reviewDirection*HitReaction.Weight(Time.time-reviewHit,.32f);
#endif
                float pulse=HitReaction.Weight(Time.time-hitAt,.32f);
                return pulse>0?transform.InverseTransformDirection(hitDirection)*pulse:Vector3.zero;
            }
        }
        internal float FallAge {get;private set;}
        // Only the pose sees a rehearsal. Input, camera and game over use the real fall.
        internal float CollapseAge {
            get {
#if UNITY_EDITOR
                if(reviewDeath>=0&&!Vitals.Defeated)return Time.time-reviewDeath;
#endif
                return FallAge;
            }
        }
        internal void TouchFire()
        {
            if(!Suspended&&!WaitingForGround) Vitals.Damage(fireDamagePerSecond*Factor("fire")*Time.deltaTime,DamageCause.Fire);
        }
        ToonEntity appearance;
#if UNITY_EDITOR
        bool reviewingModel;
        internal void ReviewModel(bool active)
        {
            reviewingModel=active;
            ApplyVisibility();
        }
#endif
        internal override void SetFactor(Magic.LuaCast source,string name,float value,float seconds)
        {
            base.SetFactor(source,name,value,seconds);
            if(name=="visibility"||name=="render")ApplyVisibility();
        }
        void ApplyVisibility()
        {
            if(!appearance)appearance=GetComponentInChildren<ToonEntity>();
            if(!appearance)return;
            appearance.Conceal(1-Factor("visibility"));
            bool hide=Factor("render")<=0;
#if UNITY_EDITOR
            hide|=reviewingModel;
#endif
            foreach(var part in appearance.pieces)if(part.source)part.source.forceRenderingOff=hide;
        }
        Magic.LuaCast wardOwner,recoveryOwner;
        float wardLeft,wardPower,recoveryLeft;
        internal void Ward(Magic.LuaCast owner,float amount,float seconds)
        { wardOwner=owner;wardPower=amount;wardLeft=seconds; }
        internal override void Push(Vector3 v)=>shove=Vector3.ClampMagnitude(shove+v,20);
        internal void Recover(Magic.LuaCast owner,float amount,float seconds)
        {
            recoveryOwner=owner;recoveryLeft=seconds;
            Vitals.SetModifier("spell.recovery",new EntityStats{staminaPerSecond=amount});
        }
        internal void EndMagic(Magic.LuaCast owner)
        {
            if(conditions.Prune(owner))ApplyVisibility();
            if(owner==wardOwner){wardOwner=null;wardPower=0;}
            if(owner==recoveryOwner){recoveryOwner=null;Vitals.RemoveModifier("spell.recovery");}
        }
        internal void ReceiveHit(float damage,Vector3 impulse,Vector3 point,Vector3 stroke,DamageCause cause)
        {
            if(damage<=0||DashActive||Vitals.Defeated)return;
            damage*=Factor("damage");impulse*=Factor("impact");
            float blocked=Mathf.Min(wardPower,damage);wardPower-=blocked;damage-=blocked;
            if(damage<=0)return;
            Vitals.Damage(damage,cause);
#if UNITY_EDITOR
            ClearPreview();
#endif
            shove=impulse;
            hitAt=Time.time;
            hitDirection=Vector3.ClampMagnitude(impulse/5,1);
            if(hitDirection.sqrMagnitude<.001f)
                hitDirection=Vector3.ProjectOnPlane(stroke,Vector3.up).normalized*.42f;
            Struck?.Invoke(point,stroke,Mathf.InverseLerp(2,5,impulse.magnitude),-impulse);
        }
        float vertical, dashLeft, nextDash, faceUntil;
        float lastGrounded = float.NegativeInfinity;
        float lastJumpPressed = float.NegativeInfinity;
        bool airDash;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            standingHeight = controller.height;
            standingCenter = controller.center;
            Initialize(BodyProfile.Human,baseStats,null);
        }

        void UpdateStance(float dt,bool crouching)
        {
            bool low = Grounded&&crouching;
            if (!low && Crouch > 0)
            {
                // Sweep only the volume above the current capsule. Ignore the player's layer.
                float radius = controller.radius - .01f;
                Vector3 top = transform.position + standingCenter + Vector3.up*(standingHeight*.5f-controller.radius);
                low = Physics.CheckCapsule(top-Vector3.up*Drop,top,radius,~((1<<gameObject.layer)|(1<<4)),QueryTriggerInteraction.Ignore);
            }
            float next = Mathf.MoveTowards(Crouch,low ? 1 : 0,dt*6.5f);
            if (Crouch == next) return;
            Crouch = next;
            controller.height = standingHeight-Drop;
            controller.center = standingCenter-Vector3.up*(Drop*.5f);
        }

        public void Relocate(Vector3 position)
        {
#if UNITY_EDITOR
            ClearPreview();
#endif
            controller.enabled=false;
            transform.SetPositionAndRotation(position,Quaternion.identity);
            controller.enabled=true;
            velocity=shove=Vector3.zero;
            hitAt=-1;
            lastGrounded=lastJumpPressed=float.NegativeInfinity;
            vertical=dashLeft=faceUntil=nextDash=Landing=Speed=0;
            hold=glide=0; releaseThrust=Flying=airDash=Sprinting=OnIce=Shocked=false;
        }

        internal void ResetPractice()
        {
#if UNITY_EDITOR
            ClearPreview();
#endif
            Vitals.Refill();
            FallAge=0;
            hitAt=-1;
            shove=Vector3.zero;
            dashLeft=nextDash=0;
            airDash=releaseThrust=false;
        }

        public void Face(Vector3 heading, float duration)
        {
            heading.y = 0;
            if (heading.sqrMagnitude < .001f) return;
            facing = heading.normalized;
            faceUntil = Time.time + duration;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (Suspended || WaitingForGround || dt <= 0f) return;
#if UNITY_EDITOR
            if(reviewDeath>=0&&(Vitals.Defeated||!Grounded||Speed>.1f||DashActive||Aiming))ClearPreview();
#endif
            if(conditions.Prune())ApplyVisibility();
            if(wardOwner!=null&&(wardLeft-=dt)<=0){wardOwner=null;wardPower=0;}
            if(recoveryOwner!=null&&(recoveryLeft-=dt)<=0){recoveryOwner=null;Vitals.RemoveModifier("spell.recovery");}
            if(!Exploring && transform.position.y < -8){Relocate(new Vector3(0,.1f,-5.47f));return;}
            if(Linked){Vitals.Run(false,dt);return;}
            var command=MoveCaptured?default:ReadInput();
            var direction=command.direction;
            bool moving=command.Desired(1).sqrMagnitude>.1f;
            bool grounded = Grounded;
            if(!Vitals.Defeated)FallAge=0;
            else if(grounded||FallAge>0)FallAge+=dt;
            UpdateStance(dt,command.crouch);
            if (grounded)
            {
                glide=0;
                airDash = false;
                lastGrounded = Time.time;
                vertical = -2;
            }
            if (command.dash && !Shocked && Time.time >= nextDash && (!airDash || Flying) && Vitals.Spend(Vitals.Stats.dashCost))
            {
                dashDirection = direction.sqrMagnitude > .01f ? direction.normalized : command.forward;
                dashLeft = dashTime;
                nextDash = Time.time + dashCooldown;
                airDash = !grounded;
                Dashed?.Invoke();
            }

            bool aiming = Aiming;
            bool thrust=command.held;
            bool dive=!grounded&&command.crouch;
            if(!thrust)releaseThrust=false;
            hold=thrust ? hold+dt : 0;
            bool liftRequested=!releaseThrust&&!dive&&thrust&&(hold>.14f||!grounded&&vertical<=0);
            Flying=Vitals.Lift(liftRequested,grounded,LimitedFlight,dt);
            if(liftRequested&&LimitedFlight&&Vitals.Stats.flightDrain>0&&(!Flying||Vitals.Flight<=0))releaseThrust=true;
            bool boost=Vitals.Run(command.sprint&&(moving||Flying)
                && !aiming && Crouch==0 && !Shocked && !DashActive,dt);
            Sprinting=boost&&moving;
            var desired = command.Desired(Mathf.Lerp(Sprinting ? runSpeed : walkSpeed,crouchSpeed,Crouch))*Factor("speed");
            bool stopping = desired.sqrMagnitude < .001f || Vector3.Dot(desired, velocity) < 0;
            float response = (stopping ? braking : acceleration) * (grounded ? 1 : airControl);
            if(grounded && OnIce)response=stopping ? 3.2f : 10;
            if(Shocked){desired*=.28f;response=65;}
            response*=Factor(grounded?"grip":"air");
            velocity = Vector3.MoveTowards(velocity, desired, response * dt);

            var look = aiming ? facing : DashActive ? dashDirection : direction;
            if (look.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), turnSpeed * Factor("turn") * dt);

            if (command.jump) lastJumpPressed = Time.time;
            if (!Vitals.Defeated&&Time.time - lastJumpPressed <= jumpBuffer && Time.time - lastGrounded <= coyoteTime)
            {
                vertical = Mathf.Sqrt(2 * gravity * jumpHeight * Factor("jump"));
                lastGrounded = lastJumpPressed = float.NegativeInfinity;
            }
            float old=vertical;
            if(Flying)
            {
                glide=.23f;
                float lift=liftSpeed*Factor("flight")*(boost?1.42f:1);
                vertical=Mathf.MoveTowards(vertical,lift,liftAcceleration*dt*(vertical<0?2:1));
                lastJumpPressed=float.NegativeInfinity;
            }
            else if(dive)
            {
                glide=0;
                vertical=Mathf.MoveTowards(vertical,-14,dt*69);
            }
            else
            {
                float g=gravity*Factor("gravity")*(glide>0?.72f:vertical<0?1.48f:thrust?1:1.85f);
                glide=Mathf.Max(0,glide-dt);
                vertical=Mathf.Max(-26,vertical-g*dt);
            }
            float height=(old+vertical)*.5f*dt;
            // Integrate the dash curve across this frame, including the return to normal movement.
            float burst = Mathf.Min(dashLeft, dt);
            float a = dashLeft / dashTime;
            dashLeft -= burst;
            float b = dashLeft / dashTime;
            float travel = dashDistance * Factor("dash") * (a - b) * (.45f + .55f * (a + b));
            var delta = velocity * (dt - burst) + dashDirection * travel + Vector3.up * height;
            delta+=shove*dt;
            shove=Vector3.MoveTowards(shove,Vector3.zero,dt*20);
            // Keep aerial dashes inside the circular practice deck.
            var horizontal=Vector3.ProjectOnPlane(transform.position+delta,Vector3.up);
            if(!Exploring && horizontal.sqrMagnitude>13.65f*13.65f)
                delta+=horizontal.normalized*13.65f-horizontal;
            var hits = controller.Move(delta*Factor("pace"));
            if ((hits & CollisionFlags.Above) != 0) vertical = Mathf.Min(vertical, 0);
            Speed = Vector3.ProjectOnPlane(controller.velocity, Vector3.up).magnitude;
            Landing = !grounded && Grounded ? Mathf.InverseLerp(3, 10, -vertical) : Mathf.MoveTowards(Landing, 0, dt * 6);
        }
    }
}
