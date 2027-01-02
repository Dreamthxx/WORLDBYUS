using Boxsand.Magic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static Boxsand.GoblinMove;

namespace Boxsand
{
    [System.Serializable]
    public sealed class GoblinStats
    {
        [Min(1)] public int health=100;
        [Min(0)] public int swing=14,smash=26,leap=20,stone=9;
        [Min(0)] public int directHit=14,blastHit=23;
        [Min(1)] public int scoutHealth=72,slingerHealth=64,shieldHealth=130;
        [Min(0)] public int knife=12,spear=18,sling=12;
        [Min(1)] public int chiefHealth=240,shamanHealth=92;
        [Min(0)] public int charge=21,hammer=30,thorns=16,mend=28;
        [Min(2)] public float corpseSeconds=5;
        internal int Health(GoblinRole role)=>Max(1,role switch {
            GoblinRole.Scout=>scoutHealth,GoblinRole.Slinger=>slingerHealth,
            GoblinRole.Shield=>shieldHealth,GoblinRole.Chief=>chiefHealth,GoblinRole.Shaman=>shamanHealth,_=>health
        });
    }

    // Each member owns its senses, motion and hit resolution. The brain uses
    // observations at 10 Hz; movement, poses and swept hits run every frame.
    internal sealed partial class GoblinAgent : EnemyMotor
    {
        internal GoblinRig Rig {get;private set;}
        internal GoblinMove Move {get;private set;}
        GoblinStats stats;
        internal GoblinRole Role=>Member.role;
        internal string RoleName=>NameOf(Role);
        internal static string NameOf(GoblinRole role)=>role switch {
            GoblinRole.Chief=>"우두머리",GoblinRole.Shaman=>"주술사",
            GoblinRole.Scout=>"척후병",GoblinRole.Slinger=>"투척병",GoblinRole.Shield=>"방패병",_=>"일반"
        };
        internal int HitsTaken {get;private set;}
        internal Vector3 LastKnown=>goal;
        internal bool InFlight=>flying;
        internal bool Watching {get;private set;}
        GoblinPack pack;
        internal override SpeciesProfile Species=>SpeciesProfile.Goblin;
        internal override object PackIdentity=>pack;
        internal override bool TogglePatrol()
        {
            bool watching=!Watching;
            pack.Reset();
            foreach(var m in pack.members){
                m.watching=watching;
                if(m.actor)m.actor.Watch(watching);
            }
            return watching;
        }
        int index;
        internal GoblinMember Member=>pack.members[index];
        float removeAt;
        internal bool Finished=>Health==0&&Time.time>=removeAt&&!flying;
        internal bool CanApproach=>Health>0&&!Watching&&(Sees||distracted)&&Free&&!Directed&&!Retreating&&Morale>=30;
        internal float Priority(float now)=>-Max(0,nextAttack-now)*5-Min(12,Distance(goal,Here))*.26f;
        internal void Watch(bool value)
        {
            if(Health<=0)return;
            ResetMorale();
            Watching=value;alerted=heard=Sees=distracted=false;awareness=default;memory=-10;
            if(Free||Move is Alarm or Listen or Charge or Maul or Thorns or Mend)Change(Idle,1.5f);
        }
        internal void Investigate(Vector3 point,float now)
        {
            if(Watching||Sees||distracted||Directed||Health<=0||!Free)return;
            goal=Limit(point);memory=now+2.4f;heard=true;
        }
        float barHeight;
        internal override Vector3 BarAnchor=>Here+up*barHeight;
        internal override bool BarVisibleFrom(Vector3 eye)=>
            !Physics.Linecast(eye,Rig.head.position,out var hit,World,QueryTriggerInteraction.Ignore)||hit.collider==body;
        internal string Label=>Fleeing?"도주":Retreating?"후퇴":Move switch {
            Idle=>"대기",Patrol=>"순찰",Listen=>"소리 감지",Search=>"수색",Alarm=>"발견",
            Chase=>"추격",Circle=>"견제",Threat=>"위협",Swing=>"후려치기",Smash=>"내려찍기",
            Leap=>"도약",Throw=>"돌팔매",Dodge=>"회피",Flinch=>"피격",Down=>"넘어짐",
            Stab=>"돌진 베기",Withdraw=>"이탈",Thrust=>"창 찌르기",Sling=>"투석",
            Thorns=>"가시 소환",Mend=>"치유",Charge=>"돌격",Maul=>"망치 휘두르기",
            Brace=>"방패 방어",Rise=>"일어나기",_=>"쓰러짐"
        };

