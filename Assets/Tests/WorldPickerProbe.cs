#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using Boxsand.Frontier;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        int pickerTick,idleScans,idleUploads;
        internal bool ReadoutFrame=>pickerTick==64;
        WorldSlot first,second;
        Vector3 bookmark;
        internal bool ProbeWorldPicker(string folder,Action<bool,string> check)
        {
            int t=++pickerTick;
            if(t==1){
                check(LabControls.FrameLimit(true,false,false)==60&&LabControls.FrameLimit(true,false,true)==30&&
                    LabControls.FrameLimit(true,true,false)==30&&LabControls.FrameLimit(false,false,false)==15,
                    "play, power saving, menu and background frame limits");
                check(ToonEntity.Visible.Any(a=>a.pieces.Count>0&&a.transform.IsChildOf(caster.Motor.transform)),
                    "player uses shared toon rendering");
                library=new WorldLibrary(folder);
                controls.WorldKey();
                check(controls.ChoosingWorld&&!CanMap&&Time.timeScale==0&&caster.Motor.Suspended,"F7 opens picker and pauses");
                check(library.Scan(out _).Any(s=>s.legacy),"legacy surface save listed");
                int previous=int.Parse(seedField.value);
                RollSeed();
                check(ReadSeed(out int next)&&next!=previous,"random seed prefill and reroll");
                seedField.value="2147483648";
                check(!createWorld.enabledSelf,"out of range seed blocked");
                seedField.value="1957";worldName.value="바람이 머무는 숲";
                second=library.Create("강 건너편",1957);
                RefreshWorlds();
                board=RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);
                GetComponent<UIDocument>().panelSettings.targetTexture=board;
            }
            if(t==5||t==10||t==63){
                var old=RenderTexture.active;
                RenderTexture.active=board;GL.Clear(true,true,Color.clear);RenderTexture.active=old;
            }
            if(t==6){
                SaveBoard("WorldPicker");
                ConfirmWorld(second);
            }
            if(t==11){
                SaveBoard("WorldConfirm");
                CancelWorlds();
                check(Directory.Exists(second.folder)&&controls.ChoosingWorld,"cancel delete retains selected world");
                CreateWorld();first=loading;
                check(first.seed==1957&&first.folder!=second.folder,"same seed independent folders");
            }
            if(t==12||t==81){
                if(controls.ChoosingWorld||!caster.Motor.Grounded||gate.expedition.stream.Pending!=0){
                    // Batch mode advances simulated time without waiting for the
                    // asynchronous mesh workers. Yield while either world loads.
                    System.Threading.Thread.Sleep(2);
                    pickerTick--;return false;
                }
                var exp=gate.expedition;
                check(exp.store.map.Seed==1957&&!exp.store.map.Region(0,0).home&&caster.Motor.transform.position.y>13.5f,"procedural dry landing");
                if(t==12){
                    const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                    check(!controls.Readouts && typeof(Expedition).GetField("environmentText",flags).GetValue(exp)==null &&
                        typeof(Expedition).GetField("statsText",flags).GetValue(exp)==null,
                        "F3 off skips environment and profiler text while loading");
                    controls.ToggleReadouts();
                    bookmark=caster.Motor.transform.position;
                    exp.survey.TogglePin(new Vector3Int(50,40,50),.1f);
                }else{
                    check(exp.survey.pins.Count==1&&Vector3.Distance(bookmark,caster.Motor.transform.position)<1,"selected save restored position and pin");
                    controls.WorldKey();controls.WorldKey();
                    var all=library.Scan(out _);
                    ConfirmWorld(all.Single(s=>s.folder==first.folder));
                    DeleteWorld();
                    check(!Directory.Exists(first.folder)&&Directory.Exists(second.folder)&&library.Scan(out _).Count==2,"confirmed deletion only removes selected save");
                    CancelWorlds();
                    library=new WorldLibrary(Application.persistentDataPath);
                    return true;
                }
            }
            if(t==44){
                // The initial sweep uses unscaled seconds, while batch frames can run
                // faster than real time. Measure the same 20 idle frames after it ends.
                if(!gate.expedition.survey.SweepComplete){
                    System.Threading.Thread.Sleep(3);
                    pickerTick--;return false;
                }
                idleScans=gate.expedition.survey.ScanCount;
                idleUploads=gate.expedition.survey.Uploads;
            }
            if(t==64){
                int scans=gate.expedition.survey.ScanCount-idleScans;
                int uploads=gate.expedition.survey.Uploads-idleUploads;
                check(scans<=3&&uploads==0,$"idle survey in 20 frames: {scans} scans, {uploads} uploads");
                SaveBoard("Readouts",true);
                check(stats.text.Contains("시드")&&monitor.resolvedStyle.display==DisplayStyle.Flex&&
                    resourceDetails.resolvedStyle.display==DisplayStyle.Flex&&history.resolvedStyle.display==DisplayStyle.Flex,
                    "F3 shows world stats, resources and spell history together");
                check(fps.text.EndsWith(" FPS")&&coords.text.Contains("Y ")&&coords.text.Contains("°C")&&
                    coords.text.Contains("습도")&&!gate.expedition.Stats.Contains("습도")&&coords.worldBound.yMin>compass.worldBound.yMax&&
                    fps.worldBound.yMax<compass.worldBound.yMin,"F3 readouts clear of minimap "+coords.text);
                controls.ToggleReadouts();
            }
            if(t==65)ShowHelp(true);
            if(t==68){
                var saving=root.Q("settings").Query<Toggle>().ToList().First(v=>v.label.StartsWith("저전력"));
                var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as
                    UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                float native=pipeline.renderScale;
                bool original=controls.LowPower;
                saving.value=!original;
                check(Mathf.Approximately(pipeline.renderScale,LabControls.PowerScale(native,Screen.height))&&
                      Mathf.Approximately(LabControls.PowerScale(1,1080),2f/3f)&&
                      LabControls.PowerScale(1,600)==1&&LabControls.PowerScale(.75f,720)==.75f,
                      "power mode caps high resolution and never upscales");
                check(controls.LowPower!=original&&saving.worldBound.width>0&&
                    root.worldBound.Contains(saving.worldBound.center),"F1 visible power mode toggle updates controller");
                SaveBoard("PowerSettings");
                saving.value=original;
                check(Mathf.Approximately(pipeline.renderScale,native),"native render scale restored");
                ShowHelp(false);
            }
            if(t==70){
                check(fps.resolvedStyle.display==DisplayStyle.None&&coords.resolvedStyle.display==DisplayStyle.None&&
                    monitor.resolvedStyle.display==DisplayStyle.None,"F3 hides all detailed readouts");
                GetComponent<UIDocument>().panelSettings.targetTexture=null;
                RenderTexture.ReleaseTemporary(board);
                controls.WorldKey();controls.WorldKey();
                var slot=library.Scan(out _).Single(s=>s.folder==first.folder);
                check(File.Exists(Path.Combine(slot.folder,"session.bin"))&&!File.Exists(Path.Combine(second.folder,"session.bin")),"world save isolation");
                LoadWorld(slot);
            }
            return false;
        }
    }
}
public sealed partial class MatterProbe
{
    bool checkingWorlds;
    int pickerFrames;
    bool ProbeLibrary()
    {
        if(++pickerFrames>1500)throw new Exception("world picker timeout");
        if(pickerFrames==1){
            var starts=new System.Collections.Generic.HashSet<Vector3>();
            var terrain=new System.Collections.Generic.HashSet<int>();
            int dry=0;
            for(int i=0;i<128;i++){
                int seed=i==0?int.MinValue:i==1?int.MaxValue:unchecked(i*1597334677);
                var map=new Geology(seed);
                var pos=map.Region(0,0).Landing(map,out _);
                starts.Add(pos);
                int signature=0;
                for(int x=-18;x<=18;x+=6)for(int z=-4;z<=32;z+=6){
                    var tile=map.Layer(map.Landscape(x*2,z*2),0);
                    signature=unchecked(signature*31+Mathf.RoundToInt(tile.floor*100));
                }
                terrain.Add(signature);
                var feet=Boxsand.Frontier.Grid.Cell(pos);
                bool clear=true;
                for(int j=-1;j<=4;j++){
                    var cell=map.Natural(feet+Vector3Int.up*j);
                    clear&=!cell.Solid&&!cell.Fluid;
                }
                var baseRock=map.Natural(feet+Vector3Int.down*3);
                if(clear&&baseRock.Solid&&pos.y>14&&baseRock.kind!=Boxsand.Magic.Medium.Wood)dry++;
            }
            Check(terrain.Count==128,$"distinct starting terrain {terrain.Count}/128");
            Check(dry==128&&starts.Count>=120,$"seed starts distinct {starts.Count} dry {dry}/128");
            var a=new Geology(1957);var b=new Geology(1957,true);var c=new Geology(1957);
            var at=a.Region(0,0).Landing(a,out _);
            Check(b.Region(0,0).home&&at==c.Region(0,0).Landing(c,out _),"same seed repeatable across legacy cache switch");
        }
        var picker=FindFirstObjectByType<Boxsand.SpellWorkshop>();
        bool done=picker.ProbeWorldPicker(testFolder,Check);
        if(picker.ReadoutFrame){
            var cam=Camera.main;
            Shot("RandomBank",cam.transform.position,cam.transform.position+cam.transform.forward*10,cam.fieldOfView);
        }
        return done;
    }
}
#endif
