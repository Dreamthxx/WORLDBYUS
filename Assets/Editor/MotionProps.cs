using UnityEngine;
using static Boxsand.MotionId;
using static Boxsand.RigSocket;

namespace Boxsand.EditorTools
{
    // Editor reference objects only. Never add a collider or a projectile to the scene being edited.
    internal sealed partial class MotionStage
    {
        Material propPaint;
        Transform ball,crate,ledge;
        Vector3 release;
        Transform Prop(string mesh)
        {
            var tr=Create("Reference "+mesh).transform;
            tr.gameObject.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>(mesh+".fbx");
            tr.gameObject.AddComponent<MeshRenderer>().sharedMaterial=propPaint;
            return tr;
        }

        void SampleProp()
        {
            var id=clip.action;
            bool useBox=id is Lift or Push or Pull;
            bool useBall=id==Toss;
            if(frame==0){
                if(!propPaint&&(useBox||useBall||id==Climb)){
                    propPaint=new Material(Resources.Load<Shader>("EntityCel"));
                    propPaint.SetColor("_BaseColor",new Color(.61f,.43f,.27f));
                    ball=Prop("Sphere");crate=Prop("Cube");ledge=Prop("Cube");
                    var stone=new MaterialPropertyBlock();
                    stone.SetColor("_BaseColor",new Color(.46f,.51f,.51f));
                    ledge.GetComponent<MeshRenderer>().SetPropertyBlock(stone);
                }
                if(!propPaint)return;
                ball.gameObject.SetActive(useBall);
                crate.gameObject.SetActive(useBox);
                ledge.gameObject.SetActive(id==Climb);
                if(id==Climb){
                    bool human=model==BodyProfile.Human;
                    float top=MotionPath.LedgeHeight(human)*model.Scale;
                    float depth=human?1.35f:.92f;
                    ledge.localScale=new Vector3(depth*model.Scale,top,depth*model.Scale);
                    ledge.position=new Vector3(0,top*.5f,(MotionPath.LedgeDepth(human)+depth*.5f)*model.Scale);
                }
            }
            if(!useBall&&!useBox)return;
            float p=(float)frame/clip.frames;
            float size=model.Scale*(model==BodyProfile.Human?1:.8f);
            var hand=view.At(RightHand).position;
            if(useBox){
                var left=view.At(LeftHand).position;
                float width=(id==Lift?.35f:.44f)*size;
                crate.localScale=new Vector3(width,.24f*size,.26f*size);
                crate.position=(left+hand)*.5f;
                crate.gameObject.SetActive(p>=(id==Lift?.36f:.21f));
                return;
            }
            ball.position=hand;
            ball.localScale=Vector3.one*(size*.14f);
            const float when=.6f;
            int start=Mathf.RoundToInt(when*clip.frames);
            if(frame<start)return;
            if(frame==start)release=hand;
            float age=(frame-start)/30f;
            var point=release+age*(Vector3.forward*5+Vector3.up*(1.8f-4.9f*age));
            point.y=Mathf.Max(point.y,ball.localScale.y*.5f);
            ball.position=point;
        }
    }
}
