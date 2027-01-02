using UnityEngine;

namespace Boxsand
{
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class HumanMotor : EntityMotor
    {
        internal override SpeciesProfile Species=>SpeciesProfile.Human;
        internal readonly System.Collections.Generic.List<(EntityMotor actor,float distanceSq)> witnesses=new(20);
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
        public PlayerInventory Inventory {get;}=new();
        public bool LimitPracticeFlight { get; set; }=true;
        internal bool Dueling;
        internal bool Linked,MoveCaptured;
        internal Vector3? ViewAnchor;
        internal Vector2 Axes=>InputDriver?InputDriver.Axes:default;
        internal bool JumpHeld=>InputDriver&&InputDriver.JumpHeld;
        internal bool SprintHeld=>InputDriver&&InputDriver.SprintHeld;
        internal void LinkBody(bool on,Vector3 position){
            ClearAction();ResetEnvironment();
            Linked=on;
            controller.enabled=false;
            transform.position=position;
            Moved();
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
        // Play the authored roll faster in combat, without changing the shared preview clip.
        const float RollTime=.6f,SlideTime=.6f;
        float rollBuffer,slidePitch;
        internal float SlidePitch=>slidePitch;
        MotionId action;
        float actionAge,slideSpeed,takeoffLeft;
        internal float FlightAge {get;private set;}
        Vector3 actionDirection;
        internal bool Rolling=>action==MotionId.Roll;
        internal bool GroundAction=>Rolling||action==MotionId.Slide;
        internal float ActionPhase=>Mathf.Clamp01(actionAge/(Rolling?RollTime:SlideTime));
        // During recovery replace the action's own crouch with the actual stance.
        // At full extension this also respects a ceiling blocking the player from standing.
        internal float StanceWeight=>Swimming||Climbing?0:!GroundAction?1:
            Rolling?MotionPath.Ease(.72f,1,ActionPhase):MotionPath.SlideRecovery(ActionPhase);
        internal bool Evading=>DashActive||Rolling&&ActionPhase>=.08f&&ActionPhase<.56f;
        internal bool CanEvade=>Grounded?Vitals.Stamina>=Vitals.Stats.rollCost:Vitals.CanDash;
        MotionClip castPose;
        Magic.LuaCast poseOwner;
        bool suggested;
        internal bool PosingFor(Magic.LuaCast owner)=>castPose!=null&&poseOwner==owner;
        internal void PlaySuggested(Magic.LuaCast owner,Magic.CastPresentation plan){
            if(plan.speed<=0)return;
            BeginCastPose(owner,plan.Clip,plan.speed,automatic:true);
        }
        float poseStart,poseSpeed;
        Vector3 grip;
        internal void BeginCastPose(Magic.LuaCast owner,MotionClip clip,float speed,Vector3 target=default,bool automatic=false)
        {
            if(Busy||DashActive||Piloting||Linked||Vitals.Defeated||Shocked)return;
            if(clip.action==MotionId.Idle){ClearCastPose();return;}
            suggested=automatic;grip=target;
            castPose=clip;poseOwner=owner;poseStart=Time.time;poseSpeed=speed;
        }
        internal void EndCastPose(Magic.LuaCast owner){
            if(poseOwner!=owner)return;
            // Instant effects can finish before their one-shot gesture. Release the pooled VM.
            if(suggested&&owner.error==null)poseOwner=null;
            else ClearCastPose();
        }
        internal void ClearCastPose(){castPose=null;poseOwner=null;}
        internal bool CastFrame(out MotionFrame frame)
        {
            frame=default;
            if(castPose==null||Busy||DashActive||Linked||Piloting||Vitals.Defeated||Shocked)return false;
            float t=(Time.time-poseStart)*poseSpeed;
            if(t*30>=castPose.frames&&castPose.action is not (MotionId.Channel or MotionId.Gather)){
                ClearCastPose();return false;
            }
            frame=CharacterView.Frame(castPose,t,Time.deltaTime,Travel,0,Vector3.back,false);
            frame.target=grip;
            MotionPath.Sample(BodyProfile.Human,ref frame);
            // Integrate the studio turn visually. Leave player facing and aim under input control.
            if(castPose.action==MotionId.Turn)frame.yaw=190/Mathf.PI*(1-Mathf.Cos(Mathf.PI*t));
            return true;
        }
        internal bool ActionPose(out MotionId id,out float phase)
        {
            id=action;phase=ActionPhase;
            if(Vitals.Defeated||Linked||Piloting||DashActive||CollapseAge>0)return false;
            if(reaction!=default){id=reaction;phase=Mathf.Clamp01(reactionTime/reactionLength);return true;}
            if(Climbing){id=MotionId.Climb;phase=Mathf.Clamp01(climbTime/MantleTime);return true;}
            if(Swimming){id=MotionId.Swim;phase=Mathf.Repeat(swimTime/2.4f,1);return true;}
            if(GroundAction)return true;
            if(Aiming||Grounded)return false;
            if(Flying){
                id=MotionId.Fly;phase=Mathf.Repeat(FlightAge*.25f,1);return true;
            }
            if(takeoffLeft<=0)return false;
            id=MotionId.Takeoff;phase=.48f*(1-takeoffLeft/.32f);return true;
        }
        void ClearAction()
        {
            action=default;
            slidePitch=actionAge=takeoffLeft=FlightAge=0;
        }

        public bool DashActive => dashLeft > 0;
        public float DashReady => Mathf.Clamp01(1 - (nextDash - Time.time) / (GroundAction?RollTime:dashCooldown));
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
            Moved();
            if(Climbing){ledgeBase+=delta;ledgeTop+=delta;}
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
        float hitAt=-1,heatAt=-1,tint;
        internal event System.Action Scorched;
        void Wound(float amount){
            if(amount>0&&!appearance)appearance=GetComponentInChildren<ToonEntity>();
            tint=amount;
            if(appearance)appearance.HurtTint(amount);
        }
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
        internal Vector3 FallDirection=>transform.InverseTransformDirection(
            fallOffset>0||reaction is MotionId.Death or MotionId.StandUp?launchDirection:hitDirection);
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
        // Keep a lethal hit during knockdown from lifting the body back to standing.
        float fallOffset;
        float KnockdownAge=>reaction switch {
            MotionId.Death=>1.18f*Mathf.Clamp01(reactionTime/reactionLength),
            MotionId.StandUp=>1.18f*(1-Mathf.Clamp01(reactionTime/reactionLength)),
            _=>0
        };
        // Only the pose sees a rehearsal. Input, camera and game over use the real fall.
        internal float CollapseAge {
            get {
#if UNITY_EDITOR
                if(reviewDeath>=0&&!Vitals.Defeated)return Time.time-reviewDeath;
#endif
                return Vitals.Defeated?FallAge+Mathf.Max(fallOffset,KnockdownAge):KnockdownAge;
            }
        }
        internal void TouchFire()
        {
            if(Suspended||WaitingForGround||Vitals.Defeated)return;
            float before=Vitals.Health;
            Vitals.Damage(fireDamagePerSecond*Factor("fire")*Time.deltaTime,DamageCause.Fire);
            if(Vitals.Health>=before||Time.time-heatAt<.50f)return;
            heatAt=Time.time;
            if(Time.time-hitAt>.32f){
                hitAt=heatAt;
                hitDirection=-transform.forward*.48f;
                Wound(.32f);
            }
            Scorched?.Invoke();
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
            if(damage<=0||Evading||Vitals.Defeated)return;
            damage*=Factor("damage");impulse*=Factor("impact");
            float blocked=Mathf.Min(wardPower,damage);wardPower-=blocked;damage-=blocked;
            if(damage<=0)return;
            Vitals.Damage(damage,cause);
#if UNITY_EDITOR
            ClearPreview();
#endif
            ClearAction();
            Climbing=false;
            if(reaction==default){
                if(cause==DamageCause.GoblinRoots)React(MotionId.Bind,.95f);
                else if(cause==DamageCause.GoblinCharge&&Grounded&&impulse.sqrMagnitude>=49){
                    launchDirection=Vector3.ProjectOnPlane(impulse,Vector3.up).normalized;
                    React(MotionId.Death,.97f);
                }
            }
            shove=impulse;
            hitAt=Time.time;Wound(.42f);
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
            Initialize(BodyProfile.Human,baseStats,null,new ActiveIndex<EntityMotor>());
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
            float next = Mathf.MoveTowards(Crouch,low ? 1 : 0,dt*(GroundAction?6.5f:low?2.12f:3.45f));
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
            Moved();
            controller.enabled=true;
            velocity=shove=Vector3.zero;
            ClearAction();ResetEnvironment();
            hitAt=heatAt=-1;Wound(0);
            lastGrounded=lastJumpPressed=float.NegativeInfinity;
            vertical=dashLeft=faceUntil=nextDash=Landing=Speed=0;
            rollBuffer=hold=glide=0; releaseThrust=Flying=airDash=Sprinting=OnIce=Shocked=false;
        }

        internal void ResetPractice()
        {
#if UNITY_EDITOR
            ClearPreview();
#endif
            Vitals.Refill();
            FallAge=fallOffset=0;
            ClearAction();ResetEnvironment();
            hitAt=heatAt=-1;Wound(0);
            shove=Vector3.zero;
            dashLeft=nextDash=0;
            rollBuffer=0;
            airDash=releaseThrust=false;
        }

        internal Vector3? EyeHeading {get;set;}
        internal void StopFacing()=>faceUntil=0;
        public void Face(Vector3 heading, float duration)
        {
            heading.y = 0;
            if (heading.sqrMagnitude < .001f) return;
            facing = heading.normalized;
            faceUntil = Time.time + duration;
        }

        void Update()
        {
            if(tint>0)Wound(Mathf.Max(0,tint-Time.deltaTime*2.25f));
            float dt = Time.deltaTime;
            if (Suspended || WaitingForGround || dt <= 0f) return;
            if(castPose!=null&&(Busy||DashActive||Linked||Piloting||Vitals.Defeated||Shocked))ClearCastPose();
#if UNITY_EDITOR
            if(reviewDeath>=0&&(Vitals.Defeated||!Grounded||Speed>.1f||DashActive||Aiming))ClearPreview();
#endif
            if(conditions.Prune())ApplyVisibility();
            if(wardOwner!=null&&(wardLeft-=dt)<=0){wardOwner=null;wardPower=0;}
            if(recoveryOwner!=null&&(recoveryLeft-=dt)<=0){recoveryOwner=null;Vitals.RemoveModifier("spell.recovery");}
            if(!Exploring && transform.position.y < -8){Relocate(new Vector3(0,.1f,-5.47f));return;}
            if(Linked){Vitals.Run(false,dt,false);return;}
            var command=MoveCaptured?default:ReadInput();
            bool wet=Immersion>.035f;
            UpdateReaction(dt);
            Water(dt,command.crouch,command.held);
            if(OnWaterbed){command.crouch=command.slide=command.sprint=command.dash=false;}
            if(reaction!=default)command=default;
            if(TryLedge(command.direction))command=default;
            if(Mantle(dt,command.crouch||Shocked||Vitals.Defeated||Piloting))return;
            grabLeft=Mathf.Max(0,grabLeft-dt);
            var direction=command.direction;
            bool moving=command.Desired(1).sqrMagnitude>.1f;
            bool grounded = Grounded;
            if(!Vitals.Defeated)FallAge=fallOffset=0;
            else if(grounded||FallAge>0)FallAge+=dt;
            if(Vitals.Defeated||Piloting||Shocked||GroundAction&&(ActionPhase>=1||!grounded))ClearAction();
            takeoffLeft=Mathf.Max(0,takeoffLeft-dt);
            // Use the support below the capsule, never the normal of a wall touching its side.
            var normal=grounded&&(moving||GroundAction)&&!Swimming?FloorNormal():Vector3.up;
            float downhill=Vector3.Dot(normal,direction.normalized);
            bool slopeStart=command.crouch&&moving&&downhill>.31f&&normal.y>.36f;
            if(command.dash&&grounded&&!Swimming&&!Shocked&&(Rolling||!Busy))rollBuffer=.12f;
            if(!grounded||Swimming||Shocked||Vitals.Defeated||OnWaterbed)rollBuffer=0;
            if(grounded&&!Busy&&!Shocked&&!DashActive&&Time.time>=nextDash){
                if(rollBuffer>0&&Vitals.Spend(Vitals.Stats.rollCost)){action=MotionId.Roll;rollBuffer=0;}
                else if((slopeStart||command.slide&&command.sprint&&moving&&Sprinting&&Speed>walkSpeed)&&Vitals.Spend(Vitals.Stats.slideCost))
                    action=MotionId.Slide;
                if(GroundAction){
                    Sound(Rolling?Magic.SpellAudio.Cue.Roll:Magic.SpellAudio.Cue.Slide,.67f);
                    actionAge=0;
                    actionDirection=Rolling||slopeStart?(moving?direction.normalized:command.forward):velocity.normalized;
                    if(actionDirection.sqrMagnitude<.01f)actionDirection=transform.forward;
                    slideSpeed=Mathf.Min(Speed,runSpeed*Factor("speed"));
                    nextDash=Time.time+(Rolling?RollTime:SlideTime);
                    lastJumpPressed=float.NegativeInfinity;
                    faceUntil=0;
                }
            }
            rollBuffer=Mathf.Max(0,rollBuffer-dt);
            bool crouchHeld=command.crouch;
            bool sliding=action==MotionId.Slide;
            float drop=sliding?Vector3.Dot(normal,actionDirection):0;
            bool gliding=sliding&&drop>.20f&&normal.y>.36f&&ActionPhase<.65f;
            if(sliding){
                float pitch=Mathf.Atan2(drop,normal.y)*Mathf.Rad2Deg;
                slidePitch=Mathf.MoveTowards(slidePitch,Mathf.Clamp(pitch,-20,55),dt*230);
                if(gliding){
                    slideSpeed=Mathf.MoveTowards(Mathf.Max(slideSpeed,walkSpeed),runSpeed+drop*8,dt*18*drop);
                    var fall=Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
                    actionDirection=Vector3.RotateTowards(actionDirection,fall,dt*1.6f,0);
                }
            }
            float startPhase=ActionPhase;
            if(GroundAction){
                actionAge+=dt;
                if(gliding&&crouchHeld)actionAge=Mathf.Min(actionAge,.52f*SlideTime);
                // Allow steering to resume as the trailing foot lands.
                if(!Rolling||ActionPhase<.82f){
                    command=default;
                    direction=actionDirection;
                    moving=false;
                }else command.dash=command.jump=command.held=command.sprint=false;
            }
            UpdateStance(dt,(GroundAction&&ActionPhase<.81f)||(crouchHeld&&!Swimming));
            if (grounded&&!Swimming&&reaction!=MotionId.Launch)
            {
                glide=0;
                airDash = false;
                lastGrounded = Time.time;
                vertical = -2;
            }
            if (!grounded && !Busy && command.dash && !Shocked && Time.time >= nextDash && (!airDash || Flying) && Vitals.Spend(Vitals.Stats.dashCost))
            {
                dashDirection = direction.sqrMagnitude > .01f ? direction.normalized : command.forward;
                dashLeft = dashTime;
                nextDash = Time.time + dashCooldown;
                airDash = true;
                Dashed?.Invoke();
            }

            bool aiming = Aiming;
            bool thrust=command.held;
            bool dive=!grounded&&command.crouch;
            if(!thrust)releaseThrust=false;
            hold=thrust ? hold+dt : 0;
            bool liftRequested=!Busy&&!releaseThrust&&!dive&&thrust&&(hold>.14f||!grounded&&vertical<=0);
            Flying=Vitals.Lift(liftRequested,LimitedFlight,dt);
            if(liftRequested&&LimitedFlight&&Vitals.Stats.flightCostPerSecond>0&&(!Flying||Vitals.Stamina<=0))releaseThrust=true;
            FlightAge=Flying?FlightAge+dt:0;
            bool boost=Vitals.Run(!Busy&&command.sprint&&(moving||Flying)
                && !aiming && Crouch==0 && !Shocked && !DashActive,dt,!Diving&&(grounded&&!Flying||Swimming));
            Sprinting=boost&&moving;
            var desired = command.Desired(Mathf.Lerp(Sprinting ? runSpeed : walkSpeed,crouchSpeed,Crouch))*Factor("speed");
            if(Swimming)desired=command.Desired(3.35f)*Factor("speed");
            else if(grounded)desired*=Mathf.Lerp(1,.48f,Mathf.InverseLerp(.25f,1.1f,Immersion));
            bool stopping = desired.sqrMagnitude < .001f || Vector3.Dot(desired, velocity) < 0;
            float response = (stopping ? braking : acceleration) * (grounded ? 1 : airControl);
            if(grounded && OnIce)response=stopping ? 3.2f : 10;
            if(Shocked){desired*=.28f;response=65;}
            response*=Factor(grounded?"grip":"air");
            velocity = Vector3.MoveTowards(velocity, desired, response * dt);

            if(GroundAction&&(!Rolling||ActionPhase<.82f))velocity=Vector3.zero;
            var look = GroundAction&&(!Rolling||ActionPhase<.82f)?actionDirection:EyeHeading??(aiming ? facing : DashActive ? dashDirection : direction);
            if (look.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), turnSpeed * Factor("turn") * dt);

            if (command.jump&&!Busy) lastJumpPressed = Time.time;
            if (!Busy&&!Vitals.Defeated&&Time.time - lastJumpPressed <= jumpBuffer && Time.time - lastGrounded <= coyoteTime)
            {
                takeoffLeft=.32f;grabLeft=.78f;
                vertical = Mathf.Sqrt(2 * gravity * jumpHeight * Factor("jump"));
                lastGrounded = lastJumpPressed = float.NegativeInfinity;
            }
            float old=vertical;
            if(Swimming)
            {
                float buoyancy=command.crouch?-3.2f:Mathf.Clamp((Immersion-.82f)*(command.held?8:4),-1.25f,command.held?4:1.2f);
                if(command.crouch&&vertical>0||command.held&&!command.crouch&&vertical<0)vertical=0;
                vertical=Mathf.MoveTowards(vertical,buoyancy,dt*24);
            }
            else if(Flying)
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
            if(GroundAction){
                float end=ActionPhase;
                // Integrate distance across the frame. The controller still resolves walls and slopes.
                float RollTravel(float phase)=>Mathf.Lerp(MotionPath.RollDepth(phase),2.86f*phase,.34f);
                float distance=Rolling?(RollTravel(end)-RollTravel(startPhase))*Factor("dash"):
                    gliding?slideSpeed*dt:
                    slideSpeed*SlideTime*(end-startPhase)*(1-.45f*(startPhase+end));
                delta+=actionDirection*distance;
            }
            delta+=shove*dt;
            shove=Vector3.MoveTowards(shove,Vector3.zero,dt*20);
            // Keep aerial dashes inside the circular practice deck.
            var horizontal=Vector3.ProjectOnPlane(transform.position+delta,Vector3.up);
            if(!Exploring && horizontal.sqrMagnitude>13.65f*13.65f)
                delta+=horizontal.normalized*13.65f-horizontal;
            var prior=transform.position;
            delta*=Factor("pace");
            if(grounded&&vertical<=0&&!Swimming&&!Flying&&!DashActive&&reaction==default)
                FollowSlope(ref delta,normal);
            var hits = controller.Move(delta);
            Moved();
            if ((hits & CollisionFlags.Above) != 0) vertical = Mathf.Min(vertical, 0);
            Speed = Vector3.ProjectOnPlane(controller.velocity, Vector3.up).magnitude;
            if(Immersion>.035f)WaterContact(!wet);
            else if(!GroundAction&&burst==0&&reaction==default)Footfalls(transform.position-prior,dt,!grounded&&vertical< -3);
            Landing = !grounded && Grounded ? Mathf.InverseLerp(3, 10, -vertical) : Mathf.MoveTowards(Landing, 0, dt * 6);
        }
    }
}
