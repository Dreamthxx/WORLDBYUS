using System.Collections.Generic;
using System.IO;
using Boxsand.Environment;
using Boxsand.Magic;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    internal sealed partial class WildMatter
    {
        // Keys stay in the original lattice so that subsequent cuts use the same adjacency.
        // Position is the transformed lower corner of origin, relative to the floating origin.
        sealed class Piece
        {
            public readonly Dictionary<Vector3Int,Voxel> cells=new();
            public Vector3Int origin;
            public Vector3 position,velocity,spin,center;
            public Quaternion rotation=Quaternion.identity;
            public float radius,mass;
            public Rigidbody body;
            public Mesh surface,leaves;
            public bool hot;
            public Vector3 Point(Vector3 local)=>position+rotation*local;
            public void Capture()
            {
                if(!body)return;
                position=body.position;rotation=body.rotation;
                velocity=body.linearVelocity;spin=body.angularVelocity;
            }
            public void Unload()
            {
                if(!body)return;
                Capture();
                body.gameObject.SetActive(false);
                Object.Destroy(body.gameObject);
                Object.Destroy(surface);
                if(leaves)Object.Destroy(leaves);
                surface=leaves=null;body=null;
            }
        }

        readonly List<Piece> pieces=new();
        readonly RockMesh bodyMesh=new();
        readonly Transform bodyRoot;
        readonly Material bodyStone,bodyPlants;
        internal int BodyCount=>pieces.Count;
        bool HasCrown(Vector3Int key,Voxel cell,out Valley.CrownSite site)
        {
            site=default;
            if(cell.kind!=Medium.Wood || cell.built)return false;
            foreach(var tree in db.map.At(key).grove)
                if(tree.tip==key){site=tree;return true;}
            return false;
        }
        Vector3 Offset(Piece part,Vector3Int key)=>Center(key-part.origin);
        void Measure(Piece part)
        {
            part.mass=0;part.center=Vector3.zero;part.hot=false;
            foreach(var pair in part.cells){
                var v=pair.Value;
                float mass=MatterRules.Get(v.kind).density;
                var p=Offset(part,pair.Key);
                part.mass+=mass;part.center+=p*mass;
                part.hot|=v.flame>0;
                if(HasCrown(pair.Key,v,out var site)){
                    float size=site.tree.size;
                    float limbs=5*size*size;
                    part.mass+=limbs;part.center+=(p+Vector3.up*.65f*size)*limbs;
                }
            }
            part.center/=part.mass;
            part.radius=0;
            foreach(var pair in part.cells){
                float r=HasCrown(pair.Key,pair.Value,out var site)?3.4f*site.tree.size:.45f;
                part.radius=Mathf.Max(part.radius,(Offset(part,pair.Key)-part.center).magnitude+r);
            }
        }
        bool Detach(List<Vector3Int> keys)
        {
            var lo=keys[0];var hi=lo;
            bool crown=false;
            foreach(var key in keys){
                lo=Vector3Int.Min(lo,key);hi=Vector3Int.Max(hi,key);
                crown|=HasCrown(key,db.Get(key),out _);
            }
            // Small grit still uses the grid solver. A shell needs one spare sample below it.
            var span=hi-lo;
            if((keys.Count<3&&!crown)||span.x>=N-1||span.y>=N-1||span.z>=N-1)return false;
            var part=new Piece{origin=lo-Vector3Int.one};
            part.position=(Vector3)(part.origin-db.anchor)*Step;
            foreach(var key in keys){
                var cell=db.Get(key);
                cell.construction&=0xfd; // A dislodged wick burns out like ordinary debris.
                part.cells.Add(key,cell);
            }
            Measure(part);
            Vector3 center=part.Point(part.center);
            var away=center-db.Local(observer);
            float strongest=0;
            foreach(var blast in impacts){
                var d=center-blast.point;
                float strength=blast.radius/Mathf.Max(.5f,d.magnitude);
                if(strength>strongest){strongest=strength;away=d;}
            }
            away.y=0;
            if(away.sqrMagnitude<.04f)away=Vector3.ProjectOnPlane(center-db.Local(observer),Vector3.up);
            if(away.sqrMagnitude<.04f)away=Vector3.forward;
            away.Normalize();
            float kick=Mathf.Clamp(strongest*5/Mathf.Sqrt(part.mass*.1f),.25f,3.4f);
            part.velocity=(away+Vector3.up*.32f)*kick;
            part.spin=Vector3.Cross(Vector3.up,away)*(crown?1.55f+kick*.3f:kick*.76f);
            foreach(var key in keys)db.Put(key,default);
            pieces.Add(part);
            return true;
        }
        static void Render(GameObject obj,Mesh mesh,Material material)
        {
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Merge full rectangular runs. For very irregular debris use a single convex hull.
        readonly HashSet<Vector3Int> unboxed=new();
        readonly List<Bounds> boxes=new();
        void Colliders(Piece part,GameObject obj)
        {
            unboxed.Clear();boxes.Clear();
            foreach(var p in part.cells.Keys)unboxed.Add(p);
            foreach(var p in part.cells.Keys){
                if(!unboxed.Contains(p))continue;
                int w=1,d=1,h=1;
                bool Layer(int y,int z,int depth){
                    for(int k=z;k<z+depth;k++)for(int x=0;x<w;x++)
                        if(!unboxed.Contains(p+new Vector3Int(x,y,k)))return false;
                    return true;
                }
                while(unboxed.Contains(p+Vector3Int.right*w))w++;
                while(Layer(0,d,1))d++;
                while(Layer(h,0,d))h++;
                for(int y=0;y<h;y++)for(int z=0;z<d;z++)for(int x=0;x<w;x++)
                    unboxed.Remove(p+new Vector3Int(x,y,z));
                var extent=new Vector3(w,h,d)*Step;
                boxes.Add(new Bounds((Vector3)(p-part.origin)*Step+extent*.5f,extent-Vector3.one*.046f));
                if(boxes.Count>16){
                    var hull=obj.AddComponent<MeshCollider>();
                    hull.convex=true;hull.sharedMesh=part.surface;
                    return;
                }
            }
            foreach(var box in boxes){
                var collider=obj.AddComponent<BoxCollider>();
                collider.center=box.center;collider.size=box.size;
            }
        }
        void Realize(Piece part)
        {
            var obj=new GameObject("Loose terrain");
            obj.transform.SetParent(bodyRoot,false);
            obj.transform.SetPositionAndRotation(part.position,part.rotation);
            part.surface=bodyMesh.Detached(part.cells,part.origin);
            Render(obj,part.surface,bodyStone);
            Colliders(part,obj);
            MeadowCover cover=null;
            foreach(var pair in part.cells){
                if(!HasCrown(pair.Key,pair.Value,out var site))continue;
                var tree=site.tree;
                var origin=(Vector3)part.origin*Step;
                var top=Offset(part,pair.Key);
                (cover??=new MeadowCover()).DetachedCrown(origin,top,site);
                // The broadest limbs form a tripod. A single sphere rolls down every bank.
                var fork=new Vector3(tree.x-origin.x,top.y,tree.z-origin.z);
                for(int j=0;j<3;j++){
                    float angle=site.variant+j*2.4f;
                    var dir=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var branch=obj.AddComponent<SphereCollider>();
                    float span=site.species switch{
                        Species.Pine or Species.Birch=>1.18f,Species.Elder or Species.Willow=>2.12f,
                        Species.Snag=>.74f,_=>1.64f
                    };
                    branch.center=fork+tree.size*(dir*(span-j*.16f)+Vector3.up*(.1f+j*.31f));
                    branch.radius=(site.species==Species.Snag?.32f:.79f)*tree.size;
                }
                var apex=obj.AddComponent<SphereCollider>();
                bool tall=site.species is Species.Pine or Species.Birch;
                apex.center=fork+Vector3.up*((tall?2.84f:1.67f)*tree.size);
                apex.radius=.86f*tree.size;
            }
            if(cover!=null){
                var child=new GameObject("Branches");
                child.transform.SetParent(obj.transform,false);
                part.leaves=new Mesh{name="Detached crown"};
                cover.Apply(part.leaves);Render(child,part.leaves,bodyPlants);
            }
            var rb=part.body=obj.AddComponent<Rigidbody>();
            rb.mass=part.mass;rb.centerOfMass=part.center;
            rb.excludeLayers=1<<4; // Water surfaces are spell targets, not solid ground.
            rb.linearDamping=cover==null?.12f:.65f;rb.angularDamping=cover==null?.42f:1.05f;
            rb.maxDepenetrationVelocity=3;
            rb.interpolation=RigidbodyInterpolation.Interpolate;
            rb.linearVelocity=part.velocity;rb.angularVelocity=part.spin;
        }
        internal void UpdateBodies(CavernStream stream,Vector3 viewer)
        {
            int budget=3;
            foreach(var part in pieces){
                part.Capture();
                var p=part.Point(part.center);
                float distance=(viewer-p).sqrMagnitude;
                if(part.body){
                    if(distance>48*48 || !stream.Ready(p+Vector3.down*(part.radius+2)))part.Unload();
                    continue;
                }
                if(budget<=0 || distance>44*44 || !stream.Cooked(p,part.radius+1))continue;
                Realize(part);budget--;
            }
        }
        void ShiftBodies(Vector3 delta)
        {
            foreach(var part in pieces){
                part.Capture();part.position+=delta;
                if(part.body)part.body.position=part.position;
            }
        }
        internal void ClearBodies()
        {
            foreach(var part in pieces)part.Unload();
            pieces.Clear();
        }

        static void WriteKey(BinaryWriter w,Vector3Int p){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
        static Vector3Int ReadKey(BinaryReader r)=>new(r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
        void SaveBodies(BinaryWriter w)
        {
            // Always delimit this section, even if only player resources follow.
            w.Write(0x424F4431);
            w.Write(pieces.Count);
            foreach(var part in pieces){
                part.Capture();
                WriteKey(w,part.origin);WriteVec(w,part.position);
                var q=part.rotation;
                w.Write(q.x);w.Write(q.y);w.Write(q.z);w.Write(q.w);
                WriteVec(w,part.velocity);WriteVec(w,part.spin);
                w.Write(part.cells.Count);
                foreach(var pair in part.cells){WriteKey(w,pair.Key);WorldStore.Write(w,pair.Value);}
            }
        }
        void LoadBodies(BinaryReader r)
        {
            if(r.ReadInt32()!=0x424F4431)throw new InvalidDataException("Unknown loose body format");
            int count=r.ReadInt32();
            for(int i=0;i<count;i++){
                var part=new Piece{origin=ReadKey(r),position=ReadVec(r),
                    rotation=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),
                    velocity=ReadVec(r),spin=ReadVec(r)};
                int n=r.ReadInt32();
                if(n<1||n>768)throw new InvalidDataException("Invalid body size");
                for(int j=0;j<n;j++){
                    var key=ReadKey(r);
                    var v=WorldStore.Read(r);
                    var p=key-part.origin;
                    if(!v.Solid || p.x<1||p.y<1||p.z<1||p.x>=N||p.y>=N||p.z>=N)
                        throw new InvalidDataException("Invalid body cell");
                    part.cells.Add(key,v);
                }
                Measure(part);pieces.Add(part);
            }
        }
    }
}
