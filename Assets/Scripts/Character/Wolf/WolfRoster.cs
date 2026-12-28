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
        internal bool watching;
        internal float nextAttack,memory;
        internal Vector3 mark,axis;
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
        readonly Dictionary<Vector3Int,List<WolfMember>> sleeping=new();
        readonly HashSet<Vector2Int> explored=new();
        readonly Dictionary<Vector2Int,Vector3> sites=new();
        readonly HumanMotor player;
        readonly SpellWorld world;
        readonly Expedition expedition;
        float scanAt;
        Vector3 Origin=>expedition?(Vector3)expedition.store.anchor*Grid.Step:zero;
        internal IReadOnlyList<WolfAgent> Active=>active;
        internal int Count=>packs.Count;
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
        }
        void Activate(WolfMember m)
        {
            m.actor=new GameObject("Wolf • "+(m.slot+1)).AddComponent<WolfAgent>();
            m.actor.Setup(player,world,m,Origin);
            active.Add(m.actor);
        }
        static Vector3Int Bucket(Vector3 point)=>Vector3Int.FloorToInt(point/32);
        void Sleep(WolfMember m)
        {
            var cell=Bucket(m.position);
            if(!sleeping.TryGetValue(cell,out var list))sleeping.Add(cell,list=new());
            list.Add(m);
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
            if(save&&m.hp>0)Sleep(m);
            if(save&&!System.Array.Exists(m.pack.members,x=>x.actor)){
                m.pack.memory=0;
                if(System.Array.TrueForAll(m.pack.members,x=>x.hp<=0))packs.Remove(m.pack);
            }
        }
        internal void Clear()
        {
            while(active.Count>0)Release(active.Count-1,false);
            packs.Clear();sleeping.Clear();explored.Clear();sites.Clear();
        }
        internal void CleanPractice()
        {
            for(int i=active.Count-1;i>=0;i--)if(active[i].Finished)Release(i,false);
        }
        internal void RestartPractice()
        {
            while(active.Count>0)Release(active.Count-1,false);
            foreach(var pack in packs){
                pack.memory=pack.nextAttack=0;
                foreach(var m in pack.members){
                    m.hp=WolfAgent.Life;m.position=m.home;m.yaw=m.initialYaw;
                    Activate(m);
                }
            }
        }
        internal WolfPack Nearest(out float distance)
        {
            WolfPack nearest=null;
            distance=30*30;
            foreach(var a in active){
                var d=(a.transform.position-player.transform.position).sqrMagnitude;
                if(a.Health>0&&d<distance){nearest=a.Member.pack;distance=d;}
            }
            return nearest;
        }
        internal static bool Toggle(WolfPack pack)
        {
            pack.watching=!pack.watching;pack.memory=0;
            foreach(var m in pack.members)if(m.actor)m.actor.OnControlChanged(m.actor.Directed);
            return pack.watching;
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
            if(expedition){
                var store=expedition.store;
                var v=store.Get(store.At(feet+up*.2f));
                if(v.Fluid||v.flame>0)return false;
            }
            return !Physics.CheckCapsule(feet+up*.42f,feet+up*.68f,.36f,world.SpellMask|(1<<6),QueryTriggerInteraction.Ignore);
        }
        bool Place(Vector3 center,Vector3 forward,bool watching)
        {
            if(!Footing(center,out var a))return false;
            Vector3 b=zero,c=zero;
            for(int i=0;i<5;i++){
                var offset=Quaternion.AngleAxis(i*36,up)*Cross(up,forward)*1.85f;
                if(!Footing(a+offset,out b)||!Footing(a-offset,out c)||
                    Physics.Linecast(b+up*.6f,c+up*.6f,1,QueryTriggerInteraction.Ignore))continue;
                var pack=new WolfPack{watching=watching};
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
            if((expedition?active.Count:packs.Count*3)+3>Limit)return "주변 늑대 소환 한도에 도달했습니다";
            if(player.WaitingForGround||!Physics.Raycast(ray,out var hit,30,world.SpellMask,QueryTriggerInteraction.Ignore)
                ||hit.collider.gameObject.layer==4)return "가까운 마른 지면을 조준하세요";
            var dir=ProjectOnPlane(ray.direction,up).normalized;
            if(!Place(hit.point,dir==zero?forward:dir,watching))return "늑대 세 마리가 설 수 있는 넓은 곳을 조준하세요";
            return watching?"늑대 순찰 관찰 시작":"늑대 세 마리 소환";
        }

        // Each 64 m surface square has one seeded den. Only attempt placement
        // at loaded sites outside the immediate combat radius, once per den.
        internal static Vector3 DenPoint(Geology map,int x,int z)
        {
            for(int i=0;i<6;i++){
                int seed=map.Seed+923+i*2;
                var spot=new Vector3(x*64+32+20*Geology.Hash(x,z,seed),0,z*64+32+20*Geology.Hash(x,z,seed+1));
                var at=Grid.Cell(spot);
                var surface=map.Layer(map.Landscape(at.x,at.z),0);
                if(surface.floor<MeadowBasin.Lake+.55f||surface.meadow.rift<3||surface.meadow.trunkRadius>0)continue;
                spot.y=surface.floor;
                return spot;
            }
            return zero;
        }
        void Discover(Vector3 absolute)
        {
            if(active.Count>Limit-3||DepthBands.At(absolute.y)!=DepthZone.Surface)return;
            var map=expedition.store.map;
            int ix=Mathf.FloorToInt(absolute.x/64),iz=Mathf.FloorToInt(absolute.z/64);
            for(int x=ix-1;x<=ix+1;x++)for(int z=iz-1;z<=iz+1;z++){
                var cell=new Vector2Int(x,z);
                if(explored.Contains(cell))continue;
                if(!sites.TryGetValue(cell,out var spot)){
                    if(sites.Count>=64)sites.Clear();
                    sites.Add(cell,spot=DenPoint(map,x,z));
                }
                float d=(spot-absolute).sqrMagnitude;
                if(d<19*19||d>28*28||spot.x*spot.x+spot.z*spot.z<32*32)continue;
                var local=spot-Origin;
                if(!Ready(local))continue;
                if(Place(local,Quaternion.Euler(0,180*Geology.Hash(x,z,map.Seed+925),0)*forward,false)){
                    explored.Add(cell);
                    return;
                }
            }
        }
        internal void Stream(Vector3 local)
        {
            for(int i=active.Count-1;i>=0;i--){
                var a=active[i];
                var p=a.transform.position;
                if(a.Finished||(p-local).sqrMagnitude>36*36||!Ready(p))Release(i,true);
            }
            if(Time.time<scanAt||player.WaitingForGround||player.Suspended)return;
            scanAt=Time.time+.25f;
            if(active.Count>=Limit)return;
            var absolute=local+Origin;
            var center=Bucket(absolute);
            if(sleeping.Count>0)
            for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++){
                var key=center+new Vector3Int(x,y,z);
                if(!sleeping.TryGetValue(key,out var list))continue;
                for(int i=list.Count-1;i>=0&&active.Count<Limit;i--){
                    var m=list[i];
                    if((m.position-absolute).sqrMagnitude>30*30||!Ready(m.position-Origin))continue;
                    list.RemoveAt(i);Activate(m);
                }
                if(list.Count==0)sleeping.Remove(key);
            }
            Discover(absolute);
        }
        internal void Shift(Vector3 delta)
        {
            foreach(var a in active){
                a.Shift(delta);
                var pack=a.Member.pack;
                foreach(var m in pack.members)if(m.actor){
                    if(m.actor==a)pack.mark+=delta;
                    break;
                }
            }
            scanAt=0;
        }
        internal void Write(BinaryWriter w)
        {
            void Point(Vector3 p){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
            w.Write(Format);w.Write(explored.Count);
            foreach(var key in explored){w.Write(key.x);w.Write(key.y);}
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
        internal void Read(BinaryReader r)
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
            for(int i=0;i<sites;i++)explored.Add(new Vector2Int(r.ReadInt32(),r.ReadInt32()));
            int count=r.ReadInt32();
            if(count<0||count*97L!=Remaining())throw new InvalidDataException("Invalid wolf pack count");
            for(int i=0;i<count;i++){
                var pack=new WolfPack{watching=r.ReadBoolean()};
                packs.Add(pack);
                foreach(var m in pack.members){
                    m.home=Point();m.position=Point();m.yaw=Number();
                    m.hp=Mathf.Clamp(r.ReadInt32(),0,WolfAgent.Life);
                    if(m.hp>0)Sleep(m);
                }
            }
        }
    }
}
