using UnityEngine;
using Boxsand.Magic;

namespace Boxsand
{
    internal abstract class EnemyMotor : EntityMotor
    {
        internal int Health=>Mathf.RoundToInt(Vitals.Health);
        internal int MaxHealth=>Mathf.RoundToInt(Vitals.Stats.maxHealth);
        internal abstract Vector3 BarAnchor {get;}
        internal abstract bool BarVisibleFrom(Vector3 eye);
    }

    // A body keeps its identity, resources and modifiers when its driver changes.
    public abstract class EntityMotor : MonoBehaviour
    {
        internal BodyProfile Profile {get;private set;}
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

        internal void Initialize(BodyProfile model,EntityStats stats,IEntityController driver)
        {
            Profile=model;
            Vitals=new EntityVitals(stats);
            InputDriver=GetComponent<PlayerController>();
            native=driver;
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
            spell.velocity=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(velocity,Vector3.up),7);
            if(start)OnControlChanged(true);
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
