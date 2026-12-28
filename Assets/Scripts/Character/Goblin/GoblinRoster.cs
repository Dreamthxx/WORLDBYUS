using System.Collections.Generic;
using System.IO;
using Boxsand.Frontier;
using Grid=Boxsand.Frontier.Grid;
using Boxsand.Magic;
using UnityEngine;
using static UnityEngine.Vector3;

namespace Boxsand
{
    // One roster per play area. Only nearby, loaded members own Unity objects.
    internal sealed class GoblinRoster
    {
        const int LocalLimit=12,LegacyFormat=0x47424C01,RolesFormat=0x47424C02,Format=0x47424C03;
        const float WakeDistance=DormantIndex<GoblinMember>.WakeRadius,SleepDistance=DormantIndex<GoblinMember>.SleepRadius;
        static readonly GoblinRole[] formation={GoblinRole.Shield,GoblinRole.Scout,GoblinRole.Slinger};
        static readonly GoblinRole[] warband={GoblinRole.Chief,GoblinRole.Scout,GoblinRole.Shield,GoblinRole.Shaman,GoblinRole.Slinger};
        static readonly GoblinRole[] regulars={GoblinRole.Brawler,GoblinRole.Brawler,GoblinRole.Brawler};
        readonly SpellCaster caster;
        readonly SpellWorld world;
        readonly OrbitCamera cameraRig;
        readonly GoblinStats tuning;
        readonly ToonEntity robe;
        readonly Expedition expedition;
        readonly List<GoblinPack> packs=new();
        readonly List<GoblinAgent> active=new(LocalLimit);
        internal readonly DormantIndex<GoblinMember> sleeping;
        Vector3 Origin=>expedition?(Vector3)expedition.store.anchor*Grid.Step:zero;
        internal IReadOnlyList<GoblinAgent> Active=>active;
        internal int Count=>packs.Count;
        internal bool HasRoom(int count)=>active.Count+count<=LocalLimit;
        internal int Reserved{
            get{
                int n=0;
                foreach(var p in packs)if(!Eliminated(p))n+=p.members.Length;
                return n;
            }
        }
        internal IReadOnlyList<GoblinPack> Packs=>packs;
        static readonly GoblinRole[] scouts={GoblinRole.Scout,GoblinRole.Brawler,GoblinRole.Slinger};
        internal GoblinPack Settle(Vector3 point,float yaw,bool camp)
        {
            if(!HasRoom(3))return null;
            var roles=camp?formation:scouts;
            if(!Footing(point,roles[0],out var a)||!expedition.Hidden(a,1.5f))return null;
            for(int i=0;i<5;i++){
                var offset=Quaternion.Euler(0,yaw+i*36,0)*right*1.7f;
                if(!Footing(a+offset,roles[1],out var b)||!Footing(a-offset,roles[2],out var c)||
                    !expedition.Hidden(b,1.5f)||!expedition.Hidden(c,1.5f)||
                    Physics.Linecast(b+up*.62f,c+up*.62f,1,QueryTriggerInteraction.Ignore))continue;
                Add(new[]{a,b,c},yaw,false,roles);
                return packs[^1];
            }
            return null;
        }
        internal bool Refill(GoblinPack pack)
        {
            if(!HasRoom(1))return false;
            foreach(var m in pack.members)if(m.actor&&(m.actor.Sees||m.actor.Directed))return false;
            foreach(var m in pack.members){
                if(m.actor||m.hp>0||!Footing(m.home+pack.origin-Origin,m.role,out var p)||!expedition.Hidden(p,1.5f))continue;
                m.position=p+Origin-pack.origin;m.hp=tuning.Health(m.role);
                Activate(m);
                return true;
            }
            return false;
        }
        internal int Alive {
            get {
                int count=0;
                foreach(var a in active)if(a.Health>0)count++;
                return count;
            }
        }

        internal GoblinRoster(SpellCaster caster,SpellWorld world,OrbitCamera orbit,GoblinStats stats,Expedition expedition=null)
        {
            this.caster=caster;this.world=world;cameraRig=orbit;tuning=stats;
            this.expedition=expedition;
            sleeping=new(LocalLimit,Ready,Activate);
            robe=caster.Motor.GetComponentInChildren<ToonEntity>();
        }

