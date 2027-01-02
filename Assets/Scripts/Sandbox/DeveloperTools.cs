using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        VisualElement kitchenRow,kitchenMood,kitchenCinema;
        readonly Button[] temper=new Button[4];
        readonly Button[] exhibits=new Button[5];
        internal void RangeChanged(){if(toolsOpen)RefreshSceneTools();}
        VisualElement tools,toolBody,squadPage,displayPage;
        Button openTools,collapseTools,squadTab,displayTab,patrol,dismiss,experiments,tank,diagnostics,outline,pause,stepFrame;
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
            else PlaceTools(new Vector2(18,hud.layout.height-tools.layout.height-82));
        }

        void InitDeveloperTools(VisualElement keys)
        {
            Button ActionButton(VisualElement parent,string id,string label,Action action)
            {
                var button=Btn(parent,label,action);
                button.name=id;
                button.focusable=false;
                Facet(button);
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
            ShowSquads(true);

            kitchenCinema=Box(toolBody,"toolRow");
            ActionButton(kitchenCinema,"replayKitchen","등장 컷씬 재생",()=>{
                SetTools(false);
                controls.ReplayKitchen();
            });
            ActionButton(kitchenCinema,"skipKitchen","건너뛰기",()=>{
                if(gate.Kitchen is {InIntro:true} scene)scene.Restart();
                RefreshSceneTools();
            });
            Display(kitchenCinema,false);
            kitchenRow=Box(toolBody,"toolRow");
            void Exhibit(string title,GiantKitchen.Show mode)
            {
                exhibits[(int)mode]=ActionButton(kitchenRow,"kitchen"+mode,title,()=>{
                    gate.Kitchen?.Select(mode);
                    RefreshSceneTools();
                });
            }
            Exhibit("자동",GiantKitchen.Show.Auto);
            Exhibit("응시",GiantKitchen.Show.Watch);
            Exhibit("칼질",GiantKitchen.Show.Chop);
            Exhibit("칼벽",GiantKitchen.Show.Fence);
            Exhibit("교체",GiantKitchen.Show.Swap);
            Display(kitchenRow,false);
            kitchenMood=Box(toolBody,"toolRow");
            string[] moods={"차분","리듬","신경질","격분"};
            for(int i=0;i<temper.Length;i++){
                var value=(ChefMotion.Mood)i;
                temper[i]=ActionButton(kitchenMood,"exchange"+value,moods[i],()=>{
                    if(gate.Kitchen is {} scene)
                        scene.SelectMood(scene.PreferredMood==value?null:value);
                    RefreshSceneTools();
                });
                temper[i].tooltip="교체 동작 반복 · 다시 누르면 순서대로 재생";
            }
            Display(kitchenMood,false);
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
            Text(toolBody,"우클릭 드래그로 시점 조절 · 중앙에 소환","toolHint");
            Inscribe(tools);
        }
        void ShowSquads(bool show)
        {
            Display(squadPage,show);
            Display(displayPage,!show);
            squadTab.EnableInClassList("selected",show);
            displayTab.EnableInClassList("selected",!show);
        }
        void FoldTools(bool fold)
        {
            if(fold)placed=true;
            folded=fold;
            collapseTools.text=fold?"펼치기":"접기";
            Display(toolBody,!fold);
            tools.EnableInClassList("folded",fold);
        }
        void SetTools(bool open)
        {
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
            Display(kitchenCinema,gate.Kitchen!=null);
            Display(kitchenRow,gate.Kitchen!=null);
            Display(kitchenMood,gate.Kitchen!=null);
            for(int i=0;i<temper.Length;i++)
                temper[i].EnableInClassList("selected",gate.Kitchen?.PreferredMood==(ChefMotion.Mood)i);
            if(gate.Kitchen!=null){
                for(int i=0;i<exhibits.Length;i++)
                    exhibits[i].EnableInClassList("selected",i==(int)gate.Kitchen.Selection);
            }
            squadPage.SetEnabled(gate.Kitchen==null);
            patrol.SetEnabled(gate.EnemiesAlive>0);
            dismiss.SetEnabled(gate.Practicing);
            experiments.text=book.Experimenting?"내 마법 복귀":"실험 슬롯";
            experiments.SetEnabled(gate.Inside||gate.Exploring);
            tank.SetEnabled(gate.Inside&&!gate.Exploring);
        }
    }
}
