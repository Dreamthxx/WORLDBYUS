using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Vector3;

namespace Boxsand.Frontier
{
    // A shared draw keeps additional hostile species from multiplying encounter density.
    internal sealed class Habitats
    {
        internal enum Group { Empty, Wolves, Patrol, Camp }
        const int Format=0x48414201;
        readonly Expedition field;
        readonly Dictionary<Vector2Int,(Vector3 point,Group group)> candidates=new();
        readonly Dictionary<Vector2Int,Den> occupied=new();
        readonly Dictionary<Vector2Int,float> retry=new();
        float scanAt;
        double Now=>field.grazers.elapsed;
        readonly List<(EntityMotor actor,float distanceSq)> near=new(20);
        internal Habitats(Expedition field)=>this.field=field;

        // Birth checks only. The two indices are disjoint, including during a recenter.
        internal int Population(Vector3 absolute,SpeciesProfile species)
        {
            bool grazer=species==SpeciesProfile.Deer||species==SpeciesProfile.Rabbit;
            if(!grazer&&species!=SpeciesProfile.Wolf&&species!=SpeciesProfile.Goblin)
                throw new System.ArgumentException("Missing population rule",nameof(species));
            float radius=grazer?48:64;
            field.Neighbors.Query(absolute-(Vector3)field.store.anchor*Grid.Step,radius,near);
            int count=0;
            foreach(var (actor,_) in near){
                if(actor.Species!=species||actor.Vitals.Defeated)continue;
                if(actor switch {
                    WolfAgent w=>w.Member.pack.den!=null,
                    GoblinAgent g=>g.Member.pack.den!=null,
                    HerbivoreAgent a=>!a.Member.herd.Summoned,
                    _=>false
                })count++;
            }
            near.Clear();
            if(species==SpeciesProfile.Wolf)return count+field.wolves.sleeping.CountWithin(absolute,radius,static m=>m.pack.den!=null);
            if(species==SpeciesProfile.Goblin)return count+field.goblins.sleeping.CountWithin(absolute,radius,static m=>m.pack.den!=null);
            return count+(species==SpeciesProfile.Rabbit
                ?field.grazers.sleeping.CountWithin(absolute,radius,static m=>!m.herd.Summoned&&m.herd.rabbit)
                :field.grazers.sleeping.CountWithin(absolute,radius,static m=>!m.herd.Summoned&&!m.herd.rabbit));
        }
        internal static bool CanSpawn(int living,int groupSize,bool returning)
            =>living+groupSize<=2*groupSize&&(!returning||living<2);

        // The last home and extinction deadline are already part of the save.
        // Only advance the deadline on a failed recovery window, never on reload.
        internal static Vector3 Alternate(Geology map,Vector2Int key,int span,Vector2 previous,double due,bool avoidDry)
        {
            int salt=unchecked(map.Seed+3019+((int)due)*31);
            float spread=span==40?13:20;
            for(int i=0;i<6;i++){
                var p=new Vector3((key.x+.5f)*span+spread*Geology.Hash(key.x,key.y,salt+i*2),0,
                    (key.y+.5f)*span+spread*Geology.Hash(key.x,key.y,salt+i*2+1));
                if(p.sqrMagnitude<32*32||(Horizontal(p)-previous).sqrMagnitude<100)continue;
                var c=Grid.Cell(p);
                var s=map.Layer(map.Landscape(c.x,c.z),0);
                var land=s.meadow;
                if(avoidDry&&land.moisture<.29f||s.floor<MeadowBasin.Lake+.65f||land.rift<3||land.trunkRadius>0||land.rock>.57f||
                    land.moisture>.74f&&s.floor<MeadowBasin.Lake+2.6f)continue;
                p.y=s.floor;
                return p;
            }
            return zero;
        }

        internal struct Recovery
        {
            double selectedAt;
            Vector3 point;
            internal Vector3 Next(Geology map,Vector2Int key,int span,Vector2 last,double due,bool avoidDry)
            {
                if(selectedAt!=due){
                    selectedAt=due;
                    point=Alternate(map,key,span,last,due,avoidDry);
                }
                return point;
            }
        }
        internal sealed class Den
        {
            internal WolfPack wolves;
            internal GoblinPack goblins;
            internal bool wolf,away,camp;
            internal Recovery recovery;
            internal double due;
            internal Vector2 home;
            readonly Habitats owner;
            internal Den(Habitats owner)=>this.owner=owner;
            internal void Loss()
            {
                double now=owner.Now;
                away=false;
                if(Alive()==0)due=now+(wolf?1200:1800);
                else if(camp&&due==0)due=now+720;
            }
            internal int Alive()
            {
                int n=0;
                if(wolves!=null)foreach(var m in wolves.members){if((m.actor?m.actor.Health:m.hp)>0)n++;}
                if(goblins!=null)foreach(var m in goblins.members){if((m.actor?m.actor.Health:m.hp)>0)n++;}
                return n;
            }
        }

