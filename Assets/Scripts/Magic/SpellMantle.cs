using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand.Magic
{
    // One shared, closed 3D mesh per silhouette. All deformation is in object space.
    internal static class SpellMantle
    {
        static Mesh fire,well;
        static Material paint;
        internal static void Attach(MeshRenderer view,bool field){
            if(!paint)paint=new Material(Resources.Load<Shader>("SpellMantle"));
            if(field&&!well)well=Build(true);
            if(!field&&!fire)fire=Build(false);
            view.GetComponent<MeshFilter>().sharedMesh=field?well:fire;
            view.sharedMaterial=paint;
        }
        static Mesh Build(bool field){
            var vertices=new List<Vector3>();
            var uv=new List<Vector4>();
            var faces=new List<int>();
            // x = part, y = independent seed, z = length fraction, w = section angle.
            void Surface(int part,float seed,int rows,int sides){
                int first=vertices.Count;
                for(int i=0;i<=rows;i++){
                    float f=i/(float)rows;
                    float z=-Cos(f*PI),r=Sin(f*PI);
                    for(int j=0;j<sides;j++){
                        float a=2*PI*j/sides;
                        vertices.Add(new Vector3(r*Cos(a),r*Sin(a),z));
                        uv.Add(new Vector4(part,seed,f,a));
                        if(i==rows)continue;
                        int l=first+i*sides+j,h=first+i*sides+(j+1)%sides;
                        faces.Add(l);faces.Add(h);faces.Add(l+sides);
                        faces.Add(h);faces.Add(h+sides);faces.Add(l+sides);
                    }
                }
            }
            Surface(0,0,12,18);
            int strands=field?6:7;
            for(int i=0;i<strands;i++)Surface(1,i/(float)strands,field?23:9,field?4:6);
            if(field)for(int i=0;i<24;i++)Surface(2,i/24f,2,4);
            var mesh=new Mesh{name=field?"Accretion":"Flame"};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*(field?2.5f:14));
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