        const int World=1, Player=1<<6;
        internal static float Radius(GoblinRole role)=>role==GoblinRole.Chief?.33f:.27f;
        const float Gravity=18;
        HumanMotor player;
        CombatAwareness awareness;
        WolfAgent rival;
        float avoidUntil,dangerUntil;
        internal override string Decision=>Watching?"관찰":Time.time<dangerUntil?"동료의 큰 피해 목격":
            rival?(Time.time<avoidUntil?"늑대에 비해 열세":"늑대 견제"):Sees?"인간 발견":Time.time<memory?"마지막 감지 위치 수색":"주변 순찰";
        internal void WitnessHeavyHit(EnemyMotor victim)
        {
            if(Watching||!PackSight.InSight(this,Eye,victim,12,false))return;
            dangerUntil=Time.time+2.4f;
            Investigate(victim.transform.position,Time.time);
        }
        CharacterController body,opponent;
        TrainingTarget target;
        SpellWorld spells;
        OrbitCamera cameraRig;
        readonly System.Collections.Generic.HashSet<EnemyMotor> clubHits=new();
        static readonly Collider[] contacts=new Collider[24];
        static readonly RaycastHit[] stoneHits=new RaycastHit[16];
        MantleMotion mantle;
        ClubWake wake;
        internal bool WakeVisible=>wake!=null&&wake.Visible;
        const float GrazeMargin=.24f;
        float ClubRadius=>Move==Maul?.21f:Move is Stab or Thrust?.078f:.115f;
        Vector3 grazeStroke,grazePoint;
        bool sweeping,evaded;
        float cutaway;
        GameObject stone;
        Material stonePaint;
        Vector3 home,goal,velocity,wanted,direction,impulse,rockSpeed,priorTip,priorHand,throwAim;
        float age,duration,nextSense,memory,nextAttack,nextDodge,nextThrow,lastHurt,vertical,flight;
        int sequence,side;
        bool struck,flying,airborne,heard,alerted;
        Vector3 recoilDirection;
        Vector3 Here=>transform.position;
        Vector3 Eye=>Here+up*(size*Min(body.height*.83f,1.03f));
        float size;
        static Vector3 Flat(Vector3 p)=>new Vector3(p.x,0,p.z);
        Vector3 Limit(Vector3 p)=>player.Exploring?p:ClampMagnitude(Flat(p),12.9f)+up*p.y;
        bool Free=>Move is Idle or Patrol or Chase or Circle or Search or Brace;

