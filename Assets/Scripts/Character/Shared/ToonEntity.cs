using System.Collections.Generic;
using UnityEngine;

namespace Boxsand
{
    // Attach once to an actor's visual root. Opaque model parts share the same
    // lighting ramp. Effects and transparent materials retain their own shaders.
    [DisallowMultipleComponent]
    public sealed class ToonEntity : MonoBehaviour
    {
        internal static readonly List<ToonEntity> Visible=new();
        internal readonly List<(Renderer source,int count,bool hem)> pieces=new();
        readonly List<(Renderer source,Material[] colors,MeshFilter filter,Mesh original)> saved=new();
        readonly Dictionary<Material,Material> paints=new();
        readonly Dictionary<Mesh,Mesh> joined=new();
        bool started;
        internal float Cutaway {get;private set;}
        // Only the actor's own material copies take the screen-door variant.
        // All layers of the robe discard the same pixels, including the hood.
        float occlusion,concealed;
        internal void RevealBehind(float amount){occlusion=amount;Fade();}
        internal void Conceal(float amount){concealed=amount;Fade();}
        internal void HurtTint(float strength){
            foreach(var paint in paints.Values)paint.SetFloat("_HitTint",strength);
        }
        void Fade()
        {
            float amount=Mathf.Max(occlusion,.81f*concealed);
            amount=Mathf.Round(Mathf.Clamp01(amount)*16)/16;
            if(amount==Cutaway)return;
            foreach(var paint in paints.Values){
                if(amount==0)paint.DisableKeyword("CHARACTER_CUTAWAY");
                else{
                    if(Cutaway==0)paint.EnableKeyword("CHARACTER_CUTAWAY");
                    paint.SetFloat("_Cutaway",amount);
                }
            }
            Cutaway=amount;
        }

        // Pooled assemblies already use EntityCel. Keep their renderer list across
        // toggles, including when the workshop switches the preview layer off.
        bool palette;
        internal static ToonEntity Palette(Transform root){
            var group=root.gameObject.AddComponent<ToonEntity>();
            group.palette=true;
            if(group.isActiveAndEnabled)Visible.Add(group);
            return group;
        }
        void Start(){started=true;if(!palette)Dress();}
        void OnEnable(){if(palette)Visible.Add(this);else if(started)Dress();}
        internal void Dress()
        {
            var shader=Resources.Load<Shader>("EntityCel");
            foreach(var source in GetComponentsInChildren<Renderer>(true)){
                if(source is not (MeshRenderer or SkinnedMeshRenderer))continue;
                var filter=source.GetComponent<MeshFilter>();
                var mesh=filter?filter.sharedMesh:source is SkinnedMeshRenderer skin?skin.sharedMesh:null;
                if(!mesh)continue;
                var colors=source.sharedMaterials;
                if(colors.Length==0||System.Array.Exists(colors,m=>!m||m.renderQueue>2500||!m.HasProperty("_BaseColor")||
                    m.IsKeywordEnabled("_ALPHATEST_ON")))continue;
                bool cloth=source.TryGetComponent<MantleMotion>(out _);
                bool combine=filter&&!cloth&&mesh.isReadable&&mesh.subMeshCount>1&&
                    System.Array.TrueForAll(colors,m=>m==colors[0]);
                saved.Add((source,colors,filter,combine?mesh:null));
                if(combine){
                    // Merge identical fabric sections once. Retain the imported
                    // mesh and never copy the dynamically simulated mantle.
                    if(!joined.TryGetValue(mesh,out var merged)){
                        merged=Instantiate(mesh);
                        merged.triangles=mesh.triangles;
                        joined.Add(mesh,merged);
                    }
                    filter.sharedMesh=merged;
                }
                var palette=new Material[combine?1:colors.Length];
                for(int i=0;i<palette.Length;i++){
                    var color=colors[i];
                    if(color.shader==shader){palette[i]=color;continue;}
                    if(!paints.TryGetValue(color,out var paint)){
                        paint=new Material(shader){name=color.name+" • Cel"};
                        paint.SetColor("_BaseColor",color.GetColor("_BaseColor"));
                        if(color.HasProperty("_BaseMap")&&color.GetTexture("_BaseMap")){
                            paint.SetTexture("_BaseMap",color.GetTexture("_BaseMap"));
                            paint.SetTextureScale("_BaseMap",color.GetTextureScale("_BaseMap"));
                            paint.SetTextureOffset("_BaseMap",color.GetTextureOffset("_BaseMap"));
                        }
                        paints.Add(color,paint);
                    }
                    palette[i]=paint;
                }
                source.sharedMaterials=palette;
                int parts=combine?1:mesh.subMeshCount;
                // Leave the small facial features inside the hood free of ink.
                if(source.name=="Hood")parts=Mathf.Min(2,parts);
                pieces.Add((source,parts,cloth));
            }
            Visible.Add(this);Fade();
        }
        void OnDisable()=>Release();
        internal void Release()
        {
            occlusion=Cutaway=0;
            Visible.Remove(this);
            if(palette)return;
            foreach(var (source,colors,filter,mesh) in saved){
                if(source)source.sharedMaterials=colors;
                if(filter&&mesh)filter.sharedMesh=mesh;
            }
            foreach(var paint in paints.Values)UnityEngine.Rendering.CoreUtils.Destroy(paint);
            foreach(var mesh in joined.Values)UnityEngine.Rendering.CoreUtils.Destroy(mesh);
            saved.Clear();pieces.Clear();paints.Clear();joined.Clear();
        }
    }
}
