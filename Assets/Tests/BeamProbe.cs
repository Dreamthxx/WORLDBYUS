#if UNITY_EDITOR
using Boxsand;
using Boxsand.Environment;
using Boxsand.Magic;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static UnityEngine.Vector3;

public sealed partial class MatterProbe
{
    void CheckCastAnchors(SpellCaster caster)
    {
        var parent=new GameObject("Cast anchor review").transform;
        parent.position=new Vector3(0,.02f,-1);
        var trace=Instantiate(spells.Effects.PreviewFlash);
        trace.enabled=false;trace.gameObject.SetActive(true);
        var live=(IAbilityWorld)spells;
        var gait=walker.GetComponentInChildren<LocomotionAnimator>();
        Check(Distance(caster.Muzzle,gait.CastPoint)<.001f,"player muzzle uses live joints");
        foreach(var model in BodyProfile.Models){
            var view=model.CreateView(null,parent);
            parent.rotation=Quaternion.Euler(0,30,0);
            view.Begin(true,false,parent.position);
            var pose=model.Quadruped?"Look":model==BodyProfile.For(GoblinRole.Shaman)?"Mend":"Fire";
            model.TryMotion(pose,out int clip);
            view.Play(clip,1,0,0);
            var initial=view.CastPoint;
            for(int j=0;j<17;j++)view.Sample(1f/30,parent.position);
            var p=view.CastPoint;
            var bone=view.At(model.cast.joint);
            Check(Distance(p,bone.TransformPoint(model.cast.local))<.001f&&Distance(initial,p)>.001f,
                $"animated cast point {model.key} {p}");
            parent.rotation=Quaternion.identity;
            var at=view.CastPoint;
            Check(Distance(p,parent.TransformPoint(Quaternion.Euler(0,30,0)*(at-parent.position)))<.001f,
                "root rotation carries "+model.key);
            if(model.Quadruped){
                view.Play(0,1,0,0);
                for(int j=0;j<22;j++)view.Sample(1f/30,parent.position);
                at=view.CastPoint;
            }
            float height=Mathf.Max(model.Height,at.y*1.14f);
            trace.Sustain(at,at+forward*height,Aspect.Sun,Mathf.Clamp(model.Height*.045f,.03f,.09f));
            var center=parent.position+up*height*.5f+forward*height*.32f;
            Shot("Anchor-"+model.key,center+(right*1.63f+up*.25f+forward*.42f)*height,center,42);
            if(model.cast.joint==RigSocket.Club){
                view.Begin(false,false,parent.position);
                Check(Distance(view.CastPoint,view.At(RigSocket.RightHand).position)<.001f,"stowed staff uses right hand");
            }
            if(!model.Quadruped){
                model.TryMotion("Channel",out int channel);
                view.Play(channel,1,0,0);
                view.Sample(.1f,parent.position);
                Check(Distance(view.CastPoint,(view.At(RigSocket.RightHand).position+view.At(RigSocket.LeftHand).position)*.5f)<.001f,
                    "paired cast "+model.key);
            }
            view.Dispose();view.root.gameObject.SetActive(false);Destroy(view.root.gameObject);
        }
        Destroy(trace.gameObject);Destroy(parent.gameObject);
        var ability=AbilityExamples.Make("모델 발사점","","active",@"
function design() model(1) skin('wolf') end
function on_cast()
 local h=figure(1,0,1,1,2,90)
 local x,y,z=muzzle(h)
 if x then line(x,y,z,x+1,y,z,.05,'Sun') end
end",Aspect.Sun);
        var trial=AbilityTrial.Run(ability);
        trial.Approve(ability);
        var cast=new LuaCast(ability,spells,100);
        cast.Begin(caster.Muzzle,forward,caster.AbilityAim);
        var from=live.ModelMuzzle(cast,1);
        var flashes=Member<SpellFlash[]>(spells.Effects,"flashes");
        var current=flashes[Member<int>(spells.Effects,"cursor")];
        Check(from.HasValue&&from.Value.x>1.5f&&Distance(current.transform.position,from.Value)<.001f,
            "Lua wolf muzzle drives actual line from rotated snout");
        cast.Close();
        Check(!live.ModelMuzzle(cast,1).HasValue,"released rig has no cast point");
        var summon=AbilityExamples.Make("소환 시전","","active",@"
function design() model(1) skin('goblin_shaman') end
function on_cast()
 local h=spawn(2,0,0,'custom',60,2,'Sun',2,1)
 local x,y,z=muzzle(h)
 if x then line(x,y,z,x,y+1,z,.04,'Sun') end
end",Aspect.Sun);
        AbilityTrial.Run(summon).Approve(summon);
        var placed=new LuaCast(summon,spells,100){serialId=12345};
        placed.Begin(caster.Muzzle,forward,caster.AbilityAim);
        var source=live.ModelMuzzle(placed,1);
        current=flashes[Member<int>(spells.Effects,"cursor")];
        Check(source.HasValue&&Distance(current.transform.position,source.Value)<.001f&&
            Distance(spells.Placements[0].Pivot,source.Value)<.001f,"custom spawn, Lua and auto aim share staff tip");
        placed.Close();spells.Clear();
    }

    internal static SpellRecipe FrostPotion()=>AbilityExamples.Make("서리 회복물약","물약을 마셔 체력을 회복합니다","active",
            @"function design()
 model(1)
 band(0,'iron',0,0,0,0,0.08,0,0.16,0.23,8)
 band(0,'jade',0,0.08,0,0,0.36,0,0.23,0.23,8)
 band(0,'ice',0,0.36,0,0,0.51,0,0.23,0.09,8)
 band(0,'ice',0,0.51,0,0,0.65,0,0.09,0.09,8)
 band(0,'steel',0,0.56,0,0,0.61,0,0.105,0.105,8)
 block(0,'wood',0,0.68,0,0.16,0.10,0.16)
 block(0,'cloth',0,0.24,0.235,0.16,0.13,0.025)
end
function on_cast()
 local x,y,z=player()
 local id=figure(x,y+0.9,z,1,0.6,0)
 follow(id,0,0,0.9,0.55)
 after(0.45,function()
  heal(35)
  local px,py,pz=player()
  emit(px,py+1,pz,0,1,0,'flake','jade','mist',12,0.9,0.035,0.55,55,-0.5,35)
 end)
end",Aspect.Frost);

    void CaptureDrink(int tick){
        var cam=new GameObject("Potion review").AddComponent<Camera>();
        cam.CopyFrom(Camera.main);cam.enabled=false;
        var body=walker.transform;
        var focus=body.position+up*1.36f+body.forward*.15f;
        cam.transform.position=focus+body.forward*1.65f+body.right*1.8f+up*.34f;
        cam.transform.LookAt(focus);
        cam.fieldOfView=33;cam.aspect=1;
        var target=RenderTexture.GetTemporary(512,512,24);
        var active=RenderTexture.active;
        try{
            using var contour=new Boxsand.Frontier.ContourPass(cam);
            cam.targetTexture=target;cam.Render();
            RenderTexture.active=target;
            var image=new Texture2D(512,512,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,512,512),0,0);image.Apply();
            System.IO.File.WriteAllBytes($"Logs/Drink{tick:D2}.png",image.EncodeToPNG());Destroy(image);
        }finally{
            RenderTexture.active=active;cam.targetTexture=null;
            RenderTexture.ReleaseTemporary(target);Destroy(cam.gameObject);
        }
    }
    IEnumerator BeamTrial()
    {
        TrialKeyboard();
        var mouse=InputSystem.AddDevice<Mouse>();
        var pad=InputSystem.AddDevice<Gamepad>();
        void Fire(bool held)=>InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left,held));
        walker=FindFirstObjectByType<HumanMotor>();
        spells=FindFirstObjectByType<SpellWorld>();
        var caster=FindFirstObjectByType<SpellCaster>();
        var book=FindFirstObjectByType<SpellBook>();
        var view=FindFirstObjectByType<OrbitCamera>();
        FindFirstObjectByType<LabControls>().HitPause=false;
        Member<GameObject>(FindFirstObjectByType<RangeGate>(),"targets").SetActive(false);
        walker.Relocate(new Vector3(0,.05f,-6));
        view.ResetView(0,0);
        var board=GameObject.CreatePrimitive(PrimitiveType.Cube);
        board.transform.position=new Vector3(0,1.6f,3);
        board.transform.localScale=new Vector3(6,3,.25f);
        var target=board.AddComponent<TrainingTarget>();
        target.LocalAim=zero;
        void Equip(SpellRecipe skill){
            AbilityTrial.Run(skill).Approve(skill);
            book.Preview(skill);
        }
        Equip(AbilityExamples.SustainedBeam());
        for(int i=0;i<6;i++)yield return null;
        // A batch player has no focused window. Queue the press where LabControls normally would.
        float stamina=walker.Vitals.Stamina;
        caster.Queue(book.Current,true);
        yield return null;
        Check(!spells.Channeling&&walker.Vitals.Stamina==stamina,"released buffered press costs nothing");
        Fire(true);caster.Queue(book.Current,true);
        for(int i=0;i<29;i++)yield return null;
        bool Pose(MotionId id)=>walker.CastFrame(out var f)&&f.clip.action==id;
        Check(spells.Channeling&&Pose(MotionId.Channel)&&target.Hits==4,$"held mouse, Channel and four hits in one second, got {target.Hits}, active={spells.Channeling}, pressed={mouse.leftButton.isPressed} {spells.AbilityNotice}");
        var flash=Member<SpellFlash>(spells.Effects,"sustained");
        if(!flash)yield break;
        var line=Member<LineRenderer>(flash,"line");
        Check(Distance(flash.transform.position,caster.Muzzle)<.001f,"held beam tracks current rendered hands");
        var end=line.GetPosition(1);
        Check(line.enabled&&spells.Effects.Audio.Beam>0,"one visible beam and sustained audio");
        Shot("HeldBeam",new Vector3(4,2.4f,-8),new Vector3(0,1.12f,-3.6f),42);
        view.ResetView(0,9);
        for(int i=0;i<3;i++)yield return null;
        Check(flash==Member<SpellFlash>(spells.Effects,"sustained")&&Distance(end,line.GetPosition(1))>.3f,"same line follows aim");
        view.ResetView(0,0);
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position=new Vector3(0,1.5f,-2);
        wall.transform.localScale=new Vector3(5,3,.2f);
        Physics.SyncTransforms();
        int hits=target.Hits;
        for(int i=0;i<17;i++)yield return null;
        Check(target.Hits==hits&&line.GetPosition(1).magnitude<end.magnitude-2,"first obstacle shortens beam and shields target");
        Fire(false);
        yield return null;
        Check(!spells.Channeling&&!line.gameObject.activeInHierarchy&&spells.Effects.Audio.Beam==0&&!walker.CastFrame(out _),"release stops light, pose and sound");
        wall.SetActive(false);
        for(int i=0;i<10;i++)yield return null;
        Check(target.Hits==hits,"no deferred beam damage");
        void Select(string body)=>Equip(AbilityExamples.Make(body,"","active","function on_cast() "+body+" end",Aspect.Sun));
        Select("cast_motion('Aim') channel_beam(.15,'Sun',.5)");
        InputSystem.QueueStateEvent(pad,new GamepadState{rightTrigger=1});caster.Queue(book.Current,true);
        for(int i=0;i<5;i++)yield return null;
        Check(spells.Channeling&&Pose(MotionId.Aim),"trigger and explicit Aim override");
        for(int i=0;i<20;i++)yield return null;
        Check(!spells.Channeling&&target.Hits==hits+2,"time limit while held, no automatic recast");
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        Select("channel_beam(.12,'Sun',3)");
        var heading=walker.transform.rotation;
        view.ResetView(0,heading.eulerAngles.y+180);
        InputSystem.QueueStateEvent(trialKeys,new KeyboardState(Key.LeftAlt));
        Fire(true);caster.Queue(book.Current,true);
        for(int i=0;i<3;i++)yield return null;
        Check(spells.Channeling,"new beam started");
        Check(view.Observing&&Quaternion.Angle(heading,walker.transform.rotation)<1&&
            Dot(caster.AimDirection,walker.transform.forward)>.9f,"observing a sustained beam preserves facing");
        InputSystem.QueueStateEvent(trialKeys,new KeyboardState());
        view.ResetView(0,0);
        book.EndPreview();
        yield return null;
        Check(!spells.Channeling&&!line.gameObject.activeInHierarchy,"changing selection cancels beam");
        Fire(false);
        for(int i=0;i<7;i++)yield return null;
        Select("cast_motion('Roll')");
        var from=walker.transform.position;
        caster.Queue(book.Current,true);
        for(int i=0;i<9;i++)yield return null;
        Check(Pose(MotionId.Roll)&&!walker.Evading&&Distance(from,walker.transform.position)<.1f,"visual Roll gives neither movement nor invulnerability");
        for(int i=0;i<25;i++)yield return null;
        Check(!walker.CastFrame(out _),"one-shot pose returns to locomotion");
        walker.Vitals.Refill();
        var drink=FrostPotion();
        walker.Vitals.Damage(45);
        Equip(drink);
        Check(drink.permit.presentation.Clip.action==MotionId.Drink&&
              Mathf.Abs(drink.permit.presentation.Duration-1)<.05f,"drink synced to 0.45s");
        caster.Queue(drink,true);
        bool frames=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-frames")>=0;
        for(int i=0;i<13;i++){yield return null;if(frames)CaptureDrink(i);}
        Check(walker.Vitals.Health==55,"potion waits for contact before healing");
        Check(Pose(MotionId.Drink),"legacy potion triggers Drink");
        var bottle=spells.transform.Find("Lua assembly/Part 0");
        var hands=walker.GetComponentInChildren<LocomotionAnimator>(true).Joints;
        var center=(hands.At(RigSocket.LeftHand).position+hands.At(RigSocket.RightHand).position)*.5f;
        Check(bottle&&bottle.gameObject.activeInHierarchy&&
              Distance(bottle.TransformPoint(drink.blueprints[1].bounds.center),center)<.09f,"potion follows both wrists");
        for(int i=13;i<35;i++){yield return null;if(frames)CaptureDrink(i);}
        Check(walker.Vitals.Health==90,"potion heals exactly 35");
        walker.Vitals.Refill();
        Check(!walker.CastFrame(out _)&&!bottle.gameObject.activeInHierarchy,"drink returns to locomotion and releases prop");
        CheckCastAnchors(caster);
        var audio=new SpellAudio(48000){Beam=.15f};
        var block=new float[1024];
        float Level(){
            for(int i=0;i<40;i++)audio.Render(block,2);
            float peak=0;
            foreach(float sample in block)peak=Mathf.Max(peak,Mathf.Abs(sample));
            return peak;
        }
        float sustained=Level();audio.Beam=0;
        Check(sustained>.001f&&Level()<.0001f,$"continuous tone fades out, peak {sustained:F4}");
        InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(pad);InputSystem.RemoveDevice(trialKeys);
    }
}
#endif
