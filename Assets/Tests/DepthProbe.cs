#if UNITY_EDITOR
using System;
using System.IO;
using Boxsand.Frontier;
using UnityEngine;
using static Boxsand.Frontier.Grid;

public sealed partial class MatterProbe
{
    bool checkingDepth;
    int depthIndex,depthTick;
    readonly int[] depthLevels={1,4,8,11};
    Geology.Chamber chamber;
    Vector3 chamberCentre;
    WorldSlot depthSlot;
    void CheckDepthRules()
    {
        int[] edges={3,-129,-305,-437};
        for(int i=0;i<edges.Length;i++){
            float y=edges[i];
            Check((int)DepthBands.At(y+.25f)==i&&(int)DepthBands.At(y)==i+1&&
                (int)DepthBands.At(y-.25f)==i+1,"depth boundary "+y);
        }
        Check(DepthBands.At(-4200)==DepthZone.Volcanic,"deep region continues");
        var folder=Path.Combine(testFolder,"Depth");
        var library=new WorldLibrary(folder);
        var old=library.Create("older",87421);
        File.WriteAllText(Path.Combine(old.folder,"world.json"),"{\"version\":1,\"seed\":87421,\"name\":\"older\"}");
        var oldMap=new WorldStore(library.Scan(out _)[0]).map;
        File.WriteAllText(Path.Combine(old.folder,"world.json"),"{\"version\":5,\"seed\":87421,\"name\":\"v5\"}");
        var previous=new WorldStore(library.Scan(out _)[0]).map;
        File.WriteAllText(Path.Combine(old.folder,"world.json"),"{\"version\":6,\"seed\":87421,\"name\":\"v6\"}");
        var v6=new WorldStore(library.Scan(out _)[0]).map;
        var newSlot=library.Create("Depth",87421);
        foreach(var slot in library.Scan(out _))if(slot.folder==newSlot.folder)depthSlot=slot;
        var map=new WorldStore(depthSlot).map;
        Check(previous.climate&&!previous.subsurface&&map.subsurface,"version 5 underground preserved");
        Check(v6.subsurface&&!v6.anchoredCaves&&map.anchoredCaves,"saved v6 caves keep original rock profiles");
        CheckRockSupport(map,v6);
        CheckCaveFields(map,previous);
        var other=new Geology(1957);
        int changed=0,rooms=0,legacy=0,blocked=0,leaks=0;
        for(int level=1;level<=14;level++)
        for(int x=-3;x<=3;x++)for(int z=-3;z<=3;z++){
            bool found=map.TryChamber(x,z,level,out var vault);
            if(other.TryChamber(x,z,level,out _)!=found)changed++;
            if(oldMap.TryChamber(x,z,level,out _))legacy++;
            if(!found)continue;
            rooms++;
            float y=DepthBands.Centre(level);
            for(int u=-24;u<=24;u+=4)for(int v=-8;v<=8;v+=4){
                var col=map.Landscape((int)((vault.x+u*vault.cos-v*vault.sin)*Units),
                    (int)((vault.z+u*vault.sin+v*vault.cos)*Units));
                var s=map.Layer(col,level);
                for(int dy=-6;dy<=10;dy+=2)
                    if(Geology.Sample(col,s,y+dy,out _)>=0)blocked++;
                if(s.above>1&&Geology.Sample(col,s,y+21,out _)<0)leaks++;
                if(s.below>1&&Geology.Sample(col,s,y-21,out _)<0)leaks++;
            }
        }
        Check(rooms>180&&rooms<430&&changed>160,$"sparse vaulted chambers {rooms}/686, seed differences {changed}");
        Check(legacy==0,"version 1 retains original caves");
        Check(blocked==0,"clear central spans blocked="+blocked);
        Check(leaks==0,"no new openings between beds "+leaks);
        portal.EnterWorld(depthSlot);
        walker.Suspended=true;
    }
    // Count detached rock components in complete beds across chunk seams.
    // Anything touching the sample boundary may be supported outside the box.
    void CheckRockSupport(Geology current,Geology previous)
    {
        const int width=N*3,height=DepthBands.Height*Units,plane=width*width;
        var cells=new bool[plane*height];
        var queue=new int[cells.Length];
        int islands=0,oldIslands=0,broken=0,columns=0;
        foreach(var map in new[]{previous,current,new Geology(1957)})
        foreach(int level in depthLevels){
            int bottom=(DepthBands.Ceiling(level)-DepthBands.Height)*Units;
            for(int z=0;z<width;z++)for(int x=0;x<width;x++){
                var c=map.Landscape(x-width/2,z-width/2);
                var bed=map.Layer(c,level);
                bool open=false,closed=false;
                for(int y=0;y<height;y++){
                    bool solid=Geology.Sample(c,bed,(bottom+y+.5f)*Step,out _)>=0;
                    cells[x+z*width+y*plane]=solid;
                    if(solid)closed|=open;
                    else{
                        if(closed&&map.anchoredCaves)broken++;
                        open=true;closed=false;
                    }
                }
                if(map.anchoredCaves)columns++;
            }
            for(int start=0;start<cells.Length;start++){
                if(!cells[start])continue;
                int count=0;
                bool boundary=false;
                void Enqueue(int i){
                    if(!cells[i])return;
                    cells[i]=false;queue[count++]=i;
                }
                Enqueue(start);
                for(int j=0;j<count;j++){
                    int i=queue[j],x=i%width,z=i/width%width,y=i/plane;
                    if(x==0||x==width-1||z==0||z==width-1||y==0||y==height-1)boundary=true;
                    if(x>0)Enqueue(i-1);
                    if(x<width-1)Enqueue(i+1);
                    if(z>0)Enqueue(i-width);
                    if(z<width-1)Enqueue(i+width);
                    if(y>0)Enqueue(i-plane);
                    if(y<height-1)Enqueue(i+plane);
                }
                if(!boundary){
                    if(map.anchoredCaves)islands++;
                    else oldIslands++;
                }
            }
        }
        Check(oldIslands>0&&islands==0,$"floating rock components v6 {oldIslands}, new {islands}");
        Check(broken==0,$"continuous cavern spans in {columns} columns, split {broken}");
    }
    readonly Vector3Int[] waterSites=new Vector3Int[3];
    readonly string[] waterNames={"Spring","Aquifer","Rift"};
    int waterVisit,waterFrames;
    bool ProbeWaterSites()
    {
        if(waterVisit==waterSites.Length)return true;
        var at=waterSites[waterVisit];
        var db=cavern.store;
        if(waterFrames++==0){
            walker.Relocate(db.Local(at)+Vector3.up*2.5f);
            return false;
        }
        if(waterFrames>950)throw new Exception("reservoir stream timeout");
        if(waterFrames<18||cavern.stream.Pending>0)return false;
        var p=db.Local(at);
        var name=waterNames[waterVisit];
        Check(cavern.EnvironmentReadout.Contains(waterVisit==0?"온천":waterVisit==1?"습한 굴":"빛 드는 굴"),
            name+" "+Center(at)+" "+cavern.EnvironmentReadout);
        if(waterVisit<2){
            var value=db.Get(at);
            Check(value.Fluid&&value.kind==Boxsand.Magic.Medium.Water&&(value.heat>=40)==(waterVisit==0),
                "streamed "+name+" degrees "+value.heat);
        }
        for(int j=0;j<6;j++){
            var dir=new Vector3(Mathf.Cos(j*1.0472f),0,Mathf.Sin(j*1.0472f));
            Shot(name+j,p+dir*7+Vector3.up*3.6f,p-dir*4+Vector3.up*(waterVisit==2?6:1.3f),64);
        }
        waterFrames=0;waterVisit++;
        return false;
    }
    void CheckCaveFields(Geology map,Geology previous)
    {
        var repeat=new Geology(map.Seed);
        int warm=0,cool=0,hot=0,damp=0,dry=0,lit=0,bad=0,changes=0;
        float shallow=0,deep=0;
        int min=9999,max=0;
        float bestSpring=0,bestCool=0,bestSky=0;
        for(int x=-360;x<=360;x+=4)for(int z=-360;z<=360;z+=4){
            var c=map.Landscape(x*Units,z*Units);
            var a=map.Layer(c,1);
            var b=map.Layer(c,11);
            if(a.cave.sky>.35f)lit++;
            if(a.cave.sky>bestSky&&a.above< -2&&a.wall>9&&a.spire>6&&a.below>4&&a.pond<a.floor){
                bestSky=a.cave.sky;
                waterSites[2]=new Vector3Int(x*Units,(int)Math.Ceiling(a.floor*Units),z*Units);
            }
            if(a.cave.moisture>.72f)damp++;
            if(a.cave.moisture<.29f)dry++;
            shallow+=a.cave.Temperature(-29);deep+=b.cave.Temperature(-469);
            if(x%24==0&&z%24==0){
                if(a.floor!=previous.Layer(c,1).floor)changes++;
                var twin=repeat.Layer(c,1);
                if(a.floor!=twin.floor||a.cave.heat!=twin.cave.heat||
                   a.cave.moisture!=twin.cave.moisture||b.cave.lava!=repeat.Layer(c,11).cave.lava)bad++;
                var cell=new Vector3Int(x*Units,(int)Math.Floor(a.floor*Units)-2,z*Units);
                var voxel=map.Terrain(cell);
                if(voxel.Solid){
                    min=Math.Min(min,(int)voxel.health);max=Math.Max(max,(int)voxel.health);
                    if(voxel.heat!=Math.Round(a.cave.Temperature(Center(cell).y)))bad++;
                }
            }
            foreach(var s in new[]{a,b}){
                if(s.pond<-1000)continue;
                var q=new Vector3Int(x*Units,(int)s.pond*Units-1,z*Units);
                var v=map.Terrain(q);
                if(!v.Fluid)continue;
                if(s.cave.lava){
                    if(v.kind!=Boxsand.Magic.Medium.Lava||v.heat<1000)bad++;
                    hot++;
                }else{
                    if(v.kind!=Boxsand.Magic.Medium.Water||v.heat!=Math.Round(s.cave.waterTemp))bad++;
                    if(s.index==11&&v.heat<30){
                        if(s.pond-s.floor>bestCool&&s.spire>5){bestCool=s.pond-s.floor;waterSites[1]=q;}
                        cool++;
                    }
                    if(s.index==1&&v.heat>=40){
                        if(s.pond-s.floor>bestSpring&&s.spire>5){bestSpring=s.pond-s.floor;waterSites[0]=q;}
                        warm++;
                    }
                }
            }
        }
        Check(warm>0&&cool>0&&hot>cool,$"springs {warm} deep groundwater {cool} lava {hot}");
        Check(dry>500&&damp>500&&lit>0&&deep>shallow*1.6f,$"cave dry {dry} wet {damp} daylight {lit}");
        Check(changes>500&&min<max&&bad==0,$"seeded erosion {changes} strength {min}-{max} mismatches {bad}");
    }
    bool ProbeDepth()
    {
        if(depthIndex==0&&depthTick==0)CheckDepthRules();
        var map=cavern.store.map;
        int layer=depthLevels[depthIndex];
        if(depthTick++==0){
            bool found=false;
            for(int d=0;d<=4&&!found;d++)
            for(int x=-d;x<=d&&!found;x++)for(int z=-d;z<=d&&!found;z++)
                found=map.TryChamber(x,z,layer,out chamber);
            if(!found)throw new Exception("missing chamber fixture");
            chamberCentre=new Vector3((float)chamber.x,DepthBands.Centre(layer),(float)chamber.z);
            walker.Relocate(chamberCentre-(Vector3)cavern.store.anchor*Step);
            return false;
        }
        if(depthTick>700)throw new Exception("chamber stream timeout");
        if(depthTick<15||cavern.stream.Pending!=0)return false;
        var centre=chamberCentre-(Vector3)cavern.store.anchor*Step;
        var along=new Vector3(chamber.cos,0,chamber.sin);
        var across=new Vector3(-chamber.sin,0,chamber.cos);
        var label=DepthBands.OfLevel(layer).Name();
        Check(cavern.EnvironmentReadout.StartsWith(label)&&cavern.EnvironmentReadout.Contains("지열")&&
            !cavern.Stats.Contains("°C")&&Vector3.Distance(centre,walker.transform.position)<.1f,
            $"region {label} near {chamberCentre}, width {2*chamber.length:F0}");
        Check(!Physics.Raycast(centre,along,24,1,QueryTriggerInteraction.Ignore)&&
              !Physics.Raycast(centre,-along,24,1,QueryTriggerInteraction.Ignore),"streamed chamber clear "+layer);
        bool landed=Physics.Raycast(centre,Vector3.down,out var ground,21,1,QueryTriggerInteraction.Ignore);
        if(landed)walker.Relocate(ground.point+Vector3.up*.08f);
        var focus=walker.transform.position+Vector3.up*1.6f;
        Shot("Depth"+layer,focus-across*6+Vector3.up*1.7f,focus+across*20+Vector3.up*5,70);
        Shot("Depth"+layer+"B",focus+across*6+Vector3.up*1.7f,focus-across*20+Vector3.up*4,70);
        Shot("Depth"+layer+"C",focus-along*6+Vector3.up*1.7f,focus+along*16+Vector3.up*3,65);
        Shot("Depth"+layer+"D",focus+along*6+Vector3.up*1.7f,focus-along*15+Vector3.up*4,65);
        depthTick=0;
        if(++depthIndex<depthLevels.Length)return false;
        walker.Suspended=false;
        portal.LeaveWorld();
        portal.EnterWorld(depthSlot);
        Check(cavern.store.At(walker.transform.position).y*Step< -437,"deep save retains absolute depth");
        portal.LeaveWorld();
        return true;
    }
}
#endif