        internal void Setup(HumanMotor actor,SpellWorld world,OrbitCamera orbit,GoblinStats tuning,GoblinMember member,Vector3 origin)
        {
            stats=tuning;pack=member.pack;index=member.slot;
            player=actor;spells=world;Effects=world.Effects;cameraRig=orbit;
            opponent=player.GetComponent<CharacterController>();
            mantle=player.GetComponentInChildren<MantleMotion>();
            Initialize(BodyProfile.For(Role),new EntityStats{maxHealth=stats.Health(Role)},new GoblinController(this),actor.Neighbors);
            size=Profile.Scale;
            transform.localScale=one*size;
            if(Role is not (GoblinRole.Slinger or GoblinRole.Shaman))wake=new ClubWake();
            body=gameObject.AddComponent<CharacterController>();
            body.radius=Radius(Role);body.skinWidth=.017f;body.stepOffset=.29f;body.slopeLimit=52;body.minMoveDistance=0;
            target=gameObject.AddComponent<TrainingTarget>();
            Rig=new GoblinRig(transform,Role);
            if(Role is GoblinRole.Slinger or GoblinRole.Brawler){
                stone=new GameObject("River pebble",typeof(MeshFilter),typeof(MeshRenderer));
                stone.GetComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                stonePaint=new Material(Resources.Load<Shader>("EntityCel"));
                stonePaint.SetColor("_BaseColor",new Color(.48f,.41f,.34f));
                stone.GetComponent<MeshRenderer>().sharedMaterial=stonePaint;
                stone.transform.localScale=new Vector3(.17f,.14f,.15f);
            }
            Restart(member,origin);
        }
        bool distracted;
        internal override void ChangeHealth(float amount){
            if(Health<=0)return;
            base.ChangeHealth(RoundToInt(amount));
            ReportImpact(player,-amount);
            if(amount<0)Rig.HitTint(.32f);
            if(Health==0)Die(zero);
        }
        internal override void OnControlChanged(bool active)
        {
            if(Health<=0)return;
            ResetMorale();
            if(Move is not (Down or Rise or Flinch))Change(Idle,0);
            velocity=wanted=zero;goal=Here;nextSense=0;Sees=distracted=false;awareness=default;
            if(active){wake?.Clear();if(flying){stone.SetActive(false);flying=false;}}
        }
        protected override void OnDisable()
        {
            launched=false;
            base.OnDisable();
            rite?.Hide();
            if(player&&player.Pilot==this&&spells)spells.ReleaseControl();
            wake?.Clear();
            if(stone)stone.SetActive(false);
        }
        internal float Cutaway()
        {
            if(Health==0)return 0;
            // Intersect the view to the goblin with the player's vertical plane.
            // Keep the normal camera and spell aim, even during a close swing.
            var eye=cameraRig.transform.position;
            float top=Max(body.height*size,Rig.head.position.y-Here.y+.36f*size+(Role==GoblinRole.Shaman?.19f:Role==GoblinRole.Chief?.14f:0));
            if(Move is Swing or Smash or Leap or Stab or Thrust or Sling or Charge or Maul)top=Max(top,Rig.Tip.y-Here.y+.16f);
            barHeight=Max(top+.13f,barHeight-3*Time.deltaTime);
            var center=player.transform.position+opponent.center;
            var normal=Flat(center-eye).normalized;
            var ray=Here+up*(body.height*.72f*size)-eye;
            float depth=Dot(ray,normal);
            float targetFade=0;
            if(!player.Vitals.Defeated&&depth>Dot(center-eye,normal)&&Flat(Here-center).sqrMagnitude<16){
                var offset=eye+ray*(Dot(center-eye,normal)/depth)-center;
                float side=InverseLerp(.56f,.22f,Flat(offset).magnitude);
                float high=InverseLerp(opponent.height*.56f,opponent.height*.42f,Abs(offset.y));
                targetFade=.75f*side*high;
            }
            cutaway=MoveTowards(cutaway,targetFade,7*Time.deltaTime);
            return cutaway;
        }
        void OnDestroy()
        {
            rite?.Dispose();
            Rig?.Dispose();
            wake?.Dispose();
            if(stone)Destroy(stone);
            if(stonePaint)Destroy(stonePaint);
        }
        internal void Shift(Vector3 delta)
        {
            bool enabledBefore=body.enabled;
            body.enabled=false;transform.position+=delta;body.enabled=enabledBefore;
            Moved();
            home+=delta;goal+=delta;throwAim+=delta;rootPoint+=delta;rite?.Shift(delta);
            priorTip+=delta;priorHand+=delta;grazePoint+=delta;
            if(stone)stone.transform.position+=delta;
            wake?.Clear();
        }
        internal void Restart(GoblinMember state,Vector3 origin)
        {
            wake?.Clear();
            if(player.Pilot==this)spells.ReleaseControl();
            conditions.Clear();magicLeft=0;ClearControl();
            body.enabled=false;
            var offset=pack.origin-origin;
            home=state.home+offset;Watching=state.watching;
            transform.SetPositionAndRotation(state.position+offset,Quaternion.Euler(0,state.yaw,0));
            Moved();
            body.height=1.22f;body.center=up*.61f;body.enabled=true;
            target.Defeated=false;target.LocalAim=up*.74f;
            target.enabled=true;target.ResetHits();
            Vitals.Refill();Vitals.RestoreHealth(state.hp);HitsTaken=sequence=0;side=index==1&&Role!=GoblinRole.Scout?-1:1;cutaway=0;
            barHeight=1.42f;
            Rig.HitTint(0);
            impulse=wanted=velocity=zero;goal=home;vertical=0;launched=false;
            Sees=distracted=flying=heard=alerted=airborne=false;
            ResetMorale();
            awareness=default;flankUntil=0;nextMend=nextCharge=0;
            if(stone)stone.SetActive(false);
            memory=nextDodge=nextThrow=nextSense=nextAttack=lastHurt=-10;
            Change(Idle,1.5f+index*.31f);Rig.ResetPose(index*.73f);priorTip=Rig.Tip;priorHand=Rig.hands[1].position;
        }
        void Change(GoblinMove next,float seconds)
        {
            if(Move is Thorns or Mend){rite?.Hide();patient=null;}
            if(Move==Charge)velocity=zero;
            sweeping=evaded=false;grazeStroke=zero;clubHits.Clear();
            if((Move is Throw or Sling)&&!flying)stone.SetActive(false);
            Retreating=false;
            if(next is Alarm or Charge or Maul)Sound(SpellAudio.Cue.Grunt,next==Alarm?.62f:.47f);
            Move=next;age=0;duration=seconds;struck=false;
            wanted=zero;
            if(next is Down or Dead){
                target.LocalAim=up*.28f;
                body.height=Max(.56f,body.radius*2);body.center=up*(body.height*.5f);
            }
            if(next==Rise){
                target.LocalAim=up*.74f;
                body.height=1.22f;body.center=up*.61f;
            }
        }
        internal override void Hear(Vector3 at,float range)
        {
            range*=conditions.Factor("hearing");
            if(Directed||range<=0||Watching||Health<=0||player.Vitals.Defeated||Sees||!Free)return;
            if(!CombatAwareness.Audible(Eye,at,range))return;
            goal=Limit(at);memory=Time.time+3.8f;
            if(!heard&&!alerted)Change(Listen,.48f);
            heard=true;
        }
        internal override void SpellHit(TrainingTarget hit,bool direct)
        {
            if(hit!=target||Health<=0||player.Vitals.Defeated)return;
            var stroke=hit.HitDirection.sqrMagnitude>.001f?hit.HitDirection:Here-player.transform.position;
            Damage(direct?stats.directHit:stats.blastHit,stroke,!direct,true);
        }
        void Die(Vector3 knockback)
        {
            // Keep the target registered until the current hit enumeration finishes.
            pack.Casualty(this,Time.time);
            pack.den?.Loss();
            target.Defeated=true;removeAt=Time.time+Max(2,stats.corpseSeconds);
            impulse=knockback;ClearControl();
            if(player.Pilot==this)spells.ReleaseControl();
            Change(Dead,float.PositiveInfinity);
        }
        internal override void ReceiveBlow(int amount,Vector3 stroke,bool heavy)=>Damage(amount,stroke,heavy,false);
        void Damage(int amount,Vector3 stroke,bool heavy,bool byPlayer)
        {
            if(amount<=0||Health<=0)return;
            if(byPlayer)Watching=false;
            float now=Time.time;
            amount=RoundToInt(amount*conditions.Factor("damage"));
            if(amount<=0)return;
            bool guarded=Move==Brace&&!heavy&&Dot(transform.forward,-Flat(stroke).normalized)>.55f;
            if(guarded)amount=Max(1,RoundToInt(amount*.25f));
            Vitals.Damage(amount);
            ReportImpact(player,amount);
            Rig.HitTint(heavy?.32f:.41f);
            Vector3 away=Flat(stroke).normalized;
            if(away.sqrMagnitude<.01f)away=-transform.forward;
            if(Health==0){
                if(Move is not (Down or Rise))recoilDirection=transform.InverseTransformDirection(away);
                Die(away*3.8f*conditions.Factor("impact"));return;}
            // Friendly fire can interrupt a swing, but never gives away the
            // player's location or turns a companion into an attack target.
            if(byPlayer){
                if(Sees&&!rival&&player.Factor("visibility")>0)goal=player.transform.position;
                else if(now>=memory)goal=Limit(Here-away*2);
                memory=now+4;alerted=true;
            }
            if(guarded){impulse=away*.9f*conditions.Factor("impact");return;}
            if(Move is Mend or Thorns)lastHurt=-10;
            if(Move is Down or Rise||now-lastHurt<(heavy?.28f:.57f))return;
            lastHurt=now;
            recoilDirection=transform.InverseTransformDirection(away);
            impulse=away*(heavy?5.4f:2.8f)*conditions.Factor("impact");
            Change(heavy?Down:Flinch,heavy?.93f:.37f);
        }

