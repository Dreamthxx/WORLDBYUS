#if UNITY_EDITOR
using System;
using Boxsand;
using Boxsand.Magic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[DefaultExecutionOrder(-240)]
public sealed class PrimitiveProbe:MonoBehaviour
{
    SpellWorld world;
    SpellCaster caster;
    HumanMotor motor;
    Keyboard keys;
    Mouse mouse;
    int frame,shots;
    Vector3 start;
    Construct body;
    Boxsand.Environment.RangeGate gate;
    Vector3 origin;
    bool pulled,lifted,expectPull,seenPull;
    Quaternion heading;
    RenderTexture eyeFrame;
    float viewDistance;
    int selectedSlot;
    int releases;
    Vector3 releasedAt;
    void ReadRelease(Vector3 at){
        releases++;
        releasedAt=at;
        Check(Vector3.Distance(at,caster.Muzzle)<.001f,"cast event matches current hand");
    }
    void Start(){
        Time.captureFramerate=30;
        FindFirstObjectByType<LabControls>().HitPause=false;
        InputSystem.settings=Instantiate(InputSystem.settings);
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        world=FindFirstObjectByType<SpellWorld>();caster=FindFirstObjectByType<SpellCaster>();motor=caster.Motor;
        keys=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();
        InputSystem.EnableDevice(keys);InputSystem.EnableDevice(mouse);
    }
    int errors;
    SpellRecipe Sample(string option,SpellRecipe fallback){
        var args=System.Environment.GetCommandLineArgs();
        int index=Array.IndexOf(args,option);
        if(index<0)return fallback;
        var book=FindFirstObjectByType<SpellBook>();
        foreach(var recipe in book.Saved)
            if(recipe.title==args[index+1])return book.Playable(recipe).Clone();
        throw new Exception("Missing mobility test spell "+option);
    }
    void Check(bool value,string message){
        if(!value){
            errors++;
            Debug.LogError("ABILITY_CHECK failed "+message+" "+world.AbilityNotice+" "+world.History);
            return;
        }
        Debug.Log("ABILITY_CHECK "+message);
    }
    void Run(SpellRecipe s){
        var trial=AbilityTrial.Run(s);trial.Approve(s);trial.Warm(world);
        motor.Vitals.Refill();
        Check(world.CastScript(s,motor.transform.position+Vector3.up,Vector3.forward,Vector3.forward*8,1),s.title+" "+world.AbilityNotice);
        body=world.Placements[0];
    }
    void Update(){
        try{Step(++frame);}catch(Exception e){Debug.LogException(e);enabled=false;UnityEditor.EditorApplication.Exit(1);}
    }
    void Step(int t){
        if(t==8){
            Run(AbilityExamples.Crawler());shots=world.Launched;start=body.transform.position;
            Check(motor.Linked&&motor.MoveCaptured&&world.PrimaryCaptured&&motor.ViewAnchor.HasValue,"independent bindings");
        }
        if(t>=8&&t<=28){
            InputSystem.QueueStateEvent(keys,t<16?new KeyboardState(Key.W,Key.D):new KeyboardState(Key.W));
            if(t>=21)InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
        }
        if(t==20)Check(world.Launched==shots,"no firing without input");
        if(t==29){
            InputSystem.QueueStateEvent(mouse,new MouseState());InputSystem.QueueStateEvent(keys,new KeyboardState());
            Check(body.Alive&&(body.transform.position-start).magnitude>1&&
                  (motor.transform.position-body.transform.position).magnitude<.01f,"velocity + body link "+(motor.transform.position-start));
            Check(body.transform.eulerAngles.y>4&&world.Launched==shots+1,"angular motion and one manual shot");
            var view=caster.View;
            var rt=RenderTexture.GetTemporary(1440,900,24);view.targetTexture=rt;view.Render();view.targetTexture=null;
            var prev=RenderTexture.active;RenderTexture.active=rt;
            var img=new Texture2D(1440,900,TextureFormat.RGB24,false);
            img.ReadPixels(new Rect(0,0,1440,900),0,0);img.Apply();
            System.IO.File.WriteAllBytes("Logs/Control.png",img.EncodeToPNG());
            Destroy(img);RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);
        }
        if(t==31)InputSystem.QueueStateEvent(keys,new KeyboardState(Key.F));
        if(t==35){
            Check(!motor.Linked&&!motor.MoveCaptured&&!world.PrimaryCaptured&&!motor.ViewAnchor.HasValue&&
                motor.GetComponent<CharacterController>().enabled&&!body.Alive,"F releases bindings");
            world.Clear();
            Run(AbilityExamples.Make("연결 해제","콜백 없는 물체","active",@"
function on_cast()
 local x,y,z=player()
 local b=spawn(x+2,y,z,'crystal',40,5,'Storm',1)
 capture('move',1)
 capture('primary',1)
 follow(0,b,0,0,0)
 focus(b,0,1,0)
end",Aspect.Storm));
            body.Damage(999);
        }
        if(t==40){
            Check(!motor.Linked&&!motor.MoveCaptured&&!world.PrimaryCaptured&&!motor.ViewAnchor.HasValue,"destruction releases bindings");
            world.Clear();
            Run(AbilityExamples.Make("원격 실험","원격 물체","active",@"
function on_cast()
 local x,y,z=player()
 local b=spawn(x+2,y,z,'crystal',45,3,'Wind',1)
 delta(b,'charge',24)
 delta(b,'hp',-7)
 rate(b,0.5,2)
 velocity(b,0,0,2)
 focus(b,0,2,0)
end",Aspect.Wind));start=body.transform.position;
        }
        if(t==56){
            Check(motor.ViewAnchor.HasValue&&!motor.Linked&&!world.PrimaryCaptured&&body.hp==38&&body.dynamics.charge==24,
                "camera without link, charge and HP");
            Check(Mathf.Abs(body.transform.position.z-start.z-.53f)<.09f,"local clock and motion");
            world.Clear();Check(!motor.ViewAnchor.HasValue,"camera restored");
            gate=FindFirstObjectByType<Boxsand.Environment.RangeGate>();
            gate.ToggleDuel();
        }
        if(t==60){
            Run(AbilityExamples.Make("원격 제어","입력 이동","active",AbilityGenerator.ControlExample,Aspect.Void));
            start=gate.Opponent.transform.position;origin=motor.transform.position;
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.D));
        }
        if(t==78){
            Check(gate.Opponent.transform.position.x>start.x+1&&motor.MoveCaptured&&motor.ViewAnchor.HasValue&&
                !motor.Linked&&!motor.Piloting&&Vector3.Distance(motor.transform.position,origin)<.3f,"Lua enemy motion independent of caster");
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.F));
        }
        if(t==82){
            Check(!motor.MoveCaptured&&!motor.ViewAnchor.HasValue&&gate.Opponent.MotionOwner==null,"Lua enemy control released");
            gate.ToggleDuel();
            world.Clear();Run(AbilityExamples.Mirror());shots=world.Launched;
        }
        if(t==86){
            var avatar=world.GetComponentInChildren<LocomotionAnimator>()?.transform;
            Check(avatar&&avatar.GetComponentsInChildren<MeshRenderer>().Length>3&&
                Array.Exists(avatar.GetComponentsInChildren<Transform>(),p=>p.name=="Wrist R")&&
                !avatar.GetComponentInChildren<EntityMotor>()&&!avatar.GetComponentInChildren<Collider>()&&
                !avatar.GetComponent<LocomotionAnimator>().enabled,"player visual isolation");
            var s=AbilityExamples.Make("발사","발사","active","function on_cast() bolt(0,2,0,0,0,1,16,0.1,1,'Wind') end",Aspect.Wind);
            AbilityTrial.Run(s).Approve(s);motor.Vitals.Refill();
            Check(world.CastScript(s,Vector3.up,Vector3.forward,Vector3.forward*8,1)&&
                !world.CastScript(s,Vector3.up,Vector3.forward,Vector3.forward*8,1),"allow first shot only");
        }
        if(t==91){
            Check(world.Launched==shots+2,"one Lua shot and one replay "+(world.Launched-shots));
            var rune=new SpellRecipe("기본");rune.Add(Rune.Bolt);
            world.Cast(rune,motor.transform.position+Vector3.up,Vector3.forward,Vector3.forward*8);
        }
        if(t==103){
            Check(world.Launched==shots+4,"one rune shot and one replay "+(world.Launched-shots));
            world.Clear();gate.ToggleDuel();
        }
        if(t==108){
            var s=Sample("-grabRecipe",AbilityExamples.Hook());var trial=AbilityTrial.Run(s);
            Check(trial.result.pullDistance>.1f,"simulated pull "+trial.result.pullDistance);
            expectPull=!trial.result.Ran(Op.CastMotion);
            if(expectPull)Check(trial.result.presentation.OnPull,"hook waits for contact");
            trial.Approve(s);motor.Vitals.Refill();
            origin=motor.transform.position+Vector3.up;
            start=gate.Opponent.transform.position;
            var aim=start+Vector3.up*.74f;
            caster.View.GetComponent<OrbitCamera>().FreeAim=false;
            caster.View.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(aim-origin));
            caster.Aim();
            Check(world.CastScript(s,origin,(aim-origin).normalized,aim,1),"launch hook "+(start-origin));
        }
        if(t>108&&t<=166&&gate.Opponent.MotionOwner!=null){
            if(!pulled)InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Space));
            seenPull|=motor.CastFrame(out var frameAtHit)&&frameAtHit.clip.action==MotionId.Pull;
            pulled=true;
            lifted|=gate.Opponent.transform.position.y>start.y+.45f;
        }
        if(t==140)InputSystem.QueueStateEvent(keys,new KeyboardState());
        if(t==166){
            if(expectPull)Check(seenPull,"caster pulls after hook contact");
            Check(lifted,"grab lifts the struck actor");
            Check(pulled&&Vector3.Distance(gate.Opponent.transform.position,origin)<Vector3.Distance(start,origin)-1,"pull struck actor "+(gate.Opponent.transform.position-start));
            world.Clear();gate.ToggleDuel();
        }
        var orbit=caster.View.GetComponent<OrbitCamera>();
        if(t==194){
            Run(Sample("-mirrorRecipe",AbilityExamples.Mirror()));start=body.transform.position;
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Space,Key.V));
        }
        if(t==198)InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Space));
        if(t==211){
            Check(body.Alive&&body.transform.position.y>start.y+.55f,"mirror jumps and survives the support check");
            Check(orbit.Perspective==OrbitCamera.Mode.Center,"V selects centered camera");
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.V));
        }
        if(t==213)InputSystem.QueueStateEvent(keys,new KeyboardState());
        if(t==219||t==229||t==248){
            eyeFrame=RenderTexture.GetTemporary(1024,640,24);
            caster.View.targetTexture=eyeFrame;
        }
        if(t==223||t==234||(t>248&&t<=254&&eyeFrame!=null&&releases==1)){
            var previous=RenderTexture.active;
            RenderTexture.active=eyeFrame;
            var image=new Texture2D(1024,640,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,1024,640),0,0);
            string name=t==223?"FirstPerson":t==234?"FirstCast":"ThrowRelease";
            System.IO.File.WriteAllBytes("Logs/"+name+".png",image.EncodeToPNG());
            Destroy(image);RenderTexture.active=previous;
            caster.View.targetTexture=null;RenderTexture.ReleaseTemporary(eyeFrame);
            eyeFrame=null;
            if(t<248)Check(orbit.FirstPerson&&(orbit.transform.position-motor.transform.position).magnitude<1.9f&&
                (caster.View.cullingMask&LayerMask.GetMask("Player"))==0,$"first person hides own robe {orbit.Perspective} {orbit.transform.position-motor.transform.position} {caster.View.cullingMask}");
        }
        if(t==230){
            world.CastSound+=ReadRelease;
            var shot=new SpellRecipe("1인칭");shot.Add(Rune.Bolt);
            caster.Aim();caster.Shoot(shot);
            Check(releases==0,"first person waits for hand extension");
        }
        if(t==233){
            Check(releases==1&&caster.View.WorldToViewportPoint(releasedAt).z>.35f,
                "first person releases in front of camera");
            world.CastSound-=ReadRelease;
        }
        if(t==236){
            Check(body.Alive&&Mathf.Abs(body.transform.position.y-start.y)<.16f,"mirror lands");
            world.Clear();
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.V));
        }
        if(t==240){
            orbit.ResetView(4,motor.transform.eulerAngles.y+180);
            heading=motor.transform.rotation;
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.LeftAlt));
        }
        if(t==248){
            Check(orbit.Observing&&orbit.Perspective==OrbitCamera.Mode.Shoulder,"Alt observes in shoulder view");
            releases=0;world.CastSound+=ReadRelease;
            start=caster.Muzzle;
            var rune=FindFirstObjectByType<SpellBook>().Lookup("starter-comet");
            caster.Aim();caster.Shoot(rune);
            Check(releases==0,"third person waits for hand extension");
        }
        if(t==254){
            world.CastSound-=ReadRelease;
            var offset=motor.transform.InverseTransformPoint(releasedAt);
            Check(releases==1&&releasedAt.y-start.y>.22f&&offset.z>.35f,
                $"throw releases from extended hand, rise {releasedAt.y-start.y:F2} m, local {offset}");
            Check(Quaternion.Angle(heading,motor.transform.rotation)<1&&Vector3.Dot(caster.AimDirection,motor.transform.forward)>.9f,"observe frontal cast");
            InputSystem.QueueStateEvent(keys,new KeyboardState());
        }
        if(t==258){
            Check(!orbit.Observing,"observation released");
            orbit.ResetView(-90,0);
            Check(orbit.transform.forward.y>.999f,"look up to the zenith");
            orbit.ResetView(90,0);
            Check(orbit.transform.forward.y<-.999f,"look down from overhead");
            orbit.ResetView(0,0);
            viewDistance=Vector3.Distance(orbit.transform.position,motor.transform.position);
            selectedSlot=FindFirstObjectByType<SpellBook>().Slot;
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.LeftAlt));
            InputSystem.QueueStateEvent(mouse,new MouseState{scroll=new Vector2(0,120)});
        }
        if(t==263){
            Check(FindFirstObjectByType<SpellBook>().Slot==selectedSlot&&
                Vector3.Distance(orbit.transform.position,motor.transform.position)<viewDistance-.25f,
                "Alt wheel zooms without switching spells");
            InputSystem.QueueStateEvent(keys,new KeyboardState());
        }
        if(t==270){
            var skill=AbilityExamples.Hook();
            AbilityTrial.Run(skill).Approve(skill);
            motor.Vitals.Refill();releases=0;world.CastSound+=ReadRelease;
            caster.Queue(skill,true);
        }
        if(t==275){
            Check(releases==1&&motor.transform.InverseTransformPoint(releasedAt).z>.35f,"scripted hook uses release pose");
            world.CastSound-=ReadRelease;
            world.Clear();
        }
        if(t==282){
            shots=world.Launched;
            var shot=new SpellRecipe("취소");shot.Add(Rune.Bolt);
            caster.Shoot(shot);caster.Cancel();
        }
        if(t==289){
            Check(shots==world.Launched,"no projectile after cancellation");
            InputSystem.RemoveDevice(keys);InputSystem.RemoveDevice(mouse);
            if(errors==0)Debug.Log("ABILITY_CHECK primitives passed");
            UnityEditor.EditorApplication.Exit(errors==0?0:1);
        }
    }
}
#endif
