using Boxsand.Frontier;
using UnityEngine;
using UnityEngine.UIElements;
using static Boxsand.Frontier.Grid;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        SurveyMap compass,atlas;
        VisualElement atlasPanel,compassPanel;
        Label fps,coords;
        float elapsed;
        int compassY=int.MinValue;
        string previousEnvironment;
        Vector3Int previousPosition;
        int frames;
        Label compassText,atlasLocation,atlasLevel,atlasCursor,atlasScale;
        SliderInt elevation;
        VisualElement elevationGauge;
        Button trailButton;
        int panPointer=-1;
        Vector2 panPoint;
        internal bool CanMap=>gate&&gate.Exploring;
        void InitAtlas()
        {
            fps=Text(hud,"","fpsReadout");
            coords=Text(hud,"","coordsReadout");
            Display(fps,false);Display(coords,false);
            compassPanel=Box(hud,"compass");
            compassPanel.pickingMode=PickingMode.Ignore;
            compass=new SurveyMap(true){pickingMode=PickingMode.Ignore};
            compass.AddToClassList("roundMap");compassPanel.Add(compass);
            Text(compassPanel,"N","north");
            compassText=Text(compassPanel,"","mapCaption");
            Display(compassPanel,false);

            atlasPanel=Box(root.Q("interface"),"atlasPanel");
            var header=Box(atlasPanel,"horizontal");
            header.AddToClassList("atlasHeader");
            header.Add(new SpellGlyph("target",RuneEtching.Gold,26));
            Text(header,"탐사 지도","title");
            atlasLocation=Text(header,"","minor");Box(header,"spacer");
            Btn(header,"내 위치   Space",MapHome,true);
            Btn(header,"닫기   M",()=>controls.Map(false));
            var body=Box(atlasPanel,"mapBody");
            atlas=new SurveyMap(false);atlas.AddToClassList("atlasChart");body.Add(atlas);
            Text(atlas,"N","north").pickingMode=PickingMode.Ignore;
            var bar=Box(body,"atlasSide");
            Text(bar,"표시 높이","section");
            atlasLevel=Text(bar,"","heading");
            elevation=new SliderInt(-40,40);
            elevation.RegisterValueChangedCallback(e=>SetHeight(e.newValue));
            bar.Add(elevation);elevationGauge=Gauge(elevation);
            var adjust=Box(bar,"horizontal");
            Btn(adjust,"− 1 m",()=>SetHeight(atlas.Y-1));
            Btn(adjust,"＋ 1 m",()=>SetHeight(atlas.Y+1));
            Btn(adjust,"현재 높이",()=>SetHeight(Mathf.RoundToInt(atlas.data.feet.y*Step)));
            Text(bar,"축척","section");
            var zoom=Box(bar,"horizontal");
            Btn(zoom,"−",()=>atlas.Zoom(atlas.contentRect.center,.8f));
            atlasScale=Text(zoom,"","legend");
            Btn(zoom,"＋",()=>atlas.Zoom(atlas.contentRect.center,1.25f));
            trailButton=Btn(bar,"",()=>{atlas.data.ToggleTrail();atlas.Invalidate();});
            trailButton.AddToClassList("trail");
            Text(bar,"탐사 기록","section");
            Key("●   직접 탐사",new Color(.79f,.85f,.61f));
            Key("●   멀리서 관측",new Color(.61f,.74f,.74f));
            Key("◇   내 표식",RuneEtching.Gold);
            Key("○   다른 높이에 있는 내 위치",new Color(.76f,.82f,.84f));
            void Key(string title,Color c){Text(bar,title,"mapKey").style.color=c;}
            Box(bar,"spacer");
            var footer=Box(atlasPanel,"horizontal");footer.AddToClassList("atlasFooter");
            Text(footer,"드래그   이동       휠   확대·축소       Shift + 휠   높이 변경       우클릭   표식 추가·삭제","mapHelp");
            Box(footer,"spacer");
            atlasCursor=Text(footer,"","mapReadout");
            atlas.RegisterCallback<WheelEvent>(e=>{
                if(e.shiftKey)SetHeight(atlas.Y-(int)Mathf.Sign(e.delta.y));
                else atlas.Zoom(e.localMousePosition,e.delta.y>0?.8f:1.25f);
                e.StopPropagation();
            });
            atlas.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button==1){atlas.Pin(e.localPosition);return;}
                if(e.button!=0)return;
                panPointer=e.pointerId;panPoint=e.localPosition;
                atlas.CapturePointer(panPointer);
            });
            atlas.RegisterCallback<PointerMoveEvent>(e=>{
                if(atlas.data==null)return;
                Vector2 point=e.localPosition;
                if(e.pointerId==panPointer){
                    atlas.centre+=atlas.Metres(panPoint)-atlas.Metres(point);
                    atlas.Invalidate();panPoint=point;
                }
                var m=atlas.Metres(point);
                atlasCursor.text=$"커서  X {m.x:0}   Y {atlas.Y}   Z {m.y:0} m";
            });
            atlas.RegisterCallback<PointerUpEvent>(e=>{if(e.pointerId==panPointer)StopPan();});
            atlas.RegisterCallback<PointerCaptureOutEvent>(_=>panPointer=-1);
            atlasPanel.Query<Button>().ForEach(Facet);
            Display(atlasPanel,false);
        }
        void StopPan()
        {
            if(panPointer>=0&&atlas.HasPointerCapture(panPointer))atlas.ReleasePointer(panPointer);
            panPointer=-1;
        }
        void SetHeight(int y)
        {
            atlas.Y=Mathf.Clamp(y,elevation.lowValue,elevation.highValue);
            elevation.SetValueWithoutNotify(atlas.Y);
            elevationGauge?.MarkDirtyRepaint();
            atlasCursor.text="";atlas.Invalidate();
        }
        internal void MapHome()
        {
            atlas.Home();SetHeight(atlas.Y);
        }
        internal void ShowAtlas(bool open)
        {
            if(atlasPanel==null)return;
            atlasMotion.Set(open);
            if(!open){StopPan();return;}
            var survey=gate.expedition.survey;
            atlas.data=survey;
            elevation.lowValue=survey.low;elevation.highValue=survey.high;
            atlas.scale=14;MapHome();
            Display(hud,false);
        }
        void DrawReadouts()
        {
            bool show=controls.Readouts&&!controls.Mapping;
            bool timing=controls.Diagnostics&&!controls.Mapping;
            Display(fps,timing);Display(coords,show);
            guide.EnableInClassList("withReadouts",timing||show);
            compassPanel.EnableInClassList("withReadouts",timing);
            coords.EnableInClassList("withTiming",timing);
            Display(compassText,!show);
            if(timing){
                elapsed+=Time.unscaledDeltaTime;frames++;
                if(elapsed>=.25f||fps.text.Length==0){
                    fps.text=$"{Mathf.RoundToInt(frames/Mathf.Max(.001f,elapsed))} FPS";
                    elapsed=0;frames=0;
                }
            }else{frames=0;elapsed=0;}
            if(!show)return;
            var pos=caster.Motor.transform.position;
            if(CanMap)pos+=(Vector3)gate.expedition.store.anchor*Step;
            var cell=Vector3Int.FloorToInt(pos);
            string environment=CanMap?gate.expedition.EnvironmentReadout:null;
            if(coords.text.Length==0||cell!=previousPosition||environment!=previousEnvironment){
                previousPosition=cell;previousEnvironment=environment;
                coords.text=$"X {cell.x}   Y {cell.y}   Z {cell.z}"+(environment==null?"":"\n"+environment);
            }
            coords.EnableInClassList("underCompass",CanMap);
        }
        void DrawAtlas()
        {
            DrawReadouts();
            if(!CanMap){
                if(compass.data!=null){compass.Release();atlas.Release();}
                Display(compassPanel,false);
                return;
            }
            var survey=gate.expedition.survey;
            float yaw=controls.CameraRig.transform.eulerAngles.y;
            bool full=controls.Mapping;
            Display(compassPanel,!full);
            if(!full){
                compass.Refresh(survey,yaw);
                if(compassY!=survey.mapY){
                    compassY=survey.mapY;
                    compassText.text=$"{DepthBands.At(compassY).Name()}    /    M  지도";
                }
                return;
            }
            atlas.Refresh(survey,yaw);
            var p=survey.feet;
            atlasLocation.text=$"내 위치    X {p.x*Step:0}    Y {p.y*Step:0}    Z {p.z*Step:0} m";
            atlasLevel.text=$"{DepthBands.At(atlas.Y).Name()}   Y {atlas.Y} m";
            atlasScale.text=$"너비  {atlas.contentRect.width/atlas.scale:0} m";
            trailButton.text=survey.showTrail?"지나온 길 숨기기":"지나온 길 표시";
            if(atlasCursor.text.Length==0)atlasCursor.text="탐사한 곳만 지도에 기록됩니다.";
        }
    }
}