        void Activate(GoblinMember m)
        {
            var host=GoblinRig.Spawn(m.role);
            host.name="Goblin • "+(m.slot+1);
            m.actor=host.gameObject.AddComponent<GoblinAgent>();
            m.actor.Setup(caster.Motor,world,cameraRig,tuning,m,Origin);
            active.Add(m.actor);
        }
        void Add(Vector3[] positions,float yaw,bool watching,GoblinRole[] roles)
        {
            var pack=new GoblinPack(positions.Length,Origin){rosterIndex=packs.Count};
            packs.Add(pack);
            for(int i=0;i<positions.Length;i++){
                var m=pack.members[i];
                m.role=roles[i];
                m.home=m.position=positions[i];
                m.initialYaw=m.yaw=yaw;
                m.watching=watching;m.hp=tuning.Health(m.role);
                Activate(m);
            }
            if(!expedition)caster.Motor.Dueling=true;
        }
#if UNITY_EDITOR
        internal void Solo(Vector3 at)=>Add(new[]{at},137,false,regulars);
#endif

        bool Ready(Vector3 at)=>!expedition||expedition.stream.Ready(at)&&expedition.stream.Ready(at+up*1.2f)
            &&expedition.stream.Ready(at+down*.6f);
        bool Footing(Vector3 point,GoblinRole role,out Vector3 feet)
        {
            feet=zero;
            if(!Physics.Raycast(point+up*1.15f,down,out var floor,2.65f,world.SpellMask,QueryTriggerInteraction.Ignore)
                ||floor.collider.gameObject.layer==4||floor.normal.y<.76f||floor.collider is CharacterController)return false;
            feet=floor.point+up*.065f;
            if(!Ready(feet)||!expedition&&new Vector2(feet.x,feet.z).sqrMagnitude>12.8f*12.8f)return false;
            if((feet-caster.Motor.transform.position).sqrMagnitude<2.25f)return false;
            if(expedition&&!expedition.SafeGround(feet,1.25f))return false;
            float scale=GoblinRig.Size(role);
            float radius=GoblinAgent.Radius(role);
            return !Physics.CheckCapsule(feet+up*((radius+.07f)*scale),feet+up*((1.25f-radius)*scale),radius*scale,world.SpellMask|(1<<6),QueryTriggerInteraction.Ignore);
        }
        internal string Summon(Ray ray,bool watching,bool mixed=true,bool leaders=false)
        {
            var roles=leaders?warband:mixed?formation:regulars;
            int reserved=expedition?active.Count:Reserved;
            if(reserved+roles.Length>LocalLimit||expedition&&expedition.FreeSlots<roles.Length)return expedition?"주변에 고블린이 너무 많습니다":"연습장 소환 한도    개발자 도구에서 무리를 해제하세요";
            if(caster.Motor.WaitingForGround||!Physics.Raycast(ray,out var hit,WakeDistance,world.SpellMask,QueryTriggerInteraction.Ignore)
                ||hit.collider.gameObject.layer==4)return "가까운 마른 지면을 조준하세요";
            var forward=ProjectOnPlane(ray.direction,up).normalized;
            if(forward==zero)forward=caster.Motor.transform.forward;
            var point=hit.point;
            if(hit.normal.y<.76f)point-=forward*.85f;
            var positions=new Vector3[roles.Length];
            if(!Footing(point,roles[0],out positions[0]))return "고블린이 설 수 있는 지면을 조준하세요";
            var right=Cross(up,forward);
            for(int i=1;i<roles.Length;i++){
                bool found=false;
                for(int j=0;j<8;j++){
                    float angle=(j%2==0?1:-1)*((j+1)/2)*36+(i>2?69:18);
                    float sign=i%2==1?-1:1;
                    float spacing=i>2?2.85f:1.5f;
                    var offset=Quaternion.AngleAxis(-angle*sign,up)*right*(sign*spacing);
                    if(!Footing(positions[0]+offset,roles[i],out var next))continue;
                    bool blocked=Mathf.Abs(next.y-positions[0].y)>1.4f;
                    for(int k=1;k<i;k++)blocked|=(next-positions[k]).sqrMagnitude<1.21f;
                    if(blocked)continue;
                    if(Physics.Linecast(positions[0]+up*.65f,next+up*.65f,1,QueryTriggerInteraction.Ignore))continue;
                    positions[i]=next;found=true;break;
                }
                if(!found)return "무리가 설 수 있는 넓은 곳을 조준하세요";
            }
            if(!expedition)packs.RemoveAll(Eliminated);
            Add(positions,Quaternion.LookRotation(-forward).eulerAngles.y,watching,roles);
            return watching?"고블린 순찰 관찰 시작":leaders?"우두머리와 주술사 포함 다섯 마리 소환":"고블린 세 마리 소환";
        }