        void Observe(float now)
        {
            Vector3 point=player.transform.position;
            Vector3 focus=point+opponent.center;
            float sight=player.Factor("visibility")*conditions.Factor("sight");
            float range=(player.Crouch>.6f?8:Role is GoblinRole.Slinger or GoblinRole.Shaman?18:14)*sight;
            if(sight<=0)awareness=default;
            Vector3 estimate=default;
            var contact=Watching||sight<=0?CombatAwareness.Contact.Lost:
                awareness.Sense(now,alerted,Eye,transform.forward,point,opponent.center,range,World,out estimate);
            var lure=Watching||conditions.Factor("sight")==0?null:spells.Lure(Eye,contact==CombatAwareness.Contact.Visible?(point-Here).magnitude:16);
            if(lure){
                estimate=point=lure.transform.position;focus=lure.Center;
                contact=CombatAwareness.Contact.Visible;
            }
            bool outnumbered=false;
            if(!ReferenceEquals(rival,null)&&(!rival||!rival.isActiveAndEnabled||rival.Health==0)){
                rival=null;memory=0;
            }
            if(!lure&&!Watching&&Factor("sight")>0&&player.Exploring&&Free){
                float nearest=contact==CombatAwareness.Contact.Visible?(point-Here).sqrMagnitude:144;
                int friends=1,threats=0;
                WolfAgent chosen=null;
                foreach(var (other,_) in pack.sight.Around(this,now)){
                    if(!other||other==this||!other.isActiveAndEnabled||other.Vitals.Defeated)continue;
                    float d=(other.transform.position-Here).sqrMagnitude;
                    if(other is GoblinAgent ally&&ally.pack==pack&&d<=81&&!ally.Watching&&!ally.Directed){friends++;continue;}
                    if(other is not WolfAgent wolf||wolf.Watching||d>144||RelationTo(wolf).attitude!=Attitude.Threat||
                        !PackSight.InSight(this,Eye,wolf,12,wolf==rival))continue;
                    threats++;
                    float cost=d*(wolf==rival?.65f:1);
                    if(cost<nearest){nearest=cost;chosen=wolf;}
                }
                rival=chosen;
                if(chosen){
                    point=estimate=chosen.transform.position;focus=point+up*.62f;
                    contact=CombatAwareness.Contact.Visible;
                    outnumbered=friends==1||threats>friends;
                    if(outnumbered)avoidUntil=now+.8f;
                }
            }else if(lure||Watching||contact==CombatAwareness.Contact.Visible)rival=null;
            Sees=!lure&&contact==CombatAwareness.Contact.Visible;
            distracted=lure;
            bool locked=distracted||Sees&&(rival||RelationTo(player).attitude==Attitude.Hostile);
            if(contact!=CombatAwareness.Contact.Lost){
                goal=estimate;memory=now+3.6f;
            }else if(player.Grounded&&player.Speed>1&&player.Crouch<.4f)
                Hear(point,(player.Sprinting?9:4.4f)*player.Factor("noise"));
            if(locked){
                if(Sees)pack.Relay(this,point,now);
                if(Move==Throw&&age<.63f||Move==Sling&&age<.71f)throwAim=focus;
                if(Move==Threat&&age>.19f&&Flat(point-Here).sqrMagnitude<.81f){
                    direction=-transform.forward;
                    if(!Obstacle(direction,1.7f)){Change(Dodge,.5f);nextDodge=now+3.6f;}
                }
            }
            if(Free&&!Watching&&now<dangerUntil&&now<memory&&Role!=GoblinRole.Chief){
                Move=Circle;
                var away=Flat(Here-goal);
                wanted=away.sqrMagnitude<25?Steer(away.normalized)*2.5f:zero;
                return;
            }
            if(Free&&rival&&(outnumbered||now<avoidUntil)){
                var away=Flat(Here-goal);
                Move=Circle;wanted=away.sqrMagnitude<64?Steer(away.normalized)*3.6f:zero;
                return;
            }
            if(!Watching&&pack.members.Length>1){
                AssessMorale(now);
                if(Free&&Retreat(now,locked))return;
            }
            if(Role==GoblinRole.Shaman&&Free&&!Watching&&now>=nextMend&&TryMend(now))return;
            if(!Free&&Move!=Listen)return;
            if(locked&&!alerted){
                alerted=true;heard=false;
                Change(Alarm,.56f);nextAttack=now+.86f;flankUntil=now+2.5f;return;
            }
            if(Move==Listen)return;
            float distance=Flat(goal-Here).magnitude;
            var toward=Flat(goal-Here).normalized;
            if(locked){
                if(Role!=GoblinRole.Brawler){
                    Specialty(now,distance,toward,focus);
                    return;
                }
                if(!lure&&!rival&&now>=nextDodge&&player.Aiming&&distance>2&&distance<8&&
                   Dot(player.transform.forward,-toward)>.9f&&body.isGrounded){
                    side=-side;
                    direction=Cross(up,toward)*side;
                    if(!Obstacle(direction,1.7f)){
                        Change(Dodge,.50f);nextDodge=now+3.6f;return;
                    }
                }
                if(!pack.Approach(this,now)){
                    var flank=pack.Flank(index,goal,Here);
                    Move=Circle;
                    wanted=flank.sqrMagnitude<.04f?zero:Steer(flank.normalized)*Min(3.6f,flank.magnitude*3);
                    return;
                }
                if(pack.Ready(now)&&now>=nextAttack&&body.isGrounded&&Dot(transform.forward,toward)>.91f){
                    if((goal.y-Here.y>1.3f||distance>7.8f)&&now>=nextThrow&&!flying){
                        throwAim=focus;
                        pack.Commit(this,index,now,1.05f);
                        Change(Throw,1.29f);nextThrow=now+3.7f;nextAttack=now+1.8f;return;
                    }
                    if(Abs(goal.y-Here.y)<1.2f){
                        if(distance>2.5f&&distance<4.55f&&!Obstacle(toward,distance-.6f)){
                            direction=toward*Min(6.1f,(distance-.93f)/.53f);
                            pack.Commit(this,index,now,.94f);
                            Change(Leap,1.25f);nextAttack=now+2.1f;return;
                        }
                        if(distance<=1.24f){
                            int pattern=sequence++%4;
                            if(pattern==3){Change(Threat,.98f);nextAttack=now+1.03f;return;}
                            bool heavy=pattern==1;
                            direction=toward;
                            pack.Commit(this,index,now,heavy?1f:.8f);
                            Change(heavy?Smash:Swing,heavy?1.4f:.96f);
                            nextAttack=now+duration+.45f;side=-side;return;
                        }
                    }
                }
                if((distance>1.06f&&goal.y-Here.y<1.35f)||distance>5){
                    Move=Chase;wanted=Steer(toward)*Min(4.2f,(distance-.76f)*5);
                }else{
                    Move=Circle;
                    var tangent=Cross(up,toward)*side;
                    wanted=Obstacle(tangent,.55f)?zero:tangent*1.22f+toward*Clamp((distance-1)*4,-1,1);
                }
                return;
            }
            if(Role==GoblinRole.Shaman&&contact==CombatAwareness.Contact.Lost&&now<memory&&distance>3&&
                Physics.Linecast(Eye,goal+opponent.center,out var blocker,World,QueryTriggerInteraction.Ignore)&&
                blocker.collider is CharacterController){
                // Step out from behind the front line using the last reported
                // position. Still require the caster's own sight to start a spell.
                Move=Circle;wanted=Steer(Cross(up,toward)*side)*2.3f;
                return;
            }
            if(contact==CombatAwareness.Contact.Nearby){
                // Finish the committed motion first, then pivot before advancing.
                Move=Search;wanted=zero;
            }else if(now<memory){
                Move=Search;wanted=distance>.48f?Steer(toward)*2.15f:zero;
            }else{
                alerted=heard=false;
                if(Move!=Patrol&&Move!=Idle)Change(Idle,1.3f);
                if(Move==Idle&&age>=duration){
                    side=-side;goal=Limit(home+new Vector3(side*2.4f,0,side*.8f));Change(Patrol,4);
                }else if(Move==Patrol){
                    if(distance<.3f||age>=duration)Change(Idle,1.3f);
                    else wanted=Steer(toward)*1.18f;
                }
            }
        }
        bool Obstacle(Vector3 dir,float distance)
        {
            if(player.Exploring&&spells.sampleAt?.Invoke(Here+dir*distance+up*.1f)?.burning==true)return true;
            if(Physics.SphereCast(Here+up*(.62f*size),.24f*size,dir,out _,distance,World,QueryTriggerInteraction.Ignore))return true;
            if(!player.Exploring&&pack.members.Length==1)return false;
            return !Physics.Raycast(Here+dir*distance+up*.48f,down,out var floor,1.62f,World|1<<4,QueryTriggerInteraction.Ignore)
                ||floor.normal.y<.62f||floor.collider.gameObject.layer==4;
        }
        Vector3 Steer(Vector3 dir)
        {
            if(Traverse(body,spells,dir,.96f,.88f,Gravity,ref vertical))return dir;
            var leftTurn=Quaternion.Euler(0,65*side,0)*dir;
            if(!Obstacle(leftTurn,.65f))return leftTurn;
            var rightTurn=Quaternion.Euler(0,-70*side,0)*dir;
            return Obstacle(rightTurn,.65f)?zero:rightTurn;
        }

