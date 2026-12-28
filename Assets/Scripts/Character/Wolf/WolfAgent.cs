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
        internal MotionId Action {get;private set;}
        internal bool Finished=>Vitals.Defeated&&age>=4;
        internal bool Watching=>Member.pack.watching;
        internal override Vector3 BarAnchor=>Here+up*1.27f;
        internal override bool BarVisibleFrom(Vector3 eye)=>
            !Physics.Linecast(eye,Here+up*.7f,out var h,World,QueryTriggerInteraction.Ignore)||h.collider==body;
        public override Vector3 Travel=>body.velocity;
        public override bool Grounded=>body.isGrounded;
        internal string Label=>Action switch {
            MotionId.Pounce=>"뛰어 물기",MotionId.Fear=>"불 회피",MotionId.Hit=>"피격",
            MotionId.Death=>"쓰러짐",_=>Sees?"포위":Action==MotionId.Walk?"순찰":"대기"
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
        bool struck;
        static Vector3 Flat(Vector3 v)=>new(v.x,0,v.z);
        internal void Setup(HumanMotor hero,SpellWorld world,WolfMember member,Vector3 origin)
        {
            Member=member;player=hero;spells=world;
            tint=new MaterialPropertyBlock();
            home=member.home-origin;
            transform.SetPositionAndRotation(member.position-origin,Quaternion.Euler(0,member.yaw,0));
            Initialize(BodyProfile.Wolf,new EntityStats{maxHealth=Life},this);
            Vitals.RestoreHealth(member.hp);
            opponent=player.GetComponent<CharacterController>();
            body=gameObject.AddComponent<CharacterController>();
            body.height=1;body.center=up*.5f;body.radius=.36f;
            body.skinWidth=.016f;body.minMoveDistance=0;body.stepOffset=.2f;
            target=gameObject.AddComponent<TrainingTarget>();
            target.LocalAim=up*.63f;
            view=new WolfView(Profile,transform);
            var ink=ToonEntity.Palette(view.root);
            ink.pieces.Add((view.root.GetComponent<SkinnedMeshRenderer>(),1,false));
            spells.Struck+=Struck;
            spells.Contact+=Fire;
            Set(MotionId.Idle);
            nextSense=Time.time+member.slot*.032f;
        }
        void OnDisable()
        {
            if(!spells)return;
            spells.Struck-=Struck;
            spells.Contact-=Fire;
            if(player&&player.Pilot==this)spells.ReleaseControl();
        }
        internal void Shift(Vector3 delta)
        {
            body.enabled=false;transform.position+=delta;body.enabled=true;
            home+=delta;fire+=delta;
        }
        internal override void OnControlChanged(bool active)
        {
            if(Vitals.Defeated)return;
            Sees=false;awareness=default;fireUntil=nextSense=0;view.Tint(null);
            wanted=velocity=heading=zero;
            Set(MotionId.Idle);
        }
        internal override void Push(Vector3 v)=>impulse=ClampMagnitude(impulse+Flat(v)*Factor("impact"),16);
        internal override void MagicInfluence(Vector3 at,float amount,float duration)
        {
            if(duration>0){clockRate=amount;rateLeft=duration;}
            else base.MagicInfluence(at,amount,duration);
        }
        void Struck(TrainingTarget victim,bool direct)
        {
            if(victim!=target||Vitals.Defeated)return;
            Hurt((direct?14:23)*Factor("damage"),victim.HitDirection);
        }
        internal override void ChangeHealth(float delta)
        {
            if(delta<0)Hurt(-delta,Here-player.transform.position);
            else base.ChangeHealth(delta);
        }
        void Hurt(float damage,Vector3 direction)
        {
            if(damage<=0||Vitals.Defeated)return;
            Vitals.Damage(Max(1,RoundToInt(damage)));
            Member.pack.watching=false;
            var away=Flat(direction).normalized;
            if(away==zero)away=-transform.forward;
            hit=transform.InverseTransformDirection(away)*(damage>18?1.5f:1);
            Push(away*3.6f);
            Set(Vitals.Defeated?MotionId.Death:MotionId.Hit);
            velocity=wanted=zero;
            if(!Vitals.Defeated)return;
            target.Defeated=true;
            body.height=.72f;body.center=up*.36f;
            ClearControl();
            if(player.Pilot==this)spells.ReleaseControl();
        }
        void Fire(Vector3 at,Vector3 direction,Inscription spell)
        {
            if(spell.aspect!=Aspect.Fire||Vitals.Defeated||Directed)return;
            float r=4+(spell.rune==Rune.Blast?spell.Radius:0);
            if((Here-at).sqrMagnitude<r*r&&!Physics.Linecast(Eye,at+up*.08f,World,QueryTriggerInteraction.Ignore))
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
            foreach(var candidate in Profile.clips)
                if(candidate.action==next){clip=candidate;return;}
            throw new System.InvalidOperationException(next.ToString());
        }
        bool Safe(Vector3 dir,float distance)
        {
            return !Physics.SphereCast(Here+up*.55f,.25f,dir,out _,distance,World,QueryTriggerInteraction.Ignore)
                &&Physics.Raycast(Here+dir*distance+up*.56f,down,out var floor,1.55f,spells.SpellMask,QueryTriggerInteraction.Ignore)
                &&floor.normal.y>.67f&&floor.collider.gameObject.layer!=4&&floor.collider is not CharacterController;
        }
        void Seek(Vector3 travel,float speed,Vector3 face)
        {
            var dir=Flat(travel).normalized;
            heading=Flat(face);
            wanted=zero;
            if(dir==zero||speed<=0)return;
            if(!Safe(dir,.86f)){
                int side=Member.slot==1?-1:1;
                var alt=Quaternion.Euler(0,side*60,0)*dir;
                if(!Safe(alt,.78f)){
                    alt=Quaternion.Euler(0,-side*60,0)*dir;
                    if(!Safe(alt,.78f))return;
                }
                dir=alt;
            }
            wanted=dir*speed;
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
                Seek(away,5.2f,away);
                if(Action!=MotionId.Fear)Set(MotionId.Fear);
                return;
            }
            float sight=Factor("sight")*player.Factor("visibility")*(player.Crouch>.6f?9:17);
            var prey=player.transform.position;
            bool engaged=now<pack.memory;
            Sees=!Watching&&sight>0&&awareness.Sense(now,engaged,Eye,transform.forward,prey,opponent.center,
                sight,World,out _)==CombatAwareness.Contact.Visible;
            if(Sees){
                if(!engaged){
                    pack.axis=Flat(prey-Here).normalized;
                    pack.nextAttack=now+.62f;
                }
                pack.mark=prey;pack.memory=now+2.6f;
            }
            var to=Flat(pack.mark-Here);
            float distance=to.magnitude;
            if(Watching||now>=pack.memory){
                var mark=home+new Vector3(2.4f*Sin(.51f*now),0,1.65f*Cos(.51f*now+Member.slot));
                var d=Flat(mark-Here);
                Seek(d,Min(1.45f,Max(0,d.magnitude-.24f)*2),d);
            }else if(!Sees){
                Seek(to,Min(3.7f,distance*2),to);
            }else{
                var dir=to.normalized;
                int side=Member.slot==1?-1:1;
                float flank=Member.slot==0?0:side*1.35f;
                var radial=-pack.axis*Cos(flank)+Cross(up,pack.axis)*Sin(flank);
                float ring=now<recover?4.6f:3.12f;
                var gap=to+radial*ring;
                bool lined=Dot(dir,transform.forward)>.91f;
                if(Grounded&&now>=recover&&now>=pack.nextAttack&&distance>=1.35f&&distance<=3.65f&&
                    Abs(prey.y-Here.y)<.72f&&lined&&Safe(dir,Max(.6f,distance-.65f))){
                    attack=dir*Clamp((distance-.81f)/.42f,1.5f,6.9f);
                    pack.nextAttack=now+1.32f;recover=now+3.65f;
                    wanted=velocity=zero;heading=dir;
                    Set(MotionId.Pounce);
                    return;
                }
                // Move around the prey instead of cutting across the middle of the ring.
                var travel=gap;
                if(distance<2.1f)travel=-dir+Cross(up,dir)*side*.5f;
                else if(distance<4.7f&&Dot(-dir,radial)<.75f)
                    travel=Cross(up,dir)*Sign(Dot(Cross(up,dir),radial))+dir*(distance-ring);
                Seek(travel,Min(5.6f,gap.magnitude*2.3f),distance>5?travel:to);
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
                if(age>1.2f&&Grounded){age+=dt;return;}
            }
            if(Action==MotionId.Hit&&age>=.49f||Action==MotionId.Pounce&&(age>=1.13f||player.Vitals.Defeated)){
                Set(MotionId.Idle);nextSense=0;
            }
            if(Action is not (MotionId.Hit or MotionId.Death or MotionId.Pounce)){
                var input=player.Vitals.Defeated?default:ReadInput();
                wanted=input.Desired(input.sprint?6:4.7f);
                heading=input.forward==zero?wanted:input.forward;
                if(heading.sqrMagnitude>.01f)
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(heading),420*dt);
                velocity=MoveTowards(velocity,wanted,26*dt);
            }
            float before=age;
            age+=dt;
            var muzzle=view.Muzzle;
            var start=Here;
            var step=(velocity*Factor("speed")+impulse)*dt;
            impulse=MoveTowards(impulse,zero,dt*16*Factor("grip"));
            float gravityStep=dt;
            if(Action==MotionId.Pounce){
                if(before<WolfView.LaunchAt&&age>=WolfView.LaunchAt){
                    vertical=4.2f;gravityStep=age-WolfView.LaunchAt;
                }
                step+=attack*(Clamp(age,WolfView.LaunchAt,WolfView.LandAt)-Clamp(before,WolfView.LaunchAt,WolfView.LandAt));
            }
            step.y=(vertical-.5f*Gravity*gravityStep)*gravityStep;
            vertical-=Gravity*gravityStep;
            if(!player.Exploring)step=ClampMagnitude(Flat(Here+step),12.9f)+up*(Here.y+step.y)-Here;
            var flags=body.Move(step);
            if((flags&CollisionFlags.Above)!=0)vertical=Min(0,vertical);
            if(Grounded)vertical=-1.8f;
            var look=Sees&&Action is MotionId.Walk or MotionId.Look?Flat(Member.pack.mark-Here):zero;
            view.Pose(new MotionFrame{clip=clip,age=age,time=age,dt=dt,grounded=Grounded,up=vertical,
                velocity=Action is MotionId.Walk or MotionId.Fear||Directed?Flat(Here-start)/dt:zero,
                yaw=look==zero?0:SignedAngle(transform.forward,look,up),
                hit=Action==MotionId.Hit?hit:zero,collapse=Vitals.Defeated?age:0});
            if(Action==MotionId.Hit||before<.5f&&Action==MotionId.Death){
                tint.SetFloat("_HitTint",Max(0,.39f-age*3));
                view.Tint(tint);
            }
            if(Action==MotionId.Pounce&&!struck&&age>=.42f&&before<=.72f)Bite(muzzle,view.Muzzle);
        }
        void Bite(Vector3 from,Vector3 to)
        {
            if(Physics.Linecast(Eye,to,World,QueryTriggerInteraction.Ignore))return;
            if(spells.ClubHit(from,to,.21f,16)){struck=true;return;}
            if(!Physics.CheckCapsule(from,to,.21f,Player,QueryTriggerInteraction.Ignore)||
                Physics.Linecast(Eye,player.transform.position+opponent.center,World,QueryTriggerInteraction.Ignore))return;
            struck=true;
            if(!player.DashActive&&!player.Vitals.Defeated)
                player.ReceiveHit(16,attack.normalized*3.4f,to,to-from,DamageCause.WolfBite);
        }
    }
}
