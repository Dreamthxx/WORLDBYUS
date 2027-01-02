using UnityEngine;

namespace Boxsand.Magic
{
    // A short, depth-tested light falloff local to the contact. No camera pass.
    internal sealed class SpellLustre
    {
        static Mesh quad;
        static Material paint;
        readonly MeshRenderer view;
        readonly MaterialPropertyBlock ink=new();
        Color tint;
        internal SpellLustre(Transform root){
            if(!quad){
                quad=new Mesh{name="Spell penumbra"};
                quad.vertices=new Vector3[]{new(-1,-1,0),new(1,-1,0),new(-1,1,0),new(1,1,0)};
                quad.triangles=new[]{0,2,1,1,2,3};
                quad.bounds=new Bounds(Vector3.zero,Vector3.one*2.9f);
                quad.UploadMeshData(true);
            }
            if(!paint)paint=new Material(Resources.Load<Shader>("SpellLustre"));
            view=SpellWeave.Create(root);
            view.name="Local glint";
            view.GetComponent<MeshFilter>().sharedMesh=quad;
            view.sharedMaterial=paint;
        }
        internal void Set(Color c,bool wave=false){
            tint=c;
            ink.SetFloat("_Front",wave?.17f:0);
        }
        internal void Draw(float radius,float power,Vector3 offset=default){
            view.enabled=power>.014f&&radius>.03f;
            if(!view.enabled)return;
            view.transform.localPosition=offset;
            view.transform.localScale=Vector3.one*radius;
            tint.a=power;
            ink.SetColor("_Ink",tint);
            view.SetPropertyBlock(ink);
        }
    }
}
