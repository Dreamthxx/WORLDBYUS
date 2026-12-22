using System.Collections.Generic;
using UnityEngine;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    // One vertex per mixed cube, shared by all quads crossing its edges.
    public sealed class SurfaceNets
    {
        const int Pitch=Edge+1;
        static readonly int[] LocalSteps={1,Pitch,Pitch*Pitch};
        static readonly int[] Corners={0,1,Row,Row+1,SliceStride,SliceStride+1,SliceStride+Row,SliceStride+Row+1};
        internal static readonly Vector3[] Crossings=BuildTable();
        readonly int[] ids=new int[Pitch*Pitch*Pitch*8];
        int style;
        readonly List<Vector3> vertices=new(1024);
        readonly List<Color32> colors=new(1024);
        readonly List<int> indices=new(5000);

        static Vector3[] BuildTable()
        {
            var table=new Vector3[256];
            for(int mask=1;mask<255;mask++)
            {
                int count=0;
                for(int corner=0;corner<8;corner++)
                for(int axis=0;axis<3;axis++)
                {
                    int bit=1<<axis;
                    if((corner&bit)!=0 || ((mask>>corner)&1)==((mask>>(corner+bit))&1))continue;
                    var p=new Vector3(corner&1,(corner>>1)&1,(corner>>2)&1);
                    p[axis]=.5f;
                    table[mask]+=p;
                    count++;
                }
                table[mask]/=count;
            }
            return table;
        }

        public void Build(TerrainVolume volume,int chunk,Mesh mesh)
        {
            vertices.Clear();indices.Clear();colors.Clear();
            System.Array.Clear(ids,0,ids.Length);
            var b=Base(chunk);
            var cells=volume.cells;
            for(int z=0;z<Edge;z++)
            for(int y=0;y<Edge;y++)
            for(int x=0;x<Edge;x++)
            {
                int i=Index(b.x+x,b.y+y,b.z+z);
                bool solid=cells[i].Solid;
                for(int axis=0;axis<3;axis++)
                {
                    if(solid==cells[i+Steps[axis]].Solid)continue;
                    var face=cells[solid?i:i+Steps[axis]];
                    bool scar=(face.exposed&(1<<(axis*2+(solid?1:0))))!=0;
                    int surface=face.kind==Substance.Timber ? 1 : face.kind==Substance.Soil ? 2 : face.built ? 3 : 0;
                    style=surface*2+(scar?1:0);
                    int u=(axis+1)%3,v=(axis+2)%3;
                    if(!solid)(u,v)=(v,u);
                    int k=(x+1)+Pitch*((y+1)+Pitch*(z+1));
                    int a=Vertex(cells,i,k),c=Vertex(cells,i-Steps[u]-Steps[v],k-LocalSteps[u]-LocalSteps[v]);
                    int d=Vertex(cells,i-Steps[v],k-LocalSteps[v]),e=Vertex(cells,i-Steps[u],k-LocalSteps[u]);
                    indices.Add(a);indices.Add(e);indices.Add(c);
                    indices.Add(a);indices.Add(c);indices.Add(d);
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
        }

        static bool HasDamage(Cell[] cells,int i)
        {
            foreach(int d in Corners)if(cells[i+d].exposed!=0)return true;
            return false;
        }

        static bool NoConstruction(Cell[] cells,int i)
        {
            foreach(int d in Corners)if(cells[i+d].built)return false;
            return true;
        }

        int Vertex(Cell[] cells,int i,int k)
        {
            k=k*8+style;
            if(ids[k]!=0)return ids[k]-1;
            int mask=0;
            bool broken=(style&1)!=0;
            for(int n=0;n<8;n++)
                if(cells[i+Corners[n]].Solid)mask|=1<<n;
            Vector3 point=Center(Coords(i))+Crossings[mask]*Size;
            if(HasDamage(cells,i) && NoConstruction(cells,i))
            {
                uint hash=unchecked((uint)i*2654435761u);
                point+=new Vector3((hash&31)-15f,((hash>>8)&31)-15f,((hash>>16)&31)-15f)*.0024f;
            }
            int id=vertices.Count;
            ids[k]=id+1;
            vertices.Add(point);
            colors.Add(new Color32((byte)(broken?255:0),(byte)(style/2==1?255:0),
                (byte)(style/2==2?255:0),(byte)(style/2==3?0:255)));
            return id;
        }
    }
}
