using UnityEngine;

namespace Boxsand.Magic
{
    [DefaultExecutionOrder(-5)]
    public sealed class SpellCaster : MonoBehaviour
    {
        [SerializeField] Camera view;
        [SerializeField] SpellWorld world;
        [SerializeField] Transform actor;
        [SerializeField, Min(.05f)] float castInterval = .16f;
        HumanMotor motor;
        LocomotionAnimator gait;
        OrbitCamera orbit;
        Vector3 aim;
        float cycle = .16f, nextCast, queuedUntil, lastShot = -1;
        SpellRecipe queued,charging,throwing;
        float throwPower;
        float chargeStart,heldPower=1;
        internal Vector3 AbilityAim=>aim;
        internal bool Observing=>orbit.Observing;
        internal void FollowHands(){
            bool first=ShowHands&&EyeJoints!=null&&EyeJoints.At(RigSocket.RightHand)&&EyeJoints.At(RigSocket.LeftHand);
            if(world.Channeling)world.TrackBeam();
            world.FollowHands(first?EyeJoints:gait.Joints,gait.spell,first?View.transform.forward:motor.transform.forward);
        }
        internal bool ShowHands=>orbit.ShowHands;
        internal HumanView.LiveJoints EyeJoints {get;set;}
        public void ReleaseCharge()
        {
            if(charging==null)return;
            heldPower=Mathf.Clamp01((Time.time-chargeStart)/2);
            queued=charging;charging=null;queuedUntil=Time.time+.125f;
        }
        public Vector2 Reticle { get; private set; }
        public bool OverTarget { get; private set; }
        internal float RecoverySeconds=>Mathf.Max(0,nextCast-Time.time);
        public float Recovery => Mathf.Clamp01((nextCast - Time.time) / cycle);
        public float ShotAge => Time.time - lastShot;
        Vector3 OriginOffset => transform.localPosition - Vector3.up* motor.Drop;
        public Vector3 AimDirection => (aim - actor.TransformPoint(OriginOffset)).normalized;
        public HumanMotor Motor => motor;
        internal float MoveYaw=>orbit.MoveYaw;
        public Camera View => view;

        void Awake()
        {
            motor = actor.GetComponent<HumanMotor>();
            gait=actor.GetComponentInChildren<LocomotionAnimator>(true);
            orbit = view.GetComponent<OrbitCamera>();
        }

        public void Queue(SpellRecipe recipe, bool pressed)
        {
            if(recipe.Scripted){
                if(!pressed)return;
                if(recipe.mode=="charge"){charging=recipe;chargeStart=Time.time;return;}
                heldPower=1;
            }
            else if (!pressed && (Time.time < nextCast || recipe.RequiresPress)) return;
            queued = recipe;
            queuedUntil = Time.time + .125f;
        }

        public void Cancel(){
            charging=queued=throwing=null;
            if(world)world.CancelBeam();
        }
        void OnDisable()=>Cancel();

        internal Ray ReticleRay()
        {
            if(Observing)return new Ray(actor.position+Vector3.up*(1.2f-motor.Drop),actor.forward);
            var mouse = UnityEngine.InputSystem.Mouse.current;
            Reticle = orbit.FreeAim && !orbit.ToolsOpen && !orbit.Precision && mouse != null
                ? mouse.position.ReadValue() : new Vector2(Screen.width*.5f, Screen.height*.5f);
            return view.ScreenPointToRay(Reticle);
        }

        public void Aim()
        {
            var ray = ReticleRay();
            OverTarget = false;
            aim = ray.GetPoint(world.Exploring?24:55);
            if (!world.AimRay(ray,world.Exploring?52:90,out var hit)) return;
            var target = hit.collider.GetComponentInParent<TrainingTarget>();
            if(target&&target.Defeated)target=null;
            OverTarget = target;
            aim = target ? Vector3.Lerp(hit.point, target.Point, .16f) : hit.point;
        }

