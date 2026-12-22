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
    PlayerMotor walker;
    Vector3Int breach;
    Vector3 savedSpawn;
    int ready;
    bool ProbeCaverns(int t)
    {
        if(t==0){
            testFolder=System.IO.Path.Combine(Application.temporaryCachePath,"Probe-"+Guid.NewGuid().ToString("N"));
            portal=FindFirstObjectByType<RangeGate>();walker=FindFirstObjectByType<SpellCaster>().Motor;
            portal.ToggleWild(testFolder);cavern=portal.expedition;
            Check(portal.Exploring && walker.Exploring,"enter caverns");
        }
        if(t==1600)throw new Exception("Chunk readiness timeout");
        if(ready==0 && (cavern.stream.Pending>0||t<28))return false;
        int k=++ready;
        var data=cavern.store;var sim=cavern.matter;
        if(k==1){
            var p=walker.transform.position;
            Check(walker.Grounded && p.y< -12,"deep spawn "+p+" "+cavern.Stats);
            Shot("Cavern",Camera.main.transform.position,Camera.main.transform.position+Camera.main.transform.forward*9);
            Shot("CavernLake",new Vector3(11,-28,11),new Vector3(2,-31,23));
            Shot("CavernVault",new Vector3(7,-31,12),new Vector3(7,-24,24));
            Shot("CavernFault",new Vector3(3,-20,19),new Vector3(12,-8,34));
            Shot("CavernDescent",new Vector3(-9,-25,22),new Vector3(-17,-46,22));
            bool clear=true;
            for(int i=-112;i<=-70;i++)if(data.Get(new Vector3Int(-30,i,44)).Solid)clear=false;
            Check(clear,"natural passage to second layer");
            Check(data.Get(new Vector3Int(6,-71,46)).Fluid,"natural basin");
            var high=new Vector3Int(10000,180,3000);
            bool air=!data.Get(high).Solid;
            high.y=-1;
            Check(air&&data.Get(high).Solid,"distant surface");
            int y=-48;
            while(!data.Get(new Vector3Int(31,y,16)).Solid && y>-100)y--;
            breach=new Vector3Int(31,y-2,16);
            Check(data.Get(breach).Solid && data.Get(breach+Vector3Int.right).Solid,"rock across seam");
            var spell=new SpellRecipe("test");var blast=spell.Add(Rune.Blast);blast.radius=2;
            FindFirstObjectByType<SpellWorld>().Cast(spell,data.Local(breach),Vector3.down,data.Local(breach));
            Check(!data.Get(breach).Solid && !data.Get(breach+Vector3Int.right).Solid && sim.Debris>0,"blast across seam plus debris");
            // Isolated two-chunk hydraulic fixture, away from the natural pool.
            var a=new Vector3Int(31,-50,12);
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
            sim.Contact(data.Local(new Vector3Int(23,-49,20)),Vector3.forward,barrier);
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
            var pond=data.Local(new Vector3Int(6,-71,46));
            sim.Contact(pond,Vector3.down,new Inscription(Rune.Beam){aspect=Aspect.Storm});
            Check(data.Get(new Vector3Int(7,-71,46)).charge>0,"natural lake charged");
        }
        if(k==22){
            savedSpawn=walker.transform.position;
            cavern.Save();portal.ToggleWild(testFolder);portal.ToggleWild(testFolder);
            Check((walker.transform.position-savedSpawn).sqrMagnitude<.01f&&!cavern.store.Get(breach).Solid,"restore position and edits");
        }
        if(k==26)Check(data.Get(new Vector3Int(7,-71,46)).charge>0,"restore lake charge");
        if(k==32){
            walker.Relocate(new Vector3(-311,21,247));var global=data.At(walker.transform.position);
            cavern.Recenter();
            Check(global==data.At(walker.transform.position) && walker.transform.position.magnitude<30,"origin rebased");
            cavern.stream.Centre(Boxsand.Frontier.Grid.Chunk(global));
            sim.observer=global;
            var remote=new Vector3Int(16,-43,16);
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
            portal.ToggleWild(testFolder,true);
        }
        if(k>72 && cavern.stream.Pending==0){
            var cam=Camera.main;
            Check(walker.Grounded && data.Get(new Vector3Int(4,-70,48)).Fluid,"meadow landing and water "+walker.transform.position);
            Shot("Meadow",cam.transform.position,cam.transform.position+cam.transform.forward*10,cam.fieldOfView);
            Shot("MeadowShore",new Vector3(12,-30,17),new Vector3(1,-31,30));
            Shot("MeadowWide",new Vector3(8,-22,15),new Vector3(5,-30,30));
            Shot("MeadowBank",new Vector3(10,-32.3f,22),new Vector3(2,-30,34));
            int crowns=0;
            foreach(var tip in data.map.tips)if(data.Get(tip).kind==Medium.Wood)crowns++;
            Check(crowns==data.map.tips.Length,"tree connections "+crowns);
            Check(data.map.seed==MeadowBasin.Seed,"separate meadow seed");
            bool clear=true;
            for(int y=-65;y<95;y++)if(data.Get(new Vector3Int(13,y,47)).Solid)clear=false;
            Check(clear,"open skylight");
            bool route=true;
            int previous=-60;
            for(int z=16;z<=44;z++){
                int x=Mathf.FloorToInt(MeadowBasin.Trail(z*.5f+.25f)*2);
                int y=-46;
                while(y>-72 && !data.Get(new Vector3Int(x,y,z)).Solid)y--;
                if(y<=-70 || Mathf.Abs(y-previous)>1)route=false;
                previous=y;
            }
            Check(route,"dry route to shore");
            var bank=new Vector3Int(24,-69,40);
            Check(data.Get(bank).Solid,"meadow bank");
            sim.Blast(data.Local(bank),1.8f,Aspect.Arcane);
            Check(!data.Get(bank).Solid,"meadow bank excavation");
            var tree=new Vector3Int(6,-58,20);
            Check(data.Get(tree).kind==Medium.Wood,"living timber");
            sim.Contact(data.Local(tree),Vector3.down,new Inscription(Rune.Beam){aspect=Aspect.Fire});
            Check(data.Get(tree).flame>0,"meadow tree catches fire");
            portal.ToggleWild(testFolder);
            portal.ToggleWild(testFolder,true);
            Check(cavern.store.Get(tree).flame>0 && !cavern.store.Get(bank).Solid,"meadow save");
            portal.ToggleWild(testFolder);
            portal.ToggleWild(testFolder);
            Check(cavern.store.map.seed==7471 && !cavern.store.Get(breach).Solid,"original cavern edit retained");
            portal.ToggleWild(testFolder);
            return true;
        }
        return false;
    }
}
#endif