        public override Vector3 Travel=>body.velocity;
        public override bool Grounded=>body.isGrounded;
        protected override void VerticalImpulse(float speed){
            vertical=Clamp((Grounded?0:vertical)+speed,-18,18);
            if(speed>0){Change(Flinch,1.4f);recoilDirection=Vector3.back;velocity=zero;}
        }
        internal override void Push(Vector3 v)=>impulse=ClampMagnitude(impulse+Flat(v)*conditions.Factor("impact"),16);
        float magicRate=1,magicLeft;
        internal override void MagicInfluence(Vector3 at,float amount,float duration)
        {
            if(duration>0){magicRate=amount;magicLeft=duration;}
            else Push(Flat(Here-at).normalized*amount);
        }
        void Update()
        {
            float dt=Min(.08f,Time.deltaTime);
            if(player.Suspended||player.WaitingForGround||dt<=0)return;
            conditions.Prune();dt*=conditions.Factor("time");if(dt<=0)return;
            if(magicLeft>0){magicLeft-=dt;dt*=magicRate;if(dt<=0)return;}
            float now=Time.time;
            Rig.FadeHit(dt);
            if(flying)FlyStone(dt);
            bool finished=player.Vitals.Defeated;
            if(finished){
                Sees=false;
                if(Move is Charge or Thorns or Mend)Change(Idle,0);
                if(flying){stone.SetActive(false);flying=false;}
                // Let the final swing and landing resolve before returning to idle.
                if(Free&&Move!=Idle)Change(Idle,0);
            }
            if(Health<=0){
                if(target.enabled)target.enabled=false;
                if(!body.enabled||age>1.2f&&body.isGrounded){
                    RetireBody(body,removeAt-now,Time.deltaTime);
                    return;
                }
            }
            if(launched&&Health>0&&Move!=Flinch)Change(Flinch,1.4f);
            if(!launched&&!Free&&age>=duration){
                if(Move==Down)Change(Rise,.62f);
                else if(Move==Stab&&!finished&&!Obstacle(-direction,1.45f)){
                    direction=-direction;
                    Change(Withdraw,.46f);
                }
                else{
                    Change(finished?Idle:Search,0);nextSense=0;
                }
            }
            bool directed=Directed;
            if(!launched&&!finished&&Health>0&&(!directed||Free)){
                var input=ReadInput();
                wanted=input.Desired(4.3f);
                if(directed){
                    var next=wanted.sqrMagnitude>.01849f?Chase:Idle;
                    if(Move!=next)Change(next,0);
                    goal=Here+wanted*(3/4.3f);
                }
            }
            float before=age;
            age+=dt;
            var face=Flat((Move==Mend&&patient?patient.Here:goal)-Here);
            if(Fleeing)face=wanted.sqrMagnitude>.02f?wanted:-face;
            if((Free&&Move!=Idle||Move==Mend||(Sees||distracted)&&(Move==Throw&&age<.63f||Move==Sling&&age<.71f)||Move==Alarm||Move==Listen&&age>.22f)&&face.sqrMagnitude>.02f){
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(face),dt*(Move==Patrol?185:415));
            }
            bool tracking=!directed&&!Fleeing&&(Sees||distracted)&&(Free||Move is Listen or Alarm or Threat);
            float gaze=face.sqrMagnitude<.04f||Move==Idle&&!tracking?0:SignedAngle(transform.forward,face,up);
            if(!Free&&Move!=Listen&&Move!=Alarm&&!tracking)gaze=0;
            float pitch=tracking?-Atan2(goal.y+opponent.center.y-Eye.y,Max(.1f,face.magnitude))*Rad2Deg:0;
            if(!directed&&Free&&Dot(wanted,transform.forward)<-.05f&&Move is not (Circle or Brace))wanted=zero;
            velocity=MoveTowards(velocity,wanted,dt*24);
            if(Move==Charge)ChargeStep(before,dt);
            if(Move==Maul)velocity=direction*(1.5f*Sin(PI*InverseLerp(.51f,.89f,age)));
            if(Move==Stab)velocity=direction*(5.4f*Sin(PI*InverseLerp(.16f,.48f,age)));
            if(Move==Withdraw)velocity=direction*(5.1f*Sin(PI*Clamp01(age/.46f)));
            if(Move==Thrust)velocity=direction*(1.48f*Sin(PI*InverseLerp(.35f,.62f,age)));
            if(Move==Dodge)velocity=direction*(5.5f*Sin(PI*age/.50f));
            if(Move==Leap&&before<.22f&&age>=.22f){vertical=4.9f;airborne=true;}
            if(Move==Leap&&airborne)velocity=direction;
            if(Move==Swing&&age>.31f&&age<.51f)velocity=direction*.76f;
            if(Move==Smash&&age>.59f&&age<.79f)velocity=direction*.54f;
            var old=Here;
            var step=(velocity*conditions.Factor("speed")+impulse)*dt;
            impulse=MoveTowards(impulse,zero,dt*16*conditions.Factor("grip"));
            step.y=(vertical-.5f*Gravity*dt)*dt;
            vertical-=Gravity*dt;
            ApplyVerticalDrive(ref step,ref vertical,dt);
            bool wasGrounded=Grounded;
            var hit=body.Move(Limit(old+step)-old);
            Footfalls(Here-old,dt,!wasGrounded&&vertical< -3);
            Moved();
            if((hit&CollisionFlags.Below)!=0){
                if(airborne)velocity=zero;
                if(launched&&Health>0){Change(Flinch,.16f);nextSense=0;}
                launched=false;vertical=-1.8f;airborne=false;
            }
            if((hit&CollisionFlags.Above)!=0)vertical=Min(vertical,0);
            if(Move==Charge)FinishRush(old,hit);
            // Idle, patrol and chase already share a stride clock and gaze solver.
            var pose=Move is Idle or Patrol or Search or Chase or Circle?Idle:Move;
            Rig.transition.Begin((int)pose,Move==Flinch?.075f:.115f);
            Rig.Pose(Move,age,Free||Move is Dodge or Withdraw or Charge?Flat(Here-old)/(dt*size):zero,
                gaze,dt,!struck,pitch,tracking,body.isGrounded,vertical,
                Move==Flinch?recoilDirection:zero,Free&&(Retreating||tracking)?Morale:60,recoilDirection);
            if(launched&&Health>0)BipedPose.Apply(Rig,Rig.root,Profile,MotionId.Launch,FlightPose(dt,vertical));
            Rig.transition.Finish(dt);
            if(Move is Thorns or Mend)CastRite(before);
            if(Move is Throw or Sling){
                bool sling=Move==Sling;
                float release=sling?.93f:.84f;
                var origin=sling?Rig.Tip:Rig.hands[0].position;
                if(age>=(sling?.12f:.25f)&&age<release){
                    stone.SetActive(true);
                    stone.transform.position=origin;
                }
                if(before<release&&age>=release){
                    var offset=throwAim-origin;
                    float time=Clamp(offset.magnitude/(sling?17:12),sling?.18f:.34f,1.2f);
                    rockSpeed=offset/time+up*(.5f*Gravity*time);
                    flight=0;flying=true;
                    stone.transform.position=origin;stone.SetActive(true);
                }
            }
            bool active=Move switch{
                Swing=>age>=.35f&&before<=.59f,
                Smash=>age>=.66f&&before<=.88f,
                Leap=>age>=.59f&&before<=.82f,
                Maul=>age>=.58f&&before<=.95f,
                Stab=>age>=.28f&&before<=.51f,
                Thrust=>age>=.41f&&before<=.64f,
                _=>false
            };
            if(active){
                if(!sweeping)Trace(now-dt,priorHand,priorTip);
                Trace(now,Rig.hands[1].position,Rig.Tip);
                if(!finished)SweepClub();
            }else if(!finished&&sweeping&&!struck&&grazeStroke.sqrMagnitude>.00001f&&mantle){
                // Wait for the entire sweep, so an approach followed by a hit
                // cannot be mistaken for a successful near miss.
                mantle.Flutter(grazeStroke,grazePoint);
            }
            sweeping=active;
            wake?.Draw(now);
            priorTip=Rig.Tip;priorHand=Rig.hands[1].position;
        }
        Vector3 Inner(Vector3 hand,Vector3 tip)=>Lerp(hand,tip,Move==Maul?.8f:Move==Thrust?.79f:Move==Stab?.23f:.47f);
        void Trace(float now,Vector3 hand,Vector3 tip)
        {
            wake.Sample(now,Inner(hand,tip),tip+(tip-hand).normalized*.075f);
        }
        void SweepClub()
        {
            var tip=Rig.Tip;
            var hand=Rig.hands[1].position;
            // Sample the swept outer half of the club, not a proximity timer.
            int n=Clamp(CeilToInt(Distance(priorTip,tip)/.12f),1,12);
            for(int i=0;i<=n;i++){
                float blend=(float)i/n;
                var end=Lerp(priorTip,tip,blend);
                var start=Inner(Lerp(priorHand,hand,blend),end);
                int count=Physics.OverlapCapsuleNonAlloc(start,end,ClubRadius,contacts,World,QueryTriggerInteraction.Ignore);
                for(int j=0;j<count;j++){
                    var c=contacts[j];
                    if(c==body||!c.TryGetComponent<EnemyMotor>(out var other)||other.Health==0||clubHits.Contains(other))continue;
                    var centerOfBody=c.bounds.center;
                    if(Physics.Linecast(Eye,centerOfBody,out var block,World,QueryTriggerInteraction.Ignore)&&block.collider!=c)continue;
                    clubHits.Add(other);
                    other.ReceiveBlow(ClubDamage,other.transform.position-Here,Move is Leap or Smash or Maul);
                }
                if(struck||evaded)continue;
                if(spells.ClubHit(start,end,ClubRadius,ClubDamage)){
                    struck=true;return;
                }
                if(!Physics.CheckCapsule(start,end,ClubRadius,Player,QueryTriggerInteraction.Ignore)){
                    if(grazeStroke==zero&&Physics.CheckCapsule(start,end,ClubRadius+GrazeMargin,Player,QueryTriggerInteraction.Ignore)
                        &&!Physics.Linecast(Eye,player.transform.position+opponent.center,World,QueryTriggerInteraction.Ignore)){
                        grazeStroke=tip-priorTip;grazePoint=end;
                    }
                    continue;
                }
                if(Physics.Linecast(Eye,player.transform.position+opponent.center,World,QueryTriggerInteraction.Ignore))continue;
                if(player.Evading){
                    evaded=true;grazeStroke=tip-priorTip;grazePoint=end;continue;
                }
                struck=true;
                var segment=end-start;
                var center=player.transform.position+opponent.center;
                float u=Clamp01(Dot(center-start,segment)/Max(.0001f,segment.sqrMagnitude));
                // The swept weapon axis can still be a club radius away from
                // the cloth. Place the dust on the struck side of the capsule.
                var contact=start+segment*u;
                float stem=Max(0,opponent.height*.5f-opponent.radius);
                var spine=center+up*Clamp(contact.y-center.y,-stem,stem);
                contact=spine+ClampMagnitude(contact-spine,opponent.radius*.82f);
                HitPlayer(contact,tip-priorTip,Flat(player.transform.position-Here).normalized,Move==Stab?2:Move==Swing?3:5,
                    ClubDamage,
                    Move==Maul?DamageCause.GoblinHammer:Move==Thrust?DamageCause.GoblinSpear:Move==Stab?DamageCause.GoblinKnife:
                    Move==Swing?DamageCause.GoblinSwing:Move==Leap?DamageCause.GoblinLeap:DamageCause.GoblinSmash);
            }
        }
        int ClubDamage=>Move==Maul?stats.hammer:Move==Stab?stats.knife:Move==Thrust?stats.spear:Move==Swing?stats.swing:Move==Leap?stats.leap:stats.smash;
        void HitPlayer(Vector3 point,Vector3 stroke,Vector3 direction,float force,float damage,DamageCause cause)
        {
            if(damage<=0||player.Evading||player.Vitals.Defeated)return;
            HitsTaken++;
            player.ReceiveHit(damage,direction*force,point,stroke,cause);
        }
        void FlyStone(float dt)
        {
            Vector3 delta=(rockSpeed-.5f*Gravity*dt*up)*dt;
            rockSpeed-=up*(Gravity*dt);flight+=dt;
            int count=Physics.SphereCastNonAlloc(stone.transform.position,.08f,delta.normalized,stoneHits,delta.magnitude,
                World|Player,QueryTriggerInteraction.Ignore);
            RaycastHit hit=default;
            for(int i=0;i<count;i++){
                var candidate=stoneHits[i];
                if(candidate.collider!=body&&(!hit.collider||candidate.distance<hit.distance))hit=candidate;
            }
            if(hit.collider){
                bool sling=Role==GoblinRole.Slinger;
                int damage=sling?stats.sling:stats.stone;
                if(hit.collider==opponent)HitPlayer(hit.point,rockSpeed,Flat(rockSpeed).normalized,2.5f,damage,
                    sling?DamageCause.GoblinSling:DamageCause.GoblinStone);
                else if(hit.collider.TryGetComponent<EnemyMotor>(out var other))other.ReceiveBlow(damage,rockSpeed,false);
                else if(hit.collider.TryGetComponent<Construct>(out var obj))obj.Damage(damage);
                flying=false;
            }else stone.transform.position+=delta;
            if(flight>2.5f)flying=false;
            if(!flying)stone.SetActive(false);
        }
    }
}
