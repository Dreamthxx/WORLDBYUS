using UnityEngine;
using UnityEngine.Rendering;

namespace Boxsand.Magic
{
    // A single small mesh per impact channel. Positions encode local launch
    // velocities. The vertex shader handles drag, gravity and camera alignment.
    internal sealed class ImpactBurst
    {
        readonly Mesh mesh;
        readonly Material ink;
        readonly MeshRenderer view;
        float start,span;
        internal bool Visible=>view.enabled;
        internal ImpactBurst(Transform parent,string name)
        {
            var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(parent,false);
            view=obj.GetComponent<MeshRenderer>();
            view.shadowCastingMode=ShadowCastingMode.Off;
            view.receiveShadows=false;
            ink=new Material(Resources.Load<Shader>("ImpactBurst"));
            view.sharedMaterial=ink;
            // Dust, momentary contact glint, then flecks. The last axis follows
            // the incoming weapon. A few loose grains spray back off the surface.
            Vector3[] drift={
                new(-.36f,.38f,.35f),new(.52f,.06f,.58f),new(.23f,.48f,-.24f),new(-.62f,-.1f,.1f),
                new(.03f,.1f,.17f),new(.2f,.12f,1.5f),
                new(-.4f,1.9f,2.5f),new(1.3f,1.7f,.82f),new(-2.4f,.4f,1.8f),
                new(.8f,-.42f,2.7f),new(.5f,1.38f,-.94f),new(-1.9f,1.3f,.1f),
                new(.46f,-1.3f,1.2f),new(-.42f,1.42f,1.47f),new(1.82f,.2f,2.2f)
            };
            var vertices=new Vector3[drift.Length*4];
            var uv=new Vector2[vertices.Length];
            var kind=new Vector2[vertices.Length];
            var indices=new int[drift.Length*6];
            for(int i=0;i<drift.Length;i++){
                int k=i*4,n=i*6;
                for(int v=0;v<4;v++){
                    vertices[k+v]=drift[i];
                    uv[k+v]=new Vector2(v==0||v==3?-1:1,v<2?-1:1);
                    kind[k+v]=new Vector2(i<4?0:i==4?1:i==5?2:3,(i*7%13)/13f);
                }
                indices[n]=k;indices[n+1]=k+1;indices[n+2]=k+2;
                indices[n+3]=k;indices[n+4]=k+2;indices[n+5]=k+3;
            }
            mesh=new Mesh{name="Contact dust",vertices=vertices,uv=uv,uv2=kind,triangles=indices,
                bounds=new Bounds(Vector3.zero,Vector3.one*4)};
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            Hide();
        }
        internal void Show(Vector3 point,Vector3 direction,float power,Color accent)
        {
            start=Time.time;span=.29f+.09f*power;
            var rotation=direction.sqrMagnitude>.00001f?Quaternion.FromToRotation(Vector3.forward,direction.normalized):Quaternion.identity;
            view.transform.SetPositionAndRotation(point,rotation);
            ink.SetFloat("_Size",.74f+.33f*power);
            ink.SetColor("_Accent",accent);
            ink.SetFloat("_Phase",0);
            view.enabled=true;
        }
        internal void Tick()
        {
            if(!Visible)return;
            float t=(Time.time-start)/span;
            if(t>=1)Hide();
            else ink.SetFloat("_Phase",t);
        }
        internal void Hide()=>view.enabled=false;
        internal void Dispose(){Object.Destroy(mesh);Object.Destroy(ink);if(view)Object.Destroy(view.gameObject);}
    }
}
