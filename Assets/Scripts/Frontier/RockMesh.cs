using System;
using System.Collections.Generic;
using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    // One vertex per crossing cube. Edges belong to the chunk containing
    // their lower endpoint, so two neighbours never emit a duplicate quad.
    internal sealed partial class RockMesh
    {
        internal readonly List<Vector3> points=new(),normals=new();
        internal readonly List<Vector4> info=new(),motion=new();
        internal readonly List<int> indices=new();
        const int D=N+2,H=D*D,Size=D*D*D;
        internal sealed class Request
        {
            // Reuse the callback with the request. A request only returns to the
            // pool after its worker has finished reading the snapshot.
            internal readonly Action bake;
            internal Request()=>bake=()=>Bake(this);
            public Vector3Int id;
            public Geology geology;
            public List<KeyValuePair<Vector3Int,Voxel>> edits=new();
            public bool terrain;
            public int[] springs;
            public RockMesh solid,liquid;
            public MeadowCover cover;
            public readonly RockMesh terrainBuffer=new(),waterBuffer=new();
        }
        sealed class Scratch
        {
            internal readonly HashSet<Vector3Int> replaced=new(),cold=new();
            internal readonly MeadowBasin.Section[] sections=new MeadowBasin.Section[D*D];
            // A 17 m sample window can intersect at most two 44 m beds.
            internal readonly Geology.CaveField[] beds=new Geology.CaveField[2*D*D];
            internal readonly float[] d=new float[Size];
            internal readonly int[] verts=new int[Size];
            internal readonly Vector4[] uv=new Vector4[Size],flow=new Vector4[Size];
        }
        [ThreadStatic] static Scratch buffer;
        static int Index(int x,int y,int z)=>x+1+D*(y+1)+H*(z+1);
        public static void Bake(Request job)
        {
            var a=buffer??=new Scratch();
            var start=job.id*N;
            if(job.terrain)
            {
                var springs=new List<int>();
                // A chunk is aligned to a single site square in XZ. It may
                // intersect two vertical layers, which own separate plans.
                var map=job.geology;
                var lower=map.sites?.At(start,Geology.Level((start.y+.5f)*Step));
                var upper=map.sites?.At(start,Geology.Level((start.y+N-.5f)*Step));
                if(upper==lower)upper=null;
                bool buildings=lower?.blocks.Count>0||upper?.blocks.Count>0;
                a.replaced.Clear();a.cold.Clear();
                bool air=false,rock=false;
                for(int z=-1;z<=N;z++)for(int x=-1;x<=N;x++)
                {
                    var col=job.geology.Landscape(start.x+x,start.z+z);
                    Geology.Stratum layer=default;layer.index=-1;
                    for(int y=-1;y<=N;y++)
                    {
                        int i=Index(x,y,z);
                        float h=(start.y+y+.5f)*Step;
                        int level=Geology.Level(h);
                        if(layer.index!=level){
                            layer=job.geology.Layer(col,level);
                            int column=x+1+(z+1)*D;
                            if(level==0)a.sections[column]=layer.meadow;
                            else if(map.subsurface)a.beds[column+(level&1)*H]=layer.cave;
                        }
                        float d=Geology.Sample(col,layer,h,out bool water);
                        // Negative indices keep the material of dormant lava pools.
                        if(water)springs.Add(map.Molten(layer)?~i:layer.cave.waterTemp>=40?i+Size:i);
                        a.d[i]=Math.Clamp(d,-1,1);
                        if(d>=0)rock=true;else air=true;
                        a.uv[i]=new Vector4(MeadowBasin.Timber(layer.meadow,h)?13:(int)Geology.Rock(layer,h),0,0,0);
                    }
                }
                job.springs=springs.ToArray();
                foreach(var change in job.edits)
                {
                    var p=change.Key-start;
                    var v=change.Value;
                    int i=Index(p.x,p.y,p.z);
                    if(buildings){
                        var block=change.Key;
                        if((lower!=null&&lower.blocks.TryGetValue(block,out var piece))||
                           (upper!=null&&upper.blocks.TryGetValue(block,out piece))){
                            if(v.Solid&&v.built&&v.kind==Outpost.Material(piece)&&v.fixture==Outpost.HasWick(piece)){
                                if(v.fixture&&v.flame<=0)a.cold.Add(block);
                                continue;
                            }
                            a.replaced.Add(block);
                            if(!v.Solid)continue;
                        }
                    }
                    if(v.Solid)rock=true;else air=true;
                    a.d[i]=v.Solid?.5f:-.5f;
                    a.uv[i]=new Vector4((int)v.kind,v.built?1:0,v.flame>0?1:0,0);
                }
                if(air&&rock){
                    job.solid=job.terrainBuffer;
                    job.solid.Extract(a,false,bedOrigin:map.subsurface&&start.y<=0?start.y:null);
                }
                job.cover??=new MeadowCover();
                var region=job.geology.At(start);
                job.cover.Grow(job.solid,job.id,region,a.sections,lower,upper);
                if(buildings){
                    var mesh=job.terrainBuffer;
                    if(job.solid==null){mesh.points.Clear();mesh.normals.Clear();mesh.indices.Clear();mesh.info.Clear();mesh.motion.Clear();}
                    if(lower!=null)mesh.BuildSite(job,lower,a.replaced,a.cold);
                    if(upper!=null)mesh.BuildSite(job,upper,a.replaced,a.cold);
                    if(mesh.motion.Count>0)
                        while(mesh.motion.Count<mesh.points.Count)mesh.motion.Add(default);
                    if(mesh.indices.Count!=0)job.solid=mesh;
                }
                foreach(var site in region.grove){
                    var tip=site.tip;
                    if(Chunk(tip)!=job.id)continue;
                    var v=tip-start;
                    int i=Index(v.x,v.y,v.z);
                    if(a.d[i]>=0 && a.uv[i].x==13 && a.uv[i].y==0){
                        job.cover.Crown(Center(v),site);
                    }
                }
            }
            if(job.edits.Count==0 && job.springs.Length==0)return;
            Array.Fill(a.d,-.5f);
            int wet=0;
            foreach(int source in job.springs)
            {
                int i=source<0?~source:source>=Size?source-Size:source;
                a.d[i]=.5f;
                a.uv[i]=new Vector4(0,source<0?(int)Medium.Lava:0,source>=Size?5:4,0);a.flow[i]=Vector4.zero;wet++;
            }
            foreach(var change in job.edits)
            {
                var p=change.Key-start;
                var v=change.Value;
                int i=Index(p.x,p.y,p.z);
                if(!v.Fluid||v.Gas){a.d[i]=-.5f;continue;}
                wet++;
                a.d[i]=Math.Max(.035f,v.fill*.0005f);
                a.uv[i]=new Vector4(v.charge>0?1e8f:0,(float)v.kind,v.kind==Medium.Water&&v.heat>=40?5:1+v.fill*.002f,0);
                a.flow[i]=new Vector4(v.velocity.x,v.velocity.z,0,0);
            }
            if(wet>0){job.liquid=job.waterBuffer;job.liquid.Extract(a,true);}
        }
        static readonly int[] corners={0,1,D,D+1,H,H+1,H+D,H+D+1};
        static readonly int[] axes={1,D,H};
        // The same surface nets as the terrain, with an empty border on every side.
        internal Mesh Detached(Dictionary<Vector3Int,Voxel> cells,Vector3Int origin)
        {
            var a=buffer??=new Scratch();
            Array.Fill(a.d,-.5f);
            Vector3Int end=default;
            foreach(var pair in cells){
                var p=pair.Key-origin;
                end=Vector3Int.Max(end,p);
                int i=Index(p.x,p.y,p.z);
                a.d[i]=.5f;
                a.uv[i]=new Vector4((int)pair.Value.kind,1,0,0);
            }
            Extract(a,false,end.x+1,end.y+1,end.z+1);
            var mesh=new Mesh{name="Detached terrain"};
            mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetUVs(0,info);mesh.SetTriangles(indices,0);
            return mesh;
        }
        void Extract(Scratch a,bool liquid,int width=N,int height=N,int depth=N,int? bedOrigin=null)
        {
            points.Clear();normals.Clear();info.Clear();motion.Clear();indices.Clear();
            float[] d=a.d;
            for(int z=-1;z<depth;z++)for(int y=-1;y<height;y++)for(int x=-1;x<width;x++)
            {
                int i=Index(x,y,z);
                bool inside=d[i]>=0;
                if(inside==(d[i+1]>=0)&&inside==(d[i+D]>=0)&&inside==(d[i+D+1]>=0)
                    &&inside==(d[i+H]>=0)&&inside==(d[i+H+1]>=0)&&inside==(d[i+H+D]>=0)&&inside==(d[i+H+D+1]>=0))continue;
                Vector3 p=default,g=default;
                int edges=0,sample=i;
                for(int j=0;j<8;j++)
                {
                    int index=i+corners[j];
                    float value=d[index];
                    if(value>=0)sample=index;
                    int u=j&1,v=(j>>1)&1,w=j>>2;
                    g.x+=value*(1-2*u);g.y+=value*(1-2*v);g.z+=value*(1-2*w);
                    for(int axis=0;axis<3;axis++)
                    {
                        if((j&(1<<axis))!=0)continue;
                        float other=d[index+axes[axis]];
                        if((value>=0)==(other>=0))continue;
                        p.x+=u;p.y+=v;p.z+=w;
                        p[axis]+=Math.Clamp(value/(value-other),.04f,.96f);edges++;
                    }
                }
                a.verts[i]=points.Count;
                points.Add((new Vector3(x+.5f,y+.5f,z+.5f)+p/edges)*Step);
                normals.Add(g.sqrMagnitude>.0001f?g.normalized:Vector3.up);
                info.Add(a.uv[sample]);
                if(liquid)motion.Add(a.flow[sample]);
                else if(bedOrigin.HasValue){
                    float worldY=(bedOrigin.Value+sample/D%D-.5f)*Step;
                    int level=Geology.Level(worldY);
                    var env=a.beds[sample%D+sample/H*D+(level&1)*H];
                    bool submerged=env.waterTemp>0&&worldY<DepthBands.Centre(level)-12;
                    motion.Add(level==0?default:new Vector4(env.moisture,env.heat,env.hardness,
                        submerged?-1:env.sky));
                }
                if(x<0||y<0||z<0)continue;
                for(int axis=0;axis<3;axis++)
                {
                    if(inside==(d[i+axes[axis]]>=0))continue;
                    int u=axes[(axis+(inside?1:2))%3],v=axes[(axis+(inside?2:1))%3];
                    int q=a.verts[i],r=a.verts[i-u],s=a.verts[i-u-v],t=a.verts[i-v];
                    indices.Add(q);indices.Add(r);indices.Add(s);
                    indices.Add(s);indices.Add(t);indices.Add(q);
                }
            }
        }
    }
}
