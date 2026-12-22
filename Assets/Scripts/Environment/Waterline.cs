using System.Collections.Generic;
using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    // A vertex shared by every exposed face at the same lattice corner.
    // Sample all eight adjacent cells, including across patch boundaries.
    // A suspended volume, a tunnel and a puddle can occupy the same column.
    internal sealed class Waterline
    {
        const int Pitch=Edge+1,Plane=Pitch*Pitch;
        static readonly int[] Neighbours={0,1,Row,Row+1,SliceStride,SliceStride+1,SliceStride+Row,SliceStride+Row+1};
        static readonly Vector3Int[] Axes={Vector3Int.right,Vector3Int.up,new Vector3Int(0,0,1)};
        readonly int[] cache=new int[Plane*(Top+1)];
        readonly int[] tags=new int[Plane*(Top+1)];
        int marker;
        Vector3Int origin;
        ElementSurface.Site[] sites;
        List<Vector3> points;
        List<Vector4> state,flow;
        List<int> triangles;

        internal void Begin(int id,ElementSurface.Site[] cells,List<Vector3> vertices,
            List<Vector4> data,List<Vector4> motion,List<int> indices)
        {
            sites=cells;points=vertices;state=data;flow=motion;triangles=indices;
            origin=new Vector3Int(id%Across*Edge,0,id/Across*Edge);
            if(marker>=int.MaxValue-8){System.Array.Clear(tags,0,tags.Length);marker=0;}
            marker+=4;
        }

        bool Same(int i,Medium m)=>sites[i].fill>0 && !sites[i].drop && sites[i].kind==m;

        internal void Tile(int i,Medium m)
        {
            var cell=Coords(i);
            for(int axis=0;axis<3;axis++)
            for(int sign=-1;sign<=1;sign+=2)
            {
                if(Same(i+Steps[axis]*sign,m))continue;
                var p=cell;
                if(sign>0)p+=Axes[axis];
                var u=Axes[(axis+1)%3];var v=Axes[(axis+2)%3];
                if(sign<0)(u,v)=(v,u);
                int a=Corner(p,m),b=Corner(p+u,m),c=Corner(p+u+v,m),d=Corner(p+v,m);
                triangles.Add(a);triangles.Add(b);triangles.Add(c);
                triangles.Add(a);triangles.Add(c);triangles.Add(d);
            }
        }

        int Corner(Vector3Int p,Medium m)
        {
            int k=p.x-origin.x+(p.z-origin.z)*Pitch+p.y*Plane;
            int tag=marker+(int)m;
            if(tags[k]==tag)return cache[k];
            tags[k]=tag;
            int index=points.Count;
            cache[k]=index;
            int baseIndex=Index(p.x-1,p.y-1,p.z-1);
            int mask=0,n=0,above=0;
            float top=0,charge=0,vx=0,vz=0,fall=0;
            Vector3 inward=Vector3.zero;
            for(int j=0;j<8;j++)
            {
                int i=baseIndex+Neighbours[j];
                if(!Same(i,m))continue;
                ref var a=ref sites[i];
                n++;mask|=1<<j;
                inward.x+=(j&1)==0?-1:1;
                inward.z+=(j&4)==0?-1:1;
                if((j&2)!=0)above++;
                else top+=a.fill/255f;
                charge=Mathf.Max(a.charged,charge);
                vx+=a.dx;vz+=a.dz;fall+=Mathf.Abs((int)a.dy);
            }
            float depth=top+above;
            int lower=mask&0x33;
            if(lower!=0)
            {
                int probe=baseIndex+Neighbours[(lower&1)!=0?0:(lower&2)!=0?1:(lower&16)!=0?4:5];
                for(int d=1;d<4 && Same(probe-d*Row,m);d++)depth+=n;
            }
            var delta=SurfaceNets.Crossings[mask]-Vector3.one*.5f;
            if(above==0)delta.y=(1+delta.y)*top/n-1;
            if(above==n && n<4)
            {
                // A thin film can be shallower than the edge rounding radius.
                float level=1;
                for(int j=0;j<8;j++)
                    if((mask&(1<<j))!=0)level=Mathf.Min(level,sites[baseIndex+Neighbours[j]].fill/255f);
                delta.y*=level;
            }
            points.Add(TerrainVolume.Origin+((Vector3)p+delta)*Size);
            float side=Mathf.Clamp01((Mathf.Abs(inward.x)+Mathf.Abs(inward.z))/n);
            float foam=Mathf.Clamp01((4-n)*.16f+fall*.012f/n);
            state.Add(new Vector4(charge,(float)m,depth/n,0));
            flow.Add(new Vector4(Mathf.Clamp(vx*.02f/n,-1,1),Mathf.Clamp(vz*.02f/n,-1,1),foam,side));
            return index;
        }
    }
}
