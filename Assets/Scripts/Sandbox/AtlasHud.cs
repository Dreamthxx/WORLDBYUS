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
            bar.Add(elevation);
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
            Text(bar,"탐사 기록","section");
            Key("●   직접 탐사",new Color(.69f,.76f,.49f));
            Key("●   멀리서 관측",new Color(.51f,.63f,.62f));
            Key("◇   내 표식",RuneEtching.Gold);
            Text(bar,"빈 원은 다른 높이에 있는 내 위치","muted");
            void Key(string title,Color c){Text(bar,title,"mapKey").style.color=c;}
            Box(bar,"spacer");
            Text(bar,"드래그    이동\n휠    확대·축소\nShift + 휠    높이 변경\n우클릭    표식 추가·삭제","mapHelp");
            atlasCursor=Text(atlasPanel,"","mapReadout");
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
            atlasCursor.text="";atlas.Invalidate();
        }
        internal void MapHome()
        {
            atlas.Home();SetHeight(atlas.Y);
        }
        internal void ShowAtlas(bool open)
        {
            if(atlasPanel==null)return;
            Display(atlasPanel,open);
            if(!open){StopPan();return;}
            var survey=gate.expedition.survey;
            atlas.data=survey;
            elevation.lowValue=survey.low;elevation.highValue=survey.high;
            atlas.scale=11;MapHome();
            Display(hud,false);
        }
        void DrawReadouts()
        {
            bool show=controls.Readouts&&!controls.Mapping;
            Display(fps,show);Display(coords,show);
            guide.EnableInClassList("withReadouts",show);
            compassPanel.EnableInClassList("withReadouts",show);
            Display(compassText,!show);
            if(!show){frames=0;elapsed=0;return;}
            elapsed+=Time.unscaledDeltaTime;frames++;
            if(elapsed>=.25f||fps.text.Length==0){
                fps.text=$"{Mathf.RoundToInt(frames/Mathf.Max(.001f,elapsed))} FPS";
                elapsed=0;frames=0;
            }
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
                    compassText.text=$"{DepthBands.At(compassY).Name()}   Y {compassY} m   M";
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
