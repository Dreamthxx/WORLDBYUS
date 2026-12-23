using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    internal sealed partial class CavernStream : IDisposable
    {
        sealed class Tile
        {
            public Mesh mesh;
            int totalIndices,details;
            bool reduced;
            public void Detail(bool far)
            {
                if(details==0||reduced==far||!obj||!obj.activeSelf)return;
                var range=mesh.GetSubMesh(0);
                range.indexCount=totalIndices-(far?details:0);
                mesh.SetSubMesh(0,range,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
                reduced=far;
            }
            public void Scatter(MeadowCover cover,Transform root,Material plants,Vector3 position)
            {
                if(cover.Empty){if(obj)obj.SetActive(false);return;}
                if(!obj){
                    obj=new GameObject("Meadow",typeof(MeshFilter),typeof(MeshRenderer));
                    obj.transform.SetParent(root,false);
                    mesh=new Mesh{name="Meadow patches"};
                    obj.GetComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=obj.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial=plants;
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                obj.transform.position=position;cover.Apply(mesh);obj.SetActive(true);
                totalIndices=(int)mesh.GetIndexCount(0);details=cover.DetailCount;reduced=false;
            }
            public MeshCollider collider;
            public GameObject obj;
            public void Set(RockMesh data,Transform root,Material material,bool liquid,Vector3 position)
            {
                if(data==null||data.indices.Count==0){if(obj)obj.SetActive(false);return;}
                if(!obj)
                {
                    obj=new GameObject(liquid?"Liquid":"Strata",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));
                    obj.transform.SetParent(root,false);
                    if(liquid)obj.layer=4;
                    collider=obj.GetComponent<MeshCollider>();
                    var renderer=obj.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial=material;
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    mesh=new Mesh{name=obj.name};
                    obj.GetComponent<MeshFilter>().sharedMesh=mesh;
                    if(liquid)mesh.MarkDynamic();
                }
                obj.transform.position=position;
                collider.sharedMesh=null;mesh.Clear();
                if(data.points.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(data.points);mesh.SetNormals(data.normals);mesh.SetUVs(0,data.info);
                if(data.motion.Count>0)mesh.SetUVs(1,data.motion);
                mesh.SetTriangles(data.indices,0);
                collider.sharedMesh=mesh;obj.SetActive(true);
            }
            public void Release()
            {
                if(obj){obj.SetActive(false);UnityEngine.Object.Destroy(obj);}
                if(mesh)UnityEngine.Object.Destroy(mesh);
            }
        }
        sealed class Slot
        {
            public Vector3Int id;
            public Tile ground=new(),water=new(),cover;
            public int[] sources;
            public readonly List<Glow> lights=new();
            public Glow? lava;
            public Vector3? steam;
            public bool dirty=true,solid=true,canopy;
            public Task task;
            public RockMesh.Request input;
            public void Release(){ground.Release();water.Release();cover?.Release();}
        }
        readonly Transform root;
        readonly Material stone,water,plants;
        readonly WorldStore data;
        readonly Dictionary<Vector3Int,Slot> chunks=new();
        readonly List<Slot> order=new(),busy=new();
        readonly List<Vector3Int> remove=new(),remote=new();
        readonly Stack<RockMesh.Request> available=new();
        internal int Remote=>remote.Count;
        int waterCursor;
        readonly int workers=Math.Clamp(System.Environment.ProcessorCount/2,1,3);
        bool pendingChanges;
        internal int Revision {get;private set;}
        Vector3Int focus;
        internal int Count=>chunks.Count;
        internal int Pending {get;private set;}
        internal CavernStream(WorldStore store,Transform parent,Material ground,Material liquid,Material meadow)
        {
            data=store;root=parent;stone=ground;water=liquid;plants=meadow;
            data.Changed=Mark;
        }
        void Mark(Vector3Int point,bool solid)
        {
            var lo=Chunk(point-Vector3Int.one);var hi=Chunk(point+Vector3Int.one);
            for(int x=lo.x;x<=hi.x;x++)for(int y=lo.y;y<=hi.y;y++)for(int z=lo.z;z<=hi.z;z++)
                if(chunks.TryGetValue(new Vector3Int(x,y,z),out var slot)){
                    slot.dirty=true;slot.solid|=solid;pendingChanges=true;
                }
        }
        internal void Shift(Vector3 delta)
        {
            sunDirty=true;sunAt=0;
            foreach(var s in order){
                if(s.ground.obj)s.ground.obj.transform.position+=delta;
                if(s.water.obj)s.water.obj.transform.position+=delta;
                if(s.cover!=null && s.cover.obj)s.cover.obj.transform.position+=delta;
            }
        }
        // Keep the horizontal footprint. Weight height twice to stream three layers
        // each way, while still scheduling nearby floor and ceiling by real distance.
        static int StreamDistance2(Vector3Int offset)=>offset.sqrMagnitude+offset.y*offset.y;
        // Snapshot needs one extra chunk on every side, including diagonal neighbours.
        internal static bool KeepPage(Vector3Int offset)=>StreamDistance2(offset)<=49;
        internal void Centre(Vector3Int here)
        {
            if(chunks.Count!=0 && here==focus)return;
            focus=here;sunDirty=true;pendingChanges=true;
            remove.Clear();
            const int reach=4,height=3,limit=23;
            foreach(var id in chunks.Keys)if(StreamDistance2(id-here)>limit)remove.Add(id);
            foreach(var id in remove){chunks[id].Release();chunks.Remove(id);}
            order.Clear();
            for(int z=-reach;z<=reach;z++)for(int y=-height;y<=height;y++)for(int x=-reach;x<=reach;x++)
            {
                var off=new Vector3Int(x,y,z);
                if(StreamDistance2(off)>limit)continue;
                var id=focus+off;
                if(!chunks.TryGetValue(id,out var slot))chunks.Add(id,slot=new Slot{id=id});
                slot.cover?.Detail(off.sqrMagnitude>=9);
                order.Add(slot);
            }
            order.Sort((a,b)=>(a.id-focus).sqrMagnitude.CompareTo((b.id-focus).sqrMagnitude));
        }
        internal bool Ready(Vector3 p)
        {
            var id=Chunk(data.At(p));
            return chunks.TryGetValue(id,out var s)&&s.sources!=null;
        }
        // A missing collider must never count as a clear view through a wall.
        internal bool SurveyReady(Vector3 eye)
        {
            var lo=Chunk(data.At(eye-new Vector3(30,30,30)));
            var hi=Chunk(data.At(eye+new Vector3(30,3,30)));
            for(int z=lo.z;z<=hi.z;z++)for(int y=lo.y;y<=hi.y;y++)for(int x=lo.x;x<=hi.x;x++)
                if(!chunks.TryGetValue(new Vector3Int(x,y,z),out var slot)||slot.sources==null)return false;
            return true;
        }
        // Wait for the old solid collider to be replaced before enabling a loose body.
        internal bool Cooked(Vector3 p,float radius)
        {
            var lo=Chunk(data.At(p-Vector3.one*radius));
            var hi=Chunk(data.At(p+Vector3.one*radius));
            for(int z=lo.z;z<=hi.z;z++)for(int y=lo.y;y<=hi.y;y++)for(int x=lo.x;x<=hi.x;x++){
                if(!chunks.TryGetValue(new Vector3Int(x,y,z),out var s) || s.sources==null ||
                    s.solid || s.input?.terrain==true)return false;
            }
            return true;
        }
        internal void Pump()
        {
            // Once all requested meshes are up to date, no queue scan is needed.
            if(!pendingChanges&&busy.Count==0&&Pending==0)return;
            pendingChanges=false;
            int applied=0;
            for(int i=busy.Count-1;i>=0 && applied<5;i--)
            {
                var s=busy[i];
                if(!s.task.IsCompleted)continue;
                busy.RemoveAt(i);s.task.GetAwaiter().GetResult();s.task=null;
                var r=s.input;s.input=null;
                available.Push(r);
                if(!chunks.TryGetValue(s.id,out var active)||active!=s)continue;
                var pos=(Vector3)(s.id*N-data.anchor)*Step;
                if(r.terrain){
                    s.sources=r.springs;
                    s.lights.Clear();s.lights.AddRange(r.cover.lights);
                    s.ground.Set(r.solid,root,stone,false,pos);
                    s.canopy=r.cover.HasCrown;
                    if(s.id.y>=0)sunDirty=true;
                    if(s.cover!=null||!r.cover.Empty){
                        (s.cover??=new Tile()).Scatter(r.cover,root,plants,pos);
                        s.cover.Detail((s.id-focus).sqrMagnitude>=9);
                    }
                }
                s.water.Set(r.liquid,root,water,true,pos);
                s.lava=null;s.steam=null;
                if(r.liquid!=null){
                    float best=float.MaxValue;
                    for(int j=0;j<r.liquid.points.Count;j++){
                        if(r.liquid.normals[j].y<.4f)continue;
                        var q=r.liquid.points[j];
                        if(r.liquid.info[j].z>=5)s.steam??=q;
                        if(r.liquid.info[j].y!=(int)Boxsand.Magic.Medium.Lava)continue;
                        float distance=(q-Vector3.one*8).sqrMagnitude;
                        if(distance>=best)continue;
                        best=distance;s.lava=new Glow(q+Vector3.up*.5f,GlowKind.Molten);
                    }
                }
                applied++;Revision++;
            }
            Pending=busy.Count;
            // Reserve a lane for new ground even during continuous liquid updates.
            int nextWater=waterCursor;
            for(int pass=0;pass<2;pass++)for(int j=0;j<order.Count;j++)
            {
                int index=pass==0?j:(waterCursor+j)%order.Count;
                var slot=order[index];
                if(!slot.dirty || slot.task!=null || (pass==0)!=(slot.solid))continue;
                Pending++;
                if(busy.Count>=workers+1 || (pass==0 && slot.sources==null && busy.Count>=workers)){
                    pendingChanges=true;continue;
                }
                if(pass==1)nextWater=index+1;
                var work=available.Count==0?new RockMesh.Request():available.Pop();
                work.edits.Clear();
                work.id=slot.id;work.geology=data.map;work.terrain=slot.solid;work.springs=slot.sources;
                work.solid=work.liquid=null;
                data.Snapshot(slot.id,work.edits);
                slot.dirty=slot.solid=false;
                slot.input=work;
                slot.task=Task.Run(()=>RockMesh.Bake(work));busy.Add(slot);
            }
            waterCursor=nextWater;
        }
        internal void Evict(bool force=false)
        {
            remove.Clear();remote.Clear();
            // Keep a bounded number of active pages without renderers. Never prune
            // a changed page without writing its material state to the region store.
            foreach(var pair in data.pages){
                if(KeepPage(pair.Key-focus))continue;
                if(!force && pair.Value.activeUntil>Time.time)remote.Add(pair.Key);
                else remove.Add(pair.Key);
            }
            if(remote.Count>12){
                remote.Sort((a,b)=>data.pages[b].activeUntil.CompareTo(data.pages[a].activeUntil));
                for(int i=12;i<remote.Count;i++)remove.Add(remote[i]);
                remote.RemoveRange(12,remote.Count-12);
            }
            foreach(var id in remove){data.Save(id);data.pages.Remove(id);}
        }
        public void Dispose()
        {
            data.Changed=null;
            ReleaseSun();
            foreach(var s in order)s.Release();
            order.Clear();chunks.Clear();
        }
    }
}
