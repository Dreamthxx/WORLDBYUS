using System.Collections.Generic;
using Boxsand.Magic;
using UnityEngine;

namespace Boxsand.Environment
{
    // Single bounded dynamic mesh for short-lived spray, frost, mist and arcs.
    [DefaultExecutionOrder(50)]
    public sealed class FlowEffects : MonoBehaviour
    {
        struct Trace
        {
            public Vector3 p,v;
            public float left,life,width;
            public int mode;
        }
        readonly Trace[] pool=new Trace[640];
        readonly List<Vector3> vertices=new(2560);
        readonly List<Vector4> state=new(2560),uv=new(2560);
        readonly List<int> triangles=new(3840);
        int count;
        Mesh mesh;
        Material particles;
        Transform eye;

        public void Init(Material mat)
        {
            var obj=new GameObject("Spray and discharges",typeof(MeshRenderer),typeof(MeshFilter));
            obj.transform.SetParent(transform,false);
            mesh=new Mesh{name="Transient matter"};
            mesh.MarkDynamic();
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.GetComponent<MeshRenderer>();
            // The transparent corners of ripple and spray quads must never
            // occlude the liquid, even when the camera changes the sort order.
            particles=new Material(mat){name="Surface spray",renderQueue=3000};
            particles.SetFloat("_DepthWrite",0);
            particles.SetFloat("_Faces",0);
            renderer.sharedMaterial=particles;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            eye=Camera.main.transform;
        }
        public void Clear(){count=0;mesh.Clear();}
        void Add(int mode,Vector3 p,Vector3 velocity,float width,float life)
        {
            if(count>=pool.Length)return;
            pool[count++]=new Trace{mode=mode,p=p,v=velocity,width=width,life=life,left=life};
        }
        public void Cloud(Vector3 p,Medium m)
        {
            if(count>=240)return;
            var drift=Random.insideUnitSphere;
            Add(m==Medium.Smoke?25:m==Medium.Steam?24:26,p,Vector3.up*.8f+drift*.29f,.32f+drift.x*.089f,.82f+drift.z*.22f);
        }
        public void Ripple(Vector3 p,float width)=>Add(22,p,Vector3.zero,width,.85f);
        public void Spray(Vector3 p,int n,float strength,bool shards=false)
        {
            for(int i=0;i<n && count<400;i++)
                Add(shards?21:20,p+Random.insideUnitSphere*.18f,(Vector3.up+Random.insideUnitSphere)*strength*.76f,
                    Random.Range(.013f,.047f),Random.Range(.32f,.68f));
        }
        public void Arc(Vector3 a,Vector3 b,bool fork)
        {
            var mid=(a+b)*.5f+Random.insideUnitSphere*.072f+Vector3.up*.05f;
            Add(23,a,mid-a,.056f,.117f);Add(23,mid,b-mid,.056f,.117f);
            if(fork)Add(23,mid,Random.insideUnitSphere*.19f+Vector3.up*.12f,.028f,.12f);
        }
        void LateUpdate()
        {
            if(count==0 || Time.deltaTime<=0 || !eye)return;
            vertices.Clear();state.Clear();uv.Clear();triangles.Clear();
            float dt=Time.deltaTime;
            for(int k=count-1;k>=0;k--)
            {
                ref var a=ref pool[k];
                a.left-=dt;
                if(a.left<=0){pool[k]=pool[--count];continue;}
                float f=a.left/a.life;
                Vector3 x=eye.right*a.width,y=eye.up*a.width,p=a.p;
                if(a.mode==23)
                {
                    x=Vector3.Cross(a.v,eye.forward).normalized*a.width;
                    y=a.v*.53f;p+=a.v*.5f;
                }
                else if(a.mode==22)
                {
                    float radius=a.width*(1-f*f);
                    x=Vector3.right*radius;y=Vector3.forward*radius;
                }
                else
                {
                    if(a.mode<22)
                    {
                        a.v.y-=16*dt;
                        y=a.v.normalized*a.width*1.74f;
                        x=Vector3.Cross(y,eye.forward).normalized*a.width*.68f;
                    }
                    else {x*=1.78f-1.36f*f;y*=1.49f-f;a.v.x+=dt*.25f;}
                    a.p+=a.v*dt;
                }
                int n=vertices.Count;
                vertices.Add(p-x-y);vertices.Add(p-x+y);vertices.Add(p+x+y);vertices.Add(p+x-y);
                for(int j=0;j<4;j++)state.Add(new Vector4(0,a.mode,f,0));
                uv.Add(new Vector4(-1,-1));uv.Add(new Vector4(-1,1));uv.Add(new Vector4(1,1));uv.Add(new Vector4(1,-1));
                triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);
                triangles.Add(n);triangles.Add(n+2);triangles.Add(n+3);
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,state);mesh.SetUVs(1,uv);mesh.SetTriangles(triangles,0);
        }
        void OnDestroy(){
            if(mesh)Destroy(mesh);
            if(particles)Destroy(particles);
        }
    }
}
