using System.Collections.Generic;
using System.IO;
using Boxsand.Frontier;
using Boxsand.Magic;
using Grid=Boxsand.Frontier.Grid;
using UnityEngine;
using static UnityEngine.Vector3;

namespace Boxsand
{
    internal sealed class GrazerMember
    {
        internal GrazerHerd herd;
        internal int slot,hp;
        internal Vector3 position,home;
        internal float yaw;
        internal HerbivoreAgent actor;
        internal void Died()
        {
            if(hp<=0)return;
            hp=0;
            if(!herd.Summoned&&herd.roster!=null)herd.Loss(herd.roster.elapsed);
        }
        internal void Capture(Vector3 origin)
        {
            if(!actor)return;
            position=actor.transform.position+origin;
            yaw=actor.transform.eulerAngles.y;
            hp=actor.Health;
        }
    }

    internal sealed class GrazerHerd
    {
        internal readonly GrazerMember[] members=new GrazerMember[2];
        internal readonly bool rabbit;
        internal readonly Vector2Int key;
        internal readonly GrazerRoster roster;
        // A 40 m patch uses far fewer than 32 bits per axis even at the
        // edge of the voxel grid. Reserve one column for developer summons.
        internal bool Summoned=>key.x==int.MinValue;
        internal int Life=>rabbit?12:42;
        internal bool watching;
        internal PackSight sight;
        internal double refillAt;
        internal bool away;
        internal GrazerHerd(Vector2Int key,bool rabbit,GrazerRoster roster=null)
        {
            this.key=key;this.rabbit=rabbit;this.roster=roster;
            for(int i=0;i<members.Length;i++)members[i]=new GrazerMember{herd=this,slot=i,hp=Life};
        }
        internal Habitats.Recovery recovery;
        internal void Loss(double now)
        {
            if(members[0].hp>0||members[1].hp>0)return;
            refillAt=now+(rabbit?480:900);
            away=false;
        }
    }

    internal sealed class GrazerRoster
    {
        const int Limit=6,Format=0x47525A01,Span=40;
        readonly Dictionary<Vector2Int,GrazerHerd> herds=new();
        readonly Dictionary<Vector2Int,(Vector3 point,bool rabbit)> sites=new();
        readonly Dictionary<Vector2Int,float> retry=new();
        readonly List<HerbivoreAgent> active=new(Limit);
        internal readonly DormantIndex<GrazerMember> sleeping;
        readonly HumanMotor player;
        readonly SpellWorld spells;
        readonly Expedition expedition;
        internal IReadOnlyList<HerbivoreAgent> Active=>active;
        int nextSummon;
        internal int Count=>herds.Count;
        internal int Alive{
            get{
                int n=0;
                foreach(var a in active)if(a.Health>0)n++;
                return n;
            }
        }
        Vector3 Origin=>expedition?(Vector3)expedition.store.anchor*Grid.Step:zero;
        float scanAt;
        internal double elapsed;
        internal GrazerRoster(HumanMotor hero,SpellWorld world,Expedition expedition=null)
        {
            player=hero;spells=world;this.expedition=expedition;
            sleeping=new(Limit,Ready,Activate);
        }
        bool Ready(Vector3 p)=>!expedition||expedition.stream.Ready(p)&&expedition.stream.Ready(p+up*1.8f)&&expedition.stream.Ready(p+down*.6f);
        void Activate(GrazerMember m)
        {
            m.actor=new GameObject(m.herd.rabbit?"Rabbit":"Deer").AddComponent<HerbivoreAgent>();
            m.actor.Setup(player,spells,m,Origin);
            active.Add(m.actor);
        }
        void Release(int i,bool save)
        {
            var actor=active[i];
            var m=actor.Member;
            if(save)m.Capture(Origin);
            actor.gameObject.SetActive(false);
            Object.Destroy(actor.gameObject);
            active.RemoveAt(i);m.actor=null;
            if(!m.herd.members[1-m.slot].actor)m.herd.sight.Clear();
            if(!save)return;
            if(m.hp>0)sleeping.Add(m,m.position);
            else if(m.herd.Summoned){
                var mate=m.herd.members[1-m.slot];
                if(!mate.actor&&mate.hp<=0)herds.Remove(m.herd.key);
            }
        }
        internal void CleanPractice()
        {
            for(int i=active.Count-1;i>=0;i--)if(active[i].Finished)Release(i,false);
        }
        internal void RestartPractice()
        {
            while(active.Count>0)Release(active.Count-1,false);
            foreach(var h in herds.Values)foreach(var m in h.members){
                m.position=m.home;m.hp=h.Life;
                Activate(m);
            }
        }
        internal void Clear()
        {
            while(active.Count>0)Release(active.Count-1,false);
            sleeping.Clear();sites.Clear();retry.Clear();herds.Clear();nextSummon=0;
        }
        internal void Shift(Vector3 delta)
        {
            foreach(var a in active)a.Shift(delta);
            scanAt=0;
        }