        internal Vector3 Muzzle {
            get {
                var delta=Vector3.ProjectOnPlane(aim-actor.position,Vector3.up);
                var facing=delta.sqrMagnitude>.01f?Quaternion.LookRotation(delta):actor.rotation;
                var chest=actor.position+Vector3.up*(1.2f-motor.Drop);
                // The authored transform is a fallback before the first pose. Use the same
                // resolved point for damage, projectiles, light and Lua, including near walls.
                var at=ShowHands&&EyeJoints!=null?motor.Profile.cast.Resolve(EyeJoints,gait.spell.clip?.action??MotionId.Idle):
                    gait&&gait.Joints!=null?gait.CastPoint:actor.position+facing*OriginOffset;
                if(Physics.Linecast(chest,at,out var hit,world.SolidMask))at=hit.point+hit.normal*.25f;
                return Vector3.Dot(aim-at,aim-chest)<=0?chest:at;
            }
        }

        // Only an immediate, hand-relative shot waits for the final arm pose.
        // An impact, delayed callback, orbit or independent emitter owns its origin.
        internal static bool ThrowsFromHand(SpellRecipe recipe)
        {
            if(recipe.Scripted)return recipe.permit?.throwsOnCast==true&&!recipe.permit.Ran(Op.ChannelBeam);
            foreach(var n in recipe.nodes){
                if(n.rune!=Rune.Beam&&(n.rune!=Rune.Bolt||n.motion==PathMode.Orbit))continue;
                var step=n;
                for(int depth=0;depth<recipe.nodes.Count&&step.origin==Origin.Here;depth++){
                    if(step.parent==recipe.Root.id)return true;
                    step=recipe.Find(step.parent);
                    if(step==null||!(step.rune is Rune.Fan or Rune.Chance or Rune.Every or Rune.Track or Rune.Repeat||
                        step.rune==Rune.Delay&&step.time==0))break;
                }
            }
            return false;
        }

        public void Shoot(SpellRecipe recipe)
        {
            if (throwing!=null||world.Channeling || motor.Busy || motor.Piloting || motor.Vitals.Defeated || Time.time < nextCast) return;
            // A buffered press can outlive the button during recovery. Do not spend mana on a released beam.
            if(recipe.permit?.Ran(Op.ChannelBeam)==true&&!world.HoldingBeam)return;
            if(!recipe.Scripted&&motor.Vitals.Mana<SpellRecipe.RuneManaCost){world.Inform("마나 부족");return;}
            motor.ClearCastPose();
            lastShot = Time.time;
            cycle = Mathf.Max(.05f, castInterval * (1 - recipe.Root.Faster * .01f));
            nextCast = lastShot + cycle;
            var flat = Vector3.ProjectOnPlane(aim - actor.position, Vector3.up);
            Quaternion facing = flat.sqrMagnitude > .01f ? Quaternion.LookRotation(flat) : actor.rotation;
            if(!Observing)motor.Face(facing * Vector3.forward, .34f);
            if(ThrowsFromHand(recipe)){
                throwing=recipe;
                throwPower=heldPower;
                return;
            }
            Cast(recipe,heldPower);
        }

        // CastingPose has finished blending the wrist and the first-person
        // sleeves for this frame. Read those joints once for the entire cast.
        internal void ReleaseThrow(float extension)
        {
            if(throwing==null)return;
            if(motor.Busy||motor.Piloting||motor.Vitals.Defeated||motor.Shocked||world.Channeling){
                throwing=null;
                return;
            }
            if(extension<.96f&&ShotAge<.10f)return;
            var recipe=throwing;
            throwing=null;
            Cast(recipe,throwPower);
        }

        void Cast(SpellRecipe recipe,float power)
        {
            var at = Muzzle;
            if(recipe.Scripted){
                if(!world.CastScript(recipe,at,(aim-at).normalized,aim,power)){nextCast=Time.time;return;}
            }else{
                if(!motor.Vitals.SpendMana(SpellRecipe.RuneManaCost)){world.Inform("마나 부족");nextCast=Time.time;return;}
                world.Cast(recipe, at, (aim - at).normalized, aim);
                if(!ThrowsFromHand(recipe))motor.PlaySuggested(null,CastPresentation.ForRunes(recipe));
            }
            orbit.Recoil();
        }

        void LateUpdate()
        {
            if (motor.Suspended || !orbit.enabled) return;
            if(motor.Vitals.Defeated){Cancel();orbit.ApplyFeedback();return;}
            Aim();
            if (queued != null && throwing==null && (Time.time > queuedUntil || Time.time >= nextCast))
            {
                if (Time.time <= queuedUntil) Shoot(queued);
                queued = null;
            }
            orbit.ApplyFeedback();
        }
    }
}
