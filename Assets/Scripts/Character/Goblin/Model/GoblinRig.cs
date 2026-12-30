using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand
{
    internal sealed partial class GoblinRig : IRigJoints
    {
        internal readonly Transform root,hips,chest,head,club;
        internal readonly Transform[] ears=new Transform[2],arms=new Transform[2],
            wrists=new Transform[2],hands=new Transform[2],legs=new Transform[2],
            knees=new Transform[2],feet=new Transform[2];
        readonly Transform knot;
        internal readonly PoseTransition transition;
        Transform IRigJoints.At(RigSocket socket)=>At(socket);
        internal Transform At(RigSocket socket)=>socket switch{
            RigSocket.LeftShoulder=>arms[0],RigSocket.RightShoulder=>arms[1],
            RigSocket.LeftElbow=>wrists[0],RigSocket.RightElbow=>wrists[1],
            RigSocket.LeftHip=>legs[0],RigSocket.RightHip=>legs[1],
            RigSocket.LeftKnee=>knees[0],RigSocket.RightKnee=>knees[1],
            RigSocket.Head=>head,RigSocket.Chest=>chest,RigSocket.Hips=>hips,
            RigSocket.LeftHand=>hands[0],RigSocket.RightHand=>hands[1],
            RigSocket.LeftFoot=>feet[0],RigSocket.RightFoot=>feet[1],
            RigSocket.LeftEar=>ears[0],RigSocket.RightEar=>ears[1],
            RigSocket.Club=>club,
            _=>null
        };
        internal static float Size(GoblinRole role)=>role==GoblinRole.Chief?1.52f:role==GoblinRole.Shaman?1.1f:1;
        readonly GoblinRole role;
        readonly Material paint;
        float hitTint;
        static class PaintIds {internal static readonly int Hit=Shader.PropertyToID("_HitTint");}
        internal void HitTint(float value)
        {
            hitTint=value;
            paint.SetFloat(PaintIds.Hit,value);
        }
        internal void FadeHit(float dt)
        {
            if(hitTint>0)HitTint(Max(0,hitTint-dt*5));
        }
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static Quaternion Turn(float x,float y=0,float z=0)=>Quaternion.Euler(x,y,z);
        internal Vector3 Tip=>club.TransformPoint(TipOffset(role));
        internal static Vector3 TipOffset(GoblinRole role)=>new(0,role switch {
            GoblinRole.Scout=>.39f,GoblinRole.Shield=>1.03f,GoblinRole.Slinger=>.49f,
            GoblinRole.Chief=>.76f,GoblinRole.Shaman=>.83f,_=>.55f
        },0);
        internal static string Path(GoblinRole role)=>"Characters/Goblins/"+role;
        internal static Transform Spawn(GoblinRole role,Transform parent=null)=>BodyProfile.For(role).Spawn(parent);

        internal GoblinRig(Transform actor,GoblinRole role,bool pooled=false)
        {
            root=actor;this.role=role;
            var skin=actor.GetComponent<SkinnedMeshRenderer>();
            var bones=skin.bones;
            transition=new PoseTransition(bones);
            // Same order as GoblinBuilder.Build and the mesh bind poses.
            hips=bones[0];chest=bones[1];head=bones[2];knot=bones[3];
            for(int i=0;i<2;i++){
                int j=4+i*7;
                ears[i]=bones[j];arms[i]=bones[j+1];wrists[i]=bones[j+2];hands[i]=bones[j+3];
                legs[i]=bones[j+4];knees[i]=bones[j+5];feet[i]=bones[j+6];
            }
            club=bones[18];
            if(!Application.isPlaying)return;
            if(pooled)ToonEntity.Palette(actor).pieces.Add((skin,1,false));
            else{
                paint=new Material(skin.sharedMaterial);
                skin.sharedMaterial=paint;
                actor.gameObject.AddComponent<ToonEntity>();
            }
        }
        internal void Dispose(){if(paint)Object.Destroy(paint);}
    }
}
