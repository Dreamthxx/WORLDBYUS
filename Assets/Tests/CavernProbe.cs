#if UNITY_EDITOR
using System;
using Boxsand;
using Boxsand.Environment;
using Boxsand.Magic;
using Boxsand.Frontier;
using UnityEngine;

public sealed partial class MatterProbe
{
    string testFolder;
    RangeGate portal;
    Expedition cavern;
    HumanMotor walker;
    Vector3Int breach;
    Vector3 savedSpawn;
    int ready;
    int burnStart;
    void CheckStreaming(WorldStore data)
    {
        var stream=cavern.stream;
        var focus=Boxsand.Frontier.Grid.Chunk(data.At(walker.transform.position));
        Vector3 Point(Vector3Int offset)=>data.Local((focus+offset)*Boxsand.Frontier.Grid.N);
        int across=0;
        bool matches=true,padded=true;
        for(int z=-4;z<=4;z++)for(int y=-4;y<=4;y++)for(int x=-4;x<=4;x++){
            var off=new Vector3Int(x,y,z);
            bool loaded=stream.Ready(Point(off));
            if(loaded && y==0)across++;
            matches&=loaded==(x*x+z*z+2*y*y<=23);
            if(!loaded)continue;
            var corner=new Vector3Int(Mathf.Abs(x)+1,Mathf.Abs(y)+1,Mathf.Abs(z)+1);
            padded&=CavernStream.KeepPage(corner);
        }
        Check(matches && across==69 && stream.Count==339,$"flattened stream {stream.Count} chunks, horizontal {across}");
        Check(padded && !CavernStream.KeepPage(Vector3Int.up*5),"stream retains snapshot neighbours");
    }
    void CheckMeadow(WorldStore data)
    {
        var cam=Camera.main;
        Check(walker.Grounded && data.Get(new Vector3Int(4,26,48)).Fluid,"meadow landing and water "+walker.transform.position);
        Shot("Meadow",cam.transform.position,cam.transform.position+cam.transform.forward*10,cam.fieldOfView);
        Shot("MeadowShore",new Vector3(12,18,17),new Vector3(1,17,30));
        Shot("MeadowWide",new Vector3(8,26,15),new Vector3(5,18,30));
        Shot("MeadowBank",new Vector3(10,15.7f,22),new Vector3(2,18,34));
        int crowns=0;
        foreach(var site in data.map.Home)if(data.Get(site.tip).kind==Medium.Wood)crowns++;
        Check(crowns==data.map.Home.Length,"tree connections "+crowns);
        bool clear=true;
        for(int y=31;y<95;y++)if(data.Get(new Vector3Int(13,y,47)).Solid)clear=false;
        Check(clear,"open sky");
        bool route=true;
        int previous=36;
        for(int z=16;z<=44;z++){
            int x=Mathf.FloorToInt(MeadowBasin.Trail(z*.5f+.25f)*2);
            int y=50;
            while(y>24 && !data.Get(new Vector3Int(x,y,z)).Solid)y--;
            if(y<=26 || Mathf.Abs(y-previous)>1)route=false;
            previous=y;
        }
        Check(route,"dry route to shore");
    }
    bool ProbeCaverns(int t)
    {
        if(t==0){
            testFolder=System.IO.Path.Combine(Application.temporaryCachePath,"Probe-"+Guid.NewGuid().ToString("N"));
            portal=FindFirstObjectByType<RangeGate>();walker=FindFirstObjectByType<SpellCaster>().Motor;
            portal.ToggleWild(testFolder);cavern=portal.expedition;
            Check(portal.Exploring && walker.Exploring,"enter caverns");
        }
        if(t>=6000)throw new Exception("Chunk readiness timeout");
        if(ready==0 && (cavern.stream.Pending>0||t<28))return false;
        int k=++ready;
        var data=cavern.store;var sim=cavern.matter;
        if(fallFrame>0)return ProbeLooseTerrain();
        if(k==1){
            var p=walker.transform.position;
            Check(walker.Grounded && p.y>13,"surface spawn "+p+" "+cavern.Stats);
            CheckStreaming(data);
            CheckMeadow(data);
            bool clear=true;
            for(int i=-16;i<=26;i++)if(data.Get(new Vector3Int(-30,i,44)).Solid)clear=false;
            Check(clear,"natural passage to first cave");
            var high=new Vector3Int(10000,180,3000);
            bool air=!data.Get(high).Solid;
            high.y=7;
            Check(air&&data.Get(high).Solid,"distant surface");
            int y=48;
            while(!data.Get(new Vector3Int(31,y,16)).Solid && y>0)y--;
            breach=new Vector3Int(31,y-2,16);
            Check(data.Get(breach).Solid && data.Get(breach+Vector3Int.right).Solid,"rock across seam");
            var spell=new SpellRecipe("test");var blast=spell.Add(Rune.Blast);blast.radius=2;
            FindFirstObjectByType<SpellWorld>().Cast(spell,data.Local(breach),Vector3.down,data.Local(breach));
            Check(!data.Get(breach).Solid && !data.Get(breach+Vector3Int.right).Solid && sim.Debris>0,"blast across seam plus debris");
            // Isolated two-chunk hydraulic fixture, away from the natural pool.
            var a=new Vector3Int(31,46,12);
            for(int x=-2;x<=4;x++)for(int z=-1;z<=1;z++)for(int h=-1;h<=2;h++){
                var q=a+new Vector3Int(x,h,z);
                data.Put(q,z!=0||x==-2||x==4||h==-1?Voxel.Stone(Medium.Rock):default);
            }
            data.Put(a,Voxel.Liquid(Medium.Water,1000));
            data.Put(a+Vector3Int.up,Voxel.Liquid(Medium.Water,1000));
            for(int j=0;j<18;j++)sim.StepMatter();
            int sum=0;for(int x=-1;x<=3;x++)for(int h=0;h<=2;h++)sum+=data.Get(a+new Vector3Int(x,h,0)).fill;
            Check(sum==2000 && data.Get(a+Vector3Int.right).fill>0,"liquid crossed seam amount="+sum);
            sim.Charge(a,.5f);
            Check(data.Get(a+Vector3Int.right*2).charge>0,"conduction across seam");
            sim.Contact(data.Local(a),Vector3.down,new Inscription(Rune.Beam){aspect=Aspect.Frost});
            Check(data.Get(a).kind==Medium.Ice,"ice");
            sim.Contact(data.Local(a),Vector3.down,new Inscription(Rune.Beam){aspect=Aspect.Fire});
            Check(data.Get(a).Fluid,"melt ice");
            var wood=a+Vector3Int.up*5;
            data.Put(wood,Voxel.Stone(Medium.Wood));data.Put(wood+Vector3Int.right,Voxel.Stone(Medium.Wood));
            sim.Contact(data.Local(wood),Vector3.down,new Inscription(Rune.Beam){aspect=Aspect.Fire});
            Check(data.Get(wood).flame>0,"burn timber");
            sim.Blast(data.Local(wood),.8f,Aspect.Fire);
            var barrier=new Inscription(Rune.Build){structure=Structure.TimberWall,radius=1};
            sim.Contact(data.Local(new Vector3Int(23,47,20)),Vector3.forward,barrier);
            int timber=0;
            foreach(var page in data.pages.Values)foreach(var cell in page.edits.Values)if(cell.kind==Medium.Wood&&cell.Solid)timber++;
            Check(timber>=10,"cast timber wall "+timber);
            var support=a+Vector3Int.up*7;
            data.Put(support,Voxel.Stone(Medium.Rock));data.Put(support+Vector3Int.up,Voxel.Stone(Medium.Wood));
            sim.Blast(data.Local(support)-Vector3.up*.36f,.8f,Aspect.Arcane);
            for(int j=0;j<9;j++)sim.StepMatter();
            Check(!data.Get(support+Vector3Int.up).Solid,"unsupported structure fell");
        }
        if(k==14){
            var pond=data.Local(new Vector3Int(4,26,48));
            sim.Contact(pond,Vector3.down,new Inscription(Rune.Beam){aspect=Aspect.Storm});
            Check(data.Get(new Vector3Int(5,26,48)).charge>0,"natural lake charged");
        }
        if(k==22){
            savedSpawn=walker.transform.position;
            var v=walker.Vitals;
            v.Refill();v.Damage(17);v.SpendMana(19);v.Spend(24);v.Lift(true,true,1.25f);
            walker.Inventory.Select(2);
            portal.ToggleWild(testFolder);
            Check(v.Health==100&&v.Stamina==100&&v.Mana==100&&walker.Inventory.Selected==0,"practice resources independent of world");
            portal.ToggleWild(testFolder);
            Check(walker.LimitedFlight&&v.Health==83&&Mathf.Abs(v.Stamina-(76-1.25f*45))<.01f&&v.Mana==81&&walker.Inventory.Selected==2,"restore resources with world");
            Check((walker.transform.position-savedSpawn).sqrMagnitude<.01f&&!cavern.store.Get(breach).Solid,"restore position and edits");
        }
        if(k==26)Check(data.Get(new Vector3Int(5,26,48)).charge>0,"restore lake charge");
        if(k==32){
            walker.Relocate(new Vector3(-311,21,247));var global=data.At(walker.transform.position);
            cavern.Recenter();
            Check(global==data.At(walker.transform.position) && walker.transform.position.magnitude<30,"origin rebased");
            cavern.stream.Centre(Boxsand.Frontier.Grid.Chunk(global));
            sim.observer=global;
            var remote=new Vector3Int(16,53,16);
            data.Put(remote,Voxel.Liquid(Medium.Oil,800));
            cavern.stream.Evict();
            Check(cavern.stream.Remote>0 && cavern.stream.Remote<=12,"bounded remote activity");
            for(int i=0;i<56;i++)sim.StepMatter();
            Check(data.Get(remote).fill==0,"remote oil continued falling");
            cavern.stream.Evict(true);
            Check(!data.pages.ContainsKey(Boxsand.Frontier.Grid.Chunk(breach))&&!data.Get(breach).Solid,"unload and restore");
        }
        if(k==44){
            portal.ToggleWild(testFolder);
            Check(!portal.Exploring&&!walker.Exploring&&portal.Inside,"return to range");
            testFolder=System.IO.Path.Combine(testFolder,"Bank");
            portal.ToggleWild(testFolder);
            Check(walker.Vitals.Health==100&&walker.Vitals.Stamina==100&&walker.Vitals.Mana==100,"new world starts full");
        }
        if(k>72 && burnStart==0 && cavern.stream.Pending==0){
            burnStart=k;
            savedSpawn=walker.transform.position;
            walker.Vitals.Damage(99.9f);
            var floor=data.At(savedSpawn)+Vector3Int.down;
            var hot=data.Get(floor);
            hot.flame=5;
            data.Put(floor,hot);
        }
        if(burnStart>0&&k-burnStart==56){
            var lab=FindFirstObjectByType<LabControls>();
            Check(walker.Vitals.FatalHit==DamageCause.Fire&&lab.DeathOpen,"open world fire death and pause");
            lab.Retry();
            Check(portal.Exploring&&data==cavern.store&&walker.Vitals.Health==100&&
                !lab.DeathOpen&&Time.timeScale==1&&Vector3.Distance(savedSpawn,walker.transform.position)<10&&
                data.Get(data.At(walker.transform.position)+Vector3Int.down).flame==0,"respawn in same world on a safe patch");
            var bank=new Vector3Int(24,27,40);
            Check(data.Get(bank).Solid,"meadow bank");
            sim.Blast(data.Local(bank),1.8f,Aspect.Arcane);
            Check(!data.Get(bank).Solid,"meadow bank excavation");
            var tree=new Vector3Int(6,38,20);
            Check(data.Get(tree).kind==Medium.Wood,"living timber");
            sim.Contact(data.Local(tree),Vector3.down,new Inscription(Rune.Beam){aspect=Aspect.Fire});
            Check(data.Get(tree).flame>0,"meadow tree catches fire");
            portal.ToggleWild(testFolder);
            portal.ToggleWild(testFolder);
            Check(cavern.store.Get(tree).flame>0 && !cavern.store.Get(bank).Solid,"meadow save");
            portal.ToggleWild(testFolder);
            testFolder=System.IO.Path.Combine(testFolder,"Collapse");
            portal.ToggleWild(testFolder);
            fallFrame=1;
        }
        return false;
    }
}
#endif
