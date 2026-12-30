using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand
{
    public enum DamageCause : byte { Unknown, GoblinSwing, GoblinSmash, GoblinLeap, GoblinStone, Fire, GoblinKnife, GoblinSpear, GoblinSling, GoblinRoots, GoblinCharge, GoblinHammer, WolfBite }

    [System.Serializable]
    public struct EntityStats
    {
        public float maxHealth, maxStamina, flightSeconds;
        public float sprintCostPerSecond, dashCost, staminaPerSecond, recoveryDelay;
        public float flightRecovery, flightDrain;

        public static EntityStats Default => new EntityStats {
            maxHealth=100, maxStamina=100, flightSeconds=3.5f,
            sprintCostPerSecond=14, dashCost=24, staminaPerSecond=23, recoveryDelay=.7f,
            flightRecovery=2.94f, flightDrain=1
        };

        internal void Add(EntityStats delta)
        {
            maxHealth+=delta.maxHealth;
            maxStamina+=delta.maxStamina;
            flightSeconds+=delta.flightSeconds;
            sprintCostPerSecond+=delta.sprintCostPerSecond;
            dashCost+=delta.dashCost;
            staminaPerSecond+=delta.staminaPerSecond;
            recoveryDelay+=delta.recoveryDelay;
            flightRecovery+=delta.flightRecovery;
            flightDrain+=delta.flightDrain;
        }

        internal void Validate()
        {
            maxHealth=Max(1,maxHealth);
            maxStamina=Max(0,maxStamina);
            flightSeconds=Max(0,flightSeconds);
            sprintCostPerSecond=Max(0,sprintCostPerSecond);
            dashCost=Max(0,dashCost);
            staminaPerSecond=Max(0,staminaPerSecond);
            recoveryDelay=Max(0,recoveryDelay);
            flightRecovery=Max(0,flightRecovery);
            flightDrain=Max(0,flightDrain);
        }
    }

    public sealed class EntityVitals
    {
        Dictionary<string,EntityStats> modifiers;
        EntityStats baseline;
        float wait;
        bool exhausted;
        public EntityStats Stats { get; private set; }
        internal event System.Action LifeChanged;
        float health;
        public float Health {
            get=>health;
            private set{
                bool before=Defeated;
                health=value;
                if(before!=Defeated)LifeChanged?.Invoke();
            }
        }
        public float Stamina { get; private set; }
        public float Flight { get; private set; }
        public bool Defeated=>Health<=0;
        public DamageCause FatalHit {get;private set;}
        public string DeathReason=>FatalHit switch {
            DamageCause.GoblinSwing=>"고블린이 휘두른 몽둥이에 맞아 사망했습니다.",
            DamageCause.GoblinSmash=>"고블린의 내려찍기에 당했습니다.",
            DamageCause.GoblinLeap=>"고블린의 도약 공격에 당했습니다.",
            DamageCause.GoblinStone=>"고블린이 던진 돌에 맞아 사망했습니다.",
            DamageCause.GoblinKnife=>"고블린 척후병의 단검에 당했습니다.",
            DamageCause.GoblinSpear=>"고블린 방패병의 창에 찔려 사망했습니다.",
            DamageCause.GoblinSling=>"고블린 투척병의 돌에 맞아 사망했습니다.",
            DamageCause.GoblinRoots=>"고블린 주술사가 불러낸 가시에 찔려 사망했습니다.",
            DamageCause.GoblinCharge=>"고블린 우두머리의 돌진에 치여 사망했습니다.",
            DamageCause.GoblinHammer=>"고블린 우두머리의 망치에 맞아 사망했습니다.",
            DamageCause.WolfBite=>"늑대에게 물려 사망했습니다.",
            DamageCause.Fire=>"불에 타 사망했습니다.",
            _=>"체력을 모두 잃었습니다."
        };
        public bool CanDash=>Stats.maxStamina>0&&!Defeated && Stamina>=Stats.dashCost;

        public EntityVitals(EntityStats stats){SetBase(stats);Refill();}
        public void SetBase(EntityStats stats){baseline=stats;Rebuild();}

        // Re-applying the same source replaces its contribution. Removing a buff
        // recomputes from base values and never grants a free refill.
        public void SetModifier(string source,EntityStats delta){(modifiers??=new())[source]=delta;Rebuild();}
        public void RemoveModifier(string source){if(modifiers?.Remove(source)==true)Rebuild();}
        void Rebuild()
        {
            var next=baseline;
            if(modifiers!=null)foreach(var bonus in modifiers.Values)next.Add(bonus);
            next.Validate();
            Stats=next;
            Health=Min(Health,next.maxHealth);
            Stamina=Min(Stamina,next.maxStamina);
            Flight=Min(Flight,next.flightSeconds);
            wait=Min(wait,next.recoveryDelay);
        }

        public void Refill()
        {
            FatalHit=DamageCause.Unknown;
            Health=Stats.maxHealth;
            Stamina=Stats.maxStamina;
            Flight=Stats.flightSeconds;
            wait=0;exhausted=false;
        }
        internal void RestoreHealth(float amount)=>Health=Clamp(amount,0,Stats.maxHealth);
        public void Heal(float amount)
        {
            if(!Defeated&&amount>0)Health=Min(Stats.maxHealth,Health+amount);
        }
        public void Damage(float amount,DamageCause cause=DamageCause.Unknown)
        {
            if(Defeated||!(amount>0))return;
            Health=Max(0,Health-amount);
            if(Defeated)FatalHit=cause;
        }
        internal void AdjustStamina(float amount){
            if(amount<0)Spend(Min(Stamina,-amount));
            else if(!Defeated)Stamina=Min(Stats.maxStamina,Stamina+amount);
        }
        public bool Spend(float cost)
        {
            if(Defeated||!(cost>=0&&Stamina>=cost))return false;
            if(cost>0){
                Stamina-=cost;
                wait=Stats.recoveryDelay;
                if(Stamina<=0)exhausted=true;
            }
            return true;
        }
        internal bool Run(bool requested,float dt)
        {
            if(Defeated)return false;
            if(requested&&!exhausted&&Stats.sprintCostPerSecond>0){
                float cost=Stats.sprintCostPerSecond*dt;
                bool enough=Stamina>=cost;
                Spend(Min(cost,Stamina));
                return enough;
            }
            float rest=Max(0,dt-wait);
            wait=Max(0,wait-dt);
            Stamina=Min(Stats.maxStamina,Stamina+rest*Stats.staminaPerSecond);
            if(Stamina>=Stats.maxStamina*.2f)exhausted=false;
            return requested&&Stats.sprintCostPerSecond==0;
        }
        internal bool Lift(bool requested,bool grounded,bool limited,float dt)
        {
            if(Defeated)return false;
            if(requested&&(!limited||Flight>0||Stats.flightDrain==0)){
                if(limited)Flight=Max(0,Flight-dt*Stats.flightDrain);
                return true;
            }
            if(grounded)Flight=Min(Stats.flightSeconds,Flight+Stats.flightRecovery*dt);
            return false;
        }

        // Optional tail after the motion and loose-body records of a world save.
        const int Format=0x56495431;
        internal void Write(BinaryWriter w)
        {
            w.Write(Format);w.Write(Health);w.Write(Stamina);w.Write(Flight);
            w.Write(wait);w.Write(exhausted);
            if(Defeated)w.Write((byte)FatalHit);
        }
        internal void Read(BinaryReader r)
        {
            if(r.BaseStream.Position==r.BaseStream.Length){Refill();return;}
            if(r.ReadInt32()!=Format)throw new InvalidDataException("Unknown player resource format");
            float Value(float max){
                float value=r.ReadSingle();
                if(!float.IsFinite(value))throw new InvalidDataException("Invalid player resource");
                return Clamp(value,0,max);
            }
            Health=Value(Stats.maxHealth);
            Stamina=Value(Stats.maxStamina);
            Flight=Value(Stats.flightSeconds);
            wait=Value(Stats.recoveryDelay);
            exhausted=r.ReadBoolean();
            FatalHit=Defeated&&r.BaseStream.Position<r.BaseStream.Length?(DamageCause)r.ReadByte():DamageCause.Unknown;
        }
    }
}
