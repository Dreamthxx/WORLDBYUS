using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    internal sealed class CavernStream : IDisposable
    {
        sealed class Tile
        {
            public Mesh mesh;
            public void Scatter(MeadowCover cover,Transform root,Material plants,Vector3 position)
            {
                if(cover==null||cover.Empty){if(obj)obj.SetActive(false);return;}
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
                    obj.GetComponent<MeshRenderer>().sharedMaterial=material;
                    mesh=new Mesh{name=obj.name};
                    obj.GetComponent<MeshFilter>().sharedMesh=mesh;
                    if(liquid)mesh.MarkDynamic();
                }
                obj.transform.position=position;
                collider.sharedMesh=null;mesh.Clear();
                mesh.SetVertices(data.points);mesh.SetNormals(data.normals);mesh.SetUVs(0,data.info);
                if(liquid)mesh.SetUVs(1,data.motion);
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
            public bool dirty=true,solid=true;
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
        readonly int workers=Math.Clamp(System.Environment.ProcessorCount-1,2,5);
        Vector3Int focus;
        internal int Count=>chunks.Count;
        internal int Pending {get;private set;}
        internal CavernStream(WorldStore store,Transform parent,Material ground,Material liquid,Material meadow=null)
        {
            data=store;root=parent;stone=ground;water=liquid;plants=meadow;
            data.Changed=Mark;
        }
        void Mark(Vector3Int point,bool solid)
        {
            var lo=Chunk(point-Vector3Int.one);var hi=Chunk(point+Vector3Int.one);
            for(int x=lo.x;x<=hi.x;x++)for(int y=lo.y;y<=hi.y;y++)for(int z=lo.z;z<=hi.z;z++)
                if(chunks.TryGetValue(new Vector3Int(x,y,z),out var slot)){
                    slot.dirty=true;slot.solid|=solid;
                }
        }
        internal void Shift(Vector3 delta)
        {
            foreach(var s in order){
                if(s.ground.obj)s.ground.obj.transform.position+=delta;
                if(s.water.obj)s.water.obj.transform.position+=delta;
                if(s.cover!=null && s.cover.obj)s.cover.obj.transform.position+=delta;
            }
        }
        internal void Centre(Vector3Int here)
        {
            if(chunks.Count!=0 && here==focus)return;
            focus=here;
            remove.Clear();
            foreach(var id in chunks.Keys)if((id-here).sqrMagnitude>23)remove.Add(id);
            foreach(var id in remove){chunks[id].Release();chunks.Remove(id);}
            order.Clear();
            for(int z=-4;z<=4;z++)for(int y=-4;y<=4;y++)for(int x=-4;x<=4;x++)
            {
                var off=new Vector3Int(x,y,z);
                if(off.sqrMagnitude>23)continue;
                var id=focus+off;
                if(!chunks.TryGetValue(id,out var slot))chunks.Add(id,slot=new Slot{id=id});
                order.Add(slot);
            }
            order.Sort((a,b)=>(a.id-focus).sqrMagnitude.CompareTo((b.id-focus).sqrMagnitude));
        }
        internal bool Ready(Vector3 p)
        {
            var id=Chunk(data.At(p));
            return chunks.TryGetValue(id,out var s)&&s.sources!=null;
        }
        internal void Pump()
        {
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
                    s.ground.Set(r.solid,root,stone,false,pos);
                    if(plants && (s.cover!=null||r.cover!=null&&!r.cover.Empty))
                        (s.cover??=new Tile()).Scatter(r.cover,root,plants,pos);
                }
                s.water.Set(r.liquid,root,water,true,pos);
                applied++;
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
                if(busy.Count>=workers+1 || (pass==0 && slot.sources==null && busy.Count>=workers))continue;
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
                if((pair.Key-focus).sqrMagnitude<=49)continue;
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
            foreach(var s in order)s.Release();
            order.Clear();chunks.Clear();
        }
    }
}
