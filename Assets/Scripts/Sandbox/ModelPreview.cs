using UnityEngine;
using UnityEngine.UIElements;
using Boxsand.Magic;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        // Only the display model is enabled during an off-screen render. No colliders or gameplay scripts.
        readonly AbilityRigs displayModels=new();
        AbilityRigs.Rig displayed;
        Camera modelCamera;
        Frontier.ContourPass modelInk;
        RenderTexture modelTexture;
        Image modelImage;
        Button nextModel;
        Label chartCaption;
        int page;
        SpellStage theatre;
        VisualElement playhead;
        Button pausePlay;
        float pausedAt=-1,nextPreview;
        void PausePlay(){
            if(pausedAt<0){pausedAt=Time.unscaledTime;pausePlay.text="계속 재생";}
            else{chartStart+=Time.unscaledTime-pausedAt;pausedAt=-1;pausePlay.text="일시 정지";}
        }
        void RestartPlay(){
            pausedAt=-1;nextPreview=0;chartStart=Time.unscaledTime;
            pausePlay.text="일시 정지";
        }

        void SetPage(int index){
            displayModels.Release(displayed);displayed=null;
            var plans=trialView!=null&&(trialView.result.triangles>0||trialView.result.skins>0)?design?.blueprints:null;
            bool Used(int i)=>plans[i]!=null&&(trialView.result.modelMask&(1<<i))!=0;
            bool any=false;
            if(plans!=null)for(int n=1;n<plans.Length;n++)if(Used(n))any=true;
            Display(nextModel,any);
            if(!any)index=0;
            while(index>0&&index<plans.Length&&!Used(index))index++;
            page=index>0&&index>=plans.Length?0:index;
            bool ready=trialView!=null||design is {Scripted:false};
            Display(modelImage,ready);
            chartCaption.text=ready?page>0?"모형 회전":"시전 미리보기":"";
            nextModel.text="모형 보기";
            Display(playhead,ready&&page==0);Display(pausePlay,ready);
            if(!ready)return;
            RestartPlay();
            if(!modelCamera){
                var go=new GameObject("Workshop model camera");
                modelCamera=go.AddComponent<Camera>();modelCamera.enabled=false;
                modelInk=new Frontier.ContourPass(modelCamera);
                modelCamera.clearFlags=CameraClearFlags.SolidColor;
                modelCamera.backgroundColor=new Color32(38,49,59,255);
                modelCamera.orthographic=true;modelCamera.nearClipPlane=.05f;modelCamera.farClipPlane=40;
                modelCamera.allowHDR=false;modelCamera.cullingMask=1<<31;modelCamera.useOcclusionCulling=false;
                modelTexture=new RenderTexture(896,512,24){name="Workshop preview"};
                modelCamera.targetTexture=modelTexture;modelCamera.aspect=896f/512;modelImage.image=modelTexture;
            }
            if(page==0){
                theatre??=new SpellStage(world,caster.Motor.transform);
                theatre.Select(design,trialView);
                chartStart=Time.unscaledTime;
                return;
            }
            var plan=plans[page];
            displayed=displayModels.Add(world,null,new AbilityCommand{model=page,duration=15},null,plan);
            for(int i=0;i<=plan.count;i++)displayed.pivots[i].gameObject.layer=31;
            if(plan.player)displayed.avatar.Layer(31);
            else if(plan.actor)displayed.actor.root.gameObject.layer=31;
            displayed.root.gameObject.SetActive(false);
            bool more=false;
            for(int i=page+1;i<plans.Length;i++)if(Used(i))more=true;
            chartCaption.text="입체 모형   /   "+page;
            nextModel.text=more?"다음 모형":"시전 보기";
            chartStart=Time.unscaledTime;
        }
        void RenderPage(){
            if(!controls.Editing||pausedAt>=0||Time.unscaledTime<nextPreview)return;
            if(controls.LowPower)nextPreview=Time.unscaledTime+.095f;
            if(page==0){
                if(theatre!=null&&(trialView!=null||design is {Scripted:false})){
                    float time=Time.unscaledTime-chartStart;
                    theatre.Render(modelCamera,time);modelImage.MarkDirtyRepaint();
                    playhead.style.width=Length.Percent(100*theatre.Progress(time));
                }
                return;
            }
            if(displayed==null||!modelCamera)return;
            float age=Time.unscaledTime-chartStart;
            var plan=displayed.data.plan;
            var bounds=plan.bounds;
            displayed.Tick(Mathf.Max(0,age-displayed.age));
            var heading=Quaternion.Euler(0,24+age*18,0);
            var center=new Vector3(0,-96,0);
            displayed.root.SetPositionAndRotation(center-heading*bounds.center,heading);
            float span=Mathf.Max(.2f,bounds.extents.magnitude);
            modelCamera.orthographicSize=span*1.14f/Mathf.Min(1,modelCamera.aspect);
            modelCamera.transform.position=center+new Vector3(0,.47f,1)*16;
            modelCamera.transform.LookAt(center);
            displayed.root.gameObject.SetActive(true);
            try{modelCamera.Render();}
            finally{displayed.root.gameObject.SetActive(false);}
            modelImage.MarkDirtyRepaint();
        }
        void DisposePreview(){
            theatre?.Dispose();displayModels.Dispose();
            modelInk?.Dispose();modelInk=null;
            if(modelCamera)Destroy(modelCamera.gameObject);
            if(modelTexture){modelTexture.Release();Destroy(modelTexture);}
        }
    }
}
