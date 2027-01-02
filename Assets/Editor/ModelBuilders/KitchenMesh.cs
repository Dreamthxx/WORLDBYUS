using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Boxsand.EditorTools
{
    // Bake one vertex-colour mesh per moving part. All dimensions in local units.
    internal sealed class KitchenMesh
    {
        readonly List<Vector3> points=new();
        readonly List<Color32> colours=new();
        readonly List<int> indices=new();
        int last=-1;
        Color32 tint;
        int Add(int c,Vector3 p)
        {
            if(last!=c){
                Color rgb=new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
                tint=rgb.linear;last=c;
            }
            colours.Add(tint);points.Add(p);
            return points.Count-1;
        }
        void Tri(int i,int j,int k){indices.Add(i);indices.Add(j);indices.Add(k);}
        internal void Triangle(int c,Vector3 a,Vector3 b,Vector3 d)
        {
            Tri(Add(c,a),Add(c,b),Add(c,d));
        }
        internal void Face(int c,Vector3 a,Vector3 b,Vector3 d,Vector3 e)
        {
            int k=Add(c,a);Add(c,b);Add(c,d);Add(c,e);
            Tri(k,k+1,k+2);Tri(k,k+2,k+3);
        }
        // Shared vertices along a shaped surface keep the light continuous across
        // bent fingers and cloth. End faces keep their own hard edge.
        internal void Loft(int rows,int sides,System.Func<int,int,Vector3> point,
            System.Func<int,int,int> color,bool closed=true,System.Func<int,int,bool> omit=null)
        {
            int start=points.Count;
            for(int i=0;i<rows;i++){
                for(int j=0;j<sides;j++){
                    int a=Add(color(i,j),point(i,j));
                    if(i==0||(!closed&&j==sides-1)||omit?.Invoke(i,j)==true)continue;
                    int b=start+i*sides+(j+1)%sides;
                    Tri(a-sides,b-sides,a);Tri(b-sides,b,a);
                }
            }
            if(!closed)return;
            for(int j=1;j<sides-1;j++){
                Triangle(color(0,j),point(0,0),point(0,j+1),point(0,j));
                int top=rows-1;
                Triangle(color(top,j),point(top,0),point(top,j),point(top,j+1));
            }
        }
        // Cross sections ordered bottom to top. Reverse the order for an inner surface.
        internal void Form(int c,int sides,params (float y,float x,float z,float dz)[] rings)
            =>Turn(c,zero,Quaternion.identity,sides,true,rings);
        internal void Turn(int c,Vector3 at,Quaternion q,int sides,bool cap,params (float y,float x,float z,float dz)[] rings)
        {
            int start=points.Count;
            for(int i=0;i<rings.Length;i++){
                var r=rings[i];
                int k=points.Count;
                for(int j=0;j<sides;j++){
                    float a=2*PI*j/sides;
                    Add(c,at+q*new Vector3(r.x*Sin(a),r.y,r.z*Cos(a)+r.dz));
                    int u=k+j,v=k+(j+1)%sides;
                    if(i==0)continue;
                    Tri(u-sides,v-sides,u);Tri(v-sides,v,u);
                }
            }
            if(!cap)return;
            int end=points.Count-sides;
            for(int j=1;j<sides-1;j++){
                Tri(start,start+j+1,start+j);Tri(end,end+j,end+j+1);
            }
        }
        internal void Oval(int c,Vector3 p,float x,float y,float z,int n=10)
            =>Turn(c,p,Quaternion.identity,n,true,(-y,x*.32f,z*.32f,0),(-y*.63f,x*.83f,z*.83f,0),
                (0,x,z,0),(y*.63f,x*.83f,z*.83f,0),(y,x*.32f,z*.32f,0));
        internal void Rod(int c,Vector3 a,Vector3 b,float r,float tip=-1,int n=10)
        {
            if(tip<0)tip=r;
            Turn(c,a,Quaternion.FromToRotation(up,b-a),n,true,(0,r,r,0),((b-a).magnitude,tip,tip,0));
        }
        internal void Box(int c,Vector3 p,Vector3 size,float bevel=0,float yaw=0)
        {
            var q=Quaternion.Euler(0,yaw,0);
            var h=size*.5f;
            float b=Min(bevel,Min(h.x,h.z)*.92f);
            Vector3 Corner(int i){
                var v=(i%8) switch{
                    0=>new Vector3(-h.x+b,0,h.z),1=>new Vector3(h.x-b,0,h.z),
                    2=>new Vector3(h.x,0,h.z-b),3=>new Vector3(h.x,0,-h.z+b),
                    4=>new Vector3(h.x-b,0,-h.z),5=>new Vector3(-h.x+b,0,-h.z),
                    6=>new Vector3(-h.x,0,-h.z+b),_=>new Vector3(-h.x,0,h.z-b)
                };
                return p+q*v;
            }
            var y=up*h.y;
            for(int i=0;i<8;i++){
                if(b==0&&i%2==1)continue;
                var a=Corner(i);var d=Corner(i+1);
                Face(c,a-y,d-y,d+y,a+y);
                Tri(Add(c,p+y),Add(c,a+y),Add(c,d+y));
                Tri(Add(c,p-y),Add(c,d-y),Add(c,a-y));
            }
        }
        internal Mesh Save(Transform node,string name,Material material,KitchenMesh relaxed=null)
        {
            var mesh=new Mesh{name=name};
            if(points.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);mesh.SetColors(colours);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            if(relaxed!=null){
                var other=new Mesh();
                other.SetVertices(relaxed.points);
                other.SetTriangles(indices,0);
                other.RecalculateNormals();
                mesh.SetUVs(1,relaxed.points);
                mesh.SetUVs(2,other.normals);
                var bounds=mesh.bounds;
                bounds.Encapsulate(other.bounds);
                mesh.bounds=bounds;
                Object.DestroyImmediate(other);
            }
            string path="Assets/Art/Galley/"+name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing){
                EditorUtility.CopySerialized(mesh,existing);
                Object.DestroyImmediate(mesh);mesh=existing;
            }else AssetDatabase.CreateAsset(mesh,path);
            if(!node.TryGetComponent<MeshFilter>(out var filter))filter=node.gameObject.AddComponent<MeshFilter>();
            if(!node.TryGetComponent<MeshRenderer>(out var renderer))renderer=node.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh=mesh;renderer.sharedMaterials=new[]{material};
            return mesh;
        }
    }
}
