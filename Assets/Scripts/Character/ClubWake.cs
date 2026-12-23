using UnityEngine;
using UnityEngine.Rendering;

namespace Boxsand
{
    // One dynamic strip, in world space. Only swept segments of the striking end
    // enter the strip. Its fading tail never participates in hit detection.
    internal sealed class ClubWake
    {
        const int Count=12;
        const float Lifetime=.12f;
        readonly Vector3[] points=new Vector3[Count*2];
        readonly Vector2[] uv=new Vector2[Count*2];
        readonly float[] times=new float[Count];
        readonly Mesh mesh;
        readonly Material paint;
        readonly MeshRenderer renderer;
        int count;
        internal bool Visible=>renderer.enabled;

        internal ClubWake()
        {
            var obj=new GameObject("Club wake",typeof(MeshFilter),typeof(MeshRenderer));
            mesh=new Mesh{name="Club sweep"};
            mesh.MarkDynamic();
            mesh.vertices=points;
            var indices=new int[6*(Count-1)];
            for(int i=0;i<Count-1;i++){
                int k=i*6,p=i*2;
                indices[k]=p;indices[k+1]=p+1;indices[k+2]=p+2;
                indices[k+3]=p+1;indices[k+4]=p+3;indices[k+5]=p+2;
            }
            mesh.triangles=indices;
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            renderer=obj.GetComponent<MeshRenderer>();
            paint=new Material(Resources.Load<Shader>("ClubWake"));
            renderer.sharedMaterial=paint;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            Clear();
        }

        internal void Sample(float now,Vector3 inner,Vector3 outer)
        {
            if(count==Count)DropFirst();
            times[count]=now;
            points[count*2]=inner;
            points[count*2+1]=outer;
            count++;
        }
        void DropFirst()
        {
            count--;
            System.Array.Copy(points,2,points,0,count*2);
            System.Array.Copy(times,1,times,0,count);
        }
        internal void Draw(float now)
        {
            if(count==0)return;
            while(count>0&&now-times[0]>=Lifetime)DropFirst();
            if(count<2){renderer.enabled=false;return;}
            for(int i=0;i<count;i++){
                float alpha=1-(now-times[i])/Lifetime;
                uv[2*i]=new Vector2(alpha,0);
                uv[2*i+1]=new Vector2(alpha,1);
            }
            // Collapse unused triangles so a new stroke cannot bridge an old one.
            for(int i=count*2;i<points.Length;i++)points[i]=points[count*2-1];
            mesh.vertices=points;mesh.uv=uv;
            mesh.RecalculateBounds();
            renderer.enabled=true;
        }
        internal void Clear(){count=0;if(renderer)renderer.enabled=false;}
        internal void Dispose()
        {
            if(renderer)Object.Destroy(renderer.gameObject);
            Object.Destroy(paint);Object.Destroy(mesh);
        }
    }
}
