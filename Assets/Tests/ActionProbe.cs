#if UNITY_EDITOR
using System.Collections;
using Boxsand;
using Boxsand.Magic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static UnityEngine.Vector3;

sealed class InventoryProbeItem : InventoryItem
{
    public bool allowed;
    public int uses;
    public override bool TryUse(HumanMotor player){uses++;return allowed;}
}

public sealed partial class MatterProbe
{
    IEnumerator ActionTrial()
    {
        TrialKeyboard();
        walker=FindFirstObjectByType<HumanMotor>();
        FindFirstObjectByType<LabControls>().HitPause=false;
        FindFirstObjectByType<OrbitCamera>().ResetView(10,0);
        void Keys(params Key[] keys)=>InputSystem.QueueStateEvent(trialKeys,new KeyboardState(keys));
        void Capture(string label){
            var p=walker.transform.position;
            Shot(label,p+right*3.6f+forward*.9f+up*1.25f,p+up*.83f,41);
        }
        var start=new Vector3(0,.05f,-5);
        walker.Relocate(start);
        for(int i=0;i<9;i++)yield return null;
        var origin=walker.transform.position;
        Keys(Key.W,Key.Q);
        for(int i=1;i<=36;i++){
            yield return null;
            if(i==1){
                Check(walker.Rolling&&!walker.Evading&&!walker.DashActive&&walker.Vitals.Stamina==82&&Distance(origin,walker.transform.position)>.02f,"ground Q moves immediately, costs 18");
                Keys();
            }
            if(i==8){
                Capture("LiveRoll");
                var hip=walker.transform.Find("Model/Hips");
                Check(walker.Evading&&hip&&hip.up.y<-.4f,"roll shoulder inversion and dodge");
                walker.ReceiveHit(16,zero,origin,forward,DamageCause.WolfBite);
                Check(walker.Vitals.Health==100,"dodge blocks a bite");
            }
            if(i==13)Check(walker.Rolling&&!walker.Evading,"vulnerable recovery");
            if(i==20)Check(!walker.Busy&&walker.DashReady>.99f,"roll hands control back by frame 20");
        }
        float distance=Distance(origin,walker.transform.position);
        Check(!walker.GroundAction&&Mathf.Abs(distance-2.86f)<.08f,$"roll returns to control after {distance:F2} m");
        walker.ResetPractice();walker.Relocate(start);
        for(int i=0;i<6;i++)yield return null;
        Keys(Key.W,Key.Q);
        for(int i=1;i<=21;i++){
            yield return null;
            if(i==1)Keys();
            if(i==16)Keys(Key.D,Key.Q);
            if(i==17)Keys(Key.D);
        }
        Check(walker.Rolling&&walker.ActionPhase<.25f&&walker.Vitals.Stamina==64&&walker.transform.position.x>.05f,
            $"buffered roll turns immediately, phase {walker.ActionPhase:F2}, stamina {walker.Vitals.Stamina}");
        Keys();
        walker.ResetPractice();walker.Relocate(start);
        for(int i=0;i<8;i++)yield return null;
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position=walker.transform.position+walker.transform.forward*1.7f+up;
        wall.transform.localScale=new Vector3(5,2,.2f);
        Physics.SyncTransforms();
        origin=walker.transform.position;
        Keys(Key.Q,Key.W);
        for(int i=0;i<36;i++){yield return null;if(i==1)Keys();}
        distance=Distance(origin,walker.transform.position);
        Check(distance>.3f&&distance<1.6f,$"wall stops roll at {distance:F2} m");
        wall.SetActive(false);Destroy(wall);
        walker.Relocate(start);
        bool sequence=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-transitionFrames")>=0;
        Keys(Key.LeftShift,Key.W);
        for(int i=0;i<14;i++){
            yield return null;
            if(sequence&&i>=8)Capture($"SlideRun{i-8:D2}");
        }
        float stamina=walker.Vitals.Stamina;
        Keys(Key.LeftShift,Key.W,Key.C);
        yield return null;if(sequence)Capture("SlideRun06");
        yield return null;if(sequence)Capture("SlideRun07");
        Check(walker.GroundAction&&!walker.Rolling&&!walker.Evading&&Mathf.Abs(walker.Vitals.Stamina-stamina+9)<.1f,"sprinting C slides, costs 9");
        var pelvis=walker.transform.Find("Model/Hips");
        float high=0,low=float.MaxValue,step=0,last=pelvis.localPosition.y,stance=1;
        for(int i=0;i<22;i++){
            yield return null;
            if(i==6)Capture("LiveSlide");
            if(sequence)Capture($"SlideHold{i:D2}");
            float height=pelvis.localPosition.y;
            if(i>=7){
                high=Mathf.Max(high,height);
                low=Mathf.Min(low,height);
                step=Mathf.Max(step,Mathf.Abs(height-last));
                stance=Mathf.Min(stance,walker.Crouch);
            }
            last=height;
        }
        Check(high<.65f&&low>.32f&&step<.11f&&stance>.98f,
            $"slide to crouch, hip={low:F3}..{high:F3}m, max frame={step:F3}m, stance={stance:F2}");
        Check(!walker.GroundAction&&walker.Crouch>.8f,"held C resumes crouch");
        Keys(Key.C);
        for(int i=0;i<8;i++){
            yield return null;
            if(sequence)Capture($"SlideRest{i:D2}");
        }
        Check(pelvis.localPosition.y<.61f,"settles into stationary crouch without releasing C");
        Keys();
        for(int i=0;i<10;i++)yield return null;
        Check(walker.Crouch==0&&pelvis.localPosition.y>.85f,"releasing C returns to standing");
        walker.Relocate(start);
        for(int i=0;i<5;i++)yield return null;
        Keys(Key.Q,Key.C);
        yield return null;
        Check(walker.Rolling,"roll with crouch held");
        Keys(Key.C);
        high=0;
        for(int i=0;i<38;i++){
            yield return null;
            if(i>=28)high=Mathf.Max(high,pelvis.localPosition.y);
        }
        Check(!walker.GroundAction&&walker.Crouch>.98f&&high<.66f,$"roll into held crouch peak {high:F3}m");
        Keys();
        for(int i=0;i<10;i++)yield return null;
        Keys(Key.Space);
        yield return null;yield return null;
        Check(walker.ActionPose(out var jump,out _)&&jump==MotionId.Takeoff,"Space takeoff");
        for(int i=0;i<8;i++)yield return null;
        Check(walker.ActionPose(out var fly,out _)&&fly==MotionId.Fly,"Space held flight pose");
        Capture("LiveFlight");
        Keys(Key.Space,Key.Q);
        yield return null;yield return null;
        Check(walker.DashActive&&!walker.GroundAction,"air Q dash");
        Keys();
        yield return null;
        var gate=FindFirstObjectByType<Boxsand.Environment.RangeGate>();
        var targets=Member<GameObject>(gate,"targets");
        targets.SetActive(false);
        walker.ResetPractice();
        walker.Relocate(new Vector3(0,.05f,-6));
        Keys(Key.W,Key.LeftShift);
        for(int i=0;i<7;i++)yield return null;
        var member=new WolfPack().members[0];
        member.home=member.position=walker.transform.position+back*2.8f;
        var hunter=member.actor=new GameObject("pursuit").AddComponent<WolfAgent>();
        hunter.Setup(walker,FindFirstObjectByType<SpellWorld>(),member,zero);
        float topSpeed=0,minRun=walker.Speed;
        for(int i=0;i<57&&walker.Vitals.Health==100;i++){
            yield return null;
            minRun=Mathf.Min(minRun,walker.Speed);
            if(hunter.Action==MotionId.Walk)topSpeed=Mathf.Max(topSpeed,hunter.Travel.z);
        }
        Check(minRun>8&&topSpeed>8.3f&&walker.Vitals.Health==84&&walker.transform.position.z<12,
            $"wolf can catch a straight sprint in open space, runner={minRun:F2}, speed={topSpeed:F2}, life={walker.Vitals.Health}, z={walker.transform.position.z:F1}");
        hunter.gameObject.SetActive(false);Destroy(hunter.gameObject);
        Keys();
        walker.ResetPractice();
        walker.Relocate(start);
        for(int i=0;i<5;i++)yield return null;
        member=new WolfPack().members[0];
        member.home=member.position=walker.transform.position+back*2.9f;
        hunter=member.actor=new GameObject("sidestep").AddComponent<WolfAgent>();
        hunter.Setup(walker,FindFirstObjectByType<SpellWorld>(),member,zero);
        for(int i=0;i<16&&hunter.Action!=MotionId.Pounce;i++)yield return null;
        Check(hunter.Action==MotionId.Pounce,"wolf commits before sidestep");
        Keys(Key.D);
        for(int i=0;i<24;i++)yield return null;
        Check(walker.Vitals.Health==100&&walker.transform.position.x>2&&Mathf.Abs(hunter.transform.position.x)<.15f,
            "lateral movement evades committed jaws without invulnerability");
        hunter.gameObject.SetActive(false);Destroy(hunter.gameObject);
        Keys();
        targets.SetActive(true);
        var bag=walker.Inventory;
        var item=ScriptableObject.CreateInstance<InventoryProbeItem>();
        item.name="Trial";item.displayName="사용 검사";
        Check(bag.TryAdd(item)&&bag.TryAdd(item)&&bag.TryAdd(item)&&!bag.TryAdd(item),"three slots without stacking");
        Keys(Key.Digit7,Key.E);
        yield return null;
        Check(bag.Selected==1&&bag[1]&&item.uses==1,"failed use keeps selected item");
        Keys();yield return null;
        item.allowed=true;
        Keys(Key.E);
        yield return null;yield return null;
        Check(!bag[1]&&bag[0]&&bag[2]&&bag.Selected==2&&item.uses==2,"E consumes once and selects next item");
        using(var data=new System.IO.MemoryStream()){
            using var writer=new System.IO.BinaryWriter(data);
            using var reader=new System.IO.BinaryReader(data);
            bag.Write(writer);writer.Flush();data.Position=0;
            bag.Clear();
            bag.Read(reader,path=>path=="Items/Trial"?item:null);
            Check(bag.Selected==2&&bag[0]==item&&!bag[1]&&bag[2]==item&&data.Position==data.Length,
                "inventory restores item keys, empty slots and selection");
        }
        Keys();yield return null;
        walker.Relocate(gate.transform.TransformPoint(back*1.8f));
        yield return null;
        Check(!gate.Inside,"outside automatic gateway");
        Keys(Key.E);
        yield return null;
        Check(gate.Inside&&item.uses==2&&bag[2],"E enters nearby gate without using item");
        bag.Clear();Destroy(item);
        walker.Vitals.Refill();
        var caster=FindFirstObjectByType<SpellCaster>();
        var rune=new SpellRecipe("mana check");
        rune.Add(Rune.Blast);
        caster.Shoot(rune);
        Check(walker.Vitals.Mana==100-SpellRecipe.RuneManaCost&&walker.Vitals.Stamina==100,"rune consumes mana only");
        walker.Vitals.SpendMana(walker.Vitals.Mana);
        for(int i=0;i<8;i++)yield return null;
        caster.Shoot(rune);
        Check(caster.Recovery==0&&walker.Vitals.Mana==0&&walker.Vitals.Stamina==100,"empty mana blocks rune");

        InputSystem.RemoveDevice(trialKeys);
        // Use a separate mixer. Never read the running DSP thread's voice state.
        var audio=new SpellAudio(48000);
        var block=new float[1024];
        for(var cue=SpellAudio.Cue.Boot;cue<SpellAudio.Cue.Count;cue++){
            for(int variant=0;variant<3;variant++){
                audio.Post(cue,.72f,-.7f);
                float left=0,rightLevel=0;
                for(int k=0;k<80;k++){
                    audio.Render(block,2);
                    for(int j=0;j<block.Length;j+=2){
                        left+=block[j]*block[j];rightLevel+=block[j+1]*block[j+1];
                    }
                }
                Check(left>.01f&&rightLevel>0&&left>rightLevel*5,$"audio {cue} {variant} non-silent, panned");
            }
        }
    }
}
#endif
