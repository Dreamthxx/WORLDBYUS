using System.Collections.Generic;
using System.IO;
using Boxsand.Frontier;
using Grid=Boxsand.Frontier.Grid;
using Boxsand.Magic;
using UnityEngine;
using static UnityEngine.Vector3;

namespace Boxsand
{
    internal sealed class WolfPack
    {
        internal readonly WolfMember[] members=new WolfMember[3];
        internal int rosterIndex;
        internal bool watching;
        internal PackSight sight;
        internal Habitats.Den den;
        internal EnemyMotor prey;
        internal float huntAfter;
        internal float memory;
        internal Vector3 mark,witness;
        internal float holdUntil;
        internal bool Knows(Vector3 point,float now)=>now<memory&&(point-witness).sqrMagnitude<=144;
        internal WolfPack()
        {
            for(int i=0;i<3;i++)members[i]=new WolfMember{pack=this,slot=i};
        }
    }

    internal sealed class WolfMember
    {
        internal WolfPack pack;
        internal int slot,hp=WolfAgent.Life;
        internal Vector3 home,position;
        internal float yaw,initialYaw;
        internal WolfAgent actor;
        internal void Capture(Vector3 origin)
        {
            if(!actor)return;
            position=actor.transform.position+origin;
            yaw=actor.transform.eulerAngles.y;
            hp=actor.Health;
        }
    }

    internal sealed class WolfRoster
    {
        const int Limit=6,Format=0x574C4601;
        readonly List<WolfPack> packs=new();
        readonly List<WolfAgent> active=new(Limit);
        internal readonly DormantIndex<WolfMember> sleeping;
        const float SleepDistance=DormantIndex<WolfMember>.SleepRadius;
        internal readonly HashSet<Vector2Int> legacySites=new();
        internal IReadOnlyList<WolfPack> Packs=>packs;
        readonly HumanMotor player;
        readonly SpellWorld world;
        readonly Expedition expedition;
        float scanAt;
        Vector3 Origin=>expedition?(Vector3)expedition.store.anchor*Grid.Step:zero;
        internal IReadOnlyList<WolfAgent> Active=>active;
        internal int Count=>packs.Count;
        internal bool HasRoom(int count)=>active.Count+count<=Limit;
        internal int Alive{
            get{
                int n=0;
                foreach(var a in active)if(a.Health>0)n++;
                return n;
            }
        }
        internal WolfRoster(HumanMotor player,SpellWorld world,Expedition expedition=null)
        {
            this.player=player;this.world=world;this.expedition=expedition;
            sleeping=new(Limit,Ready,Activate);
        }
        void Activate(WolfMember m)
        {
            m.actor=new GameObject("Wolf • "+(m.slot+1)).AddComponent<WolfAgent>();
            m.actor.Setup(player,world,m,Origin);
            active.Add(m.actor);
        }
        void Release(int i,bool save)
        {
            var actor=active[i];
            var m=actor.Member;
            m.Capture(Origin);
            actor.gameObject.SetActive(false);
            Object.Destroy(actor.gameObject);
            active.RemoveAt(i);
            m.actor=null;
            if(save&&m.hp>0)sleeping.Add(m,m.position);
            if(save&&!System.Array.Exists(m.pack.members,x=>x.actor)){
                m.pack.memory=0;m.pack.prey=null;m.pack.sight.Clear();
                if(System.Array.TrueForAll(m.pack.members,x=>x.hp<=0)){
                    int slot=m.pack.rosterIndex;
                    packs[slot]=packs[^1];
                    packs[slot].rosterIndex=slot;
                    packs.RemoveAt(packs.Count-1);
                }
            }
        }
        internal void Clear()
        {
            while(active.Count>0)Release(active.Count-1,false);
            packs.Clear();sleeping.Clear();legacySites.Clear();scanAt=0;
        }
        internal void CleanPractice()
        {
            for(int i=active.Count-1;i>=0;i--)if(active[i].Finished)Release(i,false);
        }
        internal void RestartPractice()
        {
            while(active.Count>0)Release(active.Count-1,false);
            foreach(var pack in packs){
                pack.prey=null;pack.memory=pack.holdUntil=pack.huntAfter=0;pack.sight.Clear();
                foreach(var m in pack.members){
                    m.hp=WolfAgent.Life;m.position=m.home;m.yaw=m.initialYaw;
                    Activate(m);
                }
            }
        }
        bool Ready(Vector3 p)=>!expedition||expedition.stream.Ready(p)&&expedition.stream.Ready(p+up)&&expedition.stream.Ready(p+down*.6f);
        bool Footing(Vector3 p,out Vector3 feet)
        {
            feet=zero;
            if(!Physics.Raycast(p+up*1.45f,down,out var floor,3,world.SpellMask,QueryTriggerInteraction.Ignore)
                ||floor.normal.y<.77f||floor.collider is CharacterController||floor.collider.gameObject.layer==4)return false;
            feet=floor.point+up*.055f;
            if(!Ready(feet)||!expedition&&ProjectOnPlane(feet,up).sqrMagnitude>12.6f*12.6f||
                (feet-player.transform.position).sqrMagnitude<2.56f)return false;
            if(expedition&&!expedition.SafeGround(feet,1f))return false;
            return !Physics.CheckCapsule(feet+up*.42f,feet+up*.68f,.36f,world.SpellMask|(1<<6),QueryTriggerInteraction.Ignore);
        }
        bool Place(Vector3 center,Vector3 forward,bool watching,bool natural=false)
        {
            if(!Footing(center,out var a))return false;
            Vector3 b=zero,c=zero;
            for(int i=0;i<5;i++){
                var side=Quaternion.AngleAxis(i*36,up)*Cross(up,forward);
                var along=Cross(side,up);
                if(!Footing(a+side*1.85f+along*.95f,out b)||!Footing(a-side*1.6f+along*.32f,out c)||
                    Physics.Linecast(b+up*.6f,c+up*.6f,1,QueryTriggerInteraction.Ignore))continue;
                if(natural&&(!expedition.Hidden(a,1.2f)||!expedition.Hidden(b,1.2f)||!expedition.Hidden(c,1.2f)))continue;
                var pack=new WolfPack{rosterIndex=packs.Count,watching=watching};
                packs.Add(pack);
                foreach(var m in pack.members){
                    m.position=m.home=(m.slot==0?a:m.slot==1?b:c)+Origin;
                    m.yaw=m.initialYaw=Quaternion.LookRotation(-forward).eulerAngles.y;
                    Activate(m);
                }
                if(!expedition)player.Dueling=true;
                return true;
            }
            return false;
        }
        internal string Summon(Ray ray,bool watching)
        {
            if(!expedition)packs.RemoveAll(p=>System.Array.TrueForAll(p.members,m=>!m.actor&&m.hp==0));
            if((expedition?active.Count:packs.Count*3)+3>Limit||expedition&&expedition.FreeSlots<3)return "주변 늑대 소환 한도에 도달했습니다";
            if(player.WaitingForGround||!Physics.Raycast(ray,out var hit,30,world.SpellMask,QueryTriggerInteraction.Ignore)
                ||hit.collider.gameObject.layer==4)return "가까운 마른 지면을 조준하세요";
            var dir=ProjectOnPlane(ray.direction,up).normalized;
            if(!Place(hit.point,dir==zero?forward:dir,watching))return "늑대 세 마리가 설 수 있는 넓은 곳을 조준하세요";
            return watching?"늑대 순찰 관찰 시작":"늑대 세 마리 소환";
        }

