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
        VisualElement iconSample;
        float stepStart,wrappedHeight,toolYaw;
        int simulatedRequests;
        SpellRecipe beforeFailure;
        Vector3 startPilot,startBody;
        IEntityController nativeDriver;
        EntityVitals nativeVitals;
        Keyboard simulated;
        Mouse wheel;
        int initialSlot;
        bool loadingCaptured;
        RenderTexture fullPanel;
        WorldLibrary savedWorlds;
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
            void RenderBackdrop(){
                var view=caster.View;
                var previous=view.targetTexture;
                view.targetTexture=board;
                try{view.Render();}finally{view.targetTexture=previous;}
            }
            void CheckWrap(Label label){
                var area=label.contentRect;
                var measured=label.MeasureTextSize(label.text,area.width,VisualElement.MeasureMode.Exactly,0,VisualElement.MeasureMode.Undefined);
                Check(area.height+1>=measured.y&&area.height>label.resolvedStyle.fontSize*1.8f,
                      $"wrapped {label.name} fits {area} measured {measured}");
            }
            if(t is 49 or 55 or 64 or 79 or 88 or 97 or 101 or 106 or 109 or 117 or 126 or 133)ClearFrame();
            void ChangeSize(int w,int h){
                var oldPanel=board;
                fullPanel??=board;
                board=w==0?fullPanel:RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
                GetComponent<UIDocument>().panelSettings.targetTexture=board;
                if(oldPanel!=fullPanel)RenderTexture.ReleaseTemporary(oldPanel);
            }
            if(t==28){
                iconSample=Box(root.Q("interface"),"horizontal");
                iconSample.style.position=Position.Absolute;
                iconSample.style.backgroundColor=(Color)new Color32(28,43,51,255);
                iconSample.style.paddingTop=iconSample.style.paddingBottom=14;
                void Icon(string name,Color32 color,int size=96){
                    var cell=new VisualElement();
                    cell.style.width=cell.style.height=size;
                    cell.style.marginLeft=cell.style.marginRight=12;
                    cell.generateVisualContent+=ctx=>{
                        var pen=new SkillArt(ctx.painter2D,size,color);
                        if(name==null)pen.Paint(VectorMark.Read(AbilityCompatibility.StoneGlyph));
                        else pen.Paint(name);
                    };
                    iconSample.Add(cell);
                }
                Icon("potion",new Color32(94,204,186,255));Icon("tank",new Color32(213,141,76,255));
                Icon("comet",new Color32(237,125,79,255));Icon("vortex",new Color32(181,145,221,255));
                Icon("leap",new Color32(113,196,229,255));
                foreach(int size in new[]{96,33,25})Icon(null,new Color32(113,196,229,255),size);
            }
            if(t==32){SaveBoard("IconSample");iconSample.RemoveFromHierarchy();iconSample=null;}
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
                    if(!s.Scripted||s==original&&Array.IndexOf(System.Environment.GetCommandLineArgs(),"-reviewSkills")<0)continue;
                    var trial=AbilityTrial.Run(s);
                    var r=trial.result;
                    string symbol=VectorMark.Read(s.lua)!=null?"vector":SpellGlyph.Illustration(s,out _);
                    string pose=r.Ran(Op.CastMotion)?"explicit":r.presentation.speed>0?r.presentation.Clip.key:
                        r.throwsOnCast?"throw":r.Ran(Op.ChannelBeam)?"channel":"control";
                    Debug.Log($"SKILL_REVIEW {s.title} {symbol} {pose} height={r.liftHeight:F2}");
                    if(s==original)continue;
                    AbilityGenerator.VerifyIntent(s.prompt,s,trial.result);
                    Check((original.lua!=s.lua||original.description!=s.description)&&original.key==s.key,"legacy playback "+s.title);
                }
                gate.ToggleDuel();
            }
            if(t==6){
                nativeDriver=gate.Opponent.Controller;
                nativeVitals=gate.Opponent.Vitals;
                Run(AbilityExamples.Make("pilot","적 조종","active",
                    "function on_cast() local h=mobile_target(0,0,0,16) if h then possess(h,8) end end",Aspect.Void));
                Check(motor.Piloting&&ReferenceEquals(gate.Opponent.Controller,motor.InputDriver),"input acquired");
                startPilot=gate.Opponent.transform.position;startBody=motor.transform.position;
                simulated=InputSystem.AddDevice<Keyboard>();
                InputSystem.EnableDevice(simulated);
            }
            if(t>=6&&t<23){
                // Headless editors route queued keyboard events to the editor.
                InputSystem.QueueStateEvent(simulated,new KeyboardState(Key.D));
                if(t==9)Debug.Log($"ABILITY_CHECK keyboard {simulated.enabled} {simulated.dKey.isPressed} {motor.InputDriver.Read().direction} {gate.Opponent.Move}");
            }
            if(t==23){
                Check((gate.Opponent.transform.position-startPilot).magnitude>1&&
                    (motor.transform.position-startBody).magnitude<.3f,$"movement routed to goblin {motor.InputDriver.Read().direction} {simulated.dKey.isPressed} {gate.Opponent.transform.position-startPilot} {motor.transform.position-startBody} {motor.Piloting} {Time.deltaTime}");
                InputSystem.QueueStateEvent(simulated,new KeyboardState(Key.F));
            }
            if(t==25){
                Check(!motor.Piloting&&gate.Opponent.Controller==nativeDriver&&nativeDriver!=null&&
                    ReferenceEquals(gate.Opponent.Vitals,nativeVitals),"release with F restores AI and preserves vitals");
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
                foreach(var sample in new[]{AbilityExamples.Scout(),AbilityExamples.Crawler(),AbilityExamples.Artillery(),AbilityExamples.Mirror(),MatterProbe.FrostPotion()}){
                    var trial=AbilityTrial.Run(sample);
                    trial.Approve(sample);
                    bool potion=trial.result.presentation.speed>0&&trial.result.presentation.Clip.action==MotionId.Drink;
                    theatre.Select(sample,trial);theatre.Render(modelCamera,potion?.45f:2.05f);
                    var overlay=board;board=modelTexture;
                    try{SaveBoard(potion?"PotionStage":sample.lua==AbilityExamples.MirrorCode?"Mirror":sample.lua==AbilityExamples.CrawlerCode?"TankStage":trial.result.skins>0?"ScoutStage":"GunStage");}
                    finally{board=overlay;}
                }
                if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-reviewSkills")>=0){
                    foreach(var item in book.Saved){
                        if(item.title!="추격 궁수"||!item.lua.Contains("function release_arrow()"))continue;
                        if(item.lua.Contains("ty+0.8-y")){
                            var raw=AbilityTrial.Run(item.Clone());
                            Check(!raw.result.singleTargetContact&&raw.result.passHeight>.6f,
                                "original aim above hit centre detected "+raw.result.passHeight.ToString("F2")+"m");
                        }
                        var fixedSkill=book.Playable(item).Clone();
                        var trial=AbilityTrial.Run(fixedSkill);
                        AbilityGenerator.VerifyIntent(fixedSkill.prompt,fixedSkill,trial.result);
                        Check(trial.result.singleTargetContact&&trial.previewSeconds>10&&
                            trial.preview.Exists(m=>m.op==Op.Bolt&&m.cmd.speed>0&&m.time>10)&&
                            trial.preview.Exists(m=>m.op==Op.Remove&&m.cmd.count<0&&m.time>5),"sustained archer hits "+trial.result.projectileHits);
                        trial.Approve(fixedSkill);theatre.Select(fixedSkill,trial);
                        var overlay=board;board=modelTexture;
                        try{
                            int i=0;
                            foreach(float age in new[]{.25f,.73f,.91f,2.5f,6f,11f,.73f}){
                                theatre.Render(modelCamera,age);SaveBoard("ArcherStage"+i++);
                            }
                            if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-frames")>=0)
                                for(int f=0;f<60;f++){theatre.Render(modelCamera,f/20f);SaveBoard("ArcherFrame"+f.ToString("D2"));}
                        }finally{board=overlay;}
                    }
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
                Generate(false,recover:true,paidFix:true);
            }
            if(t==87){
                if(job!=null)return false;
                Check(simulatedRequests==1&&failedPrompt==null&&design.Approved&&design.title=="바람 고리","free validation before paid repair "+statusLine.text);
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
                Snap("Options");
                PressTool("openTools");
            }
            if(t==102){
                Check(!controls.HelpOpen&&Time.timeScale==1&&controls.CameraRig.enabled&&!motor.Suspended&&toolsOpen,
                    "floating tools keep simulation and camera running");
                Check(!tank.enabledSelf&&!experiments.enabledSelf,"terrain tools gated");
                PressTool("displayTab");
            }
            if(t==104){
                var before=motor.transform.position;
                travelInput.value="0 NaN 1";PressTool("goPosition");
                Check(motor.transform.position==before,"reject invalid developer coordinates");
                travelInput.value="X 1 Y 1 Z -4";PressTool("goPosition");
                Check((motor.transform.position-new Vector3(1,1,-4)).magnitude<.01f,"developer coordinate teleport");
                motor.Relocate(before);
                PressTool("diagnostics");
                Check(controls.Diagnostics&&!controls.Readouts,"diagnostics independent from F3");
                bool oldOutline=controls.Outlines;
                PressTool("outline");
                Check(oldOutline!=controls.Outlines,"outline toggle");
                PressTool("outline");
                PressTool("closeTools");
                Check(!toolsOpen&&!controls.CameraRig.ToolsOpen,"close floating panel");
                library=new WorldLibrary(Path.GetFullPath("Logs/UI-"+Guid.NewGuid().ToString("N")));
                var fresh=library.Create("강 너머의 초원",1957);
                Check(File.ReadAllText(Path.Combine(fresh.folder,"world.json")).Contains("\"descent\""),"new world stores descent mode");
                var oldWorld=library.Create("안개 숲",27183);
                File.WriteAllText(Path.Combine(oldWorld.folder,"world.json"),
                    "{\"version\":7,\"name\":\"안개 숲\",\"seed\":27183}");
                Check(library.Scan(out int skipped).Count==2&&skipped==0,"world without mode remains accessible");
                controls.Worlds(true);seedField.value="1957";
            }
            if(t==107){Snap("Realms");LoadWorld(library.Scan(out _)[0]);}
            if(t==108&&(controls.ChoosingWorld||!motor.Grounded||!gate.expedition.survey.SweepComplete)){
                System.Threading.Thread.Sleep(4);return false;
            }
            if(t==108){
                SetTools(true);ShowSquads(false);
                var feet=motor.transform.position;
                var p=feet+WorldOffset;
                travelInput.value=FormattableString.Invariant($"{p.x}, {p.y+4}, {p.z}");
                TravelTo(false);
                Check(Mathf.Abs(motor.transform.position.y-feet.y-4)<.02f,"world coordinate input");
                TravelTo(true);
                Check(Mathf.Abs(motor.transform.position.y-feet.y)<1&&travelHint.text.Contains("이동 완료"),"developer surface lookup");
                SetTools(false);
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
                Check(monitor.resolvedStyle.display==DisplayStyle.Flex&&history.resolvedStyle.display==DisplayStyle.Flex&&
                    stats.text.Contains("시드")&&resourceDetails.text.Contains("기력")&&resourceDetails.text.Contains("마나")&&fps.text.EndsWith(" FPS")&&
                    stats.worldBound.yMin>=resourceDetails.worldBound.yMax,"diagnostics include resources, world, history and FPS");
                controls.Diagnostics=false;controls.ToggleReadouts();
                notice.style.maxWidth=slotCard.style.maxWidth=285;
                equippedText.text=AbilityExamples.Crawler().description;
            }
            // Backdrop rendering may outlast the real-time notice on a cold shader cache.
            if(t>=119&&t<=121)world.Inform(equippedText.text);
            if(t==121)RenderBackdrop();
            if(t==122){
                SaveBoard("GlassNarrowHint");
                CheckWrap(notice);CheckWrap(equippedText);
                Check(notice.contentRect.height>55&&slotCard.worldBound.Contains(equippedText.worldBound.max),
                      "narrow vehicle hint and skill card expand");
                notice.style.maxWidth=slotCard.style.maxWidth=StyleKeyword.Null;
                SelectSlot();
            }
            if(t>=122&&t<=124)world.Inform(AbilityExamples.Crawler().description+" 주변 지형을 확인한 뒤 이동하세요. 전차에서 내리면 원래 시점으로 돌아옵니다.");
            if(t==124)RenderBackdrop();
            if(t==125){
                var vitalsStyle=root.Q("vitals").resolvedStyle;
                Check(vitalsStyle.borderTopWidth>0&&vitalsStyle.borderTopWidth==slotCard.resolvedStyle.borderTopWidth&&
                      Mathf.Abs(vitalsStyle.borderTopColor.a-.65f)<.01f&&Mathf.Abs(vitalsStyle.backgroundColor.a-.38f)<.01f,
                      $"white resource glass keeps its rim ({vitalsStyle.borderTopWidth}px)");
                Check(Mathf.Abs(slotCard.resolvedStyle.backgroundColor.a-.44f)<.01f&&
                      equippedText.resolvedStyle.color.a>.99f,"translucent skill background and opaque text");
                var bag=root.Q("items");
                Check(bag.childCount==3&&bag.worldBound.xMin>root.Q("slots").worldBound.xMax&&
                      bag.worldBound.xMax<hud.worldBound.xMax&&bag.worldBound.yMin>hud.worldBound.height*.8f&&
                      manaFill.worldBound.width>0&&staminaFill.worldBound.xMax<manaFill.worldBound.xMin,
                      "three inventory slots right of spells, stamina and mana visible");
                SaveBoard("PlayerVitals");
                wrappedHeight=notice.contentRect.height;
                CheckWrap(notice);
                Check(notice.worldBound.yMax<hud.worldBound.center.y,"control hint clears reticle");
            }
            if(t==125||t==126)world.Inform("F  하차");
            if(t==127){Snap("PlayUI");
                Check(notice.contentRect.height<wrappedHeight&&notice.contentRect.height>0,"short hint shrinks again");
                Check(coords.text.Contains("°C")&&coords.resolvedStyle.display==DisplayStyle.Flex&&
                    monitor.resolvedStyle.display==DisplayStyle.None&&fps.resolvedStyle.display==DisplayStyle.None,
                    "F3 shows only coordinates and environment");
                controls.ToggleReadouts();
                controls.Edit(true);
                var crawler=AbilityExamples.Crawler();
                foreach(var saved in book.Saved)
                    if(saved.lua==crawler.lua){crawler=book.Playable(saved);break;}
                SelectDesign(crawler);
            }
            if(t==128){
                if(job!=null||editor.resolvedStyle.opacity<1)return false;
                chartStart=Time.unscaledTime-2.05f;RenderPage();
            }
            if(t==130)RenderBackdrop();
            if(t==131){
                SaveBoard("GlassFieldForge");
                Check(places.childCount==5&&places[0].worldBound.xMax+4<places[1].worldBound.xMin&&
                      forge.resolvedStyle.borderTopWidth==0&&deleteAbility.resolvedStyle.borderTopWidth==0&&
                      (!deleteAbility.visible||deleteAbility.resolvedStyle.display==DisplayStyle.None||deleteAbility.resolvedStyle.backgroundColor.a>.9f),"borderless workshop and separated slots");
                controls.Edit(false);controls.Map(true);
            }
            if(t==139){
                Snap("Cartography");controls.Map(false);gate.LeaveWorld();
                controls.CameraRig.FreeAim=false;
                motor.Relocate(new Vector3(0,.05f,-5.4f));
                controls.CameraRig.ResetView(17,-12);
            }
            if(t==142)controls.Help(true);
            if(t==149)PressTool("openTools");
            if(t==151){
                simulated=InputSystem.AddDevice<Keyboard>();
                InputSystem.EnableDevice(simulated);
                initialSlot=book.Slot;
                travelInput.Focus();
            }
            if(t==152){
                Check(EnteringPosition,"coordinate input focused");
                InputSystem.QueueStateEvent(simulated,new KeyboardState(initialSlot==0?Key.Digit2:Key.Digit1,Key.Space));
            }
            if(t==154){
                Check(motor.InputDriver.Typing&&!motor.InputDriver.JumpHeld&&!motor.InputDriver.Read().jump&&
                    book.Slot==initialSlot,"typing coordinates suppresses jump and slot changes");
                InputSystem.QueueStateEvent(simulated,new KeyboardState());
            }
            if(t==155){
                InputSystem.RemoveDevice(simulated);
                EndPositionInput();CopyPosition();
            }
            if(t==156){
                Check(tools.worldBound.width>200&&tools.worldBound.height>200&&tools.enabledInHierarchy,"tools expanded on reopen");
                ClearFrame();
            }
            if(t==157){
                Snap("ToolsDisplay");
                PressTool("squadTab");
            }
            if(t==160){
                Check(squadPage.resolvedStyle.display==DisplayStyle.Flex&&tools.Q<Button>("warbandWatch").worldBound.width>0,"squad tab");
                PressTool("warbandWatch");
            }
            if(t==163)Check(!controls.HelpOpen&&gate.Goblins.Alive==5&&gate.Goblins.Active[0].Watching,
                    $"warband button spawns a patrol {gate.Goblins.Alive} {gate.Hint}");
            if(t==164){
                Check(tools.worldBound.xMax<root.worldBound.center.x&&tools.worldBound.yMax<=hud.worldBound.yMax&&
                    tools.worldBound.yMin>0&&patrol.enabledSelf&&dismiss.enabledSelf,
                    $"panel clears central aim and refreshes {tools.worldBound} hud={hud.worldBound} center={root.worldBound.center.x} buttons={patrol.enabledSelf}/{dismiss.enabledSelf}");
                ClearFrame();
            }
            if(t==165){
                Snap("DeveloperTools");
                var rt=RenderTexture.GetTemporary(board.width,board.height,24);
                var view=caster.View;
                view.targetTexture=rt;view.Render();view.targetTexture=null;
                var overlay=board;board=rt;SaveBoard("ToolsField");board=overlay;
                RenderTexture.ReleaseTemporary(rt);
            }
            if(t==168)PressTool("togglePatrol");
            if(t==171)Check(!gate.Goblins.Active[0].Watching,"patrol enters combat");
            if(t==173)PressTool("foldTools");
            if(t==177){
                Check(tools.worldBound.height<70&&toolsOpen&&!controls.HelpOpen,"fold to title bar during combat");
                PressTool("foldTools");
            }
            if(t==183)PressTool("dismissPack");
            if(t==186){
                Check(!gate.Practicing,"end practice button");
                PressTool("wolfWatch");
            }
            if(t==187){
                Check(gate.Wolves.Alive==3&&gate.Wolves.Active[0].Watching,"wolf observation button");
                gate.Dismiss();
                PressTool("deerWatch");
                Check(gate.Grazers.Alive==2&&gate.Grazers.Active[0].Species==SpeciesProfile.Deer&&
                    gate.Grazers.Active[0].Member.herd.watching,"deer observation button");
                PressTool("togglePatrol");
                Check(gate.Grazers.Alive==2&&!gate.Grazers.Active[0].Member.herd.watching,"deer alert toggle");
                gate.Dismiss();
                PressTool("rabbitFight");
                Check(gate.Grazers.Alive==2&&gate.Grazers.Active[0].Species==SpeciesProfile.Rabbit&&
                    !gate.Grazers.Active[0].Member.herd.watching,"rabbit alert button");
                gate.Dismiss();
            }
            if(t==188){
                var grip=tools.Q("toolGrip");
                var pt=grip.worldBound.center;
                using(var e=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,button=0,mousePosition=pt}))grip.SendEvent(e);
                using(var e=PointerMoveEvent.GetPooled(new Event{type=EventType.MouseDrag,button=0,mousePosition=pt+new Vector2(2500,-2500)}))grip.SendEvent(e);
                using(var e=PointerUpEvent.GetPooled(new Event{type=EventType.MouseUp,button=0,mousePosition=pt}))grip.SendEvent(e);
            }
            if(t==192){
                Check(Mathf.Abs(tools.worldBound.xMax-hud.worldBound.xMax)<2&&Mathf.Abs(tools.worldBound.yMin-hud.worldBound.yMin)<2,
                    $"drag clamped to screen {tools.worldBound} vs {hud.worldBound}");
                ChangeSize(1024,768);
            }
            if(t==196){
                Check(tools.worldBound.xMax<=hud.worldBound.xMax+1&&tools.worldBound.yMax<=hud.worldBound.yMax+1,
                    "resized tools stay on screen");
                ChangeSize(0,0);
            }
            if(t==198)PressTool("rate1");
            if(t==200)Check(!controls.HelpOpen&&Time.timeScale==.25f,"slow motion");
            if(t==202){
                wheel=InputSystem.AddDevice<Mouse>();InputSystem.EnableDevice(wheel);
                initialSlot=book.Slot;
                var p=tools.worldBound.center-hud.worldBound.min;
                var pixel=new Vector2(p.x*Screen.width/hud.layout.width,(1-p.y/hud.layout.height)*Screen.height);
                InputSystem.QueueStateEvent(wheel,new MouseState{position=pixel,scroll=Vector2.down*120}.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            }
            if(t==204){
                Check(world.PointerBlocked&&!controls.CameraRig.CanFire&&book.Slot==initialSlot,"panel consumes click and wheel");
                InputSystem.QueueStateEvent(wheel,new MouseState{position=Vector2.zero}.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            }
            if(t==206){
                Check(world.PointerBlocked,"press remains captured outside tools");
                InputSystem.QueueStateEvent(wheel,new MouseState{position=Vector2.zero});
            }
            if(t==210){
                Check(!world.PointerBlocked,"world input restored after release");
                toolYaw=controls.CameraRig.MoveYaw;
                InputSystem.QueueStateEvent(wheel,new MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right));
            }
            if(t==211)InputSystem.QueueStateEvent(wheel,new MouseState{delta=Vector2.right*50}.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right));
            if(t==213){
                Check(controls.CameraRig.LookingWithTools&&Mathf.Abs(controls.CameraRig.MoveYaw-toolYaw)>1,"drag rotates camera outside developer panel");
                InputSystem.QueueStateEvent(wheel,new MouseState());
            }
            if(t==215){
                Check(!controls.CameraRig.LookingWithTools,"release returns tool cursor");
                PressTool("toolLook");
                toolYaw=controls.CameraRig.MoveYaw;
                InputSystem.QueueStateEvent(wheel,new MouseState{delta=Vector2.left*50});
            }
            if(t==217){
                Check(controls.CameraRig.ToolLook&&Mathf.Abs(controls.CameraRig.MoveYaw-toolYaw)>1,"developer mouse look while simulation paused");
                simulated=InputSystem.AddDevice<Keyboard>();InputSystem.EnableDevice(simulated);
                InputSystem.QueueStateEvent(simulated,new KeyboardState(Key.Escape));
            }
            if(t==219){
                Check(!controls.CameraRig.LookingWithTools&&toolsOpen&&!controls.InMenu,"Escape returns to tools");
                InputSystem.RemoveDevice(simulated);
                InputSystem.RemoveDevice(wheel);
            }
            if(t==212)PressTool("pauseSimulation");
            if(t==214)Check(controls.Paused&&Time.timeScale==0&&!motor.Suspended,"paused outside menu");
            if(t==222){
                Check(stepFrame.enabledInHierarchy&&tools.resolvedStyle.display==DisplayStyle.Flex,"tools stay open when paused");
                stepStart=Time.time;
                PressTool("stepSimulation");
            }
            if(t==227)Check(controls.Paused&&Time.timeScale==0&&Mathf.Abs(Time.time-stepStart-1f/30)<.001f,
                    $"exactly one simulation step {Time.time-stepStart}");
            if(t==235)PressTool("pauseSimulation");
            if(t==238){
#if UNITY_EDITOR_WIN
                var parent=Path.GetFullPath("Logs/Storage-"+Guid.NewGuid().ToString("N"));
                var current=Path.Combine(parent,"WORLDBYUS");
                Check(GameStorage.Resolve(current)==current,"fresh product data path");
                var legacy=Directory.CreateDirectory(Path.Combine(parent,"boxsand")).FullName;
                Check(GameStorage.Resolve(current)==legacy,"legacy data path retained");
#endif
                Check(!controls.Paused&&Time.timeScale==.25f&&controls.CameraRig.enabled,"resumed at selected speed");
                PressTool("rate0");PressTool("closeTools");
                simulated=InputSystem.AddDevice<Keyboard>();
                InputSystem.EnableDevice(simulated);
                InputSystem.QueueStateEvent(simulated,new KeyboardState(Key.Escape));
            }
            if(t==240){
                InputSystem.QueueStateEvent(simulated,new KeyboardState());
                Check(controls.ScreenMenu==LabControls.Menu.Pause&&Time.timeScale==0&&motor.Suspended&&
                      !controls.CameraRig.enabled&&hud.resolvedStyle.display==DisplayStyle.None,"Esc pauses and hides HUD");
                PressTool("returnTitle");
            }
            if(t is 244 or 274 or 286 or 330 or 340 or 350){
                var settings=root.Q<Button>("titleSettings");
                var quit=root.Q<Button>("quitGame");
                float center=root.worldBound.center.x;
                bool Centered(VisualElement element)=>Mathf.Abs(element.worldBound.center.x-center)<1.5f;
                Check(Centered(titlePage.Q(className:"wordmark"))&&Centered(startGame)&&
                      Mathf.Abs((settings.worldBound.center.x+quit.worldBound.center.x)*.5f-center)<1.5f,
                      $"title alignment {board.width}x{board.height}");
                foreach(var action in new[]{settings,quit})
                    Check(action.worldBound.width>=120&&action.worldBound.height>=38&&
                          action.resolvedStyle.fontSize==root.Q<Button>("resume").resolvedStyle.fontSize&&
                          root.panel.Pick(action.worldBound.center)==action,
                          "utility button size and hit area "+action.name);
            }
            if(t==244){
                var logoFont=wordmark.resolvedStyle.unityFont;
                Check(logoFont&&logoFont.name=="Merienda"&&startGame.resolvedStyle.unityFont!=logoFont,
                      "Merienda only on the wordmark");
                foreach(var button in new[]{startGame,root.Q<Button>("titleSettings"),root.Q<Button>("resume"),createWorld}){
                    var style=button.resolvedStyle;
                    Check(style.borderLeftWidth+style.borderRightWidth+style.borderTopWidth+style.borderBottomWidth==0,
                          "borderless button "+button.name);
                }
                Check(controls.ScreenMenu==LabControls.Menu.Title&&titlePage.resolvedStyle.display==DisplayStyle.Flex&&
                      titlePage.Q("practiceRange")==null&&titlePage.Q("freeWorld")==null&&titlePage.Q("deepRun")==null,
                      "title has a single start route even after saving");
                Check(recent!=null&&continueHint.text=="심층 원정   ·   "+recent.name&&
                      root.panel.Pick(continueHint.worldBound.center)==continueGame&&continueGame.worldBound.yMax<startGame.worldBound.yMin,
                      "resume shows mode and saved name above start");
                SaveBoard("TitleResume");
                PressTool("titleSettings");
            }
            if(t==252){
                Check(controls.HelpOpen&&!openTools.enabledSelf&&!controls.CameraRig.enabled,"title settings without gameplay");
                SaveBoard("GlassSettings");
                PressTool("resume");
            }
            if(t==259)PressTool("startGame");
            if(t==267){
                Check(controls.ChoosingWorld&&Time.timeScale==0,"title opens world browser");
                var vista=worldBook.Q(className:"worldVista");
                var form=worldBook.Q(className:"worldForm");
                var bounds=worldBook.contentRect;
                Check(Vector2.Distance(vista.layout.min,bounds.min)<1.5f&&
                      Mathf.Abs(vista.layout.xMax-bounds.xMax)<1.5f&&
                      Vector2.Distance(worldBook.WorldToLocal(form.worldBound.max),bounds.max)<1.5f&&
                      vista.resolvedStyle.borderTopLeftRadius>0&&vista.resolvedStyle.borderTopRightRadius>0&&
                      form.resolvedStyle.borderBottomRightRadius>0,"world cover and form follow window corners");
                Check(!practiceSelected&&descentMode.ClassListContains("chosen")&&!root.Q<Button>("freeWorld").enabledSelf&&
                      worldList.childCount>0&&form.worldBound.Contains(createWorld.worldBound.center),
                      "descent default, free world locked, latest save available");
                SaveBoard("GlassWorlds");
                CancelWorlds();
                ChangeSize(1632,788);
            }
            if(t==274){
                Check(controls.ScreenMenu==LabControls.Menu.Title&&!controls.ChoosingWorld,"cancel returns to title");
                Check(titlePage.worldBound.height<root.worldBound.height*.68f&&
                      startGame.worldBound.width<root.worldBound.width*.35f,"wide title leaves room for landscape");
                SaveBoard("TitleWide");
                PressTool("continueGame");
                ChangeSize(0,0);
            }
            if(t==275&&controls.ChoosingWorld){
                if(!loadingCaptured&&worldLoading.worldBound.width>0&&worldPanel.resolvedStyle.opacity>.99f){
                    SaveBoard("GlassLoading");loadingCaptured=true;
                }
                return false;
            }
            if(t==277){
                Check(CanMap&&!controls.InMenu&&controls.CameraRig.enabled&&!motor.Suspended,"continue loads and resumes");
                controls.Navigate(LabControls.Menu.Pause);
            }
            if(t==280){
                PressTool("saveGame");
                Check(pauseMessage.text.Contains("완료"),"pause save "+pauseMessage.text);
                PressTool("returnTitle");
                Check(!CanMap&&controls.ScreenMenu==LabControls.Menu.Title,"save and exit world");
                savedWorlds=library;
                library=new WorldLibrary(Path.GetFullPath("Logs/UI-empty-"+Guid.NewGuid().ToString("N")));
                controls.Navigate(LabControls.Menu.Title);
                ChangeSize(1280,720);
            }
            if(t==286){
                Check(recent==null&&continueGame.resolvedStyle.display==DisplayStyle.None&&startGame.enabledInHierarchy&&
                      root.worldBound.Contains(titlePage.worldBound.center),"fresh start without continue");
                Check(root.panel.Pick(startGame.worldBound.center)==startGame,"start click target");
                SaveBoard("TitleFirst");
                PressTool("quitGame");
            }
            if(t==288)PressTool("cancelQuit");
            if(t==289)PressTool("startGame");
            if(t==291){
                seedField.value="invalid";
                PressTool("practiceRange");
                Check(createWorld.enabledSelf&&practiceSelected,"practice bypasses seed input");
                PressTool("deepRun");
                Check(!createWorld.enabledSelf&&!practiceSelected,"descent checks seed");
                PressTool("practiceRange");PressTool("createWorld");
                Check(!controls.InMenu&&!motor.Suspended&&Time.timeScale==1,"practice starts from mode selector");
                ChangeSize(0,0);
            }
            if(t==295){controls.Edit(true);SelectDesign(AbilityExamples.SustainedBeam());}
            if(t==304){
                if(job!=null)return false;
                Check(trialView!=null,"beam preview ready");
                chartStart=Time.unscaledTime-.72f;RenderPage();
            }
            if(t==305||t==315)RenderBackdrop();
            if(t==306){
                SaveBoard("GlassForge");
                controls.Edit(false);
            }
            if(t==311)controls.Navigate(LabControls.Menu.Pause);
            if(t==316){
                SaveBoard("GlassPause");
                PressTool("pauseQuit");
                Check(confirmingExit&&controls.InMenu,"quit needs confirmation");
                MenuBack();
                Check(!confirmingExit&&controls.ScreenMenu==LabControls.Menu.Pause,"cancel quit returns to pause");
            }
            if(t==319){
                PressTool("resumeGame");
                Check(!controls.InMenu&&!motor.Suspended&&Time.timeScale==1,"resume returns to practice");
                InputSystem.RemoveDevice(simulated);
                controls.Navigate(LabControls.Menu.Title);
                ChangeSize(1920,1080);
            }
            if(t==330||t==340){
                var middle=startGame.worldBound;
                Check(middle.yMax<root.Q<Button>("titleSettings").worldBound.yMin,"start above utilities");
                Check(Mathf.Abs(root.worldBound.center.x-middle.center.x)<2&&
                      root.worldBound.Contains(root.Q<Button>("quitGame").worldBound.center)&&
                      titlePage.worldBound.yMin>=0,"centered title "+board.width+"x"+board.height);
                if(t==330){
                    SaveBoard("TitleFull");
                    ChangeSize(2560,1080);
                }else ChangeSize(2560,1440);
            }
            if(t==350){
                Check(root.worldBound.Contains(startGame.worldBound.center)&&
                      root.worldBound.Contains(root.Q<Button>("quitGame").worldBound.center),"title fits 2560x1440");
                ChangeSize(1280,720);
                library=savedWorlds;
                StartTitle();
            }
            if(t>=351&&t<=399&&Array.IndexOf(System.Environment.GetCommandLineArgs(),"-titleFrames")>=0)
                SaveBoard("Intro"+(t-351).ToString("D2"));
            if(t==356){
                Check(Mathf.Abs(wordmark.worldBound.center.y-root.worldBound.center.y)<2&&
                      wordmark.resolvedStyle.opacity>.99f&&titleEmblem.resolvedStyle.opacity==0&&
                      modes.resolvedStyle.opacity==0&&!startGame.enabledInHierarchy,"opening title alone at center");
            }
            if(t==381){
                Check(Time.timeScale==0&&wordmark.worldBound.center.y<root.worldBound.center.y-10&&
                      modes.resolvedStyle.opacity is >0 and <1&&titleEmblem.resolvedStyle.opacity is >0 and <1,
                      "title rises and controls fade in while paused");
            }
            if(t==400){
                Check(modes.resolvedStyle.opacity==1&&titleEmblem.resolvedStyle.opacity==1&&
                      startGame.enabledInHierarchy&&wordmark.worldBound.yMax<continueGame.worldBound.yMin,
                      "opening settles above start");
                PressTool("titleSettings");
            }
            if(t==407)PressTool("resume");
            if(t==415){
                Check(!controls.HelpOpen&&startGame.enabledInHierarchy&&modes.resolvedStyle.opacity==1&&
                      wordmark.worldBound.yMax<continueGame.worldBound.yMin,"settings return skips introduction");
                ChangeSize(0,0);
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
