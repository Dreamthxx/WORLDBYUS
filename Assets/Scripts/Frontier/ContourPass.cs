using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Boxsand.Frontier
{
    // Reuse the animated renderers, including the simulated robe. The opaque
    // depth buffer hides the expanded shell inside the model and behind walls.
    internal sealed class ContourPass : ScriptableRenderPass, IDisposable
    {
        readonly Camera lens;
        readonly Plane[] planes=new Plane[6];
        readonly Material ink;
        internal bool Enabled=true;
        sealed class PassData
        {
            internal Material ink;
            internal int mask;
            internal bool preview;
            internal Vector3 eye;
            internal Plane[] frustum;
        }
        internal ContourPass(Camera camera)
        {
            lens=camera;
            ink=CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("Contour"));
            ink.SetVector("_ClothGrid",new Vector4(MantleMotion.Columns,MantleMotion.Rows,0,0));
            renderPassEvent=RenderPassEvent.BeforeRenderingTransparents;
            RenderPipelineManager.beginCameraRendering+=Enqueue;
        }
        void Enqueue(ScriptableRenderContext context,Camera camera)
        {
            if(!Enabled||camera!=lens||ToonEntity.Visible.Count==0)return;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
        {
            var textures=frame.Get<UniversalResourceData>();
            using var pass=graph.AddRasterRenderPass<PassData>("Character silhouette",out var data);
            data.ink=ink;data.mask=lens.cullingMask;data.eye=lens.transform.position;data.preview=lens.orthographic;
            // A single player is normally on screen. With several actors,
            // skip off-camera parts before submitting their outline draws.
            data.frustum=null;
            if(ToonEntity.Visible.Count>1){
                GeometryUtility.CalculateFrustumPlanes(lens,planes);
                data.frustum=planes;
            }
            pass.SetRenderAttachment(textures.activeColorTexture,0,AccessFlags.ReadWrite);
            pass.SetRenderAttachmentDepth(textures.activeDepthTexture,AccessFlags.Read);
            pass.SetRenderFunc(static (PassData d,RasterGraphContext context)=>{
                foreach(var actor in ToonEntity.Visible){
                    if(actor.Cutaway>0||!d.preview&&(actor.transform.position-d.eye).sqrMagnitude>32*32)continue;
                    foreach(var (source,count,hem) in actor.pieces){
                        if(!source||!source.enabled||!source.gameObject.activeInHierarchy||source.forceRenderingOff||
                            (d.mask&(1<<source.gameObject.layer))==0)continue;
                        if(d.frustum!=null){
                            var bounds=source.bounds;
                            bounds.Expand(.05f);
                            if(!GeometryUtility.TestPlanesAABB(d.frustum,bounds))continue;
                        }
                        for(int i=0;i<count;i++)context.cmd.DrawRenderer(source,d.ink,i,0);
                        if(hem)context.cmd.DrawRenderer(source,d.ink,0,1);
                    }
                }
            });
        }
        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering-=Enqueue;
            CoreUtils.Destroy(ink);
        }
    }
}
