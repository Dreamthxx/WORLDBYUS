using UnityEngine;
using UnityEngine.Rendering;

namespace Boxsand
{
    // World-up marker independent of the wobbling head. Build once on first stun, reuse on replay.
    internal struct StunOrbit
    {
        Transform ring;
        internal void Hide(){if(ring&&ring.gameObject.activeSelf)ring.gameObject.SetActive(false);}
        internal void Sample(Transform actor,Transform head,BodyProfile profile,float time,float phase)
        {
            if(!ring){
                ring=new GameObject("Stun orbit").transform;
                ring.SetParent(actor,false);
                var material=actor.GetComponentInChildren<Renderer>(true).sharedMaterial;
                var tint=new MaterialPropertyBlock();
                tint.SetColor("_BaseColor",new Color(.92f,.76f,.41f));
                var mesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                for(int i=0;i<3;i++){
                    var spark=new GameObject("Spark").transform;
                    spark.SetParent(ring,false);
                    spark.gameObject.layer=actor.gameObject.layer;
                    var turn=Quaternion.Euler(0,i*120,0);
                    spark.SetLocalPositionAndRotation(turn*Vector3.forward*.17f,turn*Quaternion.Euler(0,0,45));
                    spark.localScale=new Vector3(.036f,.036f,.018f);
                    spark.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=spark.gameObject.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=material;
                    renderer.SetPropertyBlock(tint);
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                }
            }
            if(!ring.gameObject.activeSelf)ring.gameObject.SetActive(true);
            if(ring.gameObject.layer!=actor.gameObject.layer){
                ring.gameObject.layer=actor.gameObject.layer;
                foreach(Transform spark in ring)spark.gameObject.layer=actor.gameObject.layer;
            }
            float size=profile.Height/profile.Scale;
            float height=profile==BodyProfile.Rabbit?.52f:profile.Quadruped?.34f:.26f;
            ring.SetPositionAndRotation(head.position+Vector3.up*(size*actor.lossyScale.y*height),
                Quaternion.Euler(8,time*265,5));
            ring.localScale=Vector3.one*size*MotionPath.Ease(0,.12f,phase)*(1-MotionPath.Ease(.85f,1,phase));
        }
    }
}
