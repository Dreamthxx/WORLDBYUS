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
    bool pulled;
    void Start(){
        Time.captureFramerate=30;
        InputSystem.settings=Instantiate(InputSystem.settings);
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        world=FindFirstObjectByType<SpellWorld>();caster=FindFirstObjectByType<SpellCaster>();motor=caster.Motor;
        keys=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();
        InputSystem.EnableDevice(keys);InputSystem.EnableDevice(mouse);
    }
    static void Check(bool value,string message){
        if(!value)throw new Exception("ABILITY_CHECK failed "+message);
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
            var s=AbilityExamples.Hook();var trial=AbilityTrial.Run(s);
            Check(trial.result.pullDistance>.1f,"simulated pull "+trial.result.pullDistance);
            trial.Approve(s);motor.Vitals.Refill();
            origin=motor.transform.position+Vector3.up;
            start=gate.Opponent.transform.position;
            var aim=start+Vector3.up*.74f;
            Check(world.CastScript(s,origin,(aim-origin).normalized,aim,1),"launch hook "+(start-origin));
        }
        if(t>108&&gate.Opponent.MotionOwner!=null)pulled=true;
        if(t==166){
            Check(pulled&&Vector3.Distance(gate.Opponent.transform.position,origin)<Vector3.Distance(start,origin)-1,"pull struck actor "+(gate.Opponent.transform.position-start));
            world.Clear();gate.ToggleDuel();
            InputSystem.RemoveDevice(keys);InputSystem.RemoveDevice(mouse);
            Debug.Log("ABILITY_CHECK primitives passed");UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
