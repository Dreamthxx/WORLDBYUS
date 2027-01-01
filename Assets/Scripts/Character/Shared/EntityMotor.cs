using UnityEngine;
using Boxsand.Magic;
using Cue=Boxsand.Magic.SpellAudio.Cue;

namespace Boxsand
{
    internal abstract class EnemyMotor : EntityMotor, ILaunchReaction
    {
        protected bool launched;
        float launchAge,flightSeconds;
        protected abstract void VerticalImpulse(float speed);
        public void Launch(float impulse){
            if(Vitals.Defeated||!isActiveAndEnabled)return;
            float speed=Mathf.Clamp(impulse*Factor("impact"),-18,18);
            if(Mathf.Abs(speed)<.001f)return;
            if(speed>0){
                launched=true;launchAge=0;
                flightSeconds=Mathf.Max(.24f,speed/9);
            }
            VerticalImpulse(speed);
        }
        protected MotionFrame FlightPose(float dt,float vertical){
            launchAge+=dt;
            Profile.TryMotion("Launch",out var index);
            var clip=Profile.Clip(index);
            float phase=Mathf.Min(.74f,.08f+.66f*launchAge/flightSeconds);
            var f=CharacterView.Frame(clip,phase*clip.frames/30,dt,Travel,0,Vector3.back,false);
            f.up=vertical;f.grounded=Grounded;
            return f;
        }
        internal int Health=>Mathf.RoundToInt(Vitals.Health);
        internal int MaxHealth=>Mathf.RoundToInt(Vitals.Stats.maxHealth);
        internal abstract Vector3 BarAnchor {get;}
        internal abstract bool BarVisibleFrom(Vector3 eye);
        internal abstract bool TogglePatrol();
        internal abstract string Decision {get;}
        // One local impact, even for a fatal hit. Never reapply pack morale loss.
        internal void ReportImpact(HumanMotor hero,float amount)
        {
            if(amount<=0)return;
            Sound(Species.hurt,Health==0?.7f:.45f);
            if(!hero.Exploring)return;
            var point=transform.position;
            var list=hero.witnesses;
            Neighbors.Query(point,Health==0?12:8,list,this);
            foreach(var (other,_) in list){
                if(other is not EnemyMotor observer||observer.Directed)continue;
                if(observer is GoblinAgent goblin&&observer.PackIdentity==PackIdentity){
                    if(amount>=MaxHealth*.5f)goblin.WitnessHeavyHit(this);
                    continue;
                }
                observer.Hear(point,Health==0?12:8);
            }
            list.Clear();
        }
        // Leave a settled body in place, then sink it below the ground during its final second.
        protected void RetireBody(CharacterController body,float remaining,float dt)
        {
            if(body.enabled)body.enabled=false;
            float t=Mathf.Clamp01(1-remaining);
            float last=Mathf.Clamp01(1-remaining-dt);
            transform.position+=Vector3.down*(Mathf.Max(.75f,body.height)* (t*t-last*last));
        }
        // Probe only the chosen route at the normal AI decision cadence. A low wall needs
        // a walkable landing, overhead clearance and enough room for the actual capsule.
        float hopAfter;
        protected bool Traverse(CharacterController body,SpellWorld world,Vector3 dir,float reach,
            float rise,float gravity,ref float vertical)
        {
            var pos=transform.position;
            var end=pos+dir*reach;
            // A continuous 52 degree slope can rise farther than a single hop.
            float probeHeight=Mathf.Max(rise,reach*1.28f)+.14f;
            if(!Physics.Raycast(end+Vector3.up*probeHeight,Vector3.down,out var floor,probeHeight+.94f,
                world.SpellMask,QueryTriggerInteraction.Ignore)||floor.collider is CharacterController||
                floor.collider.gameObject.layer==4||floor.normal.y<.61f||
                world.sampleAt?.Invoke(floor.point+Vector3.up*.1f)?.burning==true)return false;
            float step=floor.point.y-pos.y;
            float r=body.radius*.79f;
            if(!Physics.SphereCast(pos+Vector3.up*(body.stepOffset+r+.04f),r,dir,out var wall,
                reach,1,QueryTriggerInteraction.Ignore))return step<=rise;
            if(wall.collider is CharacterController)return false;
            if(wall.normal.y>=.616f)return true;
            if(step>rise||step<=body.stepOffset*.7f)return false;
            if(!body.isGrounded)return vertical>0;
            if(Time.time<hopAfter)return false;
            // Don't launch before the leading paw reaches the rock.
            if(wall.distance>.62f)return true;
            float height=step+.23f;
            var top=pos+Vector3.up*(body.height-body.radius);
            if(Physics.SphereCast(top,r,Vector3.up,out _,height,1,QueryTriggerInteraction.Ignore)||
               Physics.CheckCapsule(floor.point+Vector3.up*(body.radius+.05f),
                  floor.point+Vector3.up*(body.height-body.radius+.22f),body.radius*.94f,1,QueryTriggerInteraction.Ignore))return false;
            vertical=Mathf.Sqrt(2*gravity*height);
            hopAfter=Time.time+.52f;
            return true;
        }

        internal abstract void ReceiveBlow(int amount,Vector3 stroke,bool heavy);
        internal abstract void SpellHit(TrainingTarget victim,bool direct);
        internal virtual void Hear(Vector3 at,float range){}
        internal virtual void SeeFire(Vector3 at){}
    }

