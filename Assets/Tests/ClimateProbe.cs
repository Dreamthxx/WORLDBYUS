#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using Boxsand.Frontier;
using Boxsand.Magic;
using static Boxsand.Frontier.Grid;

public sealed partial class MatterProbe
{
    int landVisit,landFrames;
    bool checkingLand;
    readonly Vector3Int[] fields=new Vector3Int[6];
    readonly string[] labels={"River","Slope","Grass","Pine","Grove","Marsh"};
    void InspectLand(Geology map)
    {
        var legacy=new Geology(map.Seed,climate:false);
        Check(map.climate&&legacy.Region(0,0).home&&!map.Region(0,0).home,"version 4 cache independent of new terrain");
        var start=map.Region(0,0).Landing(map,out _);
        var feet=Cell(start);
        var ground=map.SurfaceField(map.Landscape(feet.x,feet.z));
        Check(map.StartingArea()==Geology.LandscapeName(ground),"climate start "+start+" "+map.StartingArea());
        int trees=0,missing=0,border=0,wetBorders=0,water=0,leaks=0;
        float maxSeam=0;
        int[] species=new int[7];
        var scores=new float[fields.Length];
        Array.Fill(scores,float.MinValue);
        using var file=new BinaryWriter(File.Create("Logs/Landscape.bin"));
        for(int j=-256;j<256;j++)for(int i=-256;i<256;i++){
            int x=i*4,z=j*4;
            var f=map.SurfaceField(map.Landscape(x,z));
            var t=Geology.Air(f,f.bed);
            file.Write(f.bed);file.Write(t);file.Write(f.moisture);file.Write(f.woodland);file.Write(f.rock);
            if(f.bed<13.5f){water++;if(f.rift<2)leaks++;}
            if((x+128)%256==0||(z+96)%256==0){
                int dx=(x+128)%256==0?1:0;
                var other=map.Layer(map.Landscape(x-dx,z-(1-dx)),0);
                var s=map.Layer(map.Landscape(x,z),0);
                maxSeam=Math.Max(maxSeam,Math.Abs(other.floor-s.floor));
                if(other.floor<13.5f&&s.floor<13.5f)wetBorders++;
            }
            if(f.rift<4||f.bed<13.6f)continue;
            void Score(int k,float value){
                value-=.00027f*(Math.Abs(i)+Math.Abs(j));
                if(value<=scores[k])return;
                scores[k]=value;
                fields[k]=new Vector3Int(x,(int)(f.bed*Units),z);
            }
            if(i%3!=0||j%3!=0)continue;
            float rough=0,nearWood=0,nearWater=0,nearCold=0;
            foreach(var d in Faces){
                if(d.y!=0)continue;
                var q=map.SurfaceField(map.Landscape(x+d.x*20,z+d.z*20));
                rough+=Math.Abs(q.bed-f.bed);
                nearWood+=q.woodland;
                if(q.bed<13.5f)nearWater++;
                if(Geology.Air(q,q.bed)<13.5f)nearCold+=q.woodland;
            }
            Score(0,-Math.Abs(f.bank-3)*.23f+f.woodland*.27f+nearWater*.28f-rough*.01f);
            Score(1,f.rock-rough*.014f-Math.Abs(f.bed-39)*.034f);
            Score(2,-Math.Abs(f.woodland-.08f)-Math.Abs(f.bed-19)*.035f+f.soil*.57f-rough*.035f-nearWood*.12f);
            Score(3,f.woodland*.41f+nearCold*.25f-Math.Abs(t-9)*.05f-rough*.013f);
            Score(4,nearWood*.21f+f.woodland*.34f+Math.Min(19,t)*.03f-rough*.022f-nearWater*.25f);
            Score(5,-Math.Abs(f.bank-1)*.24f+f.moisture-f.woodland*.33f+nearWater*.24f-rough*.027f);
        }
        for(int i=-4;i<=4;i++)for(int j=-4;j<=4;j++){
            var r=map.Region(i,j);
            foreach(var tree in r.grove){
                trees++;species[(int)tree.species]++;
                if(map.Terrain(tree.tip).kind!=Medium.Wood)missing++;
                if(Math.Abs(tree.tree.x-r.center.x)>54||Math.Abs(tree.tree.z-r.center.y)>54)border++;
            }
        }
        Check(legacy.Region(0,0).home&&!map.Region(0,0).home,"switch back to new seed after version change");
        Check(trees>240&&missing==0&&border>50,$"climate trees {trees} missing {missing} rim {border}");
        Check(Array.TrueForAll(species,n=>n>0),"tree species "+string.Join(",",species));
        Check(wetBorders>0&&maxSeam<4&&leaks==0,$"stream crossings {wetBorders} wet {water} shaft leaks {leaks} steepest seam {maxSeam}");
        var repeat=new Geology(map.Seed);
        Check(RegionSignature(map)==RegionSignature(repeat)&&RegionSignature(map)!=RegionSignature(legacy),"new groves deterministic after legacy reload");
        int badSeams=0;
        for(int j=-380;j<=380;j+=2){
            foreach(int boundary in new[]{-192,-64,64,192}){
                var c=map.Landscape(boundary*Units,j*Units);
                var edge=map.Layer(c,0).meadow;
                if(edge.bed!=map.SurfaceField(c).bed||edge.moisture!=repeat.Layer(c,0).meadow.moisture)badSeams++;
            }
        }
        Check(badSeams==0,"continuous global height and moisture at tile borders");
        Check(Geology.Air(map.SurfaceField(map.Landscape(0,0)),18)>Geology.Air(map.SurfaceField(map.Landscape(0,0)),42),"altitude cooling");
        foreach(var point in fields){
            var s=map.SurfaceField(map.Landscape(point.x,point.z));
            var cell=point+Vector3Int.down*2;
            Check(map.Terrain(cell).heat==(short)Math.Round(Geology.Air(s,Center(cell).y)),
                $"rock temperature {Center(point)} air {Geology.Air(s,s.bed):0.0} soil {s.moisture:0.00} wood {s.woodland:0.00}");
        }
    }
    float[] oldShadow;
    float[] ReadShadow()
    {
        var texture=Member<RenderTexture>(cavern.stream,"canopy");
        var read=UnityEngine.Rendering.AsyncGPUReadback.Request(texture,0,TextureFormat.RFloat);
        read.WaitForCompletion();
        if(read.hasError)throw new Exception("sun height readback failed");
        return read.GetData<float>().ToArray();
    }
    bool ProbeLand()
    {
        if(landVisit==0&&landFrames==0){
            portal.EnterWorld(depthSlot);walker.Suspended=true;
            InspectLand(cavern.store.map);
        }
        var db=cavern.store;
        var at=fields[landVisit];
        if(landFrames++==0){
            walker.Relocate(db.Local(at)+Vector3.up*1.3f);
            return false;
        }
        if(landFrames>1500)throw new Exception("surface streaming stalled");
        if(landFrames<16||cavern.stream.Pending>0)return false;
        if(oldShadow!=null){
            var next=ReadShadow();
            int removed=0;
            for(int i=0;i<next.Length;i++)if(oldShadow[i]>next[i]+1)removed++;
            Check(removed>40,"felled canopy uncovers shadow samples "+removed);
            oldShadow=null;
            landFrames=0;landVisit++;
            return false;
        }
        var p=db.Local(at);
        if(Physics.Raycast(p+Vector3.up*1.1f,Vector3.down,out var hit,3,1))
            walker.Relocate(hit.point+Vector3.up*.06f);
        for(int i=0;i<6;i++){
            var dir=new Vector3(Mathf.Cos(i*1.0472f),0,Mathf.Sin(i*1.0472f));
            Shot(labels[landVisit]+i,p+dir*8+Vector3.up*4,p-dir*11+Vector3.up*2.7f,63);
            if(i%2==0)Shot(labels[landVisit]+i+"H",p+dir*12+Vector3.up*18,p-dir*8,64);
        }
        if(landVisit==4){
            var near=db.map.At(at);
            foreach(var tree in near.grove){
                if((tree.tip-at).sqrMagnitude>55*55)continue;
                var strike=db.Local(tree.tip)-Vector3.up*(tree.tree.size*4.6f-1.1f);
                oldShadow=ReadShadow();
                cavern.matter.Blast(strike,1.28f,Aspect.Arcane);cavern.matter.StepMatter();
                Check(!db.Get(tree.tip).Solid&&cavern.matter.BodyCount>0,"climate tree detaches with crown");
                return false;
            }
            Check(false,"missing tree for shade test");
        }
        Debug.Log("MAT climate photo "+labels[landVisit]+" "+Center(at));
        landFrames=0;
        if(++landVisit<fields.Length)return false;
        walker.Suspended=false;portal.LeaveWorld();
        return true;
    }
}
#endif
