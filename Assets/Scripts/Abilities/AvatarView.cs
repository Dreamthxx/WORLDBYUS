using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    // The player uses a joint hierarchy with rigid mesh pieces. Copy only transforms
    // and render data, never a motor, scripts, camera, colliders or gameplay identity.
    internal sealed class AvatarView
    {
        readonly List<(Transform source,Transform view)> nodes=new();
        readonly List<(MeshRenderer source,MeshRenderer view,int parts,bool hem)> surfaces=new();
        readonly Transform[] bones=new Transform[(int)RigSocket.Count];
        readonly Quaternion[] rest=new Quaternion[(int)RigSocket.Count];
        internal readonly Transform root;
        internal Transform At(RigSocket joint)=>bones[(int)joint];
        internal bool live;

        internal AvatarView(Transform player,Transform parent){
            root=new GameObject("Lua player skin").transform;
            root.SetParent(parent,false);
            var model=player.Find("Model");
            if(!model)model=player.GetComponentInChildren<LocomotionAnimator>(true)?.transform;
            if(!model||model==player){
                foreach(Transform child in player)if(child.GetComponentInChildren<MeshFilter>(true))Copy(child,root);
            }else Copy(model,root);
        }
        void Copy(Transform source,Transform parent){
            var node=new GameObject(source.name).transform;
            node.SetParent(parent,false);
            nodes.Add((source,node));
            if(BodyProfile.PlayerBones.TryGetValue(source.name,out var joint))bones[(int)joint]=node;
            if(source.TryGetComponent<MeshFilter>(out var mesh)&&mesh.sharedMesh&&source.TryGetComponent<MeshRenderer>(out var renderer)){
                node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;
                var view=node.gameObject.AddComponent<MeshRenderer>();
                view.sharedMaterials=renderer.sharedMaterials;
                int parts=mesh.sharedMesh.subMeshCount;
                surfaces.Add((renderer,view,source.name=="Hood"?Mathf.Min(parts,2):parts,source.TryGetComponent<MantleMotion>(out _)));
            }
            foreach(Transform child in source)Copy(child,node);
        }
        internal void Begin(ToonEntity ink,bool mirror){
            live=mirror;
            foreach(var s in surfaces){
                s.view.SetPropertyBlock(null);
                ink.pieces.Add((s.view,s.parts,s.hem));
            }
            Sample(true);root.gameObject.SetActive(true);
        }
        internal void Sample(bool force=false){
            if(live||force){
                foreach(var (src,dst) in nodes){
                    if(!src)continue;
                    dst.SetLocalPositionAndRotation(src.localPosition,src.localRotation);
                    dst.localScale=src.localScale;
                }
                foreach(var s in surfaces)if(s.source)s.view.enabled=s.source.enabled&&s.source.gameObject.activeInHierarchy;
                for(int i=0;i<bones.Length;i++)if(bones[i])rest[i]=bones[i].localRotation;
            }else{
                for(int i=0;i<bones.Length;i++)if(bones[i])bones[i].localRotation=rest[i];
            }
        }
        internal void Tint(MaterialPropertyBlock block){
            foreach(var s in surfaces)s.view.SetPropertyBlock(block);
        }
        internal void Layer(int layer){
            root.gameObject.layer=layer;
            foreach(var n in nodes)n.view.gameObject.layer=layer;
        }
    }
}
