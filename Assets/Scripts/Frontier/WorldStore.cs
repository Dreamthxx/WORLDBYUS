using System;
using System.IO;
using System.Collections.Generic;
using Boxsand.Magic;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    internal struct Voxel
    {
        public Medium kind;
        public short fill,health,heat;
        // Bit zero used to be a serialized bool. Keep page and body record sizes unchanged.
        public byte construction;
        public bool built=> (construction&1)!=0;
        public bool fixture=> (construction&2)!=0;
        public bool flammable,protectedFire;
        public float flame,charge,hold,gravityTime,gravity;
        public Vector3 velocity,remainder;
        public bool Solid=>health>0;
        public bool Fluid=>fill>0 && !Solid;
        public bool Gas=>Fluid && kind is Medium.Steam or Medium.Smoke or Medium.Gas;
        public bool Active=>Fluid||flame>0||charge>0;
        public static Voxel Stone(Medium m,bool built=true)=>new(){kind=m,construction=(byte)(built?1:0),health=(short)Mathf.Max(1,Environment.MatterRules.Get(m).strength),heat=18};
        public static Voxel Liquid(Medium m,int n)=>new(){kind=m,fill=(short)n,heat=(short)(m==Medium.Lava?1180:18)};
    }

    internal sealed class WorldStore
    {
        const int Format=0x42585731;
        internal sealed class Page
        {
            internal Dictionary<Vector3Int,Voxel> edits=new();
            internal bool dirty;
            internal float activeUntil;
            internal readonly HashSet<Vector3Int> boundary=new();
        }
        internal readonly Dictionary<Vector3Int,Page> pages=new();
        readonly string folder;
        internal string Folder=>folder;
        internal readonly Geology map;
        internal Vector3Int anchor;
        internal Action<Vector3Int,bool> Changed;
        internal Action<Vector3Int> Wake;
        internal readonly int[] reservoir=new int[4];
        public WorldStore(string path,int seed=MeadowBasin.Seed):this(WorldSlot.Legacy(path,seed)){}
        internal WorldStore(WorldSlot slot)
        {
            map=new Geology(slot.seed,slot.legacy,slot.shapedCaves,slot.landmarks,slot.settlements,slot.climate,slot.subsurface,slot.anchoredCaves);
            folder=slot.folder;
            Directory.CreateDirectory(folder);
        }
        internal Vector3 Local(Vector3Int p)=>Center(p-anchor);
        internal Vector3Int At(Vector3 p)=>Cell(p)+anchor;
        string PathFor(Vector3Int id)=>Path.Combine(folder,$"{id.x}_{id.y}_{id.z}.bin");
        static void Vec(BinaryWriter w,Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
        static Vector3 Vec(BinaryReader r)=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static void Key(BinaryWriter w,Vector3Int id){w.Write(id.x);w.Write(id.y);w.Write(id.z);}
        static Vector3Int Key(BinaryReader r)=>new(r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
        internal static void Write(BinaryWriter w,Voxel v)
        {
            w.Write((byte)v.kind);w.Write(v.fill);w.Write(v.health);w.Write(v.heat);
            w.Write(v.construction);w.Write(v.flammable);w.Write(v.protectedFire);
            w.Write(v.flame);w.Write(v.charge);w.Write(v.hold);w.Write(v.gravityTime);w.Write(v.gravity);
            Vec(w,v.velocity);Vec(w,v.remainder);
        }
        internal static Voxel Read(BinaryReader r)=>new(){
            kind=(Medium)r.ReadByte(),fill=r.ReadInt16(),health=r.ReadInt16(),heat=r.ReadInt16(),
            construction=r.ReadByte(),flammable=r.ReadBoolean(),protectedFire=r.ReadBoolean(),
            flame=r.ReadSingle(),charge=r.ReadSingle(),hold=r.ReadSingle(),gravityTime=r.ReadSingle(),gravity=r.ReadSingle(),
            velocity=Vec(r),remainder=Vec(r)};
        internal static void Atomic(string path,Action<BinaryWriter> write)
        {
            string tmp=path+".tmp";
            using(var w=new BinaryWriter(File.Create(tmp))){w.Write(Format);write(w);}
            if(!File.Exists(path)){File.Move(tmp,path);return;}
            // Windows may refuse to remove a recently read session file (ERROR_UNABLE_TO_REMOVE_REPLACED).
            // Keep the previous session on disk, as the spell book does. Avoid backups per terrain chunk.
            if(Path.GetFileName(path)!="session.bin"){File.Replace(tmp,path,null);return;}
            for(int attempt=0;;attempt++){
                try{File.Replace(tmp,path,path+".bak");return;}
                catch(IOException ex) when(attempt<3 && (ex.HResult&0xffff) is 32 or 33 or 1175
                    && File.Exists(tmp) && File.Exists(path)){
                    System.Threading.Thread.Sleep(4<<attempt);
                }
            }
        }
        internal static void Verify(BinaryReader r){if(r.ReadInt32()!=Format)throw new InvalidDataException("Unknown cavern format");}
        static bool Edge(Vector3Int p)=>(p.x&31) is 0 or 31 || (p.y&31) is 0 or 31 || (p.z&31) is 0 or 31;
        internal Page Load(Vector3Int id)
        {
            if(pages.TryGetValue(id,out var found))return found;
            var page=new Page();
            string file=PathFor(id);
            if(File.Exists(file))
            {
                using var r=new BinaryReader(File.OpenRead(file));Verify(r);
                int count=r.ReadInt32();
                if(count<0||count>N*N*N)throw new InvalidDataException();
                for(int i=0;i<count;i++){
                    var p=Key(r);
                    if(Chunk(p)!=id)throw new InvalidDataException();
                    page.edits.Add(p,Read(r));
                    if(Edge(p))page.boundary.Add(p);
                }
            }
            pages.Add(id,page);
            foreach(var e in page.edits)if(e.Value.Active)Wake?.Invoke(e.Key);
            return page;
        }
        readonly Vector3Int[] keys=new Vector3Int[16384];
        readonly Voxel[] cache=new Voxel[16384];
        readonly bool[] occupied=new bool[16384];
        internal Voxel Get(Vector3Int p)
        {
            var id=Chunk(p);
            if(!pages.TryGetValue(id,out var page))page=Load(id);
            return page.edits.TryGetValue(p,out var v)?v:Natural(p);
        }
        Voxel Natural(Vector3Int p)
        {
            int index=unchecked((p.x*73856093 ^ p.y*19349663 ^ p.z*83492791)&16383);
            if(!occupied[index] || keys[index]!=p){
                occupied[index]=true;keys[index]=p;cache[index]=map.Natural(p);
            }
            return cache[index];
        }
        internal void Put(Vector3Int p,Voxel v,bool geometry=true,bool wake=true)
        {
            var page=Load(Chunk(p));
            bool terrain=geometry && (v.Solid || Get(p).Solid);
            if(!v.Solid&&!v.Fluid && !Natural(p).Active && !Natural(p).Solid){
                page.edits.Remove(p);
                if(Edge(p))page.boundary.Remove(p);
            }else{
                page.edits[p]=v;
                if(Edge(p))page.boundary.Add(p);
            }
            if(v.Active && (geometry||v.flame>0||v.charge>0||v.velocity.sqrMagnitude>.04f))
                page.activeUntil=Time.time+12;
            page.dirty=true;
            if(geometry)Changed?.Invoke(p,terrain);
            if(wake){
                Wake?.Invoke(p);
                foreach(var face in Faces)Wake?.Invoke(p+face);
            }
        }
        internal void Save(Vector3Int id)
        {
            var page=pages[id];
            if(!page.dirty)return;
            Atomic(PathFor(id),w=>{
                w.Write(page.edits.Count);
                foreach(var e in page.edits){Key(w,e.Key);Write(w,e.Value);}
            });
            page.dirty=false;
        }
        internal void Flush(Vector3 player,Action<BinaryWriter> save)
        {
            foreach(var id in pages.Keys)Save(id);
            Atomic(Path.Combine(folder,"session.bin"),w=>{
                Key(w,anchor);Vec(w,player);
                foreach(int n in reservoir)w.Write(n);
                save(w);
            });
        }
        internal bool Resume(out Vector3 player,Action<BinaryReader> load)
        {
            player=default;
            string f=Path.Combine(folder,"session.bin");
            if(!File.Exists(f))return false;
            using var r=new BinaryReader(File.OpenRead(f));Verify(r);
            anchor=Key(r);player=Vec(r);
            for(int i=0;i<4;i++)reservoir[i]=r.ReadInt32();
            load(r);
            return true;
        }
        // Worker jobs only see immutable input copies, including one cell across seams.
        internal void Snapshot(Vector3Int id,List<KeyValuePair<Vector3Int,Voxel>> copy)
        {
            var start=id*N;
            for(int z=-1;z<=1;z++)for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++)
            {
                var page=Load(id+new Vector3Int(x,y,z));
                if(x==0 && y==0 && z==0){
                    foreach(var edit in page.edits)copy.Add(edit);
                    continue;
                }
                foreach(var key in page.boundary)
                {
                    var p=key-start;
                    if(p.x>=-1&&p.x<=N&&p.y>=-1&&p.y<=N&&p.z>=-1&&p.z<=N)
                        copy.Add(new KeyValuePair<Vector3Int,Voxel>(key,page.edits[key]));
                }
            }
        }
    }
}
