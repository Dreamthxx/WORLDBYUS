using System;
using System.Globalization;
using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        VisualElement tools,toolBody,squadPage,displayPage;
        TextField travelInput;
        Label travelHint;
        internal bool EnteringPosition=>toolsOpen&&!folded&&travelInput!=null&&
            root.focusController?.focusedElement is VisualElement e&&(e==travelInput||travelInput.Contains(e));
        internal void EndPositionInput(){
            if(EnteringPosition)(root.focusController.focusedElement as VisualElement)?.Blur();
        }
        Vector3 WorldOffset=>gate.Exploring?(Vector3)gate.expedition.store.anchor*Frontier.Grid.Step:Vector3.zero;
        void CopyPosition(){
            var p=caster.Motor.transform.position+WorldOffset;
            travelInput.value=FormattableString.Invariant($"{p.x:0.##}  {p.y:0.##}  {p.z:0.##}");
        }
        static bool ReadPosition(string text,out Vector3 position){
            position=default;
            var parts=text.ToUpperInvariant().Split(new[]{' ',',','\t','X','Y','Z'},StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length!=3)return false;
            for(int i=0;i<3;i++){
                if(!float.TryParse(parts[i],NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,out float v)||!float.IsFinite(v)||Mathf.Abs(v)>100000)return false;
                position[i]=v;
            }
            return true;
        }
        void TravelTo(bool surface){
            EndPositionInput();
            Vector3 at=caster.Motor.transform.position;
            if(surface){
                if(!gate.Exploring){travelHint.text="자유 세계에서 사용할 수 있습니다";return;}
                var grid=gate.TerrainCells;
                bool found=false;
                for(int i=0;i<17;i++){
                    var p=at+Quaternion.Euler(0,i*45,0)*Vector3.forward*(i==0?0:i<=8?2:5);
                    p.y=grid.Datum+64;
                    var y=grid.Column(p,grid.Datum+3,out var kind);
                    if(!y.HasValue||kind==Medium.Wood)continue;
                    p.y=y.Value+.23f;
                    if(!world.CanArrive(p))continue;
                    at=p;found=true;break;
                }
                if(!found){travelHint.text="근처에 비어 있는 지표가 없습니다";return;}
            }else{
                if(!ReadPosition(travelInput.value,out var xyz)){travelHint.text="X Y Z 숫자 3개를 입력하세요";return;}
                at=xyz-WorldOffset;
                // F3 floors all three coordinates. Permit the top of that metre.
                int step=0;
                while(step<=4&&!world.CanArrive(at+Vector3.up*(.25f*step)))step++;
                if(step>4){travelHint.text="막힌 위치 · 범위 밖 · 조작 연결 확인";return;}
                at.y+=.25f*step;
            }
            caster.Cancel();
            world.Arrive(at);
            CopyPosition();
            travelHint.text="이동 완료  ·  도착 좌표를 표시합니다";
        }

        Button surfaceTravel,openTools,collapseTools,squadTab,displayTab,patrol,dismiss,experiments,tank,diagnostics,outline,pause,stepFrame;
        readonly Button[] speeds=new Button[3];
        static readonly float[] rates={1,.25f,.1f};
        WindowMotion toolMotion;
        bool toolsOpen,folded,placed;
        int dragId=-1;
        Vector2 grabOffset,toolPosition;

        internal bool OverTools(Vector2 screen)
        {
            if(!toolsOpen)return false;
            var area=hud.worldBound;
            var point=new Vector2(area.x+screen.x*area.width/Screen.width,
                area.y+(1-screen.y/Screen.height)*area.height);
            return dragId>=0||tools.worldBound.Contains(point);
        }

        void PlaceTools(Vector2 pos)
        {
            var size=hud.layout.size;
            var panel=tools.layout.size;
            if(!(size.x>0&&size.y>0&&panel.x>0&&panel.y>0))return;
            toolPosition=new Vector2(Mathf.Clamp(pos.x,0,Mathf.Max(0,size.x-panel.x)),
                Mathf.Clamp(pos.y,0,Mathf.Max(0,size.y-panel.y)));
            tools.style.left=toolPosition.x;
            tools.style.top=toolPosition.y;
        }
        void FitTools()
        {
            if(!toolsOpen)return;
            if(placed)PlaceTools(toolPosition);
            else PlaceTools(new Vector2(18,hud.layout.height-tools.layout.height-94));
        }

        void InitDeveloperTools(VisualElement keys)
        {
            Button ActionButton(VisualElement parent,string id,string label,Action action)
            {
                var button=Btn(parent,label,action);
                button.name=id;
                button.focusable=false;
                return button;
            }
            Box(keys,"spacer");
            openTools=ActionButton(keys,"openTools","개발자 도구",()=>{
                controls.Help(false);
                SetTools(true);
            });
            tools=Box(hud,"developerTools");
            tools.name="developerTools";
            toolMotion=new WindowMotion(tools,tools);
            tools.RegisterCallback<GeometryChangedEvent>(e=>{
                if(e.newRect.size!=e.oldRect.size)FitTools();
            });
            hud.RegisterCallback<GeometryChangedEvent>(_=>FitTools());

            var header=Box(tools,"toolRow");
            var grip=Text(header,"≡   개발자 도구","toolGrip");
            grip.name="toolGrip";
            grip.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0||dragId>=0)return;
                dragId=e.pointerId;
                grabOffset=(Vector2)e.position-toolPosition;
                grip.CapturePointer(dragId);
                e.StopPropagation();
            });
            grip.RegisterCallback<PointerMoveEvent>(e=>{
                if(e.pointerId!=dragId)return;
                placed=true;
                PlaceTools((Vector2)e.position-grabOffset);
            });
            grip.RegisterCallback<PointerUpEvent>(e=>{
                if(e.pointerId!=dragId||e.button!=0)return;
                grip.ReleasePointer(dragId);
                dragId=-1;
            });
            grip.RegisterCallback<PointerCaptureOutEvent>(_=>dragId=-1);
            collapseTools=ActionButton(header,"foldTools","접기",()=>FoldTools(!folded));
            ActionButton(header,"closeTools","닫기",()=>SetTools(false));
            toolBody=Box(tools,"toolBody");
            var tabs=Box(toolBody,"toolRow");
            squadTab=ActionButton(tabs,"squadTab","몬스터",()=>ShowSquads(true));
            displayTab=ActionButton(tabs,"displayTab","표시 · 지형",()=>ShowSquads(false));

            squadPage=Box(toolBody,"toolPage");
            void Squad(string id,string name,string roles,Action<Ray,bool> summon,string mode="전투")
            {
                var row=Box(squadPage,"squadRow");
                var label=Text(row,name,"squadName");
                label.tooltip=roles;
                void Spawn(bool watch){
                    summon(caster.ReticleRay(),watch);
                    RefreshSceneTools();
                }
                ActionButton(row,id+"Fight",mode,()=>Spawn(false));
                ActionButton(row,id+"Watch","관찰",()=>Spawn(true));
            }
            Squad("regular","고블린  ·  3","몽둥이병 셋",(ray,w)=>gate.Summon(ray,w,false));
            Squad("mixed","혼성  ·  3","방패병 · 척후병 · 투척병",(ray,w)=>gate.Summon(ray,w));
            Squad("warband","우두머리  ·  5","혼성 무리 + 우두머리 · 주술사",(ray,w)=>gate.Summon(ray,w,true,true));
            Squad("wolf","늑대  ·  3","추격 · 뛰어 물기",(ray,w)=>gate.SummonWolves(ray,w));
            Squad("deer","사슴  ·  2","위험을 감지하면 달아납니다",(ray,w)=>gate.SummonGrazers(ray,false,w),"경계");
            Squad("rabbit","토끼  ·  2","작은 도약을 반복하며 도망칩니다",(ray,w)=>gate.SummonGrazers(ray,true,w),"경계");
            var groupActions=Box(squadPage,"toolRow");
            patrol=ActionButton(groupActions,"togglePatrol","관찰 ↔ 행동",()=>gate.TogglePatrol());
            patrol.tooltip="가장 가까운 무리의 행동 전환";
            dismiss=ActionButton(groupActions,"dismissPack","무리 해제",()=>{
                controls.EndPractice();
                RefreshSceneTools();
            });
            dismiss.tooltip="연습장 몬스터 모두 내보내기";

            displayPage=Box(toolBody,"toolPage");
            diagnostics=ActionButton(displayPage,"diagnostics","",()=>{controls.Diagnostics=!controls.Diagnostics;RefreshTools();});
            diagnostics.tooltip="FPS · 자원 · 시전 기록 · 고블린 사기 · 월드 통계";
            outline=ActionButton(displayPage,"outline","",()=>{controls.Outlines=!controls.Outlines;RefreshTools();});
            var terrain=Box(displayPage,"toolRow");
            experiments=ActionButton(terrain,"experiments","",()=>gate.ToggleExperiments());
            tank=ActionButton(terrain,"tank","수조 채우기",()=>gate.FillTank());
            Text(displayPage,"슬롯은 02 구역과 월드, 수조는 02 구역 전용","toolHint");
            travelInput=new TextField{maxLength=64,name="travelInput"};
            travelInput.textEdition.placeholder="X  Y  Z    예)  0  25  -8";
            travelInput.RegisterCallback<KeyDownEvent>(e=>{
                if(e.keyCode is not (KeyCode.Return or KeyCode.KeypadEnter))return;
                e.StopPropagation();TravelTo(false);
            },TrickleDown.TrickleDown);
            displayPage.Add(travelInput);
            var travel=Box(displayPage,"toolRow");
            ActionButton(travel,"copyPosition","현재 좌표",CopyPosition);
            surfaceTravel=ActionButton(travel,"toSurface","지표로",()=>TravelTo(true));
            surfaceTravel.tooltip="현재 위치 주변의 지상으로 이동";
            ActionButton(travel,"goPosition","이동",()=>TravelTo(false)).AddToClassList("primary");
            travelHint=Text(displayPage,"F3 기준 월드 좌표  ·  단위 m","toolHint");
            travelInput.RegisterValueChangedCallback(_=>travelHint.text="F3 기준 월드 좌표  ·  단위 m");
            ShowSquads(true);

            var speedRow=Box(toolBody,"toolRow");
            speedRow.AddToClassList("timeControls");
            for(int i=0;i<rates.Length;i++){
                float rate=rates[i];
                speeds[i]=ActionButton(speedRow,"rate"+i,rate+"배",()=>{controls.SetRate(rate);RefreshTools();});
            }
            var pauseRow=Box(toolBody,"toolRow");
            pause=ActionButton(pauseRow,"pauseSimulation","일시 정지",()=>{
                if(controls.Paused)controls.SetRate(controls.Rate);
                else controls.PauseSimulation();
                RefreshTools();
            });
            stepFrame=ActionButton(pauseRow,"stepSimulation","한 프레임",controls.StepSimulation);
            var viewRow=Box(toolBody,"toolRow");
            ActionButton(viewRow,"toolLook","마우스 시점",()=>{
                EndPositionInput();
                controls.CameraRig.StartToolLook();
            });
            Text(viewRow,"Esc  커서 복귀","toolHint");
            Text(toolBody,"패널 밖에서 우클릭 드래그로도 회전","toolHint");
        }
        void ShowSquads(bool show)
        {
            if(show)EndPositionInput();
            Display(squadPage,show);
            Display(displayPage,!show);
            squadTab.EnableInClassList("selected",show);
            displayTab.EnableInClassList("selected",!show);
        }
        void FoldTools(bool fold)
        {
            if(fold){EndPositionInput();placed=true;}
            folded=fold;
            collapseTools.text=fold?"펼치기":"접기";
            Display(toolBody,!fold);
            tools.EnableInClassList("folded",fold);
        }
        void SetTools(bool open)
        {
            if(!open)EndPositionInput();
            toolsOpen=open;
            if(open){
                FoldTools(false);
                RefreshTools();
            }else if(controls.Paused)controls.SetRate(controls.Rate);
            toolMotion.Set(open);
            controls.CameraRig.ToolCursor(open);
            FitTools();
        }
        void RefreshTools()
        {
            for(int i=0;i<rates.Length;i++)
                speeds[i].EnableInClassList("selected",!controls.Paused&&controls.Rate==rates[i]);
            pause.text=controls.Paused?"재개":"일시 정지";
            stepFrame.SetEnabled(controls.Paused);
            void Status(Button button,string name,bool active)
            {
                button.text=name+(active?"     켜짐":"     꺼짐");
                button.EnableInClassList("selected",active);
            }
            Status(diagnostics,"진단 정보",controls.Diagnostics);
            Status(outline,"캐릭터 윤곽선",controls.Outlines);
            RefreshSceneTools();
        }
        void RefreshSceneTools()
        {
            patrol.SetEnabled(gate.EnemiesAlive>0);
            dismiss.SetEnabled(gate.Practicing);
            experiments.text=book.Experimenting?"내 마법 복귀":"실험 슬롯";
            experiments.SetEnabled(gate.Inside||gate.Exploring);
            tank.SetEnabled(gate.Inside&&!gate.Exploring);
            surfaceTravel.SetEnabled(gate.Exploring);
        }
    }
}
