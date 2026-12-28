#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Boxsand;
using Boxsand.Environment;
using Boxsand.Frontier;
using Boxsand.Magic;
using UnityEngine;
using Grid=Boxsand.Frontier.Grid;
using static UnityEngine.Vector3;

public sealed partial class MatterProbe
{
    void CheckRegionalDensity(Expedition field)
    {
        Check(Habitats.CanSpawn(1,3,true)&&!Habitats.CanSpawn(2,3,true)&&
            Habitats.CanSpawn(3,3,false)&&!Habitats.CanSpawn(4,3,false)&&
            Habitats.CanSpawn(2,2,false)&&!Habitats.CanSpawn(3,2,false)&&!Habitats.CanSpawn(2,2,true),
            "new and returning populations have different thresholds");
        Check(Expedition.RemainingCapacity(6,6,6)==0&&Expedition.RemainingCapacity(9,6,2)==1&&
            Expedition.RemainingCapacity(12,6,6)==0,"total activation cap across all three rosters");
        int wolves=0,patrols=0,rabbits=0,deer=0;
        bool suitable=true;
        var map=field.store.map;
        for(int x=-10;x<10;x++)for(int z=-10;z<10;z++){
            var plan=Habitats.Plan(map,x,z);
            if(plan.group==Habitats.Group.Wolves)wolves++;
            if(plan.group==Habitats.Group.Patrol)patrols++;
            var patch=GrazerRoster.Meadow(map,new Vector2Int(x,z));
            if(patch.point==zero)continue;
            var c=Grid.Cell(patch.point);
            var land=map.Layer(map.Landscape(c.x,c.z),0).meadow;
            suitable&=patch.point.y>=MeadowBasin.Lake+.65f&&land.rock<=.57f&&land.trunkRadius<=0&&
                land.rift>=3&&(patch.rabbit||land.moisture>=.29f);
            if(patch.rabbit)rabbits++;else deer++;
        }
        Check(suitable&&wolves>0&&patrols>0&&rabbits>0&&deer>0,$"400 cells per grid, wolves={wolves}, patrols={patrols}, rabbits={rabbits}, deer={deer}");

        // Recreate the previous binary layout, including a partial pack and an empty den.
        var current=field.wolves;
        try{
            using var bytes=new MemoryStream();
            using var w=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true);
            const int packs=1001;
            w.Write(0x574C4601);w.Write(packs+1);
            for(int i=0;i<=packs;i++){w.Write(-1-i*3);w.Write(1);}
            w.Write(packs);
            for(int i=0;i<packs;i++){
                w.Write(false);
                for(int j=0;j<3;j++){
                    for(int k=0;k<2;k++){w.Write(-32f-i*192+j);w.Write(16f);w.Write(96f);}
                    w.Write(0f);w.Write(j==0?0:43);
                }
            }
            field.wolves=new WolfRoster(walker,spells,field);
            bytes.Position=0;
            using var r=new BinaryReader(bytes,System.Text.Encoding.UTF8,true);
            field.wolves.Read(r,true);
            var migrated=new Habitats(field);
            migrated.Read(r);
            var center=new Vector3(-32,16,96);
            bool matched=field.wolves.Packs.All(p=>p.den!=null&&p.den.due==0&&p.den.Alive()==2);
            Check(matched&&migrated.Population(center,SpeciesProfile.Wolf)==2,"legacy dens match injured sleeping packs exactly once");
            using var next=new MemoryStream();
            using var output=new BinaryWriter(next,System.Text.Encoding.UTF8,true);
            field.wolves.Write(output);migrated.Write(output);
            next.Position=0;
            field.wolves=new WolfRoster(walker,spells,field);
            using var input=new BinaryReader(next);
            field.wolves.Read(input,true);
            var roundtrip=new Habitats(field);
            roundtrip.Read(input);
            var timer=new System.Diagnostics.Stopwatch();
            int total=0;
            roundtrip.Population(center,SpeciesProfile.Wolf);
            timer.Start();
            long start=System.GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<1000;i++)total+=roundtrip.Population(center,SpeciesProfile.Wolf);
            long alloc=System.GC.GetAllocatedBytesForCurrentThread()-start;
            timer.Stop();
            Check(total==2000&&alloc==0&&field.wolves.Count==packs&&field.wolves.sleeping.Count==2*packs,
                $"1000 density checks, 2002 sleepers, {timer.Elapsed.TotalMilliseconds:F2}ms {alloc}B, roundtrip {next.Length}B");
        }finally{field.wolves=current;}
    }

    IEnumerator HabitatTrial()
    {
        portal=FindFirstObjectByType<RangeGate>();
        walker=FindFirstObjectByType<HumanMotor>();
        spells=FindFirstObjectByType<SpellWorld>();
        var orbit=FindFirstObjectByType<OrbitCamera>();
        FindFirstObjectByType<LabControls>().HitPause=false;
        var library=new WorldLibrary(Path.Combine(Application.temporaryCachePath,"HabitatTrial"));
        var slot=library.Create("서식지",1957);
        portal.EnterWorld(slot);
        for(int i=0;i<320&&(walker.WaitingForGround||i<45);i++)yield return null;
        var field=portal.expedition;
        var map=field.store.map;
        Vector3 Origin()=>(Vector3)field.store.anchor*Grid.Step;
        void Visit(Vector3 p){
            var cell=Grid.Cell(p);
            p.y=map.Layer(map.Landscape(cell.x,cell.z),0).floor+1;
            walker.Relocate(p-Origin());
            // Origin shifts reset the camera. Apply the requested viewing direction last.
            if(walker.transform.position.sqrMagnitude>192*192)field.Recenter();
            orbit.ResetView(12,180);
        }
        bool cap=true;
        CheckRegionalDensity(field);
        var sample=walker.transform.position+up*6;
        var tile=field.store.At(sample+up*.15f);
        var originalTile=field.store.Get(tile);
        var liquid=Voxel.Liquid(Medium.Water,100);
        field.store.Put(tile,liquid);
        bool water=!field.SafeGround(sample,1);
        field.store.Put(tile,originalTile);
        var support=tile+Vector3Int.down;
        var originalSupport=field.store.Get(support);
        var burning=Voxel.Stone(Medium.Wood);burning.flame=2;
        field.store.Put(support,burning);
        bool fire=!field.SafeGround(sample,1);
        field.store.Put(support,originalSupport);
        field.store.Put(tile,Voxel.Stone(Medium.Rock));
        bool blocked=!field.SafeGround(sample,1);
        field.store.Put(tile,originalTile);
        Check(water&&fire&&blocked&&field.SafeGround(sample,1),"reject newly flooded, burning or obstructed ground and allow recovery");
        var cam=Camera.main;
        var view=cam.transform.position+cam.transform.forward*2;
        Check(!field.Hidden(view-up*.6f,1.2f)&&field.Hidden(view-cam.transform.forward*4-up*.6f,1.2f),"visible position rejected, behind camera accepted");
        for(int i=0;i<8&&field.grazers.Alive==0;i++){
            var above=walker.transform.position+Quaternion.AngleAxis(45*i,up)*forward*4+up*3;
            portal.SummonGrazers(new Ray(above,down),false,true);
        }
        var manual=field.grazers.Active.FirstOrDefault(a=>a.Member.herd.Summoned);
        Check(manual&&manual.Member.herd.watching,"developer deer in expedition");
        if(manual){
            Check(field.habitats.Population(manual.transform.position+Origin(),SpeciesProfile.Deer)==0,"developer summons do not affect wild density");
            manual.ChangeHealth(-100);
            Check(manual.Member.herd.refillAt==0,"manual loss has no timer");
            portal.LeaveWorld();
            portal.EnterWorld(slot);
            for(int i=0;i<300&&!field.grazers.Active.Any(a=>a.Member.herd.Summoned);i++)yield return null;
            map=field.store.map;
            Check(field.grazers.Active.Count(a=>a.Member.herd.Summoned)==1,"manual survivor saved separately");
        }
        var deerKey=new Vector2Int(-4,-3);
        var patch=GrazerRoster.Meadow(map,deerKey);
        HerbivoreAgent[] Deer()=>field.grazers.Active.Where(a=>a.Member.herd.key==deerKey).ToArray();
        Visit(patch.point+back*23);
        for(int t=0;t<160&&Deer().Length<2;t++)yield return null;
        var pair=Deer();
        Check(pair.Length==2&&!patch.rabbit,"natural deer pair");
        if(pair.Length==2){
            var herd=pair[0].Member.herd;
            Check(field.habitats.Population(patch.point,SpeciesProfile.Deer)>=2,"live deer count before sleep");
            pair[0].ChangeHealth(-100);
            Check(herd.refillAt==0,"no replacement for lost deer");
            Visit(patch.point+back*46);
            for(int t=0;t<180&&Deer().Length>0;t++)yield return null;
            field.grazers.elapsed+=901;
            Check(field.habitats.Population(patch.point,SpeciesProfile.Deer)>=1,"dormant deer counts towards local density");
            Visit(patch.point+back*23);
            for(int t=0;t<100;t++)yield return null;
            Check(Deer().Length==1&&herd.refillAt==0,"deer remains alone");
            foreach(var animal in Deer())animal.ChangeHealth(-100);
            Check(System.Math.Abs(herd.refillAt-field.grazers.elapsed-900)<.01,"deer extinction timer");
            Visit(patch.point+back*46);
            for(int t=0;t<180&&(!herd.away||Deer().Length>0);t++)yield return null;
            for(int i=0;i<5&&Deer().Length==0;i++){
                field.grazers.elapsed=herd.refillAt+1;
                var at=Habitats.Alternate(map,deerKey,40,Habitats.Horizontal(herd.members[0].home),herd.refillAt,true);
                Visit((at==zero?patch.point:at)+back*23);
                for(int t=0;t<140&&Deer().Length<2&&herd.refillAt<=field.grazers.elapsed;t++)yield return null;
            }
            Check(Deer().Length==2&&Distance(Deer()[0].Member.home,patch.point)>=10,"new deer at different home after extinction");
        }
        foreach(var group in new[]{Habitats.Group.Camp,Habitats.Group.Wolves}){
            bool wolf=group==Habitats.Group.Wolves;
            int attempts=0;
            Vector3 point=zero;
            Vector2Int key=default;
            EnemyMotor[] Residents(){
                if(wolf)return field.wolves.Active.Where(a=>a.Member.pack.den!=null&&
                    Distance(a.Member.home,point)<4).Cast<EnemyMotor>().ToArray();
                return field.goblins.Active.Where(a=>a.Member.pack.den!=null&&
                    Distance(a.Member.home+a.Member.pack.origin,point)<4).Cast<EnemyMotor>().ToArray();
            }
            bool found=false;
            // A bounded fixture search. Gameplay visits only the neighbouring cells.
            for(int x=-8;x<=8&&!found&&attempts<6;x++)for(int z=-8;z<=8&&!found&&attempts<6;z++){
                var site=Habitats.Plan(map,x,z);
                if(site.group!=group)continue;
                point=site.point;key=new Vector2Int(x,z);
                var near=point+back*23;
                var c=Grid.Cell(near);
                float floor=map.Layer(map.Landscape(c.x,c.z),0).floor;
                if(floor<MeadowBasin.Lake||Mathf.Abs(point.y-floor)>5)continue;
                attempts++;
                Visit(near);
                for(int t=0;t<125;t++){
                    yield return null;
                    cap&=field.goblins.Active.Count+field.wolves.Active.Count+field.grazers.Active.Count<=18;
                    if(Residents().Length==3){found=true;break;}
                }
                if(!found){
                    var p=point-Origin();
                    Debug.Log($"SITE deferred {group} {key} d={Distance(p,walker.transform.position)} hidden={field.Hidden(p,1.35f)} ready={field.stream.Ready(p)} free={field.FreeSlots}");
                }
            }
            Check(found,$"{group} seeded group of three, attempts={attempts} cell={key}");
            if(!found)continue;
            var members=Residents();
            var den=wolf?((WolfAgent)members[0]).Member.pack.den:((GoblinAgent)members[0]).Member.pack.den;
            var survivor=members[1];
            survivor.ChangeHealth(-3);
            int injured=survivor.Health;
            members[0].ChangeHealth(-1000);
            Check(den.Alive()==2&&(wolf?den.due==0:System.Math.Abs(den.due-field.grazers.elapsed-720)<.01),group+" one casualty timer");
            field.grazers.elapsed+=721;
            for(int t=0;t<15;t++)yield return null;
            Check(den.Alive()==2&&!den.away,group+" no refill beside observer");
            Visit(point+back*46);
            for(int t=0;t<200&&(!wolf&&!den.away||Residents().Length>0);t++)yield return null;
            Check((wolf||den.away)&&Residents().Length==0&&den.Alive()==2,group+" sleeping survivors still count");
            Visit(point+back*23);
            for(int t=0;t<180&&Residents().Length<3;t++)yield return null;
            members=Residents();
            Check(members.Length==(wolf?2:3)&&den.due==0&&members.Any(a=>a.Health==injured),group+" expected survivors and injury");
            if(members.Length!=(wolf?2:3))continue;
            foreach(var a in members)a.ChangeHealth(-1000);
            Check(den.Alive()==0&&System.Math.Abs(den.due-field.grazers.elapsed-(wolf?1200:1800))<.01,group+" extinction timer");
            Visit(point+back*46);
            for(int t=0;t<200&&(!den.away||Residents().Length>0);t++)yield return null;
            Check(den.away,group+" left former den after extinction");
            field.grazers.elapsed=den.due+1;
            if(!wolf){
                var plan=map.sites.At(new Vector3Int(key.x*128+64,0,key.y*128+64),0);
                var hearth=plan.blocks.First(kv=>kv.Value==Part.Fire).Key;
                var original=field.store.Get(hearth);
                original.flame=0;
                field.store.Put(hearth,original);
                Check(Habitats.CampIntact(field.store,key),"doused hearth remains a camp");
                field.store.Put(hearth,default);
                Visit(point+back*23);
                for(int t=0;t<95;t++)yield return null;
                Check(!Habitats.CampIntact(field.store,key)&&Residents().Length==0,"destroyed hearth blocks respawn");
                field.store.Put(hearth,original);
                for(int t=0;t<200&&Residents().Length<3;t++)yield return null;
            }else{
                // A second pack sleeps 40m from the candidate, away from the player.
                var originalRoster=field.wolves;
                var alternative=Habitats.Alternate(map,key,64,den.home,den.due,true);
                var neighbors=new WolfPack{den=new Habitats.Den(field.habitats){wolf=true}};
                field.wolves=new WolfRoster(walker,spells,field);
                try{
                    for(int i=0;i<2;i++){
                        var n=neighbors.members[i];
                        n.home=n.position=alternative+forward*40+right*i;
                        field.wolves.sleeping.Add(n,n.position);
                    }
                    double deadline=den.due;
                    Visit(alternative+back*23);
                    for(int t=0;t<160&&den.due==deadline;t++)yield return null;
                    Check(alternative!=zero&&field.habitats.Population(alternative,SpeciesProfile.Wolf)>=2&&
                        den.due>field.grazers.elapsed&&Residents().Length==0,"two nearby sleepers defer a new wolf pack");
                }finally{
                    field.wolves.Clear();
                    field.wolves=originalRoster;
                }
                for(int i=0;i<5&&Residents().Length==0;i++){
                    field.grazers.elapsed=den.due+1;
                    point=Habitats.Alternate(map,key,64,den.home,den.due,true);
                    Visit((point==zero?Habitats.Plan(map,key.x,key.y).point:point)+back*23);
                    for(int t=0;t<160&&Residents().Length<3&&den.due<=field.grazers.elapsed;t++)yield return null;
                }
                Check(point!=zero&&(Habitats.Horizontal(point)-den.home).magnitude>=10,"wolf recovery moves den");
            }
            Check(Residents().Length==3&&Residents().All(a=>a.Health==a.MaxHealth),group+" one fresh group after extinction");
        }
        Check(cap,"observed active count stays within cap");
        var peak=0;
        var homes=new System.Collections.Generic.HashSet<Vector2Int>();
        int visits=0;
        long memory=System.GC.GetTotalMemory(false);
        for(int j=0;j<24;j++){
            int x=j<12?j:23-j;
            var pos=new Vector3(235+x*213,0,305+x*131);
            Visit(pos);
            for(int tick=0;tick<100&&(walker.WaitingForGround||tick<20);tick++){
                yield return null;
                peak=Mathf.Max(peak,field.wolves.Active.Count+field.goblins.Active.Count+field.grazers.Active.Count);
            }
            if(!walker.WaitingForGround)visits++;
            homes.Clear();
            foreach(var p in field.wolves.Packs)if(p.den!=null)
                cap&=homes.Add(Vector2Int.FloorToInt(p.den.home/64));
            foreach(var p in field.goblins.Packs)if(p.den!=null)
                cap&=homes.Add(Vector2Int.FloorToInt(p.den.home/64));
        }
        int records=field.wolves.Count+field.goblins.Count+field.grazers.Count;
        Check(peak<=18&&cap&&visits>=20,$"24 visits on out-and-back route, loaded={visits}, peak={peak}, groups={records}, managed delta={System.GC.GetTotalMemory(false)-memory}B");
        portal.LeaveWorld();
        library.Delete(slot);
    }
}
#endif
