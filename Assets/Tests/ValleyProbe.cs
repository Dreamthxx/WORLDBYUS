#if UNITY_EDITOR
using Boxsand.Frontier;
using Boxsand.Magic;
using UnityEngine;
using static Boxsand.Frontier.Grid;

public sealed partial class MatterProbe
{
    int visit,settle;
    readonly Vector2Int[] stops={new(0,1),new(-1,0),new(1,0),new(2,0)};
    Vector3Int felled;
    int RegionSignature(Geology map)
    {
        int hash=0;
        foreach(var stop in stops){
            var r=map.Region(stop.x,stop.y);
            foreach(var site in r.grove)hash=unchecked(hash*31+site.tip.GetHashCode());
            for(int i=-20;i<=20;i+=4){
                var c=map.Landscape((int)(r.center.x*Units)+i,(int)(r.center.y*Units));
                hash=unchecked(hash*31+map.Layer(c,0).meadow.bed.GetHashCode());
            }
        }
        return hash;
    }
    void InspectValleys(Geology map)
    {
        int original=RegionSignature(map);
        var alternate=new Geology(1957,climate:false);
        Check(RegionSignature(alternate)!=original && RegionSignature(new Geology(map.Seed,climate:false))==original,
            "seed variation and repeatability");
        int trees=0,missing=0,blocked=0,wet=0,dark=0;
        for(int x=-3;x<=3;x++)for(int z=-3;z<=3;z++){
            var r=map.Region(x,z);
            foreach(var site in r.grove){
                trees++;
                if(map.Natural(site.tip).kind!=Medium.Wood)missing++;
            }
            int cx=(int)(r.center.x*Units),cz=(int)(r.center.y*Units);
            for(int y=60;y<106;y++)if(map.Natural(new Vector3Int(cx,y,cz)).Solid){dark++;break;}
            bool pool=false;
            for(int k=-8;k<=8;k++)if(map.Natural(new Vector3Int(cx+k,26,cz)).Fluid)pool=true;
            if(pool)wet++;
            for(int axis=0;axis<2;axis++)for(int j=-3;j<=3;j++){
                int free=0;
                for(int k=-16;k<=16;k++){
                    var p=new Vector3Int((x*Valley.Span+(axis==0?64+j:8+k))*Units,42,
                        (z*Valley.Span+16+(axis==0?k-7:64+j))*Units);
                    if(!map.Natural(p).Solid&&!map.Natural(p+Vector3Int.up*3).Solid)free++;
                }
                if(free<5)blocked++;
            }
        }
        Check(missing==0 && trees>150,$"generated crowns {trees} missing {missing}");
        Check(blocked==0,"open border galleries blocked="+blocked);
        Check(wet==49 && dark==0,$"49 basins, wet={wet} blocked sky columns={dark}");
        Check(Reachable(map)==49,"continuous flight to all 49 valley interiors");
        Check(Reachable(alternate)==49,"continuous flight to 49 valley interiors on second seed");
    }
    // Flood the air at flight height with a player-sized clearance, through actual rock.
    int Reachable(Geology map)
    {
        const int edge=3*Valley.Span+48,width=edge*2+1;
        var clear=new bool[width,width];
        var reached=new bool[width,width];
        for(int block=0;block<width;block+=32)
        for(int x=0;x<width;x++)for(int z=block;z<Mathf.Min(block+32,width);z++){
            var c=map.Landscape((x-edge)*Units,(z-edge+16)*Units);
            var s=map.Layer(c,0);
            clear[x,z]=Geology.Sample(c,s,19.75f,out _)<-.25f &&
                Geology.Sample(c,s,21.25f,out _)<-.25f;
        }
        var queue=new System.Collections.Generic.Queue<Vector2Int>();
        var start=new Vector2Int(edge+8,edge-8);
        if(!clear[start.x,start.y])return 0;
        reached[start.x,start.y]=true;
        queue.Enqueue(start);
        while(queue.Count>0){
            var p=queue.Dequeue();
            foreach(var d in Faces){
                if(d.y!=0)continue;
                int x=p.x+d.x,z=p.y+d.z;
                if(x<0||x>=width||z<0||z>=width||!clear[x,z]||reached[x,z])continue;
                reached[x,z]=true;queue.Enqueue(new Vector2Int(x,z));
            }
        }
        int count=0;
        for(int x=-3;x<=3;x++)for(int z=-3;z<=3;z++){
            var p=Vector2Int.RoundToInt(map.Region(x,z).center);
            bool found=false;
            for(int i=-3;i<=3;i++)for(int j=-3;j<=3;j++)
                found|=reached[p.x+edge+i,p.y+edge-16+j];
            if(found)count++;
            else Debug.Log($"MAT isolated valley {map.Seed} {x} {z}");
        }
        return count;
    }
    Vector3 View(Valley r,float u,float y,float v)
    {
        var p=r.center+r.side*u+r.along*v;
        return new Vector3(p.x,y,p.y)-(Vector3)cavern.store.anchor*Step;
    }
    bool ProbeValleys()
    {
        if(visit==4)return SurveyTest();
        var data=cavern.store;var map=data.map;
        if(visit==0 && settle==0)InspectValleys(map);
        var stop=stops[visit];
        var region=map.Region(stop.x,stop.y);
        if(settle++==0){
            walker.Relocate(View(region,7,26,-12));
            return false;
        }
        if(settle<32 || cavern.stream.Pending>0)return false;
        string label="Valley"+visit;
        Debug.Log($"MAT {label} {region.Name} center {region.center} trees {region.grove.Length} player {walker.transform.position} anchor {data.anchor}");
        Shot(label,View(region,5,22,-11),View(region,0,20,7),57);
        Shot(label+"Bank",View(region,-7,18,-12),View(region,1,19,8),58);
        Shot(label+"High",View(region,2,30,-12),View(region,0,16,4),60);
        Shot(label+"Reverse",View(region,3,21,10),View(region,1,20,-9),59);
        if(visit==0 && region.grove.Length>0){
            var site=region.grove[0];felled=site.tip;
            var strike=data.Local(felled)-Vector3.up*(site.tree.size*4.6f-1.15f);
            cavern.matter.Blast(strike,1.45f,Aspect.Arcane);
            cavern.matter.StepMatter();
            Check(!data.Get(felled).Solid && cavern.matter.BodyCount>0,"generated trunk detaches");
            cavern.Save();
        }
        if(visit==3){
            CheckStreaming(data);
            Check(data.anchor!=Vector3Int.zero && !data.Get(felled).Solid,"generated edit after rebase and eviction");
            var buried=View(region,0,7,0);
            Check(data.Get(data.At(buried+Vector3.up)).Solid,"buried save fixture");
            walker.Relocate(buried);
            portal.ToggleWild(testFolder);
            portal.ToggleWild(System.IO.Path.Combine(testFolder,"Atlas"));
            Check(!cavern.store.Get(felled).Solid && cavern.matter.BodyCount>0,"generated edit and bodies saved");
            var recovered=walker.transform.position;
            var restored=cavern.store;
            Check(recovered!=buried && restored.map.At(restored.At(recovered)).x==stop.x &&
                !restored.Get(restored.At(recovered+Vector3.up)).Solid &&
                restored.Get(restored.At(buried+Vector3.up)).Solid,"recover obstructed save without excavating rock");
            var alternate=new WorldStore(System.IO.Path.Combine(testFolder,"Atlas"),1957);
            Check(!alternate.Resume(out _,_=>{}),"seed saves isolated");
            portal.ToggleWild(testFolder);
            testFolder=System.IO.Path.Combine(testFolder,"Survey");
            portal.ToggleWild(testFolder);visit++;
            return false;
        }
        visit++;settle=0;
        return false;
    }
}
#endif
