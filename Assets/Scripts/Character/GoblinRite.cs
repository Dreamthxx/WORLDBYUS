using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Boxsand
{
    // One reusable mesh per active caster, no colliders or extra lights.
    internal sealed class GoblinRite
    {
        const int Count=24;
        readonly Vector3[] vertices=new Vector3[Count*6];
        readonly Mesh mesh=new(){name="Willow rite"};
        readonly Material paint=new(Resources.Load<Shader>("EntityCel"));
        readonly GameObject obj=new("Willow rite",typeof(MeshFilter),typeof(MeshRenderer));
        internal GoblinRite()
        {
            paint.SetFloat("_Palette",1);
            paint.SetColor("_BaseColor",Color.white);
            var triangles=new int[Count*24];
            var colors=new Color[vertices.Length];
            for(int i=0;i<Count;i++){
                int k=i*6;
                Color tint=i%3==0?new Color32(217,187,119,255):i%3==1?
                    new Color32(113,191,168,255):new Color32(69,121,108,255);
                for(int j=0;j<6;j++)colors[k+j]=tint.linear;
                for(int j=0;j<4;j++){
                    int q=i*24+j*6,a=k+1+j,b=k+1+(j+1)%4;
                    triangles[q]=k;triangles[q+1]=a;triangles[q+2]=b;
                    triangles[q+3]=k+5;triangles[q+4]=b;triangles[q+5]=a;
                }
            }
            mesh.MarkDynamic();mesh.vertices=vertices;mesh.colors=colors;mesh.triangles=triangles;
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=paint;renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
        internal void Draw(Vector3 point,Vector3 tip,float t,bool heal)
        {
            obj.SetActive(true);obj.transform.position=point;
            float fade=SmoothStep(0,1,Clamp01(t*5))*(1-SmoothStep(0,1,InverseLerp(1.17f,1.54f,t)));
            float burst=SmoothStep(0,1,InverseLerp(.91f,1.06f,t));
            for(int i=0;i<Count;i++){
                float angle=i*2.4f+(heal?t*4:0);
                var radial=new Vector3(Cos(angle),0,Sin(angle));
                Vector3 center,axis;
                float width;
                if(heal||i>=18){
                    float f=Repeat(t*1.35f+i*.177f,1);
                    center=heal&&i<12?Lerp(tip-point,up*.88f,f)+up*(.42f*Sin(PI*f)):
                        (heal?up*(.1f+f*1.32f):tip-point+up*(f-.5f)*.45f)+radial*(heal?.46f:.15f);
                    axis=(up+Cross(up,radial)*.55f)*(.087f*fade);
                    width=.036f*fade;
                }else{
                    float r=i<12?1.04f:.48f;
                    float h=fade*(.13f+.09f*t+burst*(.82f+.32f*Sin(i*13)));
                    axis=(up-radial*.27f)*(h*.59f);
                    center=radial*r+axis-up*.065f;
                    width=(.042f+.067f*burst)*fade;
                }
                var across=Cross(up,radial)*width;
                int k=i*6;
                vertices[k]=center-axis;vertices[k+5]=center+axis;
                vertices[k+1]=center+radial*width;vertices[k+2]=center+across;
                vertices[k+3]=center-radial*width;vertices[k+4]=center-across;
            }
            mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();
        }
        internal void Shift(Vector3 delta)=>obj.transform.position+=delta;
        internal void Hide(){if(obj)obj.SetActive(false);}
        internal void Dispose(){Object.Destroy(obj);Object.Destroy(mesh);Object.Destroy(paint);}
    }
}