        internal static (Vector3 point,Group group) Plan(Geology map,int x,int z)
        {
            float Draw(int salt)=>(Geology.Hash(x,z,map.Seed+salt)+1)*.5f;
            var post=map.sites?.At(new Vector3Int(x*128+64,0,z*128+64),0);
            if(post!=null&&post.blocks.Count>0&&post.kind==SiteKind.Camp&&Draw(2042)<.7f){
                var at=Grid.Center(post.origin)+(Vector3)post.right*3.6f;
                if(at.x*at.x+at.z*at.z>=32*32)return (at,Group.Camp);
            }
            for(int i=0;i<6;i++){
                int seed=map.Seed+923+i*2;
                var p=new Vector3(x*64+32+18*Geology.Hash(x,z,seed),0,z*64+32+18*Geology.Hash(x,z,seed+1));
                if(p.sqrMagnitude<32*32)continue;
                var cell=Grid.Cell(p);
                var surface=map.Layer(map.Landscape(cell.x,cell.z),0);
                var land=surface.meadow;
                if(surface.floor<MeadowBasin.Lake+.55f||land.rift<3||land.trunkRadius>0||land.rock>.57f||
                    land.moisture>.74f&&surface.floor<MeadowBasin.Lake+2.6f)continue;
                bool forest=land.woodland>.42f,dry=!forest&&land.moisture<.29f;
                if(Draw(2040)>=(forest?.6f:dry?.25f:.4f))return default;
                p.y=surface.floor;
                return (p,dry||Draw(2041)>(forest?.8f:.5f)?Group.Patrol:Group.Wolves);
            }
            return default;
        }
        // The hearth block identifies a camp even when rain has put the fire out.
        internal static bool CampIntact(WorldStore store,Vector2Int key)
        {
            var site=store.map.sites?.At(new Vector3Int(key.x*128+64,0,key.y*128+64),0);
            if(site==null||site.kind!=SiteKind.Camp)return false;
            foreach(var (point,part) in site.blocks){
                if(part!=Part.Fire)continue;
                var v=store.Get(point);
                return v.Solid&&v.built&&v.fixture&&v.kind==Outpost.Material(part);
            }
            return false;
        }

