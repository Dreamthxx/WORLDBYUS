#if UNITY_EDITOR
using System.Linq;
using Boxsand;
using Boxsand.Magic;
using Boxsand.Environment;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static Boxsand.GoblinMove;

public sealed partial class MatterProbe
{
    int goblinFrame;
    bool hitPause,captureDuel,portraits;
    GoblinAgent duel;
    SpellWorld spells;
    LabControls controls;
    GameObject cover;
    Vector3 playerStart;
    GoblinMove last;
    int actions,enemyHits,seenFrames;
    int crossingStart,hitsBeforeCrossing;
    int grazeAt;
    Keyboard trialKeys;
    Vector3 grazeCamera,grazeFocus;
    bool sawGraze;
    MantleMotion cloth;
    SpellWorkshop duelHud;
    Vector3 takeoff,landing,attackFacing;
    void BeginGoblinTrial()
    {
        screenTrial=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-screenInk")>=0;
        captureDuel=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-goblinFrames")>=0;
        portraits=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-portraits")>=0;
        portal=FindFirstObjectByType<RangeGate>();
        controls=FindFirstObjectByType<LabControls>();
        spells=FindFirstObjectByType<SpellWorld>();
        walker=FindFirstObjectByType<HumanMotor>();
        duelHud=FindFirstObjectByType<SpellWorkshop>();
        cloth=walker.GetComponentInChildren<MantleMotion>();
        playerStart=walker.transform.position;
        hitPause=controls.HitPause;controls.HitPause=false;
        portal.ToggleDuel();duel=portal.Opponent;
        walker.Relocate(new Vector3(0,.05f,-5.4f));
    }
    bool GoblinTrial()
    {
        int t=++goblinFrame;
        if(screenTrial)return ScreenTrial(t);
        if(trialKeys!=null&&t-grazeAt-165==297){
            InputSystem.RemoveDevice(trialKeys);
            Check(!controls.DeathOpen&&Time.timeScale==1&&walker.Vitals.Health==100&&!portal.Opponent&&!duel,
                "end practice exits death and dismisses goblin once");
            Check(walker.GetComponentInChildren<ToonEntity>().Cutaway==0,"robe restored after duel");
            controls.HitPause=hitPause;
            walker.Relocate(playerStart);
            controls.CameraRig.ResetView();
            return true;
        }
        var pos=duel.transform.position;
        var look=pos+Vector3.up*.64f;
        duelHud.DuelBoard(t,Check);
        if(t==2)CheckResources();
        if(t==58)Check(spells.Effects.BurstVisible&&walker.HitLean.sqrMagnitude>.1f,"contact burst and directional flinch");
        if(t==77)Check(!spells.Effects.BurstVisible&&walker.HitLean==Vector3.zero,"impact and flinch settle");
        if(t==110)Check(!duel.WakeVisible,"held backswing has no damaging trail");
        if(t==116)Check(duel.WakeVisible,"swing trail active");
        if(t==130)Check(!duel.WakeVisible&&!cloth.Fluttering,"clean contact clears trail without near miss");
        if(t==168)Check(duel.WakeVisible,"smash trail active");
        if(t==2){
            var skin=duel.GetComponent<SkinnedMeshRenderer>();
            Check(skin.bones.Length>=18&&skin.sharedMesh.subMeshCount==1&&TrainingTarget.All.Contains(duel.GetComponent<TrainingTarget>()),
                $"goblin rig {skin.bones.Length} joints, {skin.sharedMesh.triangles.Length/3} triangles");
        }
        if(t==6){
            Shot("GoblinFront",look+duel.transform.forward*2.65f+Vector3.up*.41f,look+Vector3.up*.12f,37);
            Shot("GoblinSide",look+duel.transform.TransformDirection(1.28f,.41f,2.05f),look,36);
            Shot("GoblinBack",look+duel.transform.TransformDirection(-1.5f,.36f,-1.85f),look,36);
        }
        if(last!=duel.Move||enemyHits!=duel.HitsTaken){
            Debug.Log($"SCOUT {t} {duel.Move} {pos} player {walker.transform.position} hits {duel.HitsTaken} sees {duel.Sees}");
            last=duel.Move;enemyHits=duel.HitsTaken;
        }
        actions|=1<<(int)duel.Move;
        bool Did(GoblinMove m)=>(actions&(1<<(int)m))!=0;
        if(captureDuel&&t<=250&&t%2==0){
            var actor=walker.GetComponentInChildren<ToonEntity>();
            float cutaway=actor.Cutaway;
            actor.RevealBehind(0); // The side camera has a clear view of both actors.
            var point=(walker.transform.position+pos)*.5f+Vector3.up*.93f;
            Shot("GoblinFight"+t,point+new Vector3(-Mathf.Max(3.76f,Vector3.Distance(walker.transform.position,pos)*1.12f),.60f,.18f),point,39);
            actor.RevealBehind(cutaway);
        }
        if(captureDuel&&t>250&&t<=338&&t%2==0)
            Shot("GoblinFight"+t,new Vector3(-6.86f,2.45f,-4.2f),new Vector3(0,1.04f,-3.93f),55);
        if(captureDuel&&t>=494&&t<=554&&t%2==0)
            Shot("GoblinPatrol"+t,look+new Vector3(1.64f,.44f,-1.83f),look,37);
        if(captureDuel&&t>=370&&t<=492&&t%2==0)
            Shot("GoblinRecoil"+t,new Vector3(1.72f,1.24f,-1.08f),new Vector3(0,.62f,1.3f),36);
        if(t==164){
            var hands=duel.Rig.hands;
            Check(duel.Move==Smash&&Vector3.Distance(hands[0].position,hands[1].TransformPoint(0,-.11f,0))<.018f,"goblin holds club in both hands");
        }
        if(t is 31 or 49 or 58 or 160 or 168 or 375||captureDuel&&(t==116||t==118||t==170||t==216)){
            var cam=Camera.main;
            Shot("GoblinPlay"+t,cam.transform.position,cam.transform.position+cam.transform.forward,cam.fieldOfView);
            if(t==160)Check(walker.GetComponentInChildren<ToonEntity>().Cutaway>.45f,"goblin visible through overlapping robe");
        }
        if(t==164||t==170||t==57||t==112){
            Shot("GoblinForm"+t,pos+duel.transform.TransformDirection(1.92f,1.12f,1.85f),look+Vector3.up*.17f,41);
        }
        if(t==40)Shot("GoblinFight",pos+new Vector3(3.1f,1.15f,-1.75f),look,34);
        if(t==251){
            Check(walker.Vitals.Health==26,"leap, swing, smash and swing deal damage once each");
            Check(Did(Alarm)&&Did(Chase)&&Did(Leap),"goblin sight, chase and leap");
            Check(Did(Swing)&&Did(Smash)&&duel.HitsTaken>=2,"goblin swept melee strikes "+duel.HitsTaken);
            walker.Relocate(new Vector3(0,.04f,-9));spells.Clear();
            actions=0;
        }
        if(duel.InFlight&&++seenFrames==3)
            Shot("GoblinThrow",pos+new Vector3(2.4f,1.42f,-2.2f),look+Vector3.up*.31f,39);
        if(t==339){
            Check(walker.Vitals.Health==91,"stone damage after practice reset");
            Check(Did(Throw)&&seenFrames>0&&duel.HitsTaken>0,"goblin stone follows arc and hits");
            spells.Clear();
            cover=new GameObject("Test screen");
            cover.AddComponent<BoxCollider>().size=new Vector3(5,3,.18f);
            cover.transform.position=new Vector3(0,1.4f,-1.2f);
            Physics.SyncTransforms();
        }
        if(t==348){
            Check(!duel.Sees&&duel.Move==Idle,"goblin cannot see through cover");
            spells.Cast(new SpellRecipe("rustle"),new Vector3(.1f,1,-3.5f),Vector3.forward,Vector3.zero);
            Check(duel.Move==Listen,"goblin hears nearby cast behind wall");
        }
        if(t==369){
            Check(!duel.Sees&&duel.Move==Search&&duel.LastKnown.z> -4,"goblin investigates sound, not hidden player");
            cover.SetActive(false);Destroy(cover);
            walker.Relocate(new Vector3(0,.04f,-4));spells.Clear();
        }
        void CastAt(Rune rune){
            var spell=new SpellRecipe("sparring");
            spell.Add(rune);
            var origin=pos+Vector3.up*.78f;
            spells.Cast(spell,rune==Rune.Beam?origin-Vector3.forward*2:origin,Vector3.forward,origin);
        }
        if(t==372){
            walker.Vitals.Spend(31);
            walker.Vitals.Lift(true,true,1.85f);
            CastAt(Rune.Beam);
            Check(duel.Move==Flinch&&duel.Health==86,"goblin direct spell recoil");
        }
        if(t==389){CastAt(Rune.Blast);Check(duel.Move==Down&&duel.Health==63,"goblin blast knockdown");}
        if(t==406)Shot("GoblinDown",pos+new Vector3(1.35f,1.2f,-1.62f),pos+Vector3.up*.21f,41);
        if(t==441){
            Check(Did(Rise)&&duel.Move!=Down,"goblin stood back up");
            for(int i=0;i<3;i++)CastAt(Rune.Blast);
        }
        if(t==492){
            Check(duel.Move==Dead&&!duel.GetComponent<TrainingTarget>().enabled,"goblin death and targeting release");
            Shot("GoblinDead",pos+new Vector3(1.35f,1.2f,-1.62f),pos+Vector3.up*.21f,41);
            spells.Clear();
            Check(duel.Health==100&&duel.HitsTaken==0&&duel.GetComponent<TrainingTarget>().enabled,"goblin round reset");
            portal.ToggleDuel(true);
            if(portraits){
                walker.Relocate(duel.transform.position+duel.transform.right*1.07f);
                walker.transform.rotation=duel.transform.rotation;
            }
            actions=0;
        }
        if(t==504){
            if(portraits)Portraits();
            Shot("GoblinRest",look+duel.transform.TransformDirection(.48f,.26f,2.28f),look,37);
            Shot("GoblinPortrait",look+duel.transform.TransformDirection(.86f,.36f,1.86f),look,41);
        }
        if(t==555){
            Check(duel.Watching&&Did(Idle)&&Did(Patrol)&&!duel.Sees,"goblin inspection and patrol");
            if(portraits)walker.Relocate(new Vector3(0,.04f,-4));
            portal.ToggleDuel(true);
            walker.Face(Vector3.forward,1.4f);
        }
        if(t==595){
            Check(!duel.Watching&&Did(Dodge),"goblin dodges aimed shot");
            walker.Relocate(new Vector3(0,.04f,-9));
            spells.Clear();
        }
        if(t>595&&t<663&&duel.InFlight&&!cover){
            cover=new GameObject("Stone barrier");
            cover.AddComponent<BoxCollider>().size=new Vector3(7,5,.2f);
            cover.transform.position=new Vector3(0,2.4f,-4);
            Physics.SyncTransforms();
        }
        if(t==663){
            Check(cover&&!duel.InFlight&&duel.HitsTaken==0,"goblin stone stopped by wall before reaching player");
            walker.Relocate(new Vector3(2,.04f,-9));
        }
        if(t==684){
            Check(!duel.Sees&&duel.Move==Search&&Mathf.Abs(duel.LastKnown.x)<.1f,"goblin searches last visible position");
            cover.SetActive(false);Destroy(cover);
            walker.Relocate(new Vector3(0,.04f,-5.4f));
            spells.Clear();actions=0;
        }
        if(t==732&&duel.Move==Leap)walker.Relocate(new Vector3(3,.04f,-5.4f));
        if(t==755){
            Check(Did(Leap)&&duel.HitsTaken==0&&Mathf.Abs(duel.transform.position.x)<.1f,"goblin leap misses a sidestep");
            walker.Relocate(new Vector3(0,.04f,-5.4f));
            spells.Clear();
        }
        if(t>755&&crossingStart==0&&duel.Move==Swing){
            crossingStart=t;
            takeoff=walker.transform.position;
            attackFacing=duel.transform.forward;
            landing=pos-attackFacing*3.3f+Vector3.up*.03f;
            hitsBeforeCrossing=duel.HitsTaken;
        }
        if(t>905&&crossingStart==0)throw new System.Exception("No swing for rear crossing trial");
        if(crossingStart>0){
            // Cross during the wind-up, then stand still without giving a footstep cue.
            int tick=t-crossingStart;
            if(tick<=18){
                float f=tick/18f;
                walker.Relocate(Vector3.Lerp(takeoff,landing,f)+Vector3.up*(7.6f*f*(1-f)));
            }
            if(tick==25){
                Check(duel.Move==Swing&&!duel.Sees&&Vector3.Dot(duel.transform.forward,attackFacing)>.999f&&
                    duel.HitsTaken==hitsBeforeCrossing,"committed attack stays forward while player crosses overhead");
                Check(Vector3.Distance(duel.LastKnown,landing)<.65f,"combat remembers quiet landing behind attacker");
            }
            if(tick==45){
                Check(duel.Sees&&Vector3.Dot(duel.transform.forward,(landing-pos).normalized)>.9f,
                    "attacker turns and reacquires stationary player after swing");
                walker.Relocate(new Vector3(0,.04f,5));
                spells.Clear();
            }
        }
        if(crossingStart>0&&t-crossingStart==51){
            Check(!duel.Sees&&duel.Move==Idle,"round reset clears rear awareness");
            CheckAwareness();
            walker.Relocate(new Vector3(0,.04f,-5.4f));
            spells.Clear();
        }
        if(crossingStart>0&&t-crossingStart>51&&grazeAt==0&&duel.Move==Swing){
            grazeAt=t;hitsBeforeCrossing=duel.HitsTaken;
            walker.Relocate(pos+duel.transform.forward*1.76f+Vector3.up*.035f);
            walker.transform.rotation=Quaternion.LookRotation(-duel.transform.forward);
            grazeFocus=walker.transform.position+Vector3.up*.87f-duel.transform.forward*.77f;
            grazeCamera=grazeFocus-duel.transform.right*3.2f+Vector3.up*.96f+duel.transform.forward*1.8f;
        }
        if(t>1100&&grazeAt==0)throw new System.Exception("Missing graze setup");
        if(grazeAt>0&&cloth.Fluttering)sawGraze=true;
        if(captureDuel&&grazeAt>0&&t<=grazeAt+40&&(t-grazeAt)%2==0){
            var actor=walker.GetComponentInChildren<ToonEntity>();
            float cutaway=actor.Cutaway;
            actor.RevealBehind(0);
            Shot("GoblinGraze"+(t-grazeAt),grazeCamera,grazeFocus,36);
            actor.RevealBehind(cutaway);
        }
        if(grazeAt>0&&t==grazeAt+27){
            Check(sawGraze&&duel.HitsTaken==hitsBeforeCrossing,"near miss moves robe without damage");
        }
        if(grazeAt>0&&t==grazeAt+45){
            spells.Clear();
            walker.Relocate(new Vector3(0,.04f,-5.4f));
            walker.Vitals.Damage(90);
        }
        if(grazeAt>0&&t-grazeAt is >=94 and <=165){
            int frame=t-grazeAt;
            if(frame==165||captureDuel&&frame%2==0&&frame<=150){
                var cam=Camera.main;
                Shot("GoblinFall"+frame,cam.transform.position,cam.transform.position+cam.transform.forward,cam.fieldOfView);
            }
            if(frame==148){
                var focus=walker.transform.position+Vector3.up*.35f;
                Shot("GoblinFallSide",focus+new Vector3(-1.4f,.88f,3.2f),focus,37);
            }
            duelHud.DefeatBoard(frame,Check);
        }
        if(grazeAt>0&&t==grazeAt+164){
            Check(walker.Vitals.Defeated&&duel.HitsTaken==1&&!duel.WakeVisible&&duel.Move==Idle,"lethal leap resolves and stops combat");
            Check(walker.FallAge>=1.14f&&walker.Vitals.FatalHit==DamageCause.GoblinLeap,"full collapse before retry");
        }
        if(grazeAt>0&&t==grazeAt+165){
            Check(walker.Vitals.Health==100&&duel.HitsTaken==0,"retry restores both sides");
            portal.ToggleDuel(true);
            walker.Relocate(playerStart);
            TrialKeyboard();
            InputSystem.QueueStateEvent(trialKeys,new KeyboardState(Key.W,Key.LeftShift,Key.F3));
        }
        if(trialKeys==null)return false;
        int elapsed=t-grazeAt-165;
        if(elapsed==10){
            duelHud.CheckResourceDetails(true,Check);
            Check(walker.Sprinting&&walker.Vitals.Stamina is >92 and <96,"keyboard sprint drains stamina");
            InputSystem.QueueStateEvent(trialKeys,new KeyboardState(Key.Space));
        }
        if(elapsed==12){
            InputSystem.QueueStateEvent(trialKeys,new KeyboardState(Key.Q,Key.Space));
        }
        if(elapsed==14){
            Check(walker.DashActive&&walker.Vitals.Stamina is >65 and <69,"Q spends one dash cost");
            InputSystem.QueueStateEvent(trialKeys,new KeyboardState(Key.Space,Key.F3));
        }
        if(elapsed==42){
            duelHud.CheckResourceDetails(false,Check);
            Check(walker.Flying&&walker.Vitals.Stamina is >21 and <33&&walker.Vitals.Mana==100,"holding Space drains the same stamina as dash");
        }
        if(elapsed==76)Check(!walker.Flying&&walker.Vitals.Stamina==0,"holding Space cannot bypass flight limit");
        if(elapsed==210){
            Check(walker.Grounded&&!walker.Flying&&walker.Vitals.Stamina>30&&walker.Vitals.Mana==100,"landing recharges without auto takeoff");
            walker.Vitals.Damage(100,DamageCause.GoblinStone);
            InputSystem.QueueStateEvent(trialKeys,new KeyboardState(Key.Tab,Key.Escape));
        }
        if(elapsed==252){
            Check(controls.DeathOpen&&!controls.InMenu&&!controls.Editing&&!controls.ChoosingWorld&&walker.Vitals.FatalHit==DamageCause.GoblinStone,
                "defeat blocks other menus");
            InputSystem.QueueStateEvent(trialKeys,new KeyboardState(Key.R));
        }
        if(elapsed==254){
            Check(!controls.DeathOpen&&walker.Vitals.Health==100&&walker.FallAge==0&&duel.Health==duel.MaxHealth,
                "R retries duel and clears collapse");
            walker.Vitals.Damage(100,DamageCause.GoblinSwing);
            InputSystem.QueueStateEvent(trialKeys,new KeyboardState());
        }
        if(elapsed==296){
            Check(controls.DeathOpen&&walker.Vitals.FatalHit==DamageCause.GoblinSwing,"second death opens again");
            duelHud.PressTool("endPractice");
        }
        return false;
    }
    void CheckResources()
    {
        Check(walker.LimitedFlight&&walker.Vitals.Health==100,"duel uses full stats and flight limit");
        var v=new EntityVitals(EntityStats.Default);
        var relic=new EntityStats{maxHealth=40,maxStamina=20,dashCost=-4,maxMana=25};
        v.SetModifier("relic",relic);v.SetModifier("relic",relic);
        v.SetModifier("skill",new EntityStats{maxHealth=10,staminaPerSecond=10});
        v.Refill();
        Check(v.Health==150&&v.Stamina==120&&v.Mana==125&&Mathf.Abs(v.Flight-120f/45)<.001f&&v.Stats.dashCost==23,"modifiers stack once per source");
        v.RemoveModifier("relic");
        Check(v.Health==110&&v.Mana==100&&v.Stamina==100&&v.Stats.dashCost==27,"removal clamps resources");
        Check(v.Stats.rollCost==18&&v.Stats.slideCost==9&&v.Stats.diveCostPerSecond==9&&
              v.Stats.sprintCostPerSecond==18&&v.Stats.flightCostPerSecond==45,"movement costs use multiples of 9");
        v.Run(true,1);
        Check(v.Spend(v.Stats.dashCost)&&v.Stamina==55&&!v.Spend(56),"sprint and dash share stamina");
        v.Run(false,.6f);Check(v.Stamina==55,"regen delay");
        v.Run(false,1);Check(Mathf.Abs(v.Stamina-84.7f)<.01f,"boosted recovery");
        v.Run(true,10);
        Check(!v.CanDash&&!v.Run(true,.1f),"exhaustion blocks sprint and dash");
        Check(!v.Lift(true,true,.1f)&&v.SpendMana(40),"exhausted player can still cast");
        v.Run(false,2,false);
        Check(v.Stamina==0&&Mathf.Abs(v.Mana-89.9f)<.01f,"mana recovers independently in air after 0.7s delay");
        v.Run(false,4,true);
        Check(v.Lift(true,true,50f/45)&&Mathf.Abs(v.Stamina-50)<.01f&&v.Mana==100,"flight uses movement stamina");
        Check(v.SpendMana(100)&&!v.SpendMana(1)&&v.CanDash,"empty mana does not prevent evasion");
        v.Damage(29);v.Heal(7);
        using var data=new System.IO.MemoryStream();
        using var writer=new System.IO.BinaryWriter(data);
        using var reader=new System.IO.BinaryReader(data);
        v.Write(writer);writer.Flush();data.Position=0;
        v.Refill();v.Read(reader);
        Check(v.Health==88&&Mathf.Abs(v.Stamina-50)<.01f&&v.Mana==0,"vitals save round trip");
        v.Read(reader);
        Check(v.Health==110&&v.Stamina==100&&v.Mana==100,"legacy worlds start full");
        long legacy=data.Position;
        writer.Write(0x56495431);writer.Write(71f);writer.Write(37f);writer.Write(.8f);writer.Write(.4f);writer.Write(false);
        writer.Flush();data.Position=legacy;
        Check(!v.Read(reader)&&v.Health==71&&v.Stamina==37&&v.Mana==100&&data.Position==data.Length,"VIT1 preserves health and stamina");
        v.Damage(110,DamageCause.Fire);v.Damage(99,DamageCause.GoblinStone);
        long at=data.Position;
        v.Write(writer);writer.Flush();data.Position=at;
        v.Refill();v.Read(reader);
        Check(v.Defeated&&v.FatalHit==DamageCause.Fire&&v.DeathReason.Contains("불"),"fatal fire survives later hits and save");
        v.Refill();
        Check(v.FatalHit==DamageCause.Unknown&&!v.Defeated,"retry clears cause");
    }
    void CheckAwareness()
    {
        var track=new CombatAwareness();
        var eye=Vector3.up*12;
        CombatAwareness.Contact Sample(float now,float z,bool fighting=true)=>
            track.Sense(now,fighting,eye,Vector3.forward,eye+Vector3.forward*z,Vector3.zero,14,1,out _);
        const CombatAwareness.Contact lost=CombatAwareness.Contact.Lost,
            nearby=CombatAwareness.Contact.Nearby,seen=CombatAwareness.Contact.Visible;
        Check(Sample(1,-3)==lost&&Sample(2,3)==seen&&Sample(2.1f,-3,false)==lost,
            "unaware enemies cannot sense a quiet approach from behind");
        Check(Sample(3,3)==seen&&Sample(3.1f,-3)==nearby&&Sample(4.5f,-4)==nearby&&Sample(4.7f,-4)==lost,
            "rear awareness expires without a fresh sighting");
        Check(Sample(5,3)==seen&&Sample(5.1f,-7)==lost&&Sample(5.2f,-3)==lost,
            "leaving close range breaks rear tracking");
        var wall=new GameObject("Rear cover");
        wall.transform.position=eye-Vector3.forward*1.5f;
        wall.AddComponent<BoxCollider>().size=new Vector3(4,4,.2f);
        Physics.SyncTransforms();
        bool blocked=Sample(6,3)==seen&&Sample(6.1f,-3)==lost;
        wall.SetActive(false);Destroy(wall);
        Check(blocked&&Sample(6.2f,-3)==lost,"wall breaks short combat tracking even after it clears");
    }
    void Portraits()
    {
        var hood=walker.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="Hood");
        var head=duel.Rig.head;
        var center=(walker.transform.position+duel.transform.position)*.5f+Vector3.up*.93f;
        var view=duel.transform;
        Shot("GoblinPair",center+view.TransformDirection(.08f,.33f,3.52f),center,33);
        Shot("GoblinPairSide",center+view.TransformDirection(-2,.48f,3),center,34);
        void Bust(string name,Transform joint,Vector3 offset,float depth){
            var point=joint.TransformPoint(offset);
            Shot("Goblin"+name,point+joint.TransformDirection(.08f,.035f,1)*depth,point,32);
            Shot("Goblin"+name+"Side",point+joint.TransformDirection(-.77f,.06f,.64f)*depth,point,32);
        }
        Bust("Wizard",hood.transform,new Vector3(0,.13f,.122f),.84f);
        Bust("Scout",head,new Vector3(0,.14f,.06f),1.08f);
        Debug.Log($"PORTRAIT hood {hood.sharedMesh.triangles.Length/3} triangles in {hood.sharedMesh.subMeshCount} parts");
    }
}
#endif
