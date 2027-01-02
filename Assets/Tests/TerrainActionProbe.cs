#if UNITY_EDITOR
using System.Collections;
using System.IO;
using Boxsand;
using Boxsand.Environment;
using Boxsand.Frontier;
using Boxsand.Magic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static UnityEngine.Vector3;

public sealed partial class MatterProbe
{
    IEnumerator TerrainActions()
    {
        portal=FindFirstObjectByType<RangeGate>();
        walker=FindFirstObjectByType<HumanMotor>();
        spells=FindFirstObjectByType<SpellWorld>();
        FindFirstObjectByType<LabControls>().HitPause=false;
        var orbit=FindFirstObjectByType<OrbitCamera>();
        TrialKeyboard();
        void Keys(params Key[] keys)=>InputSystem.QueueStateEvent(trialKeys,new KeyboardState(keys));
        bool Pose(MotionId id)=>walker.ActionPose(out var current,out _)&&current==id;
        void Take(string name){
            var p=walker.transform.position;
            Shot(name,p+right*3.7f+up*1.65f-forward*.7f,p+up*.83f,47);
        }
        var start=new Vector3(0,.06f,-5);
        walker.Relocate(start);orbit.ResetView(10,0);
        for(int i=0;i<8;i++)yield return null;
        // A continuous 47-degree ramp isolates loss of ground contact from ledge falls.
        var ramp=GameObject.CreatePrimitive(PrimitiveType.Cube);
        ramp.transform.SetPositionAndRotation(up*13,Quaternion.Euler(47,0,0));
        ramp.transform.localScale=new Vector3(6,.4f,32);
        Physics.SyncTransforms();
        var top=ramp.transform.position+ramp.transform.up*.2f-ramp.transform.forward*9;
        walker.Relocate(top+up*.32f);
        for(int i=0;i<9;i++)yield return null;
        Keys(Key.S);
        int gaps=0;
        float baseY=walker.transform.position.y;
        for(int i=0;i<9;i++){yield return null;if(!walker.Grounded)gaps++;}
        Check(walker.transform.position.y>baseY+.3f&&gaps==0,$"ramp ascent, lost contact {gaps}, rise {walker.transform.position.y-baseY:F2}");
        Keys(Key.W);
        for(int i=0;i<9;i++)yield return null;
        Keys(Key.W,Key.C);
        baseY=walker.transform.position.y;
        float fastest=0;
        for(int i=0;i<25;i++){
            yield return null;
            if(!walker.Grounded)gaps++;
            fastest=Mathf.Max(fastest,walker.Speed);
            if(i==13)Take("SlopeSlide");
        }
        Check(gaps==0&&Pose(MotionId.Slide)&&walker.SlidePitch>30&&fastest>8.3f&&baseY-walker.transform.position.y>5,
            $"sustained downhill slide, gaps {gaps}, speed {fastest:F1}, drop {baseY-walker.transform.position.y:F1}, tilt {walker.SlidePitch:F1}");
        Keys();
        ramp.transform.rotation=Quaternion.Euler(60,0,0);
        Physics.SyncTransforms();
        walker.Relocate(ramp.transform.position+ramp.transform.up*.2f-ramp.transform.forward*8+up*.48f);
        for(int i=0;i<8;i++)yield return null;
        Keys(Key.W,Key.C);
        gaps=0;
        baseY=walker.transform.position.y;
        for(int i=0;i<20;i++){
            yield return null;
            if(!walker.Grounded)gaps++;
        }
        Check(gaps==0&&Pose(MotionId.Slide)&&baseY-walker.transform.position.y>4,
            $"steep descent 60 degrees, gaps {gaps}, drop {baseY-walker.transform.position.y:F1}, tilt {walker.SlidePitch:F1}");
        Keys();ramp.SetActive(false);Destroy(ramp);
        walker.ResetPractice();walker.Relocate(start);
        for(int i=0;i<8;i++)yield return null;
        var block=GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.transform.position=start+forward*2.55f+up*1.13f;
        block.transform.localScale=new Vector3(4,2.38f,3);
        Physics.SyncTransforms();
        for(int run=0;run<2;run++){
            walker.Relocate(start);
            block.SetActive(true);Physics.SyncTransforms();
            for(int i=0;i<6;i++)yield return null;
            Keys(Key.Space,Key.W);
            yield return null;yield return null;Keys(Key.W);
            for(int i=0;i<20&&!walker.Climbing;i++)yield return null;
            Check(Pose(MotionId.Climb),"ledge grab "+run+" at "+walker.transform.position);
            Keys();
            for(int i=0;i<12;i++)yield return null;
            if(run==0){
                block.SetActive(false);Physics.SyncTransforms();
                yield return null;
                Check(!walker.Climbing,"destroyed lip releases grip");
            }else{
                Take("LiveClimb");
                for(int i=0;i<28;i++)yield return null;
                var p=walker.transform.position;
                Check(!walker.Climbing&&walker.Grounded&&p.y>2.3f&&p.z>start.z+1.35f,"mantle stands above wall "+p);
            }
        }
        block.SetActive(false);
        walker.Relocate(start+up*5);
        float impact=0;
        for(int i=0;i<30;i++){yield return null;impact=Mathf.Max(impact,walker.Landing);}
        Check(impact>.9f&&walker.Grounded,"strong landing "+impact);
        walker.ReceiveHit(1,zero,start,right,DamageCause.GoblinRoots);
        Keys(Key.W);
        for(int i=0;i<10;i++)yield return null;
        Check(Pose(MotionId.Bind)&&walker.Speed<.1f,"root hit binds");
        Keys();Take("LiveBind");
        for(int i=0;i<25;i++)yield return null;
        walker.Shocked=true;yield return null;
        Check(Pose(MotionId.Stun),"shock stuns once");
        for(int i=0;i<24;i++)yield return null;
        Check(!Pose(MotionId.Stun),"shock cannot permanently stun");
        walker.Shocked=false;
        walker.ReceiveHit(1,forward*8,start,forward,DamageCause.GoblinCharge);
        for(int i=0;i<28;i++)yield return null;
        Check(walker.CollapseAge>1&&!walker.Vitals.Defeated,"heavy charge knocks down without killing");
        for(int i=0;i<31;i++)yield return null;
        Check(!walker.Busy&&walker.CollapseAge==0,"back on feet after charge");
        var origin=walker.transform.position+back+up*.8f;
        var blast=new SpellRecipe("knockback");
        blast.Add(Rune.Blast).radius=4;
        spells.Cast(blast,origin,forward,origin);
        bool launch=false,downed=false,rise=false;
        for(int i=0;i<95;i++){
            yield return null;
            launch|=Pose(MotionId.Launch)&&walker.transform.position.y>.25f;
            downed|=walker.CollapseAge>1&&!walker.Vitals.Defeated;
            rise|=Member<MotionId>(walker,"reaction")==MotionId.StandUp;
            if(i==7)Take("LiveLaunch");
        }
        Check(launch&&downed&&rise&&!walker.Busy&&walker.Grounded,$"blast, down, recover {launch} {downed} {rise}");
        walker.Relocate(new Vector3(0,.04f,4));
        block.transform.position=new Vector3(0,.34f,-2);
        block.transform.localScale=new Vector3(6,.68f,4);
        block.SetActive(true);Physics.SyncTransforms();
        var m=new WolfPack().members[0];
        m.position=m.home=new Vector3(0,.03f,-5.55f);
        var wolf=m.actor=new GameObject("rock hunter").AddComponent<WolfAgent>();
        wolf.Setup(walker,spells,m,zero);
        bool hop=false,landed=false;
        for(int i=0;i<55;i++){
            yield return null;
            hop|=wolf.Travel.y>2;
            landed|=wolf.Grounded&&wolf.transform.position.y>.57f;
            if(landed)break;
        }
        Check(hop&&landed,"wolf crosses ledge "+wolf.transform.position);
        wolf.ChangeHealth(-100);
        for(int i=0;i<92;i++)yield return null;
        float before=wolf.transform.position.y;
        for(int i=0;i<20;i++)yield return null;
        Check(before-wolf.transform.position.y>.22f&&!wolf.Finished,"wolf gradually sinks before release");
        Destroy(wolf.gameObject);yield return null;
        block.transform.rotation=Quaternion.Euler(-47,0,0);
        block.transform.localScale=new Vector3(8,.25f,12);
        block.transform.position=up*4-block.transform.up*.125f;
        var slope=Mathf.Tan(47*Mathf.Deg2Rad);
        walker.Relocate(new Vector3(0,4.3f+3*slope,3));
        Physics.SyncTransforms();
        m=new WolfPack().members[0];
        m.position=m.home=m.pack.witness=new Vector3(0,4.23f-3*slope,-3);
        m.pack.mark=walker.transform.position;
        m.pack.memory=Time.time+3;
        wolf=m.actor=new GameObject("slope hunter").AddComponent<WolfAgent>();
        wolf.Setup(walker,spells,m,zero);
        for(int i=0;i<45&&wolf.transform.position.y<2.7f;i++)yield return null;
        Check(wolf.transform.position.y>=2.7f&&wolf.transform.position.z> -1.7f,
            "wolf pursues uphill at 47 degrees "+wolf.transform.position);
        Destroy(wolf.gameObject);yield return null;
        var runner=AbilityExamples.Make("경사 시험","이동 분신","active",@"
local h
function on_cast()
 h=spawn(2,2,-2,'decoy',60,3,'Wind',1)
end
function on_tick()
 velocity(h,0,0,3)
end",Aspect.Wind);
        var trialRun=AbilityTrial.Run(runner);trialRun.Approve(runner);trialRun.Warm(spells);
        walker.Vitals.Refill();
        Check(spells.CastScript(runner,walker.transform.position+up,forward,walker.transform.position+forward,1),"cast on slope");
        var clone=spells.Placements[0];
        for(int i=0;i<38;i++)yield return null;
        Check(clone.Alive&&clone.transform.position.y>4.5f&&clone.transform.position.z>.6f,
            "moving decoy climbs 47 degrees "+clone.transform.position);
        spells.Clear();Destroy(block);yield return null;

        var library=new WorldLibrary(Path.Combine(Application.temporaryCachePath,"TerrainActionTrial"));
        var slot=library.Create("환경 동작",1957);
        portal.EnterWorld(slot);
        var field=portal.expedition;
        for(int i=0;i<340&&(walker.WaitingForGround||i<60);i++)yield return null;
        orbit.ResetView(22,127);
        var home=walker.transform.position;
        walker.Relocate(home+right*203);
        var pos=walker.transform.position;
        var relative=orbit.transform.position-pos;
        var rotation=orbit.transform.rotation;
        field.Recenter();
        Check(Quaternion.Angle(rotation,orbit.transform.rotation)<.001f&&
            Distance(relative,orbit.transform.position-walker.transform.position)<.001f,"recenter preserves orbit and offset");
        var db=field.store;
        walker.Relocate(home-(Vector3)db.anchor*.5f);
        field.Recenter();
        for(int i=0;i<20&&walker.WaitingForGround;i++)yield return null;
        var floor=db.At(walker.transform.position+up*4);
        var deposit=floor+Vector3Int.right*6;
        int added=field.matter.Deposit(deposit,Medium.Water,34000,down,zero,false,18);
        float poured=field.matter.WaterDepth(db.Local(deposit)-up*.23f);
        Check(added>0&&poured>1.27f,"magic water column "+poured);
        // Check a partial cell too. The field uses thousandths, the practice pool uses bytes.
        db.Put(floor,Voxel.Liquid(Medium.Water,500),false,false);
        Check(Mathf.Abs(field.matter.WaterDepth(db.Local(floor)-up*.23f)-.23f)<.02f,"half-filled water surface");
        // Keep the artificial test column still while varying its depth. Use actual mutable world cells.
        void Fill(int layers){
            for(int i=0;i<8;i++)db.Put(floor+Vector3Int.up*i,i<layers?Voxel.Liquid(Medium.Water,1000):default,false,false);
        }
        var feet=db.Local(floor)-up*.23f;
        Fill(1);Check(Mathf.Abs(field.matter.WaterDepth(feet)-.48f)<.02f,"shallow edited water");
        Fill(2);Check(Mathf.Abs(field.matter.WaterDepth(feet)-.98f)<.02f,"waist depth");
        // Compare walking speeds across the same floor, changing only the water.
        var bed=GameObject.CreatePrimitive(PrimitiveType.Cube);
        bed.transform.localScale=new Vector3(3,.25f,6);
        bed.transform.position=feet+forward*1.5f-up*.125f;
        Physics.SyncTransforms();
        for(int trial=0;trial<2;trial++){
            for(int z=0;z<=6;z++){
                var at=floor+Vector3Int.forward*z;
                db.Put(at,Voxel.Liquid(Medium.Water,trial==0?400:1000),false,false);
                db.Put(at+Vector3Int.up,trial==0?default:Voxel.Liquid(Medium.Water,1000),false,false);
            }
            walker.Relocate(feet+up*.04f);
            orbit.ResetView(12,0);
            for(int i=0;i<5;i++)yield return null;
            Keys(Key.W);
            for(int i=0;i<10;i++)yield return null;
            Keys();
            bool walking=walker.Grounded&&!walker.Swimming&&walker.Speed>1.8f;
            if(trial==0)Check(walking&&walker.Speed>4.5f&&Member<float>(walker,"splashAt")>0,"wet footsteps at ankle depth");
            else Check(walking&&walker.Speed<3.2f,"waist water slows walking to "+walker.Speed);
        }
        for(int z=0;z<=6;z++)
            for(int i=0;i<7;i++)db.Put(floor+Vector3Int.forward*z+Vector3Int.up*i,Voxel.Liquid(Medium.Water,1000),false,false);
        walker.Relocate(feet+up*2.66f);
        walker.Vitals.Refill();walker.Vitals.Spend(50);
        Keys(Key.LeftShift);
        for(int i=0;i<36;i++)yield return null;
        Check(walker.Swimming&&!walker.Diving&&walker.Vitals.Stamina>59,$"surface swimming restores stamina {walker.Vitals.Stamina}, depth {walker.Immersion}");
        float beforeDive=walker.Vitals.Stamina;
        Keys(Key.C);
        for(int i=0;i<35;i++)yield return null;
        Check(walker.OnWaterbed&&walker.Diving&&!walker.Swimming&&!walker.Busy&&walker.Crouch==0&&walker.Vitals.Stamina<beforeDive-8,
              $"C reaches bed, depth {walker.Immersion}, grounded {walker.Grounded}, stamina {walker.Vitals.Stamina}");
        Keys(Key.W);
        for(int i=0;i<9;i++)yield return null;
        Check(walker.OnWaterbed&&walker.Speed>1.5f&&walker.transform.position.z>feet.z+.25f,"underwater walking stays planted");
        Keys();Take("LakeBed");
        var rune=new SpellRecipe("bed cast");rune.Add(Rune.Bolt).time=.05f;
        FindFirstObjectByType<SpellCaster>().Shoot(rune);
        // Hand-thrown bolts spend mana when the casting pose releases them.
        for(int i=0;i<6;i++)yield return null;
        Check(walker.OnWaterbed&&walker.Vitals.Mana==95&&walker.Vitals.Health==100,"underwater mana cast before exhaustion");
        walker.Vitals.Spend(walker.Vitals.Stamina);
        for(int i=0;i<10;i++)yield return null;
        Check(walker.Vitals.Health<99&&walker.Vitals.Stamina==0,$"submerged exhaustion costs health {walker.Vitals.Health}, depth {walker.Immersion}");
        Keys(Key.Space);
        for(int i=0;i<50;i++)yield return null;
        Keys();
        float afterDive=walker.Vitals.Health;
        for(int i=0;i<32;i++)yield return null;
        Check(walker.Swimming&&!walker.OnWaterbed&&!walker.Diving&&walker.Vitals.Stamina>0&&afterDive==walker.Vitals.Health,
              $"Space surfaces without stamina and stops damage, depth {walker.Immersion}, hp {walker.Vitals.Health}");
        walker.Vitals.Refill();
        for(int z=1;z<=6;z++)
            for(int i=0;i<7;i++)db.Put(floor+Vector3Int.forward*z+Vector3Int.up*i,default,false,false);
        bed.SetActive(false);Destroy(bed);
        Fill(7);
        walker.Relocate(feet+up*.68f);
        for(int i=0;i<12;i++)yield return null;
        Check(Pose(MotionId.Swim)&&!walker.Flying,"swim in edited water, depth "+walker.Immersion);
        Take("LiveSwim");
        float y=walker.transform.position.y;
        Keys(Key.Space);
        for(int i=0;i<12;i++)yield return null;
        Check(walker.Swimming&&!walker.Flying&&walker.transform.position.y>y+.32f,"Space surfaces without flight");
        y=walker.transform.position.y;
        Keys(Key.C);
        for(int i=0;i<9;i++)yield return null;
        Check(walker.Swimming&&walker.transform.position.y<y-.32f,$"C dives, y={y} -> {walker.transform.position.y}");
        Keys();Fill(0);yield return null;yield return null;
        Check(!walker.Swimming,"draining water ends swimming");
        // Pick a deep stretch in the generated watershed. Its location depends on climate and seed.
        Vector3 FindWater(){
            for(int r=0;r<=120;r+=2)
                for(int x=-r;x<=r;x+=2)
                    for(int z=-r;z<=r;z+=2){
                        if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=r)continue;
                        var at=new Vector3Int(x*2,(int)(MeadowBasin.Lake*2)-4,z*2);
                        var cell=db.map.Natural(at);
                        if(!cell.Fluid||cell.kind!=Medium.Water)continue;
                        var p=db.Local(at);
                        if(field.matter.WaterDepth(p)>1.6f&&field.matter.WaterDepth(p+forward)>1.6f&&
                            field.matter.WaterDepth(p+forward*2)>1.6f)return p;
                    }
            throw new System.InvalidOperationException("No generated swimming site near spawn");
        }
        var lake=FindWater();
        walker.Relocate(lake);
        yield return null;
        for(int i=0;i<300&&walker.WaitingForGround;i++)yield return null;
        for(int i=0;i<36;i++)yield return null;
        Check(walker.Swimming&&!walker.Flying&&Mathf.Abs(walker.Immersion-.82f)<.12f,
            $"generated lake floats at the surface, depth={walker.Immersion:F2}, position={walker.transform.position}");
        var surface=walker.transform.position+up*walker.Immersion;
        Shot("WaterOutside",surface+up*2.4f,surface+forward*2);
        Shot("WaterInside",surface-up*.68f,surface+forward*3.5f);
        orbit.Cycle();orbit.Cycle();orbit.ResetView(-42,0);
        Keys(Key.C);
        for(int i=0;i<24;i++)yield return null;
        Check(orbit.FirstPerson&&portal.WaterDepth(orbit.transform.position)>.05f,
            $"diving camera below the surface {orbit.Perspective} camera {orbit.transform.position} player {walker.transform.position} depth {walker.Immersion}");
        Keys(Key.Space);orbit.Cycle();
        for(int i=0;i<37;i++)yield return null;
        orbit.ResetView(12,0);
        Keys(Key.W);
        for(int i=0;i<16;i++){
            yield return null;
            if(i%4==0)Take("LakeStroke"+i);
        }
        Check(walker.Swimming&&walker.Speed>2&&walker.transform.position.z>lake.z+1,"swim forward across lake");
        Take("LakeSwim");
        var spray=field.GetComponent<FlowEffects>();
        var fx=spray.transform.Find("Spray and discharges").GetComponent<MeshRenderer>();
        var water=Member<Material>(field,"water");
        Check(fx.sharedMaterial!=water&&fx.sharedMaterial.GetFloat("_DepthWrite")==0&&
            water.GetFloat("_DepthWrite")==1&&fx.sharedMaterial.renderQueue>water.renderQueue,
            "ripples blend after water without writing depth");
        Keys(Key.W,Key.D);
        for(int i=0;i<16;i++){
            orbit.ResetView(28,i*6);
            yield return null;
        }
        var pSwim=walker.transform.position;
        Shot("SwimTurn",pSwim+new Vector3(-2,3,-2),pSwim+up*.67f);
        Keys();
        portal.LeaveWorld();library.Delete(slot);
        walker.Relocate(start);
        for(int i=0;i<8;i++)yield return null;
        walker.ReceiveHit(1,forward*8,start,forward,DamageCause.GoblinCharge);
        for(int i=0;i<27;i++)yield return null;
        float collapse=walker.CollapseAge;
        walker.ReceiveHit(200,zero,start,forward,DamageCause.WolfBite);
        for(int i=0;i<4;i++)yield return null;
        Check(collapse>1&&walker.Vitals.Defeated&&walker.CollapseAge>=collapse&&
            walker.transform.Find("Model/Hips").localPosition.y<.35f,
            "fatal hit preserves prone pose during knockdown");
        InputSystem.RemoveDevice(trialKeys);
    }
}
#endif
