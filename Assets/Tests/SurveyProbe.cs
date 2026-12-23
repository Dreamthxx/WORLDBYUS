#if UNITY_EDITOR
using System;
using Boxsand;
using Boxsand.Frontier;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        // A real sight line down the rift can reach below Y=0 before the
        // atlas opens. Compare the observations themselves while paused.
        System.Collections.Generic.Dictionary<Vector3Int,Survey.Sample> mapSnapshot;
        internal void CaptureAtlas(int step,Action<bool,string> check)
        {
            if(step==0||step==20){
                board=RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);
                GetComponent<UIDocument>().panelSettings.targetTexture=board;
            }
            // The UI panel is rendered after LateUpdate. Clear the capture
            // target one frame before reading it so the previous HUD is gone.
            if(step==5||step==13||step==16||step==24){
                var previous=RenderTexture.active;
                RenderTexture.active=board;GL.Clear(true,true,Color.clear);RenderTexture.active=previous;
            }
            if(step==6){
                var previous=RenderTexture.active;
                RenderTexture.active=board;
                var panel=root.panel;
                var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance;
                panel.GetType().GetMethod("Repaint",flags,null,new[]{typeof(Event)},null)?.Invoke(panel,new object[]{new Event{type=EventType.Repaint}});
                var snap=new Texture2D(board.width,board.height,TextureFormat.RGBA32,false);
                snap.ReadPixels(new Rect(0,0,board.width,board.height),0,0);snap.Apply();
                System.IO.File.WriteAllBytes("Logs/Compass.png",snap.EncodeToPNG());
                Destroy(snap);RenderTexture.active=previous;
                controls.Map(true);
            }
            if(step==10){
                check(controls.Mapping&&caster.Motor.Suspended&&Time.timeScale==0&&!controls.CameraRig.enabled,"atlas pauses casting and input");
                var center=atlas.worldBound.center;
                var movement=new Vector2(40,20);
                var start=atlas.centre;
                using(var down=PointerDownEvent.GetPooled(new Event {type=EventType.MouseDown,button=0,mousePosition=center}))
                    atlas.SendEvent(down);
                using(var move=PointerMoveEvent.GetPooled(new Event {type=EventType.MouseDrag,button=0,mousePosition=center+movement}))
                    atlas.SendEvent(move);
                using(var up=PointerUpEvent.GetPooled(new Event {type=EventType.MouseUp,button=0,mousePosition=center+movement}))
                    atlas.SendEvent(up);
                check((atlas.centre-start-new Vector2(-40,20)/atlas.scale).sqrMagnitude<.001f&&panPointer==-1,"map pointer drag and release");
                MapHome();
                var at=atlas.contentRect.center+new Vector2(128,-99);
                var point=atlas.Metres(at);
                atlas.Zoom(at,1.25f);
                check((point-atlas.Metres(at)).sqrMagnitude<.001f,"zoom anchored to pointer");
                using(var click=PointerDownEvent.GetPooled(new Event {type=EventType.MouseDown,button=1,mousePosition=atlas.LocalToWorld(at)}))
                    atlas.SendEvent(click);
                check(atlas.data.pins.Count==1,"pin added with right click");
                atlas.Pin(at);check(atlas.data.pins.Count==0,"pin removed");
                atlas.Pin(at);
            }
            if(step==14){
                SaveBoard("Atlas");
                mapSnapshot=new();
                atlas.data.Visit(-80,80,-80,90,(p,s)=>mapSnapshot.Add(p,s));
                int originalY=compass.Y;
                SetHeight(1);
                check(atlas.Y==1&&compass.Y==originalY&&originalY!=1,"independent height controls");
            }
            if(step==17){
                SaveBoard("AtlasUnknown");
                bool unchanged=mapSnapshot.Count>0;
                atlas.data.Visit(-80,80,-80,90,(p,s)=>{
                    unchanged&=mapSnapshot.TryGetValue(p,out var before)&&s.Equals(before);
                    mapSnapshot.Remove(p);
                });
                check(unchanged&&mapSnapshot.Count==0,"changing map height leaves all survey observations unchanged");
                mapSnapshot=null;
                MapHome();check(atlas.Y>10,"return to player height");
            }
            if(step==20)controls.Map(true);
            if(step==25){
                check(atlas.Y<0&&Mathf.Abs(atlas.Y-compass.Y)<2,"atlas opens at cave depth");
                SaveBoard("AtlasCave");
            }
            if(step==17||step==25){
                controls.Map(false);
                check(!controls.Mapping&&!caster.Motor.Suspended&&controls.CameraRig.enabled,"resume exploration after atlas");
                GetComponent<UIDocument>().panelSettings.targetTexture=null;
                RenderTexture.ReleaseTemporary(board);
            }
        }
    }
}

