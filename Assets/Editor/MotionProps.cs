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
        float sphereWidth;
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
                    sphereWidth=ball.GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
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
                    float top=MotionPath.LedgeHeight(model)*model.Scale;
                    float depth=human?1.35f:.92f;
                    ledge.localScale=new Vector3(depth*model.Scale,top,depth*model.Scale);
                    ledge.position=new Vector3(0,top*.5f,(MotionPath.LedgeDepth(human)+depth*.5f)*model.Scale);
                }
            }
            if(!useBall&&!useBox)return;
            float p=(float)frame/clip.frames;
            float size=model.Scale*(model==BodyProfile.Human?1:.8f);
            var palm=view.At(RightHand);
            var hand=palm.TransformPoint(model==BodyProfile.Human?new Vector3(0,-.127f,.02f):
                new Vector3(-.044f,0,model==BodyProfile.For(GoblinRole.Chief)?.112f:.086f));
            if(useBox&&model.Quadruped){
                float span=model.Height*.27f;
                var muzzle=view.CastPoint;
                float height=model.Height*(id==Push?.48f:.54f);
                crate.localScale=new Vector3(span,height,span);
                crate.position=new Vector3(muzzle.x,height*.5f,muzzle.z+span*.5f);
                crate.gameObject.SetActive(p>=.19f&&p<=.78f);
                return;
            }
            if(id is Lift or Push){
                float Limb(RigSocket middle,RigSocket end)=>view.At(middle).localPosition.magnitude+view.At(end).localPosition.magnitude;
                var grip=GripTarget.For(id,preset,Limb(LeftKnee,LeftFoot),Limb(LeftElbow,LeftHand));
                float radius=grip.radius;
                var prop=grip.round?ball:crate;
                ball.gameObject.SetActive(grip.round);
                crate.gameObject.SetActive(!grip.round);
                prop.localScale=(grip.round?Vector3.one/sphereWidth:new Vector3(1,.72f,.72f))*(2*radius*model.Scale);
                var center=actor.TransformPoint(grip.center);
                if(id==Lift){
                    float carry=MotionPath.Ease(.36f,.42f,p);
                    center=Vector3.Lerp(center,(view.At(LeftHand).position+palm.position)*.5f,carry);
                }else center.z+=MotionPath.Ease(.3f,.65f,p)*Limb(LeftElbow,LeftHand)*.48f*model.Scale;
                prop.position=center;
                return;
            }
            if(id==Pull){
                var left=view.At(LeftHand).position;
                float width=.44f*size;
                crate.localScale=new Vector3(width,.24f*size,.26f*size);
                crate.position=(left+palm.position)*.5f;
                crate.gameObject.SetActive(p>=.21f);
                return;
            }
            ball.position=hand;
            ball.localScale=Vector3.one*(size*.14f/sphereWidth);
            const float when=.6f;
            int start=Mathf.RoundToInt(when*clip.frames);
            if(frame<start)return;
            if(frame==start)release=hand;
            float age=(frame-start)/30f;
            var point=release+age*(Vector3.forward*5+Vector3.up*(1.8f-4.9f*age));
            point.y=Mathf.Max(point.y,size*.07f);
            ball.position=point;
        }
    }
}
