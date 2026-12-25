#if UNITY_EDITOR
using System;
using System.IO;
using Boxsand;
using Boxsand.Magic;
using Boxsand.Frontier;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

[DefaultExecutionOrder(-250)]
public sealed class InterfaceProbe:MonoBehaviour
{
    SpellWorkshop ui;
    int frame,timeout;
    void Start(){
        InputSystem.settings=Instantiate(InputSystem.settings);
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        Time.captureFramerate=30;ui=FindFirstObjectByType<SpellWorkshop>();
    }
    void Update(){
        try{
            if(++timeout>1800)throw new Exception("interface timeout "+frame);
            if(ui.CheckInterface(frame))frame++;
        }catch(Exception e){Debug.LogException(e);enabled=false;UnityEditor.EditorApplication.Exit(1);}
    }
}

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        int simulatedRequests;
        SpellRecipe beforeFailure;
        Vector3 startPilot,startBody;
        Keyboard simulated;
        Mouse wheel;
        int initialSlot;
        RenderTexture fullPanel;
        internal bool CheckInterface(int t){
            void Check(bool ok,string msg){
                if(!ok)throw new Exception("ABILITY_CHECK failed "+msg);
                Debug.Log("ABILITY_CHECK "+msg);
            }
            var motor=caster.Motor;
            void Run(SpellRecipe s){
                motor.Vitals.Refill();
                AbilityTrial.Run(s).Approve(s);
                Check(world.CastScript(s,motor.transform.position+Vector3.up,Vector3.forward,Vector3.forward*8,1),s.title);
            }
            void ClearFrame(){
                var prev=RenderTexture.active;RenderTexture.active=board;
                GL.Clear(true,true,Color.clear);RenderTexture.active=prev;
            }
            void Snap(string name)=>SaveBoard(name,true);
            if(t is 49 or 55 or 64 or 79 or 88 or 97 or 109 or 117 or 129)ClearFrame();
            void ChangeSize(int w,int h){
                var oldPanel=board;
                fullPanel??=board;
                board=w==0?fullPanel:RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
                GetComponent<UIDocument>().panelSettings.targetTexture=board;
                if(oldPanel!=fullPanel)RenderTexture.ReleaseTemporary(oldPanel);
            }
            if(t==46)ChangeSize(1280,720);
            if(t==50||t==56){
                Snap(t==50?"Wide":"Classic");
                Check(chart.worldBound.height>150&&request.worldBound.xMin>collection.worldBound.xMax&&
                      forge.worldBound.Contains(generate.worldBound.center)&&price.worldBound.xMin>=abilityName.worldBound.xMax-1,
                      $"workshop layout {board.width}x{board.height}");
                if(t==50)ChangeSize(1024,768);
                else ChangeSize(0,0);
            }
            if(t==43)Check(editor.style.opacity.value>0&&editor.style.opacity.value<1,"open transition while paused");
            if(t==60){
                request.SetValueWithoutNotify("화염을 앞으로 발사해 줘");
                request.Focus();request.SelectRange(request.value.Length,request.value.Length);
            }
            if(t==65){
                Snap("Caret");
                Check(request.parent.ClassListContains("writing"),"prompt focus");
                request.Blur();request.SetValueWithoutNotify("");
            }
            if(t==66){
                apiKey.value="offline-ui-test";
                Check(provider.text.Contains("GPT-6 Luna"),"default Luna provider");
                SelectModel(1);
                Check(provider.text.Contains("GPT-6.1 Terra")&&settingsModels.Q<Button>("gpt-6.1-terra").ClassListContains("selected"),"Terra selection");
                SelectModel(2);
                Check(provider.text.Contains("GPT-6.1 Sol")&&workshopModels.Q<Button>("gpt-6.1-sol").ClassListContains("selected"),"Sol selection");
                apiKey.GetFirstAncestorOfType<Foldout>().value=true;
            }
            if(t==70)root.Q<ScrollView>("abilityDetail").ScrollTo(workshopModels);
            if(t==77){
                Check(workshopModels.worldBound.width>130,"workshop model choices visible");
                Snap("Providers");
                apiKey.GetFirstAncestorOfType<Foldout>().value=false;
                SelectModel(0);apiKey.value="";
            }
            if(t==79){chartStart=Time.unscaledTime-.72f;RenderPage();}
            if(t==2){
                var shot=AbilityExamples.Make("조준","전방 연속 발사","active",
                    @"function on_cast()
 local function fire()
  local x,y,z=muzzle()
  local a,b,c=forward()
  bolt(x,y,z,a,b,c,30,0.12,1,'Fire')
 end
 fire()
 after(0.05,fire)
end",Aspect.Fire);
                var live=new LuaCast(shot,world,1);
                var cam=caster.View.transform;var start=cam.rotation;
                caster.Aim();var first=(caster.AbilityAim-caster.Muzzle).normalized;
                live.Begin(caster.Muzzle,first,caster.AbilityAim);
                cam.rotation=Quaternion.Euler(0,95,0)*start;caster.Aim();
                live.offset=new Vector3(512,0,-384);live.Advance();
                Check(world.CheckRetarget(live,first,caster.Muzzle,caster.AbilityAim),"live aim and shifted origin");
                live.Close();world.Clear();cam.rotation=start;caster.Aim();
            }
            if(t==3){
                board=RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);
                GetComponent<UIDocument>().panelSettings.targetTexture=board;
                foreach(var original in book.Saved){
                    var s=book.Playable(original);
                    if(s==original)continue;
                    var trial=AbilityTrial.Run(s);
                    AbilityGenerator.VerifyIntent(s.prompt,s,trial.result);
                    Check(original.lua!=s.lua&&original.key==s.key,"legacy playback "+s.title);
                }
                gate.ToggleDuel();
            }
            if(t==6){
                Run(AbilityExamples.Make("pilot","적 조종","active",
                    "function on_cast() local h=mobile_target(0,0,0,16) if h then possess(h,8) end end",Aspect.Void));
                Check(motor.Piloting,"input acquired");
                startPilot=gate.Opponent.transform.position;startBody=motor.transform.position;
                simulated=InputSystem.AddDevice<Keyboard>();
                InputSystem.EnableDevice(simulated);
            }
            if(t>=6&&t<23){
                // Headless editors route queued keyboard events to the editor.
                InputSystem.QueueStateEvent(simulated,new KeyboardState(Key.D));
                if(t==9)Debug.Log($"ABILITY_CHECK keyboard {simulated.enabled} {simulated.dKey.isPressed} {motor.MoveInput} {gate.Opponent.Move}");
            }
            if(t==23){
                Check((gate.Opponent.transform.position-startPilot).magnitude>1&&
                    (motor.transform.position-startBody).magnitude<.3f,$"movement routed to goblin {motor.MoveInput} {simulated.dKey.isPressed} {gate.Opponent.transform.position-startPilot} {motor.transform.position-startBody} {motor.Piloting} {Time.deltaTime}");
                InputSystem.QueueStateEvent(simulated,new KeyboardState(Key.F));
            }
            if(t==25){
                Check(!motor.Piloting,"release with F");
                InputSystem.RemoveDevice(simulated);
                gate.ToggleDuel();world.Clear();
                var spin=AbilityExamples.Veil();
                spin.lua=@"function design()
 model(1)
 block(0,'wood',0,0.8,0,2,0.15,0.15)
end
"+spin.lua.Replace("local dx,dy,dz=forward()",@"local art=figure(cx,cy,cz,1,3,0)
 follow(art,decoy,0,0,0)
 local dx,dy,dz=forward()");
                Run(spin);
            }
            if(t==41){
                Check(Mathf.Abs(motor.SpellYaw)>1&&world.Placements[0].hull.transform.localEulerAngles.y>1,"self and construct turn");
                var pivot=world.transform.Find("Lua assembly/Part 0");
                Check(pivot&&pivot.localEulerAngles.y>1&&!world.Placements[0].hull.enabled,"authored decoy model turns");
                world.Clear();Check(motor.SpellYaw==0,"reset yaw");
                controls.Edit(true);OpenDesignSample();
            }
            if(t==80){
                if(trialView==null)throw new Exception(statusLine.text);
                apiKey.value="offline-ui-test";
                Check(provider.text.Contains("GPT-6 Luna"),"Luna provider label");
                apiKey.value="";
                Check(provider.text.Contains("Qwen3"),"clearing key restores local provider");
                Snap("Theatre");
                if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-frames")>=0){
                    var ui=board;
                    board=modelTexture;
                    for(int f=0;f<55;f++){
                        chartStart=Time.unscaledTime-f/15f;
                        RenderPage();SaveBoard("PreviewMotion"+f.ToString("D2"));
                    }
                    board=ui;
                }
                var wide=AbilityExamples.Make("높이 시험","검사","active",
                    "function on_cast() local h=shape(0,12,0,'box',1,2,1,'Wind',2,0) move(h,8,15,3) resize(h,3,4,3) end",Aspect.Wind);
                var demo=AbilityTrial.Run(wide);demo.Approve(wide);
                theatre.Select(wide,demo);theatre.Render(modelCamera,.2f);
                foreach(var point in new[]{Vector3.zero,Vector3.forward*8,new Vector3(8,17,3),new Vector3(6.5f,13,1.5f)}){
                    var uv=modelCamera.WorldToViewportPoint(point);
                    if(uv.x<.02f||uv.x>.98f||uv.y<.02f||uv.y>.98f||uv.z<=0)throw new Exception("stage cropping "+point);
                }
                Check(modelImage.scaleMode==ScaleMode.ScaleToFit,"cast frame includes moved and resized props");
                foreach(var sample in new[]{AbilityExamples.Scout(),AbilityExamples.Crawler(),AbilityExamples.Artillery(),AbilityExamples.Mirror()}){
                    var trial=AbilityTrial.Run(sample);
                    trial.Approve(sample);
                    theatre.Select(sample,trial);theatre.Render(modelCamera,2.05f);
                    var overlay=board;board=modelTexture;
                    try{SaveBoard(sample.lua==AbilityExamples.MirrorCode?"Mirror":sample.lua==AbilityExamples.CrawlerCode?"TankStage":trial.result.skins>0?"ScoutStage":"GunStage");}
                    finally{board=overlay;}
                }
                int total=world.Launched;
                foreach(var s in book.Examples){
                    SelectDesign(s);
                    foreach(float age in new[]{.13f,.68f,1.32f}){chartStart=Time.unscaledTime-age;RenderPage();}
                }
                Check(world.Launched==total&&world.Active==0,"rune previews isolated "+book.Examples.Count);
                Check(!repair.value,"extra request off by default");
                apiKey.value="offline-ui-test";
                probeResponse=input=>{
                    simulatedRequests++;
                    return "-- 바람 고리 | 주변을 타격합니다 | active | Wind\nfunction on_cast() strike(0,0,0,5,'Wind') end";
                };
                beforeFailure=design;
                request.value="주변을 타격해 줘";
                Generate(false);
            }
            if(t==81){
                if(job!=null)return false;
                Check(simulatedRequests==1&&failedPrompt!=null&&failureReason.text.Contains("strike")&&statusLine.text.Contains("API 요청 1회"),
                      "failed draft saved after one request "+statusLine.text);
                Check(beforeFailure==design&&!saveAbility.enabledSelf&&!testAbility.enabledSelf,"failure keeps original separate");
            }
            if(t==86){
                Check(root.Q("abilityDetail").worldBound.Contains(fixOnce.worldBound.center),"draft actions visible");
                Snap("Draft");
                failedCode.value=failedCode.value.Replace("0,5,'Wind'","0,3,'Wind'");
                Generate(false,recover:true);
            }
            if(t==87){
                if(job!=null)return false;
                Check(simulatedRequests==1&&failedPrompt==null&&design.Approved&&design.title=="바람 고리","offline edit and validation "+statusLine.text);
                repair.value=true;
                probeResponse=input=>{
                    simulatedRequests++;
                    return input.Contains("Validation:")?"-- 은신 | 은신합니다 | active | Void\nfunction on_cast() guard(1,1) end":"-- 잘못된 응답";
                };
                request.value="은신";Generate(false);
            }
            if(t==88){
                if(job!=null)return false;
                Check(simulatedRequests==3&&failureReason.text.Contains("응답 형식")&&failureReason.text.Contains("요청 일치"),"opt-in retry shows both errors");
                Generate(false,recover:true,paidFix:true);
            }
            if(t==89){
                if(job!=null)return false;
                Check(simulatedRequests==4&&failedPrompt!=null,"manual fix limited to one request");
                probeResponse=null;repair.value=false;apiKey.value="";
                ClearFailure();
                controls.Edit(false);controls.Help(true);
            }
            if(t==91)Check(!editor.enabledInHierarchy&&editor.style.opacity.value>0&&editor.style.opacity.value<1,"close transition blocks input");
            if(t==98){
                Check(editor.style.display.value==DisplayStyle.None,"workshop fully closed");
                var rail=root.Q(className:"switchTrack");
                Check(rail.worldBound.width>30&&rail.worldBound.height>16&&root.Q("sheet").worldBound.Contains(rail.worldBound.center),"settings switch visible");
                Check(settingsModels.worldBound.xMax<=root.Q("resume").worldBound.xMin+1&&
                    settingsModels.worldBound.xMin>root.Q("sheet").Q<Label>().worldBound.xMax,"settings model choices fit");
                Snap("Options");controls.Edit(false);
                library=new WorldLibrary(Path.GetFullPath("Logs/UI-"+Guid.NewGuid().ToString("N")));
                library.Create("강 너머의 초원",1957);library.Create("안개 숲",27183);
                controls.WorldKey();seedField.value="1957";
            }
            if(t==107){Snap("Realms");LoadWorld(library.Scan(out _)[0]);}
            if(t==108&&(controls.ChoosingWorld||!motor.Grounded||!gate.expedition.survey.SweepComplete)){
                System.Threading.Thread.Sleep(4);return false;
            }
            if(t==111){
                initialSlot=book.Slot;
                wheel=InputSystem.AddDevice<Mouse>();InputSystem.EnableDevice(wheel);
                InputSystem.QueueStateEvent(wheel,new MouseState{scroll=Vector2.down*120});
            }
            if(t==114){
                Check(book.Slot==(initialSlot+1)%5&&equipped.text.StartsWith(book.Current.title)&&equippedText.text.Length>0&&
                      slotCard.resolvedStyle.display==DisplayStyle.Flex,"mouse wheel changes name and description");
                InputSystem.QueueStateEvent(wheel,new MouseState{scroll=Vector2.up*120});
            }
            if(t==117){
                Check(book.Slot==initialSlot&&equipped.text.StartsWith(book.Current.title)&&
                      (!book.Current.Scripted||string.IsNullOrEmpty(book.Current.description)||equippedText.text==book.Current.description),
                      "reverse wheel restores skill tooltip");
                InputSystem.RemoveDevice(wheel);
            }
            if(t==119){
                var view=caster.View;
                var rt=RenderTexture.GetTemporary(1440,900,24);
                view.targetTexture=rt;view.Render();view.targetTexture=null;
                var overlay=board;board=rt;SaveBoard("Field");board=overlay;
                RenderTexture.ReleaseTemporary(rt);
                Snap("PlayUI");controls.ToggleReadouts();}
            if(t==127){Snap("DebugUI");
                Check(stats.worldBound.yMin>=resourceDetails.worldBound.yMax,"F3 rows do not overlap");
                Check(history.resolvedStyle.display==DisplayStyle.Flex,"F3 details");controls.ToggleReadouts();controls.Map(true);}
            if(t==139){
                Snap("Cartography");controls.Map(false);gate.LeaveWorld();
                GetComponent<UIDocument>().panelSettings.targetTexture=null;RenderTexture.ReleaseTemporary(board);
                Debug.Log("ABILITY_CHECK interface passed");UnityEditor.EditorApplication.Exit(0);
            }
            return true;
        }
    }
}
namespace Boxsand.Magic
{
    public sealed partial class SpellWorld
    {
        internal bool CheckRetarget(LuaCast owner,Vector3 initial,Vector3 muzzle,Vector3 aim){
            var b=Owned(owner,2);
            return b&&(b.Position-muzzle).sqrMagnitude<.00001f&&Vector3.Dot(initial,b.direction)<.8f&&
                Vector3.Dot((aim-muzzle).normalized,b.direction)>.999f;
        }
    }
}
#endif
