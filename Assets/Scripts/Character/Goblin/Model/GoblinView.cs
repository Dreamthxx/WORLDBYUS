using UnityEngine;
using static Boxsand.GoblinMove;

namespace Boxsand
{
    internal sealed class GoblinView : CharacterView
    {
        readonly GoblinRig rig;
        readonly SkinnedMeshRenderer skin;
        readonly ToonEntity ink;
        bool armed=true;

        internal static BodyProfile Register(GoblinRole role)
        {
            string key=role==GoblinRole.Brawler?"goblin":"goblin_"+role.ToString().ToLowerInvariant();
            string label=role==GoblinRole.Brawler?"일반 고블린":GoblinAgent.NameOf(role);
            float height=role switch {GoblinRole.Shaman=>1.63f,GoblinRole.Chief=>1.60f,GoblinRole.Shield=>1.62f,_=>1.32f};
            float size=GoblinRig.Size(role);
            var profile=new BodyProfile(key,label,GoblinRig.Path(role),new[]{
                RigSocket.Head,RigSocket.Chest,RigSocket.Hips,RigSocket.Club,
                RigSocket.LeftEar,RigSocket.RightEar,RigSocket.LeftShoulder,RigSocket.RightShoulder,
                RigSocket.LeftElbow,RigSocket.RightElbow,RigSocket.LeftHand,RigSocket.RightHand,
                RigSocket.LeftHip,RigSocket.RightHip,RigSocket.LeftKnee,RigSocket.RightKnee,
                RigSocket.LeftFoot,RigSocket.RightFoot
            },
                role==GoblinRole.Shaman?
                    new CastAnchor(RigSocket.Club,GoblinRig.TipOffset(role),new Vector3(.34f,1.39f,.39f),true):
                    new CastAnchor(RigSocket.RightHand,Vector3.zero,new Vector3(.28f,.88f,.47f),true),
                new Bounds(new Vector3(0,.695f,0)*size,new Vector3(1.55f,1.39f,1.65f)*size),
                new Vector3(.68f,1.24f,.68f)*size,(model,_,parent)=>new GoblinView(model,role,parent),
                size,height,1.18f,hasHands:true,framing:role is GoblinRole.Chief or GoblinRole.Brawler?1.17f:1);
            void Add(MotionId id,string title,float duration,GoblinMove move)
            {
                float framing=move is Thrust or Maul or Leap or Smash?1.38f:1;
                profile.Register(new MotionClip(id,title,duration,framing,move));
            }
            switch(role){
                case GoblinRole.Brawler:
                    Add(MotionId.Swing,"후려치기",.96f,Swing);
                    Add(MotionId.Smash,"내려찍기",1.4f,Smash);
                    Add(MotionId.Leap,"도약 공격",1.25f,Leap);
                    Add(MotionId.Throw,"돌팔매",1.29f,Throw);break;
                case GoblinRole.Shield:
                    Add(MotionId.Brace,"방패 방어",2,Brace);
                    Add(MotionId.Thrust,"창 찌르기",1.19f,Thrust);break;
                case GoblinRole.Scout:
                    Add(MotionId.Stab,"돌진 베기",.73f,Stab);
                    Add(MotionId.Withdraw,"이탈",.46f,Withdraw);break;
                case GoblinRole.Slinger:
                    Add(MotionId.Sling,"투석구 던지기",1.39f,Sling);break;
                case GoblinRole.Shaman:
                    Add(MotionId.Thorns,"가시 소환",1.62f,Thorns);
                    Add(MotionId.Mend,"동료 치유",1.58f,Mend);break;
                case GoblinRole.Chief:
                    Add(MotionId.Charge,"돌격",1.8f,Charge);
                    Add(MotionId.Maul,"망치 휘두르기",1.67f,Maul);break;
            }
            Add(MotionId.Listen,"소리 듣기",.55f,Listen);
            Add(MotionId.Alarm,"경보",.56f,Alarm);
            Add(MotionId.Search,"수색",2.5f,Search);
            Add(MotionId.Circle,"견제",2,Circle);
            return profile;
        }

        GoblinView(BodyProfile profile,GoblinRole role,Transform parent) : base(profile,parent)
        {
            rig=new GoblinRig(root,role,pooled:true);
            transition=rig.transition;
            skin=root.GetComponent<SkinnedMeshRenderer>();
            if(!Application.isPlaying){
                skin.updateWhenOffscreen=true;
                ink=root.gameObject.AddComponent<ToonEntity>();
                ink.pieces.Add((skin,1,false));
                ToonEntity.Visible.Add(ink);
            }
        }

        internal override Transform At(RigSocket socket)=>rig.At(socket);
        internal override void Begin(bool weapon,bool copySource,Vector3 position)
        {
            skin.SetPropertyBlock(null);
            armed=weapon;
            base.Begin(weapon,copySource,position);
        }
        protected override void ResetJoints(){
            rig.club.localScale=Vector3.one*(armed?1:.0001f);
            rig.ResetPose();
        }
        internal override Vector3 NominalVelocity(MotionClip clip)=>clip.native==null?
            base.NominalVelocity(clip):clip.native.Value switch {
                Brace=>Vector3.forward*1.35f,Search=>Vector3.forward*.95f,
                Circle=>Vector3.right*1.6f,Withdraw=>Vector3.back*2.5f,_=>default
            };
        protected override void SolvePose(in MotionFrame f)
        {
            var action=f.clip.action;
            rig.club.localScale=Vector3.one*(armed&&!BipedPose.EmptyHands(action)?1:.0001f);
            var move=action switch {
                MotionId.StandUp=>Rise,
                MotionId.Walk=>Patrol,MotionId.Look=>Chase,MotionId.Death=>Dead,
                MotionId.Hit when f.hit!=Vector3.zero=>Flinch,
                _=>f.clip.native??Idle
            };
            float age=action switch {
                MotionId.StandUp=>f.phase*.65f,
                _=>f.age
            };
            rig.Pose(move,age,f.velocity,f.yaw,f.dt,targetPitch:f.pitch,tracking:action!=MotionId.Idle&&f.clip.native==null,
                grounded:f.grounded,verticalSpeed:f.up,recoil:move==Flinch?f.hit:default,fallDirection:f.fallDirection);
            BipedPose.Apply(this,f);
        }
        internal override void Tint(MaterialPropertyBlock block)=>skin.SetPropertyBlock(block);
        internal override void Layer(int layer)=>root.gameObject.layer=layer;
        internal override void Dispose(){if(ink)ink.Release();rig.Dispose();}
    }
}
