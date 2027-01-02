using Boxsand.Magic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Boxsand
{
    internal sealed class HerbivoreAgent : EnemyMotor,IEntityController
    {
        internal GrazerMember Member {get;private set;}
        bool Rabbit=>Member.herd.rabbit;
        internal override SpeciesProfile Species=>Rabbit?SpeciesProfile.Rabbit:SpeciesProfile.Deer;
        internal override object PackIdentity=>Member.herd;
        const float CorpseSeconds=3;
        internal bool Finished=>Vitals.Defeated&&age>=CorpseSeconds;
        internal override string Decision=>Sees&&!Fleeing?"움직임 주시":Fleeing?"위협에서 도주":Member.herd.watching?"관찰":
            wanted==zero?"풀밭에서 대기":"서식지 주변 이동";
        internal bool Fleeing=>Time.time<alarmUntil&&!Directed&&!Vitals.Defeated;
        internal override Vector3 BarAnchor=>Here+up*(Profile.Height+.18f);
        internal override bool BarVisibleFrom(Vector3 eye)=>!Physics.Linecast(eye,Eye,out var h,1,QueryTriggerInteraction.Ignore)||h.collider==body;
        internal override bool TogglePatrol()
        {
            var herd=Member.herd;
            herd.watching=!herd.watching;
            foreach(var m in herd.members)if(m.actor&&!m.actor.Directed)m.actor.Forget();
            return herd.watching;
        }
        public override Vector3 Travel=>body.velocity;
        public override bool Grounded=>body.isGrounded;
        internal CharacterController body {get;private set;}
        HumanMotor player;
        SpellWorld spells;
        TrainingTarget target;
        HerbivoreView view;
        MotionClip clip;
        Vector3 Here=>transform.position;
        Vector3 Eye=>Here+up*(Rabbit?.29f:1.24f);
        Vector3 home,danger,wanted,velocity,hit,impulse;
        float age,nextSense,alarmUntil,vertical,clockRate=1,rateLeft;
        Vector3 gazePoint,normal=up,groundUp=up;
        void Forget()
        {
            alarmUntil=nextSense=0;Sees=false;wanted=zero;
        }
        static Vector3 Flat(Vector3 p)=>new(p.x,0,p.z);

        internal void Setup(HumanMotor hero,SpellWorld world,GrazerMember member,Vector3 origin)
        {
            Member=member;player=hero;spells=world;Effects=world.Effects;
            home=member.home-origin;
            transform.SetPositionAndRotation(member.position-origin,Quaternion.Euler(0,member.yaw,0));
            Initialize(Rabbit?BodyProfile.Rabbit:BodyProfile.Deer,new EntityStats{maxHealth=member.herd.Life},this,hero.Neighbors);
            Vitals.RestoreHealth(member.hp);
            body=gameObject.AddComponent<CharacterController>();
            body.stepOffset=Rabbit?.14f:.29f;
            body.radius=Rabbit?.15f:.31f;
            body.height=Rabbit?.38f:1.36f;body.center=up*(body.height*.5f);
            body.slopeLimit=52;body.skinWidth=.012f;body.minMoveDistance=0;
            target=gameObject.AddComponent<TrainingTarget>();target.LocalAim=body.center;
            view=new HerbivoreView(Profile,transform,Rabbit);
            ToonEntity.Palette(view.root).pieces.Add((view.root.GetComponent<SkinnedMeshRenderer>(),1,false));
            clip=Profile.Clip(0);
            nextSense=Time.time+.12f*member.slot;
        }
        protected override void OnDisable()
        {
            launched=false;
            base.OnDisable();
            if(player&&player.Pilot==this&&spells)spells.ReleaseControl();
        }
        internal void Shift(Vector3 delta)
        {
            bool enabledBefore=body.enabled;
            body.enabled=false;transform.position+=delta;body.enabled=enabledBefore;
            home+=delta;danger+=delta;gazePoint+=delta;Moved();
        }
        internal override void OnControlChanged(bool active)
        {
            Forget();velocity=zero;
        }
        protected override void VerticalImpulse(float speed){
            vertical=Clamp((Grounded?0:vertical)+speed,-18,18);
            if(speed>0){Set(MotionId.Launch);velocity=zero;}
        }
        internal override void Push(Vector3 force)=>impulse=ClampMagnitude(impulse+Flat(force)*Factor("impact"),14);
        internal override void MagicInfluence(Vector3 at,float amount,float duration)
        {
            if(duration>0){clockRate=amount;rateLeft=duration;}
            else base.MagicInfluence(at,amount,duration);
        }
        void Set(MotionId motion)
        {
            if(clip.action==motion&&motion!=MotionId.Hit)return;
            if(motion==MotionId.Fear)Sound(Magic.SpellAudio.Cue.Rustle,Rabbit?.23f:.41f);
            foreach(var c in Profile.clips)if(c.action==motion){clip=c;age=0;return;}
            throw new System.InvalidOperationException(motion.ToString());
        }
        internal override void SpellHit(TrainingTarget victim,bool direct)=>Hurt((direct?14:23)*Factor("damage"),victim.HitDirection,!direct);
        internal override void ChangeHealth(float delta)
        {
            if(delta<0)Hurt(-delta,Here-player.transform.position);
            else base.ChangeHealth(delta);
        }
        internal override void ReceiveBlow(int amount,Vector3 stroke,bool heavy)=>Hurt(amount*Factor("damage"),stroke,heavy);
        void Hurt(float damage,Vector3 stroke,bool heavy=false)
        {
            damage=RoundToInt(damage);
            if(Vitals.Defeated||damage<=0)return;
            Vitals.Damage(damage);
            ReportImpact(player,damage);
            var away=Flat(stroke).normalized;
            if(away==zero)away=-transform.forward;
            hit=transform.InverseTransformDirection(away)*(heavy?1.5f:1);
            velocity=wanted=zero;
            Push(away*2.8f);
            Member.herd.watching=false;
            Alarm(Here-away*2,2.4f);
            Set(Vitals.Defeated?MotionId.Death:MotionId.Hit);
            if(!Vitals.Defeated)return;
            Member.Died();
            target.Defeated=true;ClearControl();
            if(player.Pilot==this)spells.ReleaseControl();
        }
        internal override void SeeFire(Vector3 at)
        {
            if(!Directed&&!Member.herd.watching&&!Physics.Linecast(Eye,at+up*.08f,1,QueryTriggerInteraction.Ignore))Alarm(at,1.8f);
        }
        internal override void Hear(Vector3 at,float range)
        {
            if(!Directed&&!Member.herd.watching&&CombatAwareness.Audible(Eye,at,range*Factor("hearing")))Alarm(at,1.45f);
        }
        void Alarm(Vector3 point,float duration)
        {
            // Only direct witnesses broadcast. Recipients never repeat the alarm.
            foreach(var m in Member.herd.members){
                var a=m.actor;
                if(!a||a.Directed||a.Vitals.Defeated||(a.Here-Here).sqrMagnitude>100)continue;
                if(a!=this&&a.Fleeing)continue;
                if(!a.Fleeing)a.nextSense=0;
                a.danger=point;a.alarmUntil=Max(a.alarmUntil,Time.time+duration);
            }
        }
        bool Safe(Vector3 dir)=>Traverse(body,spells,dir,Rabbit?.67f:1.15f,Rabbit?.5f:1.08f,18,ref vertical);
        void Think(float now)
        {
            nextSense=now+.25f;
            var herd=Member.herd;
            Sees=false;
            if(!herd.watching){
                float closest=float.PositiveInfinity;
                Vector3 threat=zero;
                foreach(var (other,_) in herd.sight.Around(this,now)){
                    if(!other||!other.isActiveAndEnabled||other.Vitals.Defeated)continue;
                    var attitude=RelationTo(other).attitude;
                    if(attitude is not (Attitude.Threat or Attitude.Wary))continue;
                    var p=other.transform.position;
                    float d=(p-Here).sqrMagnitude;
                    if(d>=closest)continue;
                    float range=(attitude==Attitude.Threat?12:other==player&&player.Crouch>.6f?3.5f:7)
                        *Factor("sight")*other.Factor("visibility");
                    // The same sight check covers a brief look before the animal bolts.
                    float notice=attitude==Attitude.Wary?range*1.5f:range;
                    if(notice<=0||d>(notice+2)*(notice+2))continue;
                    var collider=other.GetComponent<CharacterController>();
                    if(!collider)continue;
                    var focus=collider.bounds.center;
                    if(!CombatAwareness.Visible(Eye,transform.forward,focus,notice,collider,-.72f))continue;
                    if((focus-Eye).sqrMagnitude>range*range){
                        if(!Sees||d<(gazePoint-Here).sqrMagnitude)gazePoint=focus;
                        Sees=true;
                        continue;
                    }
                    closest=d;threat=p;
                }
                if(closest<float.PositiveInfinity)Alarm(threat,1.7f);
            }
            bool flee=Fleeing;
            if(flee)Sees=false;
            if(Sees){wanted=zero;return;}
            float t=now*.43f+Member.slot*2+Member.yaw;
            var dHome=Flat(home-Here);
            var move=flee?Flat(Here-danger):dHome+new Vector3(Sin(t),0,Cos(t*.74f))*1.6f;
            // Short grazing breaks also stop the herd walking in a permanent circle.
            wanted=zero;
            if(!flee&&(move.sqrMagnitude<.24f||dHome.sqrMagnitude<6&&Sin(t*1.8f)<.22f))return;
            var dir=move==zero?transform.forward:move.normalized;
            if(!Safe(dir)){
                float turn=Member.slot==0?62:-62;
                var side=Quaternion.AngleAxis(turn,up)*dir;
                if(!Safe(side)){
                    side=Quaternion.AngleAxis(-turn,up)*dir;
                    if(!Safe(side))return;
                }
                dir=side;
            }
            wanted=dir*(flee?(Rabbit?3.5f:5.35f):Min(move.magnitude,Rabbit?.74f:1.35f));
        }
        EntityInput IEntityController.Read()
        {
            if(Time.time>=nextSense)Think(Time.time);
            var face=wanted;
            if(Sees&&Angle(transform.forward,Flat(gazePoint-Here))>72)face=Flat(gazePoint-Here);
            return new EntityInput{velocity=wanted,forward=face};
        }
        // Reuse the floor contact from Move. Keep the capsule upright and only tilt the skin.
        void OnControllerColliderHit(ControllerColliderHit contact)
        {
            if(contact.normal.y>.72f&&contact.collider is not CharacterController)normal=contact.normal;
        }
        void Update()
        {
            if(player.Suspended||player.WaitingForGround||Time.deltaTime<=0)return;
            conditions.Prune();
            float dt=Min(.08f,Time.deltaTime)*Factor("time");
            if(rateLeft>0){rateLeft-=dt;dt*=clockRate;}
            if(dt<=0)return;
            if(Vitals.Defeated){
                target.enabled=false;
                if(!body.enabled||age>1&&Grounded){
                    age+=dt;
                    RetireBody(body,CorpseSeconds-age,dt);
                    return;
                }
            }else if(!launched&&(clip.action!=MotionId.Hit||age>=(hit.sqrMagnitude>1.21f?.62f:.49f))){
                var input=ReadInput();
                var wish=input.Desired(Rabbit?3.5f:5.35f);
                var face=Flat(input.forward==zero?wish:input.forward);
                if(face.sqrMagnitude>.001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(face),550*dt);
                velocity=MoveTowards(velocity,wish,22*dt);
                Set(Fleeing?MotionId.Fear:velocity.sqrMagnitude>.035f?MotionId.Walk:Sees?MotionId.Look:MotionId.Idle);
            }
            age+=dt;
            var before=Here;
            vertical-=18*dt;
            var step=(velocity*Factor("speed")+impulse+up*vertical)*dt;
            ApplyVerticalDrive(ref step,ref vertical,dt);
            if(!player.Exploring)step=ClampMagnitude(Flat(Here+step),12.9f)+up*(Here.y+step.y)-Here;
            bool landedBefore=Grounded;
            normal=up;
            var flags=body.Move(step);
            Footfalls(Here-before,dt,!landedBefore&&vertical< -3);
            Moved();
            if((flags&CollisionFlags.Above)!=0)vertical=Min(0,vertical);
            if(Grounded){
                if(launched&&!Vitals.Defeated){Set(MotionId.Hit);hit=Vector3.back*.36f;nextSense=0;}
                launched=false;vertical=-1.8f;
            }
            impulse=MoveTowards(impulse,zero,dt*14*Factor("grip"));
            groundUp=Grounded&&!landedBefore?normal:Vector3.Slerp(groundUp,Grounded?normal:up,1-Exp(-22*dt));
            // A vertical capsule's base sits above an inclined contact plane.
            float gap=Grounded?(body.radius+body.skinWidth)/groundUp.y-body.radius:0;
            view.root.SetLocalPositionAndRotation(down*gap,Quaternion.FromToRotation(up,transform.InverseTransformDirection(groundUp)));
            var look=clip.action==MotionId.Look?gazePoint-Eye:zero;
            view.Pose(launched&&!Vitals.Defeated?FlightPose(dt,vertical):new MotionFrame{clip=clip,age=age,time=age,dt=dt,grounded=Grounded,up=vertical,
                yaw=look==zero?0:SignedAngle(transform.forward,Flat(look),up),
                pitch=look==zero?0:-Atan2(look.y,Flat(look).magnitude)*Rad2Deg,
                velocity=ProjectOnPlane(Here-before,groundUp)/dt,hit=clip.action==MotionId.Hit?hit:zero,
                fallDirection=hit,collapse=Vitals.Defeated?age:0});
        }
    }
}