        internal WolfPack Settle(Vector3 point,float yaw)
        {
            if(!HasRoom(3)||!Place(point,Quaternion.Euler(0,yaw,0)*forward,false,true))return null;
            return packs[^1];
        }
        internal void Stream(Vector3 local)
        {
            for(int i=active.Count-1;i>=0;i--){
                var a=active[i];
                var p=a.transform.position;
                if(a.Finished||(p-local).sqrMagnitude>SleepDistance*SleepDistance||!Ready(p))Release(i,true);
            }
            if(Time.time<scanAt||player.WaitingForGround||player.Suspended)return;
            scanAt=Time.time+.25f;
            sleeping.Wake(local,Origin,Mathf.Min(Limit-active.Count,expedition.FreeSlots));
        }
        internal void Shift(Vector3 delta)
        {
            foreach(var a in active){
                a.Shift(delta);
                var pack=a.Member.pack;
                foreach(var m in pack.members)if(m.actor){
                    if(m.actor==a){pack.mark+=delta;pack.witness+=delta;}
                    break;
                }
            }
            scanAt=0;
        }
        internal void Write(BinaryWriter w)
        {
            void Point(Vector3 p){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
            w.Write(Format);w.Write(0); // The optional habitat tail now owns den history.
            int count=0;
            foreach(var a in active)a.Member.Capture(Origin);
            foreach(var pack in packs)if(System.Array.Exists(pack.members,m=>m.hp>0))count++;
            w.Write(count);
            foreach(var pack in packs){
                if(!System.Array.Exists(pack.members,m=>m.hp>0))continue;
                w.Write(pack.watching);
                foreach(var m in pack.members){
                    Point(m.home);Point(m.position);w.Write(m.yaw);w.Write(m.hp);
                }
            }
        }
        internal void Read(BinaryReader r,bool hasMore=false)
        {
            long Remaining()=>r.BaseStream.Length-r.BaseStream.Position;
            if(Remaining()==0)return;
            if(r.ReadInt32()!=Format)throw new InvalidDataException("Unknown wolf format");
            float Number(){
                float n=r.ReadSingle();
                if(!float.IsFinite(n))throw new InvalidDataException("Invalid wolf position");
                return n;
            }
            Vector3 Point()=>new(Number(),Number(),Number());
            int sites=r.ReadInt32();
            if(sites<0||sites>Remaining()/8)throw new InvalidDataException("Invalid den count");
            for(int i=0;i<sites;i++)legacySites.Add(new Vector2Int(r.ReadInt32(),r.ReadInt32()));
            int count=r.ReadInt32();
            if(count<0||count*97L>Remaining()||!hasMore&&count*97L!=Remaining())throw new InvalidDataException("Invalid wolf pack count");
            for(int i=0;i<count;i++){
                var pack=new WolfPack{rosterIndex=packs.Count,watching=r.ReadBoolean()};
                foreach(var m in pack.members){
                    m.home=Point();m.position=Point();m.yaw=Number();
                    m.hp=Mathf.Clamp(r.ReadInt32(),0,WolfAgent.Life);
                    if(m.hp>0)sleeping.Add(m,m.position);
                }
                if(System.Array.Exists(pack.members,m=>m.hp>0))packs.Add(pack);
            }
        }
    }
}
