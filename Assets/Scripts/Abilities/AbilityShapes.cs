using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    // Opaque shapes share the same light ramp as actors. Translucency uses the cutaway variant.
    internal sealed class AbilityShapes
    {
        sealed class Part
        {
            internal LuaCast owner;
            internal int id;
            internal float life,spin;
            internal Transform t;
            internal MeshRenderer renderer;
            internal MeshFilter mesh;
        }
        readonly List<Part> pool=new();
        readonly Dictionary<string,Mesh> geometry=new();
        MaterialPropertyBlock tint;
        Material paint,fade;
        Mesh Form(string type)
        {
            if(geometry.TryGetValue(type,out Mesh existing))return existing;
            const int n=14;
            int steps=type switch{"box" or "blade"=>4,"ring" or "lens"=>36,"gem"=>6,_=>n};
            var verts=new List<Vector3>();var faces=new List<int>();
            void Row(float width,float y,float depth)
            {
                int start=verts.Count;
                for(int i=0;i<steps;i++){
                    float a=(i+(type=="box"?.5f:0))*Mathf.PI*2/steps;
                    verts.Add(new Vector3(Mathf.Cos(a)*width,y,Mathf.Sin(a)*depth));
                    if(start==0)continue;
                    int k=start+i,j=start+(i+1)%steps;
                    faces.Add(k-steps);faces.Add(k);faces.Add(j);
                    faces.Add(k-steps);faces.Add(j);faces.Add(j-steps);
                }
            }
            if(type=="gem"){
                Row(0,-.5f,0);Row(.46f,-.2f,.46f);Row(.5f,.14f,.5f);Row(.28f,.37f,.28f);Row(0,.5f,0);
            }else if(type=="lens"||type=="spindle"||type=="shell"){
                for(int j=0;j<=16;j++){
                    float f=j/16f;
                    float width=type=="lens"?.5f*Mathf.Pow(1-Mathf.Abs(2*f-1),.38f):
                        type=="spindle"?.5f*Mathf.Sin(f*Mathf.PI):.5f*Mathf.Cos(f*Mathf.PI*.5f);
                    Row(width,f-.5f,width);
                }
            }else if(type=="sphere"||type=="ring"){
                for(int i=0;i<=10;i++){
                    float a=type=="sphere"?Mathf.PI*(i*.1f-.5f):Mathf.PI*i*.2f;
                    float w=type=="sphere"?.5f*Mathf.Cos(a):.43f+.07f*Mathf.Cos(a);
                    Row(w,.5f*Mathf.Sin(a),w);
                }
            }else{
                float w=type=="box"?.7071f:.5f;
                Row(0,-.5f,0);Row(w,-.5f,w);
                if(type=="blade")Row(.38f,.22f,.32f);
                else if(type!="cone")Row(w,.5f,w);
                Row(0,.5f,0);
            }
            var mesh=new Mesh{name="Ability "+type};
            var flat=new Vector3[faces.Count];
            for(int i=0;i<flat.Length;i++){flat[i]=verts[faces[i]];faces[i]=i;}
            mesh.vertices=flat;mesh.SetTriangles(faces,0);mesh.RecalculateNormals();mesh.UploadMeshData(true);
            geometry.Add(type,mesh);return mesh;
        }
        internal void Add(LuaCast owner,in AbilityCommand c,Transform root)
        {
            Part p=null;
            foreach(var candidate in pool)if(!candidate.t.gameObject.activeSelf){p=candidate;break;}
            if(p==null){
                if(pool.Count>=48)throw new System.InvalidOperationException("외형 한도");
                var go=new GameObject("Ability visual");go.transform.SetParent(root,false);if(owner==null)go.layer=31;
                p=new Part{t=go.transform,renderer=go.AddComponent<MeshRenderer>(),mesh=go.AddComponent<MeshFilter>()};
                if(!paint){
                    paint=new Material(Resources.Load<Shader>("EntityCel"));
                    fade=new Material(paint);fade.EnableKeyword("CHARACTER_CUTAWAY");
                }
                p.renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                pool.Add(p);
            }
            p.owner=owner;p.id=c.id;p.life=c.duration;p.spin=c.spin;
            p.t.gameObject.SetActive(true);p.mesh.sharedMesh=Form(c.shape);
            var facing=Vector3.ProjectOnPlane(owner?.forward??Vector3.forward,Vector3.up);
            p.t.SetPositionAndRotation(c.at,Quaternion.LookRotation(facing.sqrMagnitude>.001f?facing:Vector3.forward));
            p.t.localScale=c.size;
            tint??=new MaterialPropertyBlock();
            tint.Clear();p.renderer.sharedMaterial=paint;
            tint.SetColor("_BaseColor",c.look.Painted?c.look.Light(c.aspect):SpellVisual.Tint(c.aspect));
            p.renderer.SetPropertyBlock(tint);
        }
        internal Vector3? Position(LuaCast owner,int id)
        {
            foreach(var p in pool)if(p.t.gameObject.activeSelf&&p.owner==owner&&p.id==id)return p.t.position;
            return null;
        }
        static void Hide(Part p){p.owner=null;p.t.gameObject.SetActive(false);}
        internal void Change(LuaCast owner,in AbilityCommand c)
        {
            foreach(var p in pool)if(p.t.gameObject.activeSelf&&p.owner==owner&&p.id==c.id){
                if(c.op==Op.Rotate)p.t.rotation=Quaternion.Euler(c.direction);
                if(c.op==Op.Shade){
                    p.renderer.GetPropertyBlock(tint);
                    var rgb=c.direction;
                    var color=Color.Lerp(new Color(rgb.x,rgb.y,rgb.z),Color.gray,.38f);
                    p.renderer.sharedMaterial=c.power<1?fade:paint;
                    tint.SetFloat("_Cutaway",1-c.power);tint.SetColor("_BaseColor",color);p.renderer.SetPropertyBlock(tint);
                }
                if(c.op==Op.Remove)Hide(p);
                else if(c.op==Op.Resize)p.t.localScale=c.size;
                else if(c.op==Op.Move)p.t.position=c.at;
                return;
            }
        }
        internal void Shift(Vector3 d){foreach(var p in pool)if(p.owner!=null)p.t.position+=d;}
        internal void Tick(float dt)
        {
            foreach(var p in pool)if(p.t.gameObject.activeSelf){
                if((p.life-=dt)<=0)Hide(p);else if(p.spin!=0)p.t.Rotate(0,p.spin*dt,0);
            }
        }
        internal void Clear(LuaCast owner){foreach(var p in pool)if(p.owner==owner)Hide(p);}
        internal void Dispose(){foreach(var mesh in geometry.Values)Object.Destroy(mesh);if(paint)Object.Destroy(paint);if(fade)Object.Destroy(fade);}
    }
}
