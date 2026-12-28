using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand.EditorTools
{
    internal sealed class Sculpt
    {
        readonly Transform origin;
        internal readonly List<Transform> bones=new();
        readonly List<Matrix4x4> bind=new();
        readonly List<Vector3> points=new();
        readonly List<Color32> colors=new();
        readonly List<BoneWeight> weights=new();
        readonly List<int> indices=new();
        int joint;
        Matrix4x4 frame;
        readonly int clay;
        static Vector3 V(float x,float y,float z)=>new(x,y,z);
        internal Sculpt(Transform root,int clay=-1){origin=root;this.clay=clay;}
        internal Transform Joint(string name,Transform parent,Vector3 offset)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition=offset*.01f;
            bones.Add(t);
            bind.Add(t.worldToLocalMatrix*origin.localToWorldMatrix);
            return t;
        }
        internal void Use(Transform t)
        {
            joint=bones.IndexOf(t);
            frame=origin.worldToLocalMatrix*t.localToWorldMatrix;
        }
        void Add(int c,Vector3 point)
        {
            points.Add(frame.MultiplyPoint3x4(point*.01f));
            Color tone=new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
            var tint=tone.linear;
            // Alpha controls soft modelling of unpainted clay in EntityCel.
            if(c==clay)tint.a=0;
            colors.Add(tint);
            weights.Add(new BoneWeight{boneIndex0=joint,weight0=1});
        }
        void Tri(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
        // Rings wind from +Z to +X as seen in the local tangent frame.
        void Ring(int color,int n,Vector3 center,float width,float depth,Quaternion q,bool first)
        {
            int k=points.Count;
            for(int j=0;j<n;j++){
                float t=j*(2*PI/n);
                Add(color,center+q*V(width*Sin(t),0,depth*Cos(t)));
                if(first)continue;
                int u=k+j,v=k+(j+1)%n;
                Tri(u-n,v-n,u);Tri(v-n,v,u);
            }
        }
        void Cap(int n,int rows)
        {
            int first=points.Count-n*rows,last=points.Count-n;
            for(int j=1;j<n-1;j++){
                Tri(first,first+j+1,first+j);
                Tri(last,last+j,last+j+1);
            }
        }
        internal void Form(int c,int n,params (float y,float w,float d,float z)[] rings)
        {
            for(int i=0;i<rings.Length;i++){
                var r=rings[i];
                Ring(c,n,V(0,r.y,r.z),r.w,r.d,Quaternion.identity,i==0);
            }
            Cap(n,rings.Length);
        }
        // Sections along the animal's spine, from tail to muzzle.
        internal void Loft(int color,int n,params (float z,float w,float h,float y)[] rings)
        {
            var q=Quaternion.Euler(90,0,0);
            for(int i=0;i<rings.Length;i++){
                var r=rings[i];
                Ring(color,n,V(0,r.y,r.z),r.w,r.h,q,i==0);
            }
            Cap(n,rings.Length);
        }
        internal void Pole(int c,Vector3 from,Vector3 to,float bottom,float top,int n=9)
        {
            var q=Quaternion.FromToRotation(Vector3.up,to-from);
            Ring(c,n,from,bottom,bottom,q,true);
            Ring(c,n,to,top,top,q,false);
            Cap(n,2);
        }
        internal void Oval(int c,Vector3 o,Vector3 size,float yaw=0,float roll=0,int n=10,float pitch=0)
        {
            var q=Quaternion.Euler(pitch,yaw,roll);
            int m=n<=7?4:6;
            for(int k=0;k<m;k++){
                float r=PI*(.035f+.93f*k/(m-1));
                Ring(c,n,o+q*V(0,-size.y*Cos(r),0),size.x*Sin(r),size.z*Sin(r),q,k==0);
            }
            Cap(n,m);
        }
        internal void Cast(int color,Mesh shape)
        {
            int start=points.Count;
            foreach(var p in shape.vertices)Add(color,p*100);
            foreach(var index in shape.triangles)indices.Add(start+index);
        }
        internal void Ear(int side)
        {
            // One pigment from rim to bowl. Sweep the tips back along the skull.
            Vector3[] edge={V(-2,3,1),V(4,5,0),V(10,7,-3),V(16,9.6f,-7),V(17,9.8f,-8),
                V(16.5f,8,-8),V(14,3,-6),V(10,-2,-4),V(5,-4.75f,-1),V(0,-5,0),V(-2,-2,0)};
            int start=points.Count,n=edge.Length;
            var center=V(5,1,-1);
            void Point(Vector3 p)=>Add(clay,V(side*p.x,p.y,p.z));
            void Face(int a,int b,int c){if(side>0)Tri(a,c,b);else Tri(a,b,c);}
            foreach(var v in edge)Point(v);
            foreach(var v in edge)Point(Vector3.Lerp(v,center,.25f)+V(0,0,1.3f));
            Point(center-V(0,0,.9f));Point(center-V(0,0,3.2f));
            for(int j=0;j<n;j++){
                int u=start+j,v=start+(j+1)%n;
                Face(u,v,u+n);Face(v,v+n,u+n);
                Face(u+n,v+n,start+2*n);Face(v,u,start+2*n+1);
            }
        }
        internal Mesh Finish(Mesh result=null)
        {
            if(result)result.Clear();
            else result=new Mesh();
            result.SetVertices(points);result.SetColors(colors);result.SetTriangles(indices,0);
            result.boneWeights=weights.ToArray();result.bindposes=bind.ToArray();
            result.RecalculateNormals();
            return result;
        }
    }
}
