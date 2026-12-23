#if UNITY_EDITOR
using System;
using Boxsand.Frontier;
using Boxsand.Magic;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    internal sealed partial class CavernStream
    {
        // Read only the streamed scene, including what the mesh jobs actually emitted.
        internal bool FindGlow(GlowKind kind,Vector3 near,out Vector3 point)
        {
            float best=float.MinValue;
            point=default;
            foreach(var slot in order)foreach(var glow in slot.lights){
                if(glow.kind!=kind)continue;
                var target=(Vector3)(slot.id*N-data.anchor)*Step+glow.local;
                float distance=(target-near).magnitude;
                if(distance>=22)continue;
                float size=Physics.Raycast(target,Vector3.down,out var hit,4,1)?hit.distance:0;
                float score=size-distance*.047f;
                if(score<=best)continue;
                point=target;
                best=score;
            }
            return best>float.MinValue;
        }
    }
}

public sealed partial class MatterProbe
{
    bool checkingSites;
    int siteVisit,siteFrames;
    bool checkingCold;
    readonly (SiteKind kind,int level)[] landmarks={
        (SiteKind.Lodge,0),(SiteKind.Camp,0),(SiteKind.Mine,1),(SiteKind.Bridge,0),
        (SiteKind.Lodge,4),(SiteKind.Quarry,8),(SiteKind.Forge,11),
        (SiteKind.Well,0),(SiteKind.TimberYard,0),(SiteKind.Fishery,0),(SiteKind.Shelter,1),
        (SiteKind.Nursery,4),(SiteKind.Hoist,8),(SiteKind.Boiler,11)
    };
    Outpost site;
    Vector3Int destroyed,lavaCell,doused;
    void ProbeWick(Outpost plan)
    {
        var db=cavern.store;
        var sim=cavern.matter;
        foreach(var pair in plan.blocks){
            if(!Outpost.HasWick(pair.Value))continue;
            var p=pair.Key;
            var above=p+Vector3Int.up;
            var point=db.Local(p);
            var label=plan.kind+" "+pair.Value;
            var cell=db.Get(p);
            Check(cell.fixture&&cell.flame>0&&cell.heat>=200,"hot fixture "+label);
            if(db.Get(above).Solid)continue;
            if(pair.Value==Part.Fire&&plan.kind==SiteKind.Camp){
                db.Put(above,Voxel.Stone(Medium.Wood));
                sim.StepMatter();
                Check(db.Get(above).flame>0,"campfire lights timber");
                db.Put(above,default);
                var oil=Voxel.Liquid(Medium.Oil,800);oil.hold=.5f;
                db.Put(above,oil);sim.StepMatter();
                Check(db.Get(above).flame>0,"open fire ignites spilled oil");
                db.Put(above,default);
                db.Put(above,Voxel.Stone(Medium.Ice));
                sim.StepMatter();
                Check(db.Get(above).Fluid&&db.Get(above).kind==Medium.Water&&db.Get(p).flame==0,"ice melts on the hearth and douses embers");
                db.Put(above,default);
                sim.Contact(point,Vector3.down,new Inscription(Rune.Alter){process=Process.Ignite,radius=.3f});
                doused=p;
            }
            var water=Voxel.Liquid(Medium.Water,1000);water.hold=1;
            db.Put(above,water);
            sim.StepMatter();
            Check(db.Get(p).Solid&&db.Get(p).flame==0&&db.Get(p).heat<50,"water extinguishes "+label);
            db.Put(above,default);
            sim.Contact(point,Vector3.down,new Inscription(Rune.Alter){process=Process.Ignite,radius=.3f});
            Check(db.Get(p).flame>0&&db.Get(p).heat>=200,"relit "+label);
            sim.Contact(point,Vector3.down,new Inscription(Rune.Alter){process=Process.Cool,radius=.3f,degrees=-30});
            Check(db.Get(p).flame==0&&db.Get(p).heat<0,"cold extinguishes "+label);
        }
    }
    void InspectGarden(GlowKind kind,Vector3 near)
    {
        bool found=cavern.stream.FindGlow(kind,near,out var p);
        Check(found,"streamed "+kind);
        if(!found)return;
        string key=kind.ToString();
        Shot(key,p+new Vector3(3,1,-4),p,53);
        Shot(key+"B",p+new Vector3(-3,.6f,-3),p,54);
        Shot(key+"C",p+new Vector3(2,.7f,3),p,58);
        Shot(key+"D",p+new Vector3(-4,1.5f,4),p,52);
    }
    void WalkAcross(Vector3 centre,Vector3 forward)
    {
        var body=walker.GetComponent<CharacterController>();
        foreach(int sign in new[]{-1,1}){
            var dir=forward*sign;
            walker.Relocate(centre-dir*9.4f+Vector3.up*2);
            for(int j=0;j<48;j++)body.Move(Vector3.down*.12f);
            bool grounded=true;
            for(int j=0;j<205;j++){
                body.Move(dir*.1f-Vector3.up*.046f);
                var delta=walker.transform.position-centre;
                if(Mathf.Abs(Vector3.Dot(delta,dir))<6&&delta.y<.15f)grounded=false;
            }
            float distance=Vector3.Dot(walker.transform.position-centre,dir);
            Check(grounded&&distance>8.8f,"cross bridge direction "+sign+" reached "+distance);
        }
    }
    bool ProbeLava(WorldStore db)
    {
        if(siteFrames++==0){
            walker.Relocate(db.Local(lavaCell)+Vector3.up*3);
            return false;
        }
        if(siteFrames>900)throw new Exception("lava stream stalled");
        if(siteFrames<20||cavern.stream.Pending>0)return false;
        var centre=db.Local(lavaCell);
        walker.Relocate(centre+Vector3.right*13-Vector3.forward*12);
        InspectGarden(GlowKind.Vent,centre);
        Shot("Pool",centre+new Vector3(5,4,-7),centre,61);
        Shot("PoolB",centre+new Vector3(-7,3,3),centre,58);
        Shot("PoolC",centre+new Vector3(1,6,9),centre,60);
        Shot("PoolD",centre+new Vector3(-3,2,-4),centre+Vector3.up,67);
        var water=Voxel.Liquid(Medium.Water,1000);
        water.hold=1;
        db.Put(lavaCell+Vector3Int.up,water);
        cavern.matter.StepMatter();
        Check(db.Get(lavaCell).Solid&&db.Get(lavaCell).kind==Medium.Rock&&
            db.Get(lavaCell+Vector3Int.up).kind==Medium.Steam,"natural lava quenched to stone and steam");
        portal.LeaveWorld();portal.EnterWorld(depthSlot);
        Check(cavern.store.Get(doused).fixture&&cavern.store.Get(doused).flame==0,"camp stays cold on reload");
        Check(!cavern.store.Get(destroyed).Solid,"site damage persists through streaming and reload");
        walker.Suspended=false;
        portal.LeaveWorld();
        return true;
    }
    Outpost LocateSite(Geology map,int level,SiteKind kind)
    {
        for(int ring=0;ring<=15;ring++)
        for(int x=-ring;x<=ring;x++)for(int z=-ring;z<=ring;z++){
            if(Math.Max(Math.Abs(x),Math.Abs(z))!=ring)continue;
            var plan=map.sites.At(new Vector3Int(x*128,0,z*128),level);
            if(plan.blocks.Count>0&&plan.kind==kind)return plan;
        }
        return null;
    }
    bool ProbeSites()
    {
        if(siteFrames==0&&siteVisit==0){
            portal.EnterWorld(depthSlot);walker.Suspended=true;
            var map=cavern.store.map;
            int lava=0,best=0;
            for(int x=-100;x<100;x+=2)for(int z=-100;z<100;z+=2){
                var cell=new Vector3Int(x*Units,(DepthBands.Centre(11)-12)*Units-1,z*Units);
                var fluid=map.Terrain(cell);
                if(!fluid.Fluid||fluid.kind!=Medium.Lava||fluid.heat<=1000)continue;
                lava++;
                int score=0;
                for(int i=-10;i<=10;i+=2)for(int j=-10;j<=10;j+=2)
                    if(map.Terrain(cell+new Vector3Int(i,0,j)).kind==Medium.Lava)score++;
                if(score>best){lavaCell=cell;best=score;}
            }
            Check(lava>20,"natural hot lava samples "+lava+" pool "+Center(lavaCell));
            var previous=new Geology(map.Seed,landmarks:false);
            Check(previous.sites==null&&previous.Terrain(lavaCell).Fluid&&
                previous.Terrain(lavaCell).kind==Medium.Water,"previous generation retains water and no sites");
        }
        var db=cavern.store;
        if(checkingCold){
            if(++siteFrames>650)throw new Exception("camp light stream timeout");
            if(siteFrames<15||cavern.stream.Pending>0)return false;
            var hearth=db.Local(doused);
            bool visible=cavern.stream.FindGlow(GlowKind.Camp,hearth,out var glow)&&(hearth-glow).sqrMagnitude<1;
            Check(!visible,"extinguished hearth no longer emits light");
            var centrePoint=db.Local(site.origin);
            Shot("Doused",centrePoint+(Vector3)site.right*2.5f+Vector3.up*1.52f-(Vector3)site.forward*4.3f,
                centrePoint+Vector3.up*.19f,55);
            checkingCold=false;
            siteFrames=0;siteVisit++;
            return false;
        }
        if(siteVisit==landmarks.Length)return ProbeWaterSites()&&ProbeLava(db);
        var (kind,layer)=landmarks[siteVisit];
        if(siteFrames++==0){
            site=LocateSite(db.map,layer,kind);
            Check(site!=null,"found "+kind+" layer "+layer);
            if(site==null){siteVisit++;siteFrames=0;return false;}
            walker.Relocate(db.Local(site.origin)-(Vector3)site.forward*5+Vector3.up*1.1f);
            return false;
        }
        if(siteFrames>850)throw new Exception("landmark stream stalled");
        if(siteFrames<12||cavern.stream.Pending>0)return false;
        var duplicate=new Geology(db.map.Seed).sites.At(site.origin,layer);
        bool solid=true,same=duplicate.kind==kind&&duplicate.blocks.Count==site.blocks.Count;
        foreach(var pair in site.blocks){
            var cell=db.Get(pair.Key);
            if(!duplicate.blocks.TryGetValue(pair.Key,out var piece)||piece!=pair.Value)same=false;
            if(!cell.Solid||cell.kind!=Outpost.Material(pair.Value))solid=false;
        }
        var centre=db.Local(site.origin);
        var name=kind.ToString()+layer;
        Check(same,"same seed placement "+name);
        Check(solid,$"site {name} base {Center(site.origin)} count {site.blocks.Count} forward {site.forward}");
        Check((kind is SiteKind.Well or SiteKind.TimberYard||cavern.stream.LightCount>0)&&cavern.stream.LightCount<=8,"bounded light count "+name);
        Vector3 View(float x,float y,float z)=>centre+(Vector3)site.right*x+Vector3.up*y+(Vector3)site.forward*z;
        float h=kind==SiteKind.Lodge?2:1;
        if(Physics.Raycast(View(kind==SiteKind.Bridge?0:-4.2f,5,kind==SiteKind.Bridge?3:-3),Vector3.down,out var floor,14,1))
            walker.Relocate(floor.point+Vector3.up*.03f);
        if(kind==SiteKind.Camp)Shot("Hearth",View(2.5f,1.52f,-4.3f),View(0,.19f,0),55);
        Shot(name,View(6,3.3f,-9),View(0,h,0),52);
        Shot(name+"B",View(-5,2.3f,-8),View(0,h,0),57);
        Shot(name+"C",View(4,5,9),View(0,h,0),58);
        Shot(name+"D",View(-1,2,-6.6f),View(0,h,1),65);
        if((int)kind>=(int)SiteKind.Well){
            h=kind==SiteKind.Hoist?2:kind==SiteKind.Boiler?1.7f:.82f;
            Shot(name+"E",View(3.6f,2.42f,-5.6f),View(0,h,0),54);
            Shot(name+"F",View(-3.2f,1.7f,-5.6f),View(0,h,0),56);
        }
        if(kind is SiteKind.Camp or SiteKind.Lodge or SiteKind.Forge or SiteKind.Boiler)ProbeWick(site);
        if(kind==SiteKind.Lodge&&layer==4)InspectGarden(GlowKind.Spore,centre);
        if(kind==SiteKind.Quarry&&layer==8)InspectGarden(GlowKind.Quartz,centre);
        if(siteVisit==0){
            destroyed=site.origin+site.right*4-site.forward*3+Vector3Int.up*2;
            var point=db.Local(destroyed);
            Check(db.Get(destroyed).kind==Medium.Wood&&Physics.Raycast(point-(Vector3)site.forward*.9f,site.forward,1.25f,1),"lodge timber collision");
            cavern.matter.Blast(point,1.25f,Aspect.Arcane);
            Check(!db.Get(destroyed).Solid,"spell breaks lodge timber");
        }
        siteFrames=0;
        if(kind==SiteKind.Camp){checkingCold=true;return false;}
        if(kind==SiteKind.Bridge)WalkAcross(centre,site.forward);
        siteVisit++;
        return false;
    }
}
#endif
