using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Boxsand
{
    // Request opaque depth only in terrain scenes. Fog is blended in place,
    // before the underside of the water and the particles are rendered.
    internal sealed class WaterView : ScriptableRenderPass,System.IDisposable
    {
        readonly Camera lens;
        readonly Magic.SpellCaster caster;
        readonly Material fog;
        float immersion;
        sealed class Data { internal Material material; }

        internal WaterView(Camera camera,Magic.SpellCaster controller){
            lens=camera;caster=controller;
            fog=CoreUtils.CreateEngineMaterial(Shader.Find("Boxsand/Element surface"));
            renderPassEvent=RenderPassEvent.BeforeRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            RenderPipelineManager.beginCameraRendering+=Enqueue;
        }
        void Enqueue(ScriptableRenderContext context,Camera camera){
            if(camera!=lens||!caster.Motor||!caster.Motor.Gate)return;
            var gate=caster.Motor.Gate;
            if(!gate.Exploring&&!gate.Inside){immersion=0;return;}
            var eye=camera.transform.position;
            float depth=gate.WaterDepth(eye-Vector3.up*.055f)-.055f;
            float target=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.035f,.11f,depth));
            float dt=Time.captureDeltaTime>0?Time.captureDeltaTime:Time.unscaledDeltaTime;
            immersion=Mathf.MoveTowards(immersion,target,dt*9);
            fog.SetVector("_WaterEye",new Vector4(immersion,Mathf.Max(.02f,depth),0,0));
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame){
            if(immersion<=0)return;
            var resources=frame.Get<UniversalResourceData>();
            using var pass=graph.AddRasterRenderPass<Data>("Underwater visibility",out var data);
            data.material=fog;
            pass.UseTexture(resources.cameraDepthTexture,AccessFlags.Read);
            pass.SetRenderAttachment(resources.activeColorTexture,0,AccessFlags.ReadWrite);
            pass.SetRenderFunc(static (Data d,RasterGraphContext ctx)=>
                ctx.cmd.DrawProcedural(Matrix4x4.identity,d.material,1,MeshTopology.Triangles,3));
        }
        public void Dispose(){
            RenderPipelineManager.beginCameraRendering-=Enqueue;
            CoreUtils.Destroy(fog);
        }
    }
}
