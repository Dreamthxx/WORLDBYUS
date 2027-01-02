using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    // A shared branching path. Each joint is a pair of vertices expanded by the
    // shader perpendicular to the local tangent, in the active camera's view.
    internal sealed class StormArc
    {
        static Mesh mesh;
        static Material ink;
        readonly MeshRenderer view;
        readonly MaterialPropertyBlock settings=new();
        internal StormArc(Transform root){
            var child=new GameObject("Discharge"){layer=root.gameObject.layer};
            child.transform.SetParent(root,false);
            if(!mesh)mesh=Build();
            if(!ink)ink=new Material(Resources.Load<Shader>("StormArc"));
            child.AddComponent<MeshFilter>().sharedMesh=mesh;
            view=child.AddComponent<MeshRenderer>();
            view.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows=false;
            view.sharedMaterial=ink;
        }
        internal void Hide()=>view.enabled=false;
        internal void Show(Vector3 direction,float width,EffectStyle look){
            look.Paint(settings,Aspect.Storm);
            float distance=direction.magnitude;
            view.enabled=true;
            var tr=view.transform;
            tr.rotation=Quaternion.LookRotation(direction);
            tr.localScale=new Vector3(Mathf.Min(distance*.14f,1.65f),Mathf.Min(distance*.14f,1.65f),distance);
            settings.SetFloat("_Radius",Mathf.Min(distance*.1f,Mathf.Clamp(width,.055f,.35f)));
        }
        internal void Tick(float t){
            settings.SetFloat("_Age",t);
            view.SetPropertyBlock(settings);
        }
        static Mesh Build(){
            var v=new List<Vector3>();var tangents=new List<Vector3>();
            var data=new List<Vector4>();var triangles=new List<int>();
            var rng=new System.Random(1307);
            float Noise()=>(float)rng.NextDouble()*2-1;
            void Stroke(Vector3[] path,float scale,float seed){
                int start=v.Count;
                for(int i=0;i<path.Length;i++){
                    float t=i/(float)(path.Length-1);
                    var dir=path[Mathf.Min(i+1,path.Length-1)]-path[Mathf.Max(0,i-1)];
                    float w=scale*(seed==0?1+.17f*Noise():1-t*.94f);
                    for(int side=-1;side<=1;side+=2){
                        v.Add(path[i]);tangents.Add(dir);data.Add(new Vector4(side,w,seed,t));
                    }
                    if(i==0)continue;
                    int j=start+(i-1)*2;
                    triangles.Add(j);triangles.Add(j+1);triangles.Add(j+2);
                    triangles.Add(j+1);triangles.Add(j+3);triangles.Add(j+2);
                }
            }
            var spine=new Vector3[33];
            for(int j=0;j<spine.Length;j++){
                float t=j/32f;
                float mask=Mathf.Sin(t*Mathf.PI);
                spine[j]=new Vector3((.37f*Mathf.Sin(12*t)+.17f*Noise())*mask,
                    (.28f*Mathf.Sin(19*t)+.17f*Noise())*mask,t);
            }
            Stroke(spine,1,0);
            for(int i=0;i<12;i++){
                var points=new Vector3[9];
                points[0]=spine[3+i*2];
                float angle=i*2.4f;
                var outward=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),.19f);
                for(int k=1;k<points.Length;k++)
                    points[k]=points[0]+outward*(k*(.09f+.025f*(i%3)))+new Vector3(.1f*Noise(),.11f*Noise(),.017f*Noise());
                Stroke(points,.31f+.08f*(i%3),(i+1)/13f);
            }
            var result=new Mesh{name="Forked discharge"};
            result.SetVertices(v);result.SetNormals(tangents);result.SetUVs(0,data);result.SetTriangles(triangles,0);
            result.bounds=new Bounds(Vector3.forward*.5f,new Vector3(5,5,2));
            result.UploadMeshData(true);return result;
        }
    }
}