        static bool Eliminated(GoblinPack pack)
        {
            foreach(var m in pack.members)if(m.actor||m.hp>0)return false;
            return true;
        }
        internal void CleanPractice()
        {
            for(int i=active.Count-1;i>=0;i--){
                var actor=active[i];
                if(!actor.Finished)continue;
                active.RemoveAt(i);
                actor.Member.Capture(Origin);
                actor.Member.Release();
            }
        }
        internal void RestartPractice()
        {
            foreach(var pack in packs){
                pack.Reset();
                for(int i=0;i<pack.members.Length;i++){
                    var m=pack.members[i];
                    m.position=m.home;m.yaw=m.initialYaw;m.hp=tuning.Health(m.role);
                    if(!m.actor)Activate(m);
                    else {m.watching=m.actor.Watching;m.actor.Restart(m,Origin);}
                }
            }
        }
        internal void Clear()
        {
            foreach(var actor in active)actor.Member.Release();
            packs.Clear();active.Clear();sleeping.Clear();scanAt=0;
            if(robe)robe.RevealBehind(0);
        }
        internal void Reveal()
        {
            if(!robe||caster.Motor.Suspended||Time.deltaTime<=0)return;
            float fade=0;
            foreach(var a in active)fade=Mathf.Max(fade,a.Cutaway());
            robe.RevealBehind(fade);
        }

        float scanAt;
        internal void Stream(Vector3 player)
        {
            // Check active feet immediately when a chunk disappears. Dormant
            // members only need a distance check four times per second.
            for(int i=active.Count-1;i>=0;i--){
                var actor=active[i];
                var pos=actor.transform.position;
                if(!actor.Finished&&(pos-player).sqrMagnitude<=SleepDistance*SleepDistance&&Ready(pos))continue;
                active.RemoveAt(i);
                var m=actor.Member;
                m.Capture(Origin);
                m.Release();
                if(m.hp>0)sleeping.Add(m,m.position+m.pack.origin);
                else if(Eliminated(m.pack)){
                    int slot=m.pack.rosterIndex;
                    packs[slot]=packs[^1];
                    packs[slot].rosterIndex=slot;
                    packs.RemoveAt(packs.Count-1);
                }
            }
            if(Time.time<scanAt)return;
            scanAt=Time.time+.25f;
            sleeping.Wake(player,Origin,expedition?Mathf.Min(LocalLimit-active.Count,expedition.FreeSlots):LocalLimit-active.Count);
        }
        internal void Shift(Vector3 delta)
        {
            foreach(var actor in active)actor.Shift(delta);
            scanAt=0;
        }

        // Optional session tail. A missing tail is a pre-pack save.
        internal void Write(BinaryWriter w)
        {
            void Point(Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
            w.Write(Format);w.Write(packs.Count);
            var origin=Origin;
            foreach(var pack in packs){
                // Saves use coordinates relative to the current session origin.
                var offset=pack.origin-origin;
                w.Write((byte)pack.members.Length);
                foreach(var m in pack.members){
                    m.Capture(origin);
                    Point(m.home+offset);Point(m.position+offset);w.Write(m.yaw);w.Write(m.hp);w.Write(m.watching);w.Write((byte)m.role);
                }
            }
        }
        internal void Read(BinaryReader r,bool hasMore=false)
        {
            if(r.BaseStream.Position==r.BaseStream.Length)return;
            int version=r.ReadInt32();
            if(version!=LegacyFormat&&version!=RolesFormat&&version!=Format)throw new InvalidDataException("Unknown goblin format");
            int count=r.ReadInt32();
            int bytesPerMember=version==LegacyFormat?33:34;
            if(count<0||count>65536||count*3*bytesPerMember>r.BaseStream.Length-r.BaseStream.Position)
                throw new InvalidDataException("Invalid goblin count");
            float Number(){
                float n=r.ReadSingle();
                if(!float.IsFinite(n))throw new InvalidDataException("Invalid goblin position");
                return n;
            }
            Vector3 Point()=>new(Number(),Number(),Number());
            for(int p=0;p<count;p++){
                int size=version==Format?r.ReadByte():3;
                if(size!=3&&size!=5)throw new InvalidDataException("Invalid goblin pack size");
                var pack=new GoblinPack(size,Origin){rosterIndex=packs.Count};
                foreach(var m in pack.members){
                    m.home=Point();m.position=Point();m.yaw=Number();
                    int health=r.ReadInt32();m.watching=r.ReadBoolean();
                    if(version!=LegacyFormat)m.role=(GoblinRole)r.ReadByte();
                    if(m.role>(version==Format?GoblinRole.Chief:GoblinRole.Slinger))throw new InvalidDataException("Unknown goblin role");
                    m.hp=Mathf.Clamp(health,0,tuning.Health(m.role));
                    if(m.hp>0)sleeping.Add(m,m.position+pack.origin);
                }
                if(!Eliminated(pack))packs.Add(pack);
            }
            if(!hasMore&&r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Unexpected goblin data");
        }
    }
}
