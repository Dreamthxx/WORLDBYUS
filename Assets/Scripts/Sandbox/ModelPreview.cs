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
        RenderTexture modelTexture;
        Image modelImage;
        Button nextModel;
        Label chartCaption;
        int page;

        void SetPage(int index){
            displayModels.Release(displayed);displayed=null;
            var plans=trialView?.result.triangles>0?design?.blueprints:null;
            bool Used(int i)=>plans[i]!=null&&(trialView.result.modelMask&(1<<i))!=0;
            bool any=false;
            if(plans!=null)for(int n=1;n<plans.Length;n++)if(Used(n))any=true;
            Display(nextModel,any);
            if(!any)index=0;
            while(index>0&&index<plans.Length&&!Used(index))index++;
            page=index>4?0:index;
            Display(modelImage,page!=0);
            if(page==0){
                chartCaption.text="가상 실험장   /   위에서 본 경로";
                nextModel.text="모델 보기";chart.MarkDirtyRepaint();return;
            }
            if(!modelCamera){
                var go=new GameObject("Workshop model camera");
                modelCamera=go.AddComponent<Camera>();modelCamera.enabled=false;
                modelCamera.clearFlags=CameraClearFlags.SolidColor;
                modelCamera.backgroundColor=new Color32(26,34,35,255);
                modelCamera.orthographic=true;modelCamera.nearClipPlane=.05f;modelCamera.farClipPlane=40;
                modelCamera.allowHDR=false;modelCamera.cullingMask=1<<31;modelCamera.useOcclusionCulling=false;
                modelTexture=new RenderTexture(640,400,16){name="Workshop preview"};
                modelCamera.targetTexture=modelTexture;modelImage.image=modelTexture;
            }
            var plan=plans[page];
            displayed=displayModels.Add(world,null,new AbilityCommand{model=page,duration=15},null,plan);
            for(int i=0;i<=plan.count;i++)displayed.pivots[i].gameObject.layer=31;
            displayed.root.gameObject.SetActive(false);
            bool more=false;
            for(int i=page+1;i<plans.Length;i++)if(Used(i))more=true;
            chartCaption.text="입체 모형   /   "+page;
            nextModel.text=more?"다음 모형":"경로 보기";
            chartStart=Time.unscaledTime;
        }
        void RenderPage(){
            if(!controls.Editing)return;
            if(page==0){if(trialView!=null||design is {Scripted:false})chart.MarkDirtyRepaint();return;}
            if(displayed==null||!modelCamera)return;
            float age=Time.unscaledTime-chartStart;
            var plan=displayed.data.plan;
            var bounds=plan.bounds;
            displayed.age=age;displayed.Tick(0);
            var heading=Quaternion.Euler(0,24+age*18,0);
            var center=new Vector3(0,-96,0);
            displayed.root.SetPositionAndRotation(center-heading*bounds.center,heading);
            float span=Mathf.Max(.2f,bounds.extents.magnitude);
            modelCamera.orthographicSize=span*1.07f;
            modelCamera.transform.position=center+new Vector3(0,.47f,1)*16;
            modelCamera.transform.LookAt(center);
            displayed.root.gameObject.SetActive(true);
            try{modelCamera.Render();}
            finally{displayed.root.gameObject.SetActive(false);}
            modelImage.MarkDirtyRepaint();
        }
        void DisposePreview(){
            displayModels.Dispose();
            if(modelCamera)Destroy(modelCamera.gameObject);
            if(modelTexture){modelTexture.Release();Destroy(modelTexture);}
        }
    }
}