        internal void Stream(Vector3 local)
        {
            if(Time.time<scanAt)return;
            scanAt=Time.time+.25f;
            var origin=(Vector3)field.store.anchor*Grid.Step;
            var absolute=local+origin;
            if(DepthBands.At(absolute.y)!=DepthZone.Surface)return;
            var map=field.store.map;
            int ix=Mathf.FloorToInt(absolute.x/64),iz=Mathf.FloorToInt(absolute.z/64);
            for(int x=ix-1;x<=ix+1;x++)for(int z=iz-1;z<=iz+1;z++){
                var key=new Vector2Int(x,z);
                if(!candidates.TryGetValue(key,out var site)){
                    if(candidates.Count>=64){candidates.Clear();retry.Clear();}
                    candidates.Add(key,site=Plan(map,x,z));
                }
                if(site.group==Group.Empty)continue;
                bool camp=site.group==Group.Camp;
                bool wolf=site.group==Group.Wolves;
                bool refill=false;
                var point=site.point;
                if(occupied.TryGetValue(key,out var den)){
                    if(den.due<=0)continue;
                    if((Horizontal(absolute)-den.home).sqrMagnitude>36*36)den.away=true;
                    if(!den.away||Now<den.due)continue;
                    refill=den.Alive()>0;
                    if(!camp){
                        if(refill)continue;
                        point=den.recovery.Next(map,key,64,den.home,den.due,wolf);
                        if(point==zero){den.due=Now+300;continue;}
                    }
                }
                float d=(point-absolute).sqrMagnitude;
                if(d<19*19||d>28*28||retry.TryGetValue(key,out float until)&&Time.time<until)continue;
                var p=point-origin;
                int need=refill?1:3;
                if(field.FreeSlots<need||!(wolf?field.wolves.HasRoom(need):field.goblins.HasRoom(need))||
                    !field.stream.Ready(p)||!field.Hidden(p,1.35f))continue;
                if(!field.TryPlacement())return;
                retry[key]=Time.time+1.5f;
                if(camp&&!CampIntact(field.store,key))continue;
                if(refill){
                    if(field.goblins.Refill(den.goblins))den.due=den.Alive()==3?0:Now+720;
                    return;
                }
                if(!camp&&!CanSpawn(Population(point,wolf?SpeciesProfile.Wolf:SpeciesProfile.Goblin),3,den!=null)){
                    if(den!=null)den.due=Now+300;
                    else retry[key]=Time.time+30;
                    continue;
                }
                var next=new Den(this){wolf=wolf,camp=camp};
                float yaw=180*Geology.Hash(x,z,map.Seed+925);
                if(wolf){
                    next.wolves=field.wolves.Settle(p,yaw);
                    if(next.wolves==null){if(den!=null)den.due=Now+300;return;}
                    next.wolves.den=next;
                    next.home=Horizontal(next.wolves.members[0].home);
                }else{
                    next.goblins=field.goblins.Settle(p,yaw,site.group==Group.Camp);
                    if(next.goblins==null){if(den!=null&&!camp)den.due=Now+300;return;}
                    next.goblins.den=next;
                    next.home=Horizontal(next.goblins.members[0].home+origin);
                }
                occupied[key]=next;
                return;
            }
        }
        internal static Vector2 Horizontal(Vector3 p)=>new(p.x,p.z);
        internal void Write(BinaryWriter w)
        {
            w.Write(Format);w.Write(occupied.Count);
            foreach(var (key,d) in occupied){
                w.Write(key.x);w.Write(key.y);w.Write(d.wolf);
                w.Write(d.home.x);w.Write(d.home.y);w.Write(d.due);w.Write(d.away);
            }
        }
        internal void Read(BinaryReader r)
        {
            long Left()=>r.BaseStream.Length-r.BaseStream.Position;
            // Prior saves recorded den cells but did not tag individual packs.
            if(Left()==0){
                foreach(var key in field.wolves.legacySites)
                    occupied[key]=new Den(this){wolf=true,due=Now+1200,away=true};
            }else{
                if(r.ReadInt32()!=Format)throw new InvalidDataException("Unknown habitat format");
                int count=r.ReadInt32();
                if(count<0||Left()!=26L*count)throw new InvalidDataException("Invalid habitat count");
                for(int i=0;i<count;i++){
                    var key=new Vector2Int(r.ReadInt32(),r.ReadInt32());
                    var d=new Den(this){wolf=r.ReadBoolean(),home=new Vector2(r.ReadSingle(),r.ReadSingle()),due=r.ReadDouble(),away=r.ReadBoolean()};
                    if(!double.IsFinite(d.due)||d.due<0||!float.IsFinite(d.home.sqrMagnitude)||!occupied.TryAdd(key,d))
                        throw new InvalidDataException("Invalid habitat");
                }
            }
            Den Match(Vector3 home,bool wolf)
            {
                var key=new Vector2Int(Mathf.FloorToInt(home.x/64),Mathf.FloorToInt(home.z/64));
                if(!occupied.TryGetValue(key,out var d)||d.wolf!=wolf||d.wolves!=null||d.goblins!=null)return null;
                if(d.home!=Vector2.zero&&(Horizontal(home)-d.home).sqrMagnitude>.0025f)return null;
                d.home=Horizontal(home);
                return d;
            }
            foreach(var pack in field.wolves.Packs){
                var d=Match(pack.members[0].home,true);
                if(d==null)continue;
                d.wolves=pack;pack.den=d;
                d.due=0; // Older partial-loss timers never refill a wild pack.
            }
            foreach(var pack in field.goblins.Packs){
                var d=Match(pack.members[0].home+pack.origin,false);
                if(d!=null){
                    d.goblins=pack;pack.den=d;
                    d.camp=Plan(field.store.map,Mathf.FloorToInt(d.home.x/64),Mathf.FloorToInt(d.home.y/64)).group==Group.Camp;
                    if(!d.camp)d.due=0;
                }
            }
            field.wolves.legacySites.Clear();
        }
    }
}