        // One draw per patch. More species divide the same occupancy budget.
        internal static (Vector3 point,bool rabbit) Meadow(Geology map,Vector2Int cell)
        {
            int x=cell.x,z=cell.y;
            float Draw(int salt)=>Geology.Hash(x,z,map.Seed+salt);
            var point=new Vector3(x*Span+20+6*Draw(1351),0,z*Span+20+6*Draw(1352));
            if(point.sqrMagnitude<32*32)return default;
            var at=Grid.Cell(point);
            var surface=map.Layer(map.Landscape(at.x,at.z),0);
            var land=surface.meadow;
            if(surface.floor<MeadowBasin.Lake+.65f||land.rift<3||land.trunkRadius>0||land.rock>.57f||
                land.moisture>.74f&&surface.floor<MeadowBasin.Lake+2.6f)return default;
            bool forest=land.woodland>.42f,dry=land.moisture<.29f;
            if((Draw(1353)+1)*.5f>=(dry?.25f:forest?.55f:.65f))return default;
            point.y=surface.floor;
            return (point,dry||Draw(1354)>(forest?.35f:-.15f));
        }
        bool Footing(Vector3 p,bool rabbit,out Vector3 feet,bool summoned=false)
        {
            feet=zero;
            if(!Ready(p)||!Physics.Raycast(p+up*1.45f,down,out var h,3,spells.SpellMask,QueryTriggerInteraction.Ignore)
                ||h.normal.y<.78f||h.collider is CharacterController||h.collider.gameObject.layer==4)return false;
            feet=h.point+up*.045f;
            if(!Ready(feet)||(feet-player.transform.position).sqrMagnitude<2.25f)return false;
            if(expedition){
                if(!summoned&&!expedition.Hidden(feet,rabbit?.55f:2.2f))return false;
                if(!expedition.SafeGround(feet,rabbit?.5f:1.8f))return false;
            }else if(ProjectOnPlane(feet,up).sqrMagnitude>12.5f*12.5f)return false;
            float radius=rabbit?.2f:.37f;
            return !Physics.CheckCapsule(feet+up*(radius+.06f),feet+up*(rabbit?.39f:1.7f),radius,
                spells.SpellMask|(1<<6),QueryTriggerInteraction.Ignore);
        }
        internal string Summon(Ray ray,bool rabbit,bool watch)
        {
            if((expedition?active.Count:Count*2)+2>Limit||expedition&&expedition.FreeSlots<2)
                return "주변 초식동물 소환 한도에 도달했습니다";
            if(player.WaitingForGround||!Physics.Raycast(ray,out var hit,30,spells.SpellMask,QueryTriggerInteraction.Ignore)||
                hit.collider is CharacterController||hit.collider.gameObject.layer==4||!Footing(hit.point,rabbit,out var a,true))
                return "가까운 마른 지면을 조준하세요";
            var dir=ProjectOnPlane(ray.direction,up).normalized;
            if(dir==zero)dir=forward;
            for(int i=0;i<6;i++){
                var offset=Quaternion.AngleAxis(60*i,up)*Cross(up,dir)*(rabbit?1.15f:2.25f);
                if(!Footing(a+offset,rabbit,out var b,true))continue;
                Vector2Int key;
                do key=new Vector2Int(int.MinValue,nextSummon++);while(herds.ContainsKey(key));
                herds.Remove(key);
            Add(key,rabbit,a,b,Quaternion.LookRotation(-dir).eulerAngles.y,watch);
                if(!expedition)player.Dueling=true;
                return (rabbit?"토끼":"사슴")+(watch?" 두 마리 관찰 시작":" 두 마리 소환");
            }
            return "두 마리가 설 수 있는 넓은 곳을 조준하세요";
        }
        void Add(Vector2Int key,bool rabbit,Vector3 a,Vector3 b,float yaw,bool watch)
        {
            var herd=new GrazerHerd(key,rabbit,this){watching=watch};
            herds.Add(key,herd);
            foreach(var m in herd.members){
                m.position=m.home=(m.slot==0?a:b)+Origin;
                m.yaw=yaw+m.slot*125;
                Activate(m);
            }
        }
        bool Place(Vector2Int key,Vector3 p,bool rabbit)
        {
            if(!Footing(p,rabbit,out var a))return false;
            var offset=Quaternion.Euler(0,Geology.Hash(key.x,key.y,expedition.store.map.Seed+1355)*180,0)*right*(rabbit?1.15f:2.25f);
            if(!Footing(a+offset,rabbit,out var b)&&!Footing(a-offset,rabbit,out b))return false;
            herds.Remove(key);
            Add(key,rabbit,a,b,Quaternion.LookRotation(offset).eulerAngles.y,false);
            return true;
        }
        void Discover(Vector3 absolute,int free)
        {
            if(DepthBands.At(absolute.y)!=DepthZone.Surface)return;
            int ix=Mathf.FloorToInt(absolute.x/Span),iz=Mathf.FloorToInt(absolute.z/Span);
            for(int x=ix-1;x<=ix+1;x++)for(int z=iz-1;z<=iz+1;z++){
                var key=new Vector2Int(x,z);
                if(!sites.TryGetValue(key,out var site)){
                    if(sites.Count>=64){sites.Clear();retry.Clear();}
                    sites.Add(key,site=Meadow(expedition.store.map,key));
                }
                if(site.point==zero)continue;
                var point=site.point;
                if(herds.TryGetValue(key,out var herd)){
                    if(herd.refillAt<=0)continue;
                    var last=Habitats.Horizontal(herd.members[0].home);
                    if((Habitats.Horizontal(absolute)-last).sqrMagnitude>36*36)herd.away=true;
                    if(!herd.away||elapsed<herd.refillAt||herd.members[0].actor||herd.members[1].actor)continue;
                    point=herd.recovery.Next(expedition.store.map,key,Span,last,herd.refillAt,!site.rabbit);
                    if(point==zero){herd.refillAt=elapsed+180;continue;}
                }
                float d=(absolute-point).sqrMagnitude;
                if(free<2||d<19*19||d>28*28||!Ready(point-Origin))continue;
                if(retry.TryGetValue(key,out float until)&&Time.time<until||!expedition.Hidden(point-Origin,site.rabbit?.55f:2.2f))continue;
                if(!expedition.TryPlacement())return;
                retry[key]=Time.time+1.5f;
                var species=site.rabbit?SpeciesProfile.Rabbit:SpeciesProfile.Deer;
                if(!Habitats.CanSpawn(expedition.habitats.Population(point,species),2,herd!=null)){
                    if(herd!=null)herd.refillAt=elapsed+180;
                    else retry[key]=Time.time+30;
                    continue;
                }
                if(!Place(key,point-Origin,site.rabbit)&&herd!=null)herd.refillAt=elapsed+180;
                return;
            }
        }
        internal void Stream(Vector3 local)
        {
            if(!player.Suspended)elapsed+=Time.deltaTime;
            for(int i=active.Count-1;i>=0;i--){
                var a=active[i];
                var p=a.transform.position;
                if(a.Finished||(p-local).sqrMagnitude>36*36||!Ready(p))Release(i,true);
            }
            if(Time.time<scanAt||player.WaitingForGround||player.Suspended)return;
            scanAt=Time.time+.25f;
            int Free()=>Mathf.Min(Limit-active.Count,expedition.FreeSlots);
            sleeping.Wake(local,Origin,Free());
            Discover(local+Origin,Free());
        }
        internal void Write(BinaryWriter w)
        {
            void Point(Vector3 p){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
            foreach(var a in active)a.Member.Capture(Origin);
            w.Write(Format);w.Write(elapsed);w.Write(herds.Count);
            foreach(var h in herds.Values){
                w.Write(h.key.x);w.Write(h.key.y);w.Write(h.rabbit);w.Write(h.watching);
                w.Write(h.refillAt);w.Write(h.away);
                foreach(var m in h.members){Point(m.home);Point(m.position);w.Write(m.yaw);w.Write(m.hp);}
            }
        }
        internal void Read(BinaryReader r)
        {
            long Left()=>r.BaseStream.Length-r.BaseStream.Position;
            if(Left()==0)return;
            if(r.ReadInt32()!=Format)throw new InvalidDataException("Unknown herd format");
            elapsed=r.ReadDouble();
            int count=r.ReadInt32();
            if(!double.IsFinite(elapsed)||elapsed<0||count<0||Left()<83L*count)throw new InvalidDataException("Invalid herd data");
            float Number(){
                float n=r.ReadSingle();
                if(!float.IsFinite(n))throw new InvalidDataException("Invalid herd position");
                return n;
            }
            Vector3 Point()=>new(Number(),Number(),Number());
            for(int i=0;i<count;i++){
                var key=new Vector2Int(r.ReadInt32(),r.ReadInt32());
                var h=new GrazerHerd(key,r.ReadBoolean(),this){watching=r.ReadBoolean(),refillAt=r.ReadDouble(),away=r.ReadBoolean()};
                if(!double.IsFinite(h.refillAt)||h.refillAt<0||!herds.TryAdd(key,h))throw new InvalidDataException("Invalid herd site");
                foreach(var m in h.members){
                    m.home=Point();m.position=Point();m.yaw=Number();m.hp=Mathf.Clamp(r.ReadInt32(),0,h.Life);
                    if(m.hp>0)sleeping.Add(m,m.position);
                }
                if(h.members[0].hp>0||h.members[1].hp>0)h.refillAt=0;
                else if(h.Summoned)herds.Remove(key);
            }
        }
    }
}
