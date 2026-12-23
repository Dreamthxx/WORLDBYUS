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
    }

    // One optional sparring partner on the flat practice deck. The brain uses
    // observations at 10 Hz; movement, poses and swept hits run every frame.
    internal sealed class GoblinDuel : MonoBehaviour
    {
        internal GoblinRig Rig {get;private set;}
        internal GoblinMove Move {get;private set;}
        internal int Health {get;private set;}
        GoblinStats stats;
        internal int MaxHealth=>stats.health;
        internal int HitsTaken {get;private set;}
        internal Vector3 LastKnown=>goal;
        internal bool Sees {get;private set;}
        internal bool InFlight=>flying;
        internal bool Watching {get;private set;}
        internal void Watch(bool value){Watching=value;Restart();}
        float barHeight;
        internal Vector3 BarAnchor=>Here+up*barHeight;
        internal bool BarVisibleFrom(Vector3 eye)=>
            !Physics.Linecast(eye,Rig.head.position,out var hit,World,QueryTriggerInteraction.Ignore)||hit.collider==body;
        internal string Label=>Move switch {
            Idle=>"대기",Patrol=>"순찰",Listen=>"소리 감지",Search=>"수색",Alarm=>"발견",
            Chase=>"추격",Circle=>"견제",Threat=>"위협",Swing=>"후려치기",Smash=>"내려찍기",
            Leap=>"도약",Throw=>"돌팔매",Dodge=>"회피",Flinch=>"피격",Down=>"넘어짐",
            Rise=>"일어나기",_=>"쓰러짐   R  다시 시작"
        };

        const int World=1, Player=1<<6;
        const float Radius=.27f;
        const float Gravity=18;
        PlayerMotor player;
        CombatAwareness awareness;
        CharacterController body,opponent;
        TrainingTarget target;
        SpellWorld spells;
        OrbitCamera cameraRig;
        ToonEntity robe;
        MantleMotion mantle;
        ClubWake wake;
        internal bool WakeVisible=>wake.Visible;
        const float ClubRadius=.115f, GrazeMargin=.24f;
        Vector3 grazeStroke,grazePoint;
        bool sweeping,evaded;
        float cutaway;
        GameObject stone;
        Material stonePaint;
        Vector3 home,goal,velocity,wanted,direction,impulse,rockSpeed,priorTip,priorHand,throwAim;
        float age,duration,nextSense,memory,nextAttack,nextDodge,nextThrow,lastHurt,vertical,flight;
        int sequence,side;
        bool struck,flying,airborne,heard,alerted;
        Vector3 Here=>transform.position;
        Vector3 Eye=>Here+up*Min(body.height*.83f,1.03f);
        static Vector3 Flat(Vector3 p)=>new Vector3(p.x,0,p.z);
        static Vector3 Limit(Vector3 p)=>ClampMagnitude(Flat(p),12.9f)+up*p.y;
        bool Free=>Move is Idle or Patrol or Chase or Circle or Search;

        internal void Setup(PlayerMotor actor,SpellWorld world,OrbitCamera orbit,GoblinStats tuning)
        {
            stats=tuning;
            player=actor;spells=world;cameraRig=orbit;
            opponent=player.GetComponent<CharacterController>();
            robe=player.GetComponentInChildren<ToonEntity>();
            mantle=player.GetComponentInChildren<MantleMotion>();
            wake=new ClubWake();
            body=gameObject.AddComponent<CharacterController>();
            body.radius=Radius;body.skinWidth=.017f;body.stepOffset=.16f;body.minMoveDistance=0;
            target=gameObject.AddComponent<TrainingTarget>();
            Rig=new GoblinRig(transform);
            stone=new GameObject("River pebble",typeof(MeshFilter),typeof(MeshRenderer));
            stone.GetComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            stonePaint=new Material(Resources.Load<Shader>("EntityCel"));
            stonePaint.SetColor("_BaseColor",new Color(.48f,.41f,.34f));
            stone.GetComponent<MeshRenderer>().sharedMaterial=stonePaint;
            stone.transform.localScale=new Vector3(.17f,.14f,.15f);
            spells.Struck+=Hurt;
            spells.CastSound+=HearCast;
            spells.Exploded+=HearBlast;
            player.Dashed+=HearDash;
            Restart();
        }
        internal Magic.LuaCast motionSource;
        internal Vector3 motionCommand;
        internal void ChangeHealth(int amount){
            if(Health<=0)return;
            Health=Clamp(Health+amount,0,MaxHealth);
            if(amount<0)Rig.HitTint(.32f);
            if(Health==0){target.Defeated=true;Change(Dead,float.PositiveInfinity);}
        }
        internal void Direct(bool active)
        {
            if(Health<=0)return;
            if(Move is not (Down or Rise or Flinch))Change(Idle,0);
            velocity=wanted=zero;goal=Here;nextSense=0;Sees=false;
            if(active){wake.Clear();if(flying){stone.SetActive(false);flying=false;}}
        }
        void OnDisable()
        {
            if(player&&player.Pilot==this&&spells)spells.ReleaseControl();
            wake?.Clear();
            if(robe)robe.RevealBehind(0);
            if(spells){
                if(spells.Effects)spells.Effects.ClearImpacts();
                spells.Struck-=Hurt;spells.CastSound-=HearCast;spells.Exploded-=HearBlast;
            }
            if(player)player.Dashed-=HearDash;
            if(stone)stone.SetActive(false);
        }
        void LateUpdate()
        {
            if(!robe||player.Suspended||Time.deltaTime<=0)return;
            // Intersect the view to the goblin with the player's vertical plane.
            // Keep the normal camera and spell aim, even during a close swing.
            var eye=cameraRig.transform.position;
            float top=Max(body.height,Rig.head.position.y-Here.y+.36f);
            if(Move is Swing or Smash or Leap)top=Max(top,Rig.Tip.y-Here.y+.16f);
            barHeight=Max(top+.13f,barHeight-3*Time.deltaTime);
            var center=player.transform.position+opponent.center;
            var normal=Flat(center-eye).normalized;
            var ray=Here+up*(body.height*.72f)-eye;
            float depth=Dot(ray,normal);
            float targetFade=0;
            if(!player.Vitals.Defeated&&depth>Dot(center-eye,normal)&&Flat(Here-center).sqrMagnitude<16){
                var offset=eye+ray*(Dot(center-eye,normal)/depth)-center;
                float side=InverseLerp(.56f,.22f,Flat(offset).magnitude);
                float high=InverseLerp(opponent.height*.56f,opponent.height*.42f,Abs(offset.y));
                targetFade=.75f*side*high;
            }
            cutaway=MoveTowards(cutaway,targetFade,7*Time.deltaTime);
            robe.RevealBehind(cutaway);
        }
        void OnDestroy()
        {
            Rig?.Dispose();
            wake?.Dispose();
            if(stone)Destroy(stone);
            if(stonePaint)Destroy(stonePaint);
        }
        internal void Restart()
        {
            if(player.Pilot==this)spells.ReleaseControl();
            conditions.Clear();magicLeft=0;
            wake.Clear();
            spells.Effects.ClearImpacts();
            player.ResetPractice();
            body.enabled=false;
            home=new Vector3(0,.035f,1.2f);
            if(Flat(home-player.transform.position).sqrMagnitude<12)home=new Vector3(0,.035f,-4.4f);
            transform.SetPositionAndRotation(home,Quaternion.Euler(0,137,0));
            body.height=1.22f;body.center=up*.61f;body.enabled=true;
            target.Defeated=false;target.LocalAim=up*.74f;
            target.enabled=true;target.ResetHits();
            motionSource=null;Health=MaxHealth;HitsTaken=sequence=0;side=1;
            barHeight=1.42f;
            Rig.HitTint(0);
            impulse=wanted=velocity=zero;goal=home;vertical=0;
            Sees=flying=heard=alerted=airborne=false;
            awareness=default;
            stone.SetActive(false);
            memory=nextDodge=nextThrow=nextSense=nextAttack=lastHurt=-10;
            Change(Idle,1.5f);Rig.ResetPose();priorTip=Rig.Tip;priorHand=Rig.hands[1].position;
        }
        void Change(GoblinMove next,float seconds)
        {
            sweeping=evaded=false;grazeStroke=zero;
            if(Move==Throw&&!flying)stone.SetActive(false);
            Move=next;age=0;duration=seconds;struck=false;
            wanted=zero;
            if(next is Down or Dead){
                target.LocalAim=up*.28f;
                body.height=.56f;body.center=up*.28f;
            }
            if(next==Rise){
                target.LocalAim=up*.74f;
                body.height=1.22f;body.center=up*.61f;
            }
        }
        void HearCast(Vector3 at)=>Hear(at,13);
        void HearBlast(Vector3 at,float radius,Aspect aspect)=>Hear(at,15+radius);
        void HearDash()=>Hear(player.transform.position,9*player.Factor("noise"));
        void Hear(Vector3 at,float range)
        {
            range*=conditions.Factor("hearing");
            if(player.Pilot==this||range<=0||Watching||Health<=0||player.Vitals.Defeated||Sees||!Free)return;
            var noise=at+up*.15f;
            if((noise-Eye).sqrMagnitude>range*range)return;
            if(Physics.Linecast(Eye,noise,World,QueryTriggerInteraction.Ignore))range*=.55f;
            if((noise-Eye).sqrMagnitude>range*range)return;
            goal=Limit(at);memory=Time.time+3.8f;
            if(!heard&&!alerted)Change(Listen,.48f);
            heard=true;
        }
        void Hurt(TrainingTarget hit,bool direct)
        {
            if(hit!=target||Health<=0||player.Vitals.Defeated)return;
            Watching=false;
            float now=Time.time;
            // Multi-shot bursts deal damage but don't restart flinch on each pellet.
            int injury=RoundToInt((direct?stats.directHit:stats.blastHit)*conditions.Factor("damage"));
            if(injury<=0)return;
            Health=Max(0,Health-injury);
            Rig.HitTint(direct?.41f:.32f);
            // A sentry, clone or blast need not be at the caster's position.
            Vector3 away=Flat(hit.HitDirection).normalized;
            if(away.sqrMagnitude<.01f)away=-transform.forward;
            if(Health==0){
                target.Defeated=true;
                impulse=away*3.8f;
                Change(Dead,float.PositiveInfinity);
                // Don't remove from TrainingTarget.All inside the blast enumeration.
                return;
            }
            if(Sees&&player.Factor("visibility")>0)goal=player.transform.position;
            else if(now>=memory)goal=Limit(Here-away*2);
            memory=now+4;alerted=true;
            if(Move is Down or Rise||now-lastHurt<(direct?.57f:.28f))return;
            lastHurt=now;
            impulse=away*(direct?2.8f:5.4f)*conditions.Factor("impact");
            Change(direct?Flinch:Down,direct?.37f:.93f);
        }

        void Observe(float now)
        {
            Vector3 point=player.transform.position;
            Vector3 focus=point+opponent.center;
            float sight=player.Factor("visibility")*conditions.Factor("sight");
            float range=(player.Crouch>.6f?8:14)*sight;
            if(sight<=0)awareness=default;
            Vector3 estimate=default;
            var contact=Watching||sight<=0?CombatAwareness.Contact.Lost:
                awareness.Sense(now,alerted,Eye,transform.forward,point,opponent.center,range,World,out estimate);
            var lure=Watching||conditions.Factor("sight")==0?null:spells.Lure(Eye,contact==CombatAwareness.Contact.Visible?(point-Here).magnitude:16);
            if(lure){
                estimate=point=lure.transform.position;focus=lure.Center;
                contact=CombatAwareness.Contact.Visible;
            }
            Sees=!lure&&contact==CombatAwareness.Contact.Visible;
            bool locked=Sees||lure;
            if(contact!=CombatAwareness.Contact.Lost){
                goal=estimate;memory=now+3.6f;
            }else if(player.Grounded&&player.Speed>1&&player.Crouch<.4f)
                Hear(point,(player.Sprinting?9:4.4f)*player.Factor("noise"));
            if(locked){
                if(Move==Throw&&age<.63f)throwAim=focus;
                if(Move==Threat&&age>.19f&&Flat(point-Here).sqrMagnitude<.81f){
                    direction=-transform.forward;
                    if(!Obstacle(direction,1.7f)){Change(Dodge,.5f);nextDodge=now+3.6f;}
                }
            }
            if(!Free&&Move!=Listen)return;
            if(locked&&!alerted){
                alerted=true;heard=false;
                Change(Alarm,.56f);nextAttack=now+.86f;return;
            }
            if(Move==Listen)return;
            float distance=Flat(goal-Here).magnitude;
            var toward=Flat(goal-Here).normalized;
            if(locked){
                if(!lure&&now>=nextDodge&&player.Aiming&&distance>2&&distance<8&&
                   Dot(player.transform.forward,-toward)>.9f&&body.isGrounded){
                    side=-side;
                    direction=Cross(up,toward)*side;
                    if(!Obstacle(direction,1.7f)){
                        Change(Dodge,.50f);nextDodge=now+3.6f;return;
                    }
                }
                if(now>=nextAttack&&body.isGrounded&&Dot(transform.forward,toward)>.91f){
                    if((goal.y-Here.y>1.3f||distance>7.8f)&&now>=nextThrow&&!flying){
                        throwAim=focus;
                        Change(Throw,1.29f);nextThrow=now+3.7f;nextAttack=now+1.8f;return;
                    }
                    if(Abs(goal.y-Here.y)<1.2f){
                        if(distance>2.5f&&distance<4.55f&&!Obstacle(toward,distance-.6f)){
                            direction=toward*Min(6.1f,(distance-.93f)/.53f);
                            Change(Leap,1.25f);nextAttack=now+2.1f;return;
                        }
                        if(distance<=1.24f){
                            int pattern=sequence++%4;
                            if(pattern==3){Change(Threat,.98f);nextAttack=now+1.03f;return;}
                            bool heavy=pattern==1;
                            direction=toward;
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
            if(contact==CombatAwareness.Contact.Nearby){
                // Finish the committed motion first, then pivot before advancing.
                Move=Search;wanted=zero;
            }else if(now<memory){
                Move=Search;wanted=distance>.48f?Steer(toward)*2.15f:zero;
            }else{
                alerted=heard=false;
                if(Move!=Patrol&&Move!=Idle)Change(Idle,1.3f);
                if(Move==Idle&&age>=duration){
                    side=-side;goal=home+new Vector3(side*2.4f,0,side*.8f);Change(Patrol,4);
                }else if(Move==Patrol){
                    if(distance<.3f||age>=duration)Change(Idle,1.3f);
                    else wanted=Steer(toward)*1.18f;
                }
            }
        }
        bool Obstacle(Vector3 dir,float distance)=>Physics.SphereCast(Here+up*.62f,.24f,dir,out _,distance,World,QueryTriggerInteraction.Ignore);
        Vector3 Steer(Vector3 dir)
        {
            if(!Obstacle(dir,.86f))return dir;
            var leftTurn=Quaternion.Euler(0,65*side,0)*dir;
            return Obstacle(leftTurn,.65f)?Quaternion.Euler(0,-70*side,0)*dir:leftTurn;
        }

        internal readonly AbilityStates conditions=new();
        internal Vector3 Travel=>body.velocity;
        internal bool Grounded=>body.isGrounded;
        internal void Push(Vector3 v)=>impulse=ClampMagnitude(impulse+Flat(v)*conditions.Factor("impact"),16);
        float magicRate=1,magicLeft;
        internal void MagicInfluence(Vector3 at,float amount,float duration)
        {
            if(duration>0){magicRate=amount;magicLeft=duration;}
            else Push(Flat(Here-at).normalized*amount);
        }
        void Update()
        {
            float dt=Min(.08f,Time.deltaTime);
            if(player.Suspended||dt<=0)return;
            conditions.Prune();dt*=conditions.Factor("time");if(dt<=0)return;
            if(magicLeft>0){magicLeft-=dt;dt*=magicRate;if(dt<=0)return;}
            float now=Time.time;
            Rig.FadeHit(dt);
            if(flying)FlyStone(dt);
            bool finished=player.Vitals.Defeated;
            if(finished){
                Sees=false;
                if(flying){stone.SetActive(false);flying=false;}
                // Let the final swing and landing resolve before returning to idle.
                if(Free&&Move!=Idle)Change(Idle,0);
            }
            if(Health<=0){
                if(target.enabled)target.enabled=false;
                if(!body.enabled)return;
                if(age>1.2f&&body.isGrounded){body.enabled=false;return;}
            }
            if(!Free&&age>=duration){
                if(Move==Down)Change(Rise,.62f);
                else{
                    Change(finished?Idle:Search,0);nextSense=0;
                }
            }
            bool directed=motionSource!=null||player.Pilot==this&&player.Piloting;
            if(directed){
                if(Free){
                    var input=motionSource!=null?motionCommand/4.3f:player.MoveInput;
                    var next=input.sqrMagnitude>.001f?Chase:Idle;
                    if(Move!=next)Change(next,0);
                    goal=Here+input*3;
                    wanted=input*4.3f;
                }
            }
            else if(!finished&&now>=nextSense&&Health>0){nextSense=now+.1f;Observe(now);}
            float before=age;
            age+=dt;
            var face=Flat(goal-Here);
            if((Free&&Move!=Idle||Move==Throw&&Sees&&age<.63f||Move==Alarm||Move==Listen&&age>.22f)&&face.sqrMagnitude>.02f){
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(face),dt*(Move==Patrol?185:415));
            }
            float gaze=face.sqrMagnitude<.04f||Move==Idle?0:SignedAngle(transform.forward,face,up);
            if(!Free&&Move!=Listen&&Move!=Alarm)gaze=0;
            if(!directed&&Free&&Dot(wanted,transform.forward)<-.05f&&Move!=Circle)wanted=zero;
            velocity=MoveTowards(velocity,wanted,dt*24);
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
            var hit=body.Move(Limit(old+step)-old);
            if((hit&CollisionFlags.Below)!=0){
                if(airborne)velocity=zero;
                vertical=-1.8f;airborne=false;
            }
            if((hit&CollisionFlags.Above)!=0)vertical=Min(vertical,0);
            Rig.Pose(Move,age,Free||Move==Dodge?Flat(Here-old)/dt:zero,gaze,dt,!struck);
            if(Move==Throw){
                if(age>=.25f&&age<.84f){
                    stone.SetActive(true);
                    stone.transform.position=Rig.hands[0].position;
                }
                if(before<.84f&&age>=.84f){
                    var origin=Rig.hands[0].position;
                    var offset=throwAim-origin;
                    float time=Clamp(offset.magnitude/12,.34f,1.2f);
                    rockSpeed=offset/time+up*(.5f*Gravity*time);
                    flight=0;flying=true;
                    stone.transform.position=origin;stone.SetActive(true);
                }
            }
            bool active=Move switch{
                Swing=>age>=.35f&&before<=.59f,
                Smash=>age>=.66f&&before<=.88f,
                Leap=>age>=.59f&&before<=.82f,
                _=>false
            };
            if(active){
                if(!sweeping)Trace(now-dt,priorHand,priorTip);
                Trace(now,Rig.hands[1].position,Rig.Tip);
                if(!finished&&!struck&&!evaded)SweepClub();
            }else if(!finished&&sweeping&&!struck&&grazeStroke.sqrMagnitude>.00001f&&mantle){
                // Wait for the entire sweep, so an approach followed by a hit
                // cannot be mistaken for a successful near miss.
                mantle.Flutter(grazeStroke,grazePoint);
            }
            sweeping=active;
            wake.Draw(now);
            priorTip=Rig.Tip;priorHand=Rig.hands[1].position;
        }
        static Vector3 Inner(Vector3 hand,Vector3 tip)=>Lerp(hand,tip,.47f);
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
                if(spells.ClubHit(start,end,ClubRadius,Move==Swing?stats.swing:Move==Leap?stats.leap:stats.smash)){
                    struck=true;return;
                }
                if(!Physics.CheckCapsule(start,end,ClubRadius,Player,QueryTriggerInteraction.Ignore)){
                    if(grazeStroke==zero&&Physics.CheckCapsule(start,end,ClubRadius+GrazeMargin,Player,QueryTriggerInteraction.Ignore)
                        &&!Physics.Linecast(Eye,player.transform.position+opponent.center,World,QueryTriggerInteraction.Ignore)){
                        grazeStroke=tip-priorTip;grazePoint=end;
                    }
                    continue;
                }
                if(Physics.Linecast(Eye,player.transform.position+opponent.center,World,QueryTriggerInteraction.Ignore))return;
                if(player.DashActive){
                    evaded=true;grazeStroke=tip-priorTip;grazePoint=end;return;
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
                HitPlayer(contact,tip-priorTip,Flat(player.transform.position-Here).normalized,Move==Swing?3:5,
                    Move==Swing?stats.swing:Move==Leap?stats.leap:stats.smash,
                    Move==Swing?DamageCause.GoblinSwing:Move==Leap?DamageCause.GoblinLeap:DamageCause.GoblinSmash);
                return;
            }
        }
        void HitPlayer(Vector3 point,Vector3 stroke,Vector3 direction,float force,float damage,DamageCause cause)
        {
            if(damage<=0||player.DashActive||player.Vitals.Defeated)return;
            HitsTaken++;
            player.ReceiveHit(damage,direction*force,point,stroke,cause);
        }
        void FlyStone(float dt)
        {
            Vector3 delta=(rockSpeed-.5f*Gravity*dt*up)*dt;
            rockSpeed-=up*(Gravity*dt);flight+=dt;
            if(Physics.SphereCast(stone.transform.position,.08f,delta.normalized,out var hit,delta.magnitude,World|Player,QueryTriggerInteraction.Ignore)){
                if(hit.collider.TryGetComponent<Construct>(out var obj))obj.Damage(stats.stone);
                if(hit.collider==opponent)HitPlayer(hit.point,rockSpeed,Flat(rockSpeed).normalized,2.5f,stats.stone,DamageCause.GoblinStone);
                flying=false;
            }else stone.transform.position+=delta;
            if(flight>2.5f)flying=false;
            if(!flying)stone.SetActive(false);
        }
    }
}
