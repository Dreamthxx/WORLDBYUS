using System.Collections.Generic;
using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    // Render and collision geometry are partitioned in 3.2m columns. One shared
    // scratch buffer per phase serves every column, including those underwater.
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider))]
    public sealed class LiquidSheet : MonoBehaviour
    {
        sealed class Patch
        {
            public Mesh mesh;
            public MeshCollider shape;
        }
        readonly Patch[] patches=new Patch[Across*Across];
        readonly bool[] dirty=new bool[Across*Across];
        readonly Queue<int> pending=new();
        readonly List<Vector3> points=new(2048);
        readonly List<Vector4> state=new(2048);
        readonly List<Vector4> edge=new(2048);
        readonly List<int> indices=new(3072);
        ElementSurface.Site[] sites;
        readonly Waterline surface=new();
        Material material;
        ElementSurface field;
        bool solid;

        public void Init(ElementSurface owner,bool rigid)
        {
            field=owner;
            sites=owner.sites;solid=rigid;
            material=new Material(GetComponent<MeshRenderer>().sharedMaterial){renderQueue=2950};
            material.SetFloat("_DepthWrite",1);
            material.SetFloat("_Faces",2);
        }

        Patch Create(int id)
        {
            var obj=new GameObject("Surface "+id,typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));
            obj.layer=gameObject.layer;
            obj.transform.SetParent(transform,false);
            var p=new Patch{mesh=new Mesh{name=name+" "+id},shape=obj.GetComponent<MeshCollider>()};
            p.mesh.MarkDynamic();
            obj.GetComponent<MeshFilter>().sharedMesh=p.mesh;
            var render=obj.GetComponent<MeshRenderer>();
            render.sharedMaterial=material;
            render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return patches[id]=p;
        }

        public void ResetSheets()
        {
            pending.Clear();
            System.Array.Clear(dirty,0,dirty.Length);
            foreach(var p in patches)if(p!=null){p.shape.sharedMesh=null;p.mesh.Clear();}
        }

        public void Dirty(Vector3Int p)
        {
            for(int z=(p.z-1)/Edge;z<=(p.z+1)/Edge;z++)
            for(int x=(p.x-1)/Edge;x<=(p.x+1)/Edge;x++)
            {
                int id=x+z*Across;
                if(dirty[id])continue;
                dirty[id]=true;pending.Enqueue(id);
            }
        }

        public void Draw(HashSet<int>[] buckets,int budget)
        {
            while(pending.Count>0 && budget-->0)
            {
                int id=pending.Dequeue();dirty[id]=false;
                points.Clear();indices.Clear();state.Clear();edge.Clear();
                if(!solid && buckets[id].Count>0)surface.Begin(id,sites,points,state,edge,indices);
                foreach(int i in buckets[id])
                    if(!sites[i].Gas && sites[i].Solid==solid)Tile(i);
                var p=patches[id];
                if(points.Count==0 && p==null)continue;
                p??=Create(id);
                p.shape.sharedMesh=null;
                p.mesh.Clear();
                if(points.Count==0)continue;
                if(points.Count>65535)p.mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                p.mesh.SetVertices(points);
                p.mesh.SetUVs(0,state);
                p.mesh.SetUVs(1,edge);
                p.mesh.SetTriangles(indices,0);
                if(!solid)p.mesh.RecalculateNormals();
                p.shape.sharedMesh=p.mesh;
            }
        }

        bool Same(int i,Medium m)=>sites[i].fill>0 && !sites[i].drop && sites[i].kind==m;
        float Level(int i,Medium m)=>Same(i,m)?(Same(i+Row,m)?1:sites[i].fill/255f):0;
        // Join neighbouring surface samples across a one-step change in
        // bed height. A vertical waterfall still receives its own skirt.
        float Surface(int i,Medium m)
        {
            if(Same(i,m))
            {
                if(!Same(i+Row,m))return sites[i].fill/255f;
                return Same(i+2*Row,m)?2+Level(i+2*Row,m):1+Level(i+Row,m);
            }
            if(Same(i-Row,m))return sites[i-Row].fill/255f-1;
            if(Same(i+Row,m))return 1+sites[i+Row].fill/255f;
            if(Same(i-2*Row,m))return sites[i-2*Row].fill/255f-2;
            return -3;
        }
        Vector4 data,flow;
        Vector3 Corner(int i,Vector3 center,Medium m,int x,int z,out float foam)
        {
            float a=Surface(i+x,m),b=Surface(i+z*SliceStride,m),c=Surface(i+x+z*SliceStride,m);
            float f=Level(i,m);
            bool left=a>-2,up=b>-2,diagonal=c>-2;
            int count=1+(left?1:0)+(up?1:0)+(diagonal?1:0);
            float h=solid && m!=Medium.Ice?1:Same(i+Row,m)?1:
                (f+(left?a:0)+(up?b:0)+(diagonal?c:0))/count;
            foam=count<4?.95f:Mathf.Clamp01(Mathf.Abs(a-b)*.38f);
            float dx=.5f,dz=.5f;
            if((!solid || m==Medium.Ice) && !Same(i-Row,m))
            {
                if(!left&&!up&&!diagonal)dx=dz=.17f;
                if(left&&up&&!diagonal)dx=dz=.82f;
                if(!left&&up&&diagonal){dx=.82f;dz=.18f;}
                if(left&&!up&&diagonal){dx=.18f;dz=.82f;}
            }
            return center+new Vector3(x*dx,Mathf.Max(-.86f,h)-.5f,z*dz)*Size;
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float fa=0,float fb=0,float fc=0,float fd=0)
        {
            int k=points.Count;
            points.Add(a);points.Add(b);points.Add(c);points.Add(d);
            state.Add(data);state.Add(data);state.Add(data);state.Add(data);
            flow.z=fa;edge.Add(flow);flow.z=fb;edge.Add(flow);
            flow.z=fc;edge.Add(flow);flow.z=fd;edge.Add(flow);
            indices.Add(k);indices.Add(k+1);indices.Add(k+2);
            indices.Add(k);indices.Add(k+2);indices.Add(k+3);
        }
        void Side(Vector3 a,Vector3 b,float y)
        {
            flow.w=1;
            if(a.y<y+.0005f && b.y<y+.0005f)return;
            Quad(b,a,new Vector3(a.x,y,a.z),new Vector3(b.x,y,b.z),.18f,.18f,0,0);
        }

        void Tile(int i)
        {
            var s=sites[i];var m=s.kind;
            if(!solid && !s.drop)
            {
                surface.Tile(i,m);
                return;
            }
            bool top=!Same(i+Row,m);
            bool l=!Same(i-1,m),r=!Same(i+1,m),u=!Same(i+SliceStride,m),v=!Same(i-SliceStride,m);
            if(s.drop)
            {
                // Tiny airborne droplets have a narrow profile.
                flow=new Vector4(0,0,0,1);
                data=new Vector4(s.charged,(float)m,.6f,0);
                Vector3 mid=Center(Coords(i)),x=Vector3.right*.014f,z=Vector3.forward*.014f,y2=Vector3.up*.124f;
                Quad(mid-x,mid+y2,mid+x,mid-y2);
                Quad(mid-z,mid+y2,mid+z,mid-y2);
                Quad(mid+x,mid+y2,mid-x,mid-y2);
                Quad(mid+z,mid+y2,mid-z,mid-y2);
                return;
            }
            if(!top&&!l&&!r&&!u&&!v && (!solid || Same(i-Row,m)))return;
            Vector3 p=Center(Coords(i));
            float depth=s.fill/255f;
            for(int j=i-Row;depth<6 && Same(j,m);j-=Row)depth+=sites[j].fill/255f;
            data=new Vector4(s.charged,(float)m,depth,s.until);
            flow=new Vector4(Level(i-1,m)-Level(i+1,m)+s.dx*.022f,
                Level(i-SliceStride,m)-Level(i+SliceStride,m)+s.dz*.022f,0,0);
            Vector3 a=Corner(i,p,m,-1,-1,out float fa),b=Corner(i,p,m,-1,1,out float fb);
            Vector3 c=Corner(i,p,m,1,1,out float fc),d=Corner(i,p,m,1,-1,out float fd);
            if(top)Quad(a,b,c,d,fa,fb,fc,fd);
            float y=p.y-Size*.5f;
            if(l)Side(a,b,y);
            if(u)Side(b,c,y);
            if(r)Side(c,d,y);
            if(v)Side(d,a,y);
            if(solid && !Same(i-Row,m))
                Quad(new Vector3(a.x,y,a.z),new Vector3(d.x,y,d.z),new Vector3(c.x,y,c.z),new Vector3(b.x,y,b.z));
        }

        void OnDestroy(){if(material)Destroy(material);foreach(var p in patches)if(p!=null && p.mesh)Destroy(p.mesh);}
    }
}