public sealed partial class MatterProbe
{
    int atlasTick,caveCapture;
    float firstContrast;
    // Pixel differences across the far bank's leaves and bark, using the
    // exact same camera for both passes. Ignore sky, HUD and walking pose.
    float BankDetail(string suffix)
    {
        var shot=new Texture2D(2,2);
        shot.LoadImage(System.IO.File.ReadAllBytes("Logs/Bank"+suffix+".png"));
        var pixels=shot.GetPixels32();
        long total=0;
        for(int y=260;y<510;y+=2)for(int x=285;x<480;x+=2){
            int k=x+y*shot.width;
            total+=Math.Abs(pixels[k].g-pixels[k+6].g);
        }
        Destroy(shot);
        return total/(125f*98);
    }
    int CountSurvey(Survey survey,out int seen)
    {
        int a=0,b=0;
        survey.Visit(-50,50,-50,65,(p,s)=>{
            if(s.visited)a++;else b++;
        });
        seen=b;return a;
    }
    bool SurveyTest()
    {
        if(atlasTick==0 && (cavern.stream.Pending!=0||!walker.Grounded))return false;
        int t=++atlasTick;
        if(t==1){
            Shot("SurfaceSky",new Vector3(25,38,-6),new Vector3(1,19,27),60);
            Shot("Skyward",new Vector3(6,22,17),new Vector3(1,28,27),64);
            Shot("Zenith",new Vector3(6,22,17),new Vector3(6,32,18),72);
        }
        // Keep camera and exposure fixed while the player scouts the far bank.
        if(t==1||t==279){
            string suffix=t==1?"First":"Explored";
            Shot("Bank"+suffix,new Vector3(9.8f,20.6f,2.25f),new Vector3(3,17,33),47);
            float detail=BankDetail(suffix);
            if(t==1){
                firstContrast=detail;
                Check(RenderSettings.skybox.GetFloat("_Daylight")>.95f,"open sky at meadow height");
            }else Check(detail>firstContrast*1.3f,$"far bank detail {firstContrast:F2} to {detail:F2}");
            Shot("Tree"+suffix,new Vector3(8.3f,19.8f,8.3f),new Vector3(15,18.6f,27),41);
        }
        // Survey both sides of the river on a low flight loop, then return home.
        if(t>=2&&t<=241){
            float a=(t-2)*Mathf.PI/120;
            float z=21-13*Mathf.Cos(a);
            float x=4+10*Mathf.Sin(a)+4*Mathf.Cos(a);
            walker.Relocate(new Vector3(x,18.8f,z));
        }
        if(t==244){walker.Relocate(new Vector3(8.25f,18.12f,8.25f));FindFirstObjectByType<OrbitCamera>().ResetView(10,-5);}
        if(t==286){
            var cam=Camera.main;
            Shot("Returned",cam.transform.position,cam.transform.position+cam.transform.forward*10,cam.fieldOfView);
        }
        if(t>=280&&t<=297)FindFirstObjectByType<SpellWorkshop>().CaptureAtlas(t-280,Check);
        if(t==300){
            var log=cavern.survey;
            int direct=CountSurvey(log,out int seen);
            Check(direct>80&&seen>40,$"survey visited {direct} observed {seen}");
            int hidden=0;
            log.Visit(-50,50,-50,65,(p,s)=>{if(s.y*Boxsand.Frontier.Grid.Step< -15)hidden++;});
            Check(hidden==0,"no deep cave floor revealed from surface");
            int path=log.trail.Count;log.ToggleTrail();
            portal.ToggleWild(testFolder);
            portal.ToggleWild(testFolder);
            log=cavern.survey;
            Check(CountSurvey(log,out int after)==direct && seen==after&&log.trail.Count==path&&path>5&&
                log.pins.Count==1&&!log.showTrail,"survey, trail and pin restored");
            walker.Relocate(new Vector3(-15,18,22));
        }
        if(t>300 && t<410 && walker.transform.position.y< -5)atlasTick=409;
        if(t==410){
            Check(walker.transform.position.y< -5,"descended through the surface rift "+walker.transform.position);
        }
        if(t>=470&&(caveCapture>0||cavern.stream.Pending==0)){
            FindFirstObjectByType<SpellWorkshop>().CaptureAtlas(20+caveCapture++,Check);
            if(caveCapture<6)return false;
            Check(RenderSettings.skybox.GetFloat("_Daylight")<.01f,"underground sky fades to cave mist");
            var camera=Camera.main;
            Shot("CaveLight",camera.transform.position,camera.transform.position+camera.transform.forward*10,58);
            int caves=0;
            cavern.survey.Visit(-45,25,-10,55,(p,s)=>{if(s.y<0)caves++;});
            Check(caves>5 && cavern.survey.mapY<0,"cave exploration updates minimap "+caves);
            portal.ToggleWild(testFolder);
            return true;
        }
        return false;
    }
}
#endif
