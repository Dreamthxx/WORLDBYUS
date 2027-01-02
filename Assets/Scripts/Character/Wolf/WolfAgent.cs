using Boxsand.Magic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Boxsand
{
    internal sealed class WolfAgent : EnemyMotor, IEntityController
    {
        internal const int Life=70;
        const int World=1,Player=1<<6;
        const float Gravity=18;
        internal WolfMember Member {get;private set;}
        internal override SpeciesProfile Species=>SpeciesProfile.Wolf;
        internal override object PackIdentity=>Member.pack;
        internal override bool TogglePatrol()
        {
            var pack=Member.pack;
            pack.watching=!pack.watching;pack.memory=pack.holdUntil=0;pack.prey=null;
            foreach(var m in pack.members)if(m.actor)m.actor.OnControlChanged(m.actor.Directed);
            return pack.watching;
        }
        internal MotionId Action {get;private set;}
        const float CorpseSeconds=4;
        internal bool Finished=>Vitals.Defeated&&age>=CorpseSeconds;
        internal bool Watching=>Member.pack.watching;
        internal override Vector3 BarAnchor=>Here+up*1.27f;
        internal override bool BarVisibleFrom(Vector3 eye)=>
            !Physics.Linecast(eye,Here+up*.7f,out var h,World,QueryTriggerInteraction.Ignore)||h.collider==body;
        public override Vector3 Travel=>body.velocity;
        public override bool Grounded=>body.isGrounded;
        internal override string Decision=>Watching?"관찰":Time.time<fireUntil?"화염 회피":
            Sees&&Member.pack.prey?Member.pack.prey.Profile.name+" 추적":Sees?"인간 추격":Member.pack.Knows(Here,Time.time)?"마지막 목격 위치 수색":
            Time.time<Member.pack.huntAfter?"사냥 후 휴식":"주변 순찰";
        internal string Label=>Action switch {
            MotionId.Pounce=>"뛰어 물기",MotionId.Fear=>"불 회피",MotionId.Hit=>"피격",
            MotionId.Death=>"쓰러짐",_=>Sees?"추격":Action==MotionId.Walk?"순찰":"대기"
        };
        HumanMotor player;
        SpellWorld spells;
        CharacterController body,opponent;
        TrainingTarget target;
        WolfView view;
        MaterialPropertyBlock tint;
        CombatAwareness awareness;
        MotionClip clip;
        Vector3 Here=>transform.position;
        Vector3 Eye=>Here+up*.82f;
        Vector3 home,wanted,heading,velocity,impulse,hit,fire,attack;
        float age,nextSense,recover,vertical,fireUntil,clockRate=1,rateLeft;
        float pace,reach,breakSide,patrolPhase,runIn;
        int lunges;
        bool struck;
        EnemyMotor biteTarget;
        static Vector3 Flat(Vector3 v)=>new(v.x,0,v.z);
        internal void Setup(HumanMotor hero,SpellWorld world,WolfMember member,Vector3 origin)
        {
            Member=member;player=hero;spells=world;Effects=world.Effects;
            tint=new MaterialPropertyBlock();
            home=member.home-origin;
            // Stable across sleep and origin shifts, without sampling the world every tick.
            float variation=Variation(0);
            pace=9.8f+.8f*variation;
            reach=3.72f+.42f*Variation(1);
            breakSide=variation<0?-1:1;
            patrolPhase=PI*Variation(2);
            transform.SetPositionAndRotation(member.position-origin,Quaternion.Euler(0,member.yaw,0));
            Initialize(BodyProfile.Wolf,new EntityStats{maxHealth=Life},this,hero.Neighbors);
            Vitals.RestoreHealth(member.hp);
            opponent=player.GetComponent<CharacterController>();
            body=gameObject.AddComponent<CharacterController>();
            body.height=1;body.center=up*.5f;body.radius=.36f;
            body.skinWidth=.016f;body.minMoveDistance=0;body.stepOffset=.33f;body.slopeLimit=52;
            target=gameObject.AddComponent<TrainingTarget>();
            target.LocalAim=up*.63f;
            view=new WolfView(Profile,transform);
            var ink=ToonEntity.Palette(view.root);
            ink.pieces.Add((view.root.GetComponent<SkinnedMeshRenderer>(),1,false));
            Set(MotionId.Idle);
            nextSense=Time.time+member.slot*.032f;
        }
        float Variation(int salt)=>Frontier.Geology.Hash(RoundToInt(Member.home.x*4),RoundToInt(Member.home.z*4),Member.slot+salt*3);
        protected override void OnDisable()
        {
            launched=false;
            base.OnDisable();
            if(!spells)return;
            if(player&&player.Pilot==this)spells.ReleaseControl();
        }
        internal void Shift(Vector3 delta)
        {
            bool enabledBefore=body.enabled;
            body.enabled=false;transform.position+=delta;body.enabled=enabledBefore;
            Moved();
            home+=delta;fire+=delta;
        }
        internal override void OnControlChanged(bool active)
        {
            if(Vitals.Defeated)return;
            Sees=false;awareness=default;fireUntil=nextSense=0;view.Tint(null);
            wanted=velocity=heading=zero;
            Set(MotionId.Idle);
        }
        protected override void VerticalImpulse(float speed){
            vertical=Clamp((Grounded?0:vertical)+speed,-18,18);
            if(speed>0){Set(MotionId.Launch);velocity=zero;}
        }
        internal override void Push(Vector3 v)=>impulse=ClampMagnitude(impulse+Flat(v)*Factor("impact"),16);
        internal override void MagicInfluence(Vector3 at,float amount,float duration)
        {
            if(duration>0){clockRate=amount;rateLeft=duration;}
            else base.MagicInfluence(at,amount,duration);
        }
        internal override void SpellHit(TrainingTarget victim,bool direct)
        {
            if(victim!=target||Vitals.Defeated)return;
            Hurt((direct?14:23)*Factor("damage"),victim.HitDirection);
        }
        internal override void ChangeHealth(float delta)
        {
            if(delta<0)Hurt(-delta,Here-player.transform.position);
            else base.ChangeHealth(delta);
        }
        internal override void ReceiveBlow(int amount,Vector3 stroke,bool heavy)=>Hurt(amount*Factor("damage"),stroke);
        void Hurt(float damage,Vector3 direction)
        {
            if(damage<=0||Vitals.Defeated)return;
            Vitals.Damage(Max(1,RoundToInt(damage)));
            ReportImpact(player,damage);
            Member.pack.watching=false;
            var away=Flat(direction).normalized;
            if(away==zero)away=-transform.forward;
            hit=transform.InverseTransformDirection(away)*(damage>18?1.5f:1);
            Push(away*3.6f);
            Set(Vitals.Defeated?MotionId.Death:MotionId.Hit);
            velocity=wanted=zero;
            if(!Vitals.Defeated)return;
            Member.pack.den?.Loss();
            target.Defeated=true;
            body.height=.72f;body.center=up*.36f;
            ClearControl();
            if(player.Pilot==this)spells.ReleaseControl();
        }
        internal override void SeeFire(Vector3 at)
        {
            if(!Directed&&!Physics.Linecast(Eye,at+up*.08f,World,QueryTriggerInteraction.Ignore))
                Avoid(at);
        }
        void Avoid(Vector3 at)
        {
            fire=at;fireUntil=Time.time+1.55f;
            if(Action==MotionId.Pounce&&age<WolfView.LaunchAt)Set(MotionId.Fear);
        }
        void Set(MotionId next)
        {
            Action=next;age=0;struck=false;
            if(next!=MotionId.Pounce)biteTarget=null;
            foreach(var candidate in Profile.clips)
                if(candidate.action==next){clip=candidate;return;}
            throw new System.InvalidOperationException(next.ToString());
        }
        bool Safe(Vector3 dir,float distance)
        {
            return spells.sampleAt?.Invoke(Here+dir*distance+up*.1f)?.burning!=true
                &&!Physics.SphereCast(Here+up*.55f,.25f,dir,out _,distance,World,QueryTriggerInteraction.Ignore)
                &&Physics.Raycast(Here+dir*distance+up*.56f,down,out var floor,1.55f,spells.SpellMask,QueryTriggerInteraction.Ignore)
                &&floor.normal.y>.67f&&floor.collider.gameObject.layer!=4&&floor.collider is not CharacterController;
        }
        void Seek(Vector3 travel,float speed,Vector3 face)
        {
            var dir=Flat(travel).normalized;
            heading=Flat(face);
            wanted=zero;
            if(dir==zero||speed<=0)return;
            if(!Traverse(body,spells,dir,.97f,.93f,Gravity,ref vertical)){
                var alt=Quaternion.Euler(0,breakSide*60,0)*dir;
                if(!Safe(alt,.78f)){
                    alt=Quaternion.Euler(0,-breakSide*60,0)*dir;
                    if(!Safe(alt,.78f))return;
                }
                dir=alt;
            }
            wanted=dir*speed;
        }
        EnemyMotor FindPrey(float now,WolfPack pack,float closest)
        {
            if(now<pack.huntAfter||Flat(Here-home).sqrMagnitude>24*24)return null;
            EnemyMotor chosen=null;
            int goblins=0;
            var candidates=pack.sight.Around(this,now);
            foreach(var (actor,_) in candidates){
                if(actor is not EnemyMotor other||!other||!other.isActiveAndEnabled||other.Health<=0||
                    other is GoblinAgent {Watching:true}||!RelationTo(other).potentialPrey)continue;
                float d=(other.transform.position-Here).sqrMagnitude;
                bool current=other==pack.prey;
                if(d>16*16||!PackSight.InSight(this,Eye,other,16,current))continue;
                if(other is GoblinAgent)goblins++;
                if(!current&&now<pack.holdUntil&&pack.Knows(Here,now))continue;
                float cost=d*(current?.58f:1)*(other is GoblinAgent?1.6f:1);
                if(cost>=closest)continue;
                closest=cost;chosen=other;
            }
            if(chosen is GoblinAgent goblin&&goblins>1&&goblin.Health*3>goblin.MaxHealth)return null;
            return chosen;
        }
        void Think(float now)
        {
            nextSense=now+.1f;
            var pack=Member.pack;
            var ahead=Here+transform.forward*.85f;
            if(spells.sampleAt?.Invoke(Here+down*.12f)?.burning==true)Avoid(Here);
            else if(spells.sampleAt?.Invoke(ahead+up*.12f)?.burning==true||
               spells.sampleAt?.Invoke(ahead+down*.16f)?.burning==true)Avoid(ahead);
            if(now<fireUntil){
                Sees=false;
                var away=Flat(Here-fire);
                if(away.sqrMagnitude<.01f)away=transform.forward;
                Seek(away,7.2f,away);
                if(Action!=MotionId.Fear)Set(MotionId.Fear);
                return;
            }
            float sight=Factor("sight")*player.Factor("visibility")*(player.Crouch>.6f?9:17);
            var prey=player.transform.position;
            if(!ReferenceEquals(pack.prey,null)&&(!pack.prey||pack.prey.Health<=0||!pack.prey.isActiveAndEnabled)){
                pack.prey=null;pack.memory=0;
            }
            bool engaged=pack.Knows(Here,now);
            if(now>=pack.memory)pack.prey=null;
            Sees=!Watching&&sight>0&&awareness.Sense(now,engaged,Eye,transform.forward,prey,opponent.center,
                sight,World,out _)==CombatAwareness.Contact.Visible;
            bool locked=Sees&&RelationTo(player).attitude==Attitude.Hostile;
            if(!Watching&&player.Exploring){
                if(engaged&&pack.prey&&now<pack.holdUntil&&(prey-Here).sqrMagnitude>4)locked=Sees=false;
                var animal=FindPrey(now,pack,locked?(prey-Here).sqrMagnitude:float.PositiveInfinity);
                if(animal){
                    if(animal!=pack.prey)engaged=false;
                    prey=animal.transform.position;
                    pack.prey=animal;
                    locked=Sees=true;
                }else if(locked&&pack.prey){pack.prey=null;engaged=false;}
            }
            if(locked){
                if(!engaged)pack.holdUntil=now+.85f;
                pack.witness=Here;pack.mark=prey;pack.memory=now+2.6f;
            }
            var to=Flat(pack.mark-Here);
            float distance=to.magnitude;
            if(Watching||!pack.Knows(Here,now)){
                float phase=.51f*now+patrolPhase;
                var mark=home+new Vector3(2.4f*Sin(phase),0,1.65f*Cos(phase+Member.slot));
                var d=Flat(mark-Here);
                Seek(d,Min(1.45f,Max(0,d.magnitude-.24f)*2),d);
            }else if(!locked){
                Seek(to,Min(3.7f,distance*2),to);
            }else{
                // A shared sighting never reserves a turn or a position around the target.
                var dir=distance>.01f?to/distance:transform.forward;
                bool hunting=pack.prey;
                float minimum=hunting?.86f:1.35f;
                // A fleeing runner can cover five metres between the windup and contact.
                // Commit to a straight line at sighting. A turn or a roll still evades it.
                float retreat=hunting?0:Clamp(Dot(dir,player.Travel),0,8.3f);
                // Carry the last running stride through the crouch instead of braking to a stop.
                float carry=Min(retreat,Max(0,Dot(velocity,dir)));
                float launchRange=reach-.075f*retreat;
                float approach=carry*WolfView.LaunchAt;
                float leap=Clamp(distance-.81f+retreat*.62f-approach,.63f,6.5f);
                if(now>=recover&&Grounded&&distance>=minimum&&distance<=launchRange&&
                    Abs(prey.y-Here.y)<.72f&&Dot(dir,transform.forward)>.91f&&
                    Safe(dir,Max(approach+leap,distance-(hunting?.95f:.65f)))){
                    runIn=carry;
                    attack=dir*(leap/.42f);
                    float rhythm=Variation(3+lunges++);
                    recover=now+2f+.35f*rhythm;
                    breakSide=rhythm<0?-1:1;
                    wanted=velocity=zero;heading=dir;
                    biteTarget=pack.prey;
                    Sound(SpellAudio.Cue.Snarl,.88f,29);
                    Set(MotionId.Pounce);
                    return;
                }
                if(distance<minimum||now<recover&&distance<2.15f){
                    // Clear the landing spot, then turn back in as soon as the jaws are ready.
                    Seek(-dir+Cross(up,dir)*breakSide*.68f,3.5f,dir);
                }else if(now<recover&&distance<3.15f){
                    Seek(Cross(up,dir)*breakSide,1.85f,dir);
                }else{
                    Seek(dir,Min(pace,retreat+Max(0,distance-minimum)*6),dir);
                }
            }
            var action=wanted.sqrMagnitude>.03f?MotionId.Walk:MotionId.Look;
            if(Action!=action)Set(action);
        }
        EntityInput IEntityController.Read()
        {
            if(Time.time>=nextSense)Think(Time.time);
            return new EntityInput{velocity=wanted,forward=heading};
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
                if(!body.enabled||age>1.2f&&Grounded){
                    age+=dt;
                    RetireBody(body,CorpseSeconds-age,dt);
                    return;
                }
            }
            if(Action==MotionId.Hit&&age>=.49f||Action==MotionId.Pounce&&(age>=WolfView.RecoverAt||player.Vitals.Defeated)){
                Set(MotionId.Idle);nextSense=0;
            }
            // Check the committed lane once more at takeoff. A wall or another
            // wolf can enter it during the crouch. Never redirect a leap in flight.
            if(Action==MotionId.Pounce&&age<WolfView.LaunchAt&&age+dt>=WolfView.LaunchAt&&
                (!Safe(attack.normalized,attack.magnitude*.42f)||
                 !ReferenceEquals(biteTarget,null)&&(!biteTarget||biteTarget.Health<=0||!biteTarget.isActiveAndEnabled))){
                Set(MotionId.Look);
                Sees=false;
                recover=Time.time+.35f;
                nextSense=0;
            }
            if(!launched&&Action is not (MotionId.Hit or MotionId.Death or MotionId.Pounce)){
                var input=player.Vitals.Defeated?default:ReadInput();
                wanted=input.Desired(input.sprint?6:4.7f);
                heading=input.forward==zero?wanted:input.forward;
                if(heading.sqrMagnitude>.01f)
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(heading),(Sees?610:420)*dt);
                velocity=MoveTowards(velocity,wanted,(Sees?46:26)*dt);
            }
            float before=age;
            age+=dt;
            var muzzle=view.Muzzle;
            var start=Here;
            var step=(velocity*Factor("speed")+impulse)*dt;
            impulse=MoveTowards(impulse,zero,dt*16*Factor("grip"));
            float gravityStep=dt;
            if(Action==MotionId.Pounce){
                if(before<WolfView.LaunchAt)
                    step+=attack.normalized*(runIn*(Min(age,WolfView.LaunchAt)-before));
                if(before<WolfView.LaunchAt&&age>=WolfView.LaunchAt){
                    vertical=4.2f;gravityStep=age-WolfView.LaunchAt;
                }
                step+=attack*(Clamp(age,WolfView.LaunchAt,WolfView.LandAt)-Clamp(before,WolfView.LaunchAt,WolfView.LandAt));
            }
            step.y=(vertical-.5f*Gravity*gravityStep)*gravityStep;
            vertical-=Gravity*gravityStep;
            ApplyVerticalDrive(ref step,ref vertical,dt);
            if(!player.Exploring)step=ClampMagnitude(Flat(Here+step),12.9f)+up*(Here.y+step.y)-Here;
            bool wasGrounded=Grounded;
            var flags=body.Move(step);
            Footfalls(Here-start,dt,!wasGrounded&&vertical< -3);
            Moved();
            if((flags&CollisionFlags.Above)!=0)vertical=Min(0,vertical);
            if(Grounded){
                if(launched&&!Vitals.Defeated){Set(MotionId.Hit);hit=Vector3.back*.36f;nextSense=0;}
                launched=false;vertical=-1.8f;
            }
            var look=Sees&&Action is MotionId.Walk or MotionId.Look?Flat(Member.pack.mark-Here):zero;
            view.Pose(launched&&!Vitals.Defeated?FlightPose(dt,vertical):new MotionFrame{clip=clip,age=age,time=age,dt=dt,grounded=Grounded,up=vertical,
                velocity=Action is MotionId.Walk or MotionId.Fear||Directed?Flat(Here-start)/dt:zero,
                yaw=look==zero?0:SignedAngle(transform.forward,look,up),
                pitch=biteTarget&&biteTarget.Species==SpeciesProfile.Rabbit?32:0,
                hit=Action==MotionId.Hit?hit:zero,fallDirection=hit,collapse=Vitals.Defeated?age:0});
            if(Action==MotionId.Hit||before<.5f&&Action==MotionId.Death){
                tint.SetFloat("_HitTint",Max(0,.39f-age*3));
                view.Tint(tint);
            }
            if(Action==MotionId.Pounce&&before<WolfView.LaunchAt+.19f&&age>=WolfView.LaunchAt+.19f)
                Sound(SpellAudio.Cue.Snap,.77f);
            if(Action==MotionId.Pounce&&!struck&&age>=WolfView.LaunchAt+.12f&&before<=WolfView.LandAt+(biteTarget?.09f:-.04f))Bite(muzzle,view.Muzzle);
        }
        void Bite(Vector3 from,Vector3 to)
        {
            var pack=Member.pack;
            if(!ReferenceEquals(biteTarget,null)){
                var victim=biteTarget;
                if(!victim||!victim.isActiveAndEnabled||victim.Health<=0)return;
                var collider=victim.GetComponent<CharacterController>();
                if(Physics.Linecast(Eye,collider.bounds.center,out var block,World,QueryTriggerInteraction.Ignore)&&block.collider!=collider)return;
                // Short prey can be below the jaw. Sweep down only through the
                // animal's body, never through the ground or another blocker.
                var jaw=to+down*(victim.Species==SpeciesProfile.Rabbit?.2f:.1f);
                var bounds=collider.bounds;
                float radius=bounds.extents.x+.23f;
                float stem=Max(0,bounds.extents.y-bounds.extents.x);
                var delta=jaw-bounds.center;
                delta.y-=Clamp(delta.y,-stem,stem);
                if(delta.sqrMagnitude>radius*radius)return;
                struck=true;
                victim.ReceiveBlow(16,attack.normalized,false);
                if(victim.Health<=0){
                    pack.prey=null;pack.memory=0;pack.huntAfter=Time.time+24;
                }
                return;
            }
            if(Physics.Linecast(Eye,to,World,QueryTriggerInteraction.Ignore))return;
            if(spells.ClubHit(from,to,.21f,16)){struck=true;return;}
            if(!Physics.CheckCapsule(from,to,.21f,Player,QueryTriggerInteraction.Ignore)||
                Physics.Linecast(Eye,player.transform.position+opponent.center,World,QueryTriggerInteraction.Ignore))return;
            struck=true;
            if(!player.Evading&&!player.Vitals.Defeated)
                player.ReceiveHit(16,attack.normalized*3.4f,to,to-from,DamageCause.WolfBite);
        }
    }
}