    // A body keeps its identity, resources and modifiers when its driver changes.
    public abstract class EntityMotor : MonoBehaviour
    {
        internal SpellEffects Effects {get;set;}
        float stepDistance;
        internal void Sound(Cue cue,float gain,float range=21)
        {
            if(Effects)Effects.Actor(cue,transform.position,gain*Factor("noise"),range);
        }
        // Use actual ground travel, so pushing against a wall or being carried is silent.
        internal void Footfalls(Vector3 delta,float dt,bool landing=false)
        {
            if(!Effects||!Grounded||Vitals.Defeated||dt<=0){stepDistance=0;return;}
            float metres=Mathf.Sqrt(delta.x*delta.x+delta.z*delta.z);
            if(!landing&&metres<.15f*dt){stepDistance=0;return;}
            float run=Mathf.InverseLerp(1,8,metres/dt);
            var species=Species;
            stepDistance+=metres;
            float interval=species.stepLength*Mathf.Lerp(.44f,1,run);
            if(!landing&&stepDistance<interval)return;
            stepDistance=landing?0:Mathf.Max(0,stepDistance-interval);
            float level=landing?.35f:.085f+.14f*run;
            if(this is HumanMotor human)level*=1-.68f*human.Crouch;
            Sound(species.step,level*species.stepGain,species.stepRange);
        }

        internal BodyProfile Profile {get;private set;}
        internal abstract SpeciesProfile Species {get;}
        internal virtual object PackIdentity=>null;
        internal BaseRelation RelationTo(EntityMotor other)
        {
            if(!other||other==this)return default;
            if(PackIdentity!=null&&ReferenceEquals(PackIdentity,other.PackIdentity))return new(Attitude.Ally);
            return Species.Toward(other.Species);
        }
        public EntityVitals Vitals {get;private set;}
        internal readonly AbilityStates conditions=new();
        internal float Factor(string name)=>conditions.Factor(name);
        internal virtual void SetFactor(LuaCast owner,string name,float value,float seconds)=>
            conditions.Set(owner,name,value,seconds);
        public abstract Vector3 Travel {get;}
        public abstract bool Grounded {get;}
        internal bool Sees {get;set;}
        internal abstract void Push(Vector3 force);
        internal virtual void MagicInfluence(Vector3 at,float amount,float duration)
        {
            if(duration<=0)Push(Vector3.ProjectOnPlane(transform.position-at,Vector3.up).normalized*amount);
        }
        internal virtual void ChangeHealth(float delta)
        {
            if(delta<0)Vitals.Damage(-delta);
            else Vitals.Heal(delta);
        }

        internal PlayerController InputDriver {get;private set;}
        internal EntityMotor Pilot=>InputDriver?InputDriver.Target:null;
        internal bool Piloting=>Pilot&&Pilot.isActiveAndEnabled&&!Pilot.Vitals.Defeated&&!Vitals.Defeated;
        IEntityController native,temporary;
        SkillController spell;
        internal LuaCast MotionOwner=>spell?.owner;
        internal bool Directed=>temporary!=null||MotionOwner!=null||InputDriver;
        internal IEntityController Controller=>MotionOwner!=null?spell:temporary??(InputDriver?InputDriver:native);
        internal EntityInput ReadInput()
        {
            if(Vitals.Defeated||Piloting)return default;
            return Controller?.Read()??default;
        }

        internal ActiveIndex<EntityMotor> Neighbors {get;private set;}
        ActiveIndex<EntityMotor>.Entry location;
        protected void OnEnable()=>Moved();
        protected virtual void OnDisable()=>location?.Remove();
        internal void Moved()
        {
            if(location==null)return; // AddComponent enables an agent before Setup.
            if(isActiveAndEnabled&&!Vitals.Defeated)location.Move(transform.position);
            else location.Remove();
        }
        internal void Initialize(BodyProfile model,EntityStats stats,IEntityController driver,ActiveIndex<EntityMotor> neighbors)
        {
            Profile=model;
            Vitals=new EntityVitals(stats);
            InputDriver=GetComponent<PlayerController>();
            native=driver;
            Neighbors=neighbors;
            location=new(neighbors,this);
            Vitals.LifeChanged+=Moved;
            Moved();
        }
        internal void Control(IEntityController driver)
        {
            if(temporary==driver)return;
            temporary=driver;
            if(MotionOwner==null)OnControlChanged(Directed);
        }
        internal void Drive(LuaCast owner,Vector3 velocity)
        {
            if(MotionOwner!=null&&MotionOwner!=owner)
                throw new System.InvalidOperationException("다른 능력이 이미 제어 중입니다");
            spell??=new SkillController();
            bool start=MotionOwner==null;
            spell.owner=owner;
            spell.velocity=Vector3.ClampMagnitude(velocity,7);
            if(start)OnControlChanged(true);
        }
        // Steering stays horizontal. Resolve the vertical command once, before the
        // character controller sweeps the full displacement against the world.
        protected void ApplyVerticalDrive(ref Vector3 step,ref float vertical,float dt)
        {
            if(MotionOwner==null||Vitals.Defeated||Mathf.Abs(spell.velocity.y)<.001f)return;
            step.y=spell.velocity.y*dt;
            vertical=0;
        }
        internal void ReleaseDrive(LuaCast owner)
        {
            if(MotionOwner==null||MotionOwner!=owner)return;
            spell.owner=null;
            OnControlChanged(Directed);
        }
        internal void ClearControl()
        {
            temporary=null;
            if(spell!=null)spell.owner=null;
        }
        internal virtual void OnControlChanged(bool active){}
    }
}
