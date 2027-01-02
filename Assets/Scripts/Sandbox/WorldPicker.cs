using System;
using System.Globalization;
using System.IO;
using Boxsand.Frontier;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        VisualElement worldPanel,worldBook,worldConfirm,worldLoading;
        ScrollView worldList;
        TextField worldName,seedField;
        Label worldCount,worldError,deleteTitle,deleteInfo,loadTitle,loadMessage,seedHint;
        Button createWorld,descentMode,practiceMode;
        VisualElement worldFields;
        Label modeHint;
        bool practiceSelected;
        WorldLibrary library;
        WorldSlot removing,loading;
        int loadFrame;
        internal bool HasGate=>gate;
        internal void Interact()
        {
            if(gate&&gate.CanInteract){gate.Interact();return;}
            var motor=caster.Motor;
            var bag=motor.Inventory;
            if(bag[bag.Selected]&&!bag.Use(motor))world.Inform("지금은 사용할 수 없습니다");
        }
        void InitWorlds()
        {
            library=new WorldLibrary(GameStorage.Root);
            worldPanel=Box(root.Q("interface"),"worldShade");
            worldBook=Box(worldPanel,"worldBook");
            var vista=Box(worldBook,"worldVista");
            var vistaImage=Resources.Load<Texture2D>("WorldVista");
            if(vistaImage)vista.style.backgroundImage=vistaImage;
            var head=Box(vista,"horizontal");head.AddToClassList("worldHeader");
            head.Add(new SpellGlyph("mirror",RuneEtching.Mint,27));
            Text(head,"월드 선택","title");
            Box(head,"spacer");
            Btn(head,"뒤로   Esc",CancelWorlds);
            var body=Box(worldBook,"worldColumns");
            var left=Box(body,"worldLibrary");
            var caption=Box(left,"horizontal");
            Text(caption,"저장된 월드","heading");Box(caption,"spacer");
            worldCount=Text(caption,"","minor");
            worldList=new ScrollView(ScrollViewMode.Vertical);
            worldList.AddToClassList("worldList");left.Add(worldList);
            worldError=Text(left,"","worldError");
            var right=Box(body,"worldForm");
            Text(right,"새 월드","heading");
            var options=Box(right,"modeChoices");
            Button Mode(string key,string glyph,string caption,Action select){
                var button=Btn(options,"",select);
                button.name=key;
                button.Add(new SpellGlyph(glyph,RuneEtching.Mint,23));
                Text(button,caption,"modeLabel").pickingMode=PickingMode.Ignore;
                return button;
            }
            descentMode=Mode("deepRun","descent","심층 원정",()=>SelectMode(false));
            practiceMode=Mode("practiceRange","target","연습장",()=>SelectMode(true));
            var free=Mode("freeWorld","valley","자유 세계",null);
            Text(free,"준비 중","modeStatus").pickingMode=PickingMode.Ignore;
            free.SetEnabled(false);
            worldFields=Box(right,"worldFields");
            Text(worldFields,"월드 이름","section");
            worldName=new TextField{maxLength=24};
            worldName.textEdition.placeholder="비워 두면 자동으로 이름 지정";
            worldFields.Add(worldName);
            Text(worldFields,"시드","section");
            var row=Box(worldFields,"horizontal");
            seedField=new TextField();
            seedField.textEdition.placeholder="자동 생성";
            seedField.RegisterValueChangedCallback(_=>CheckSeed());
            row.Add(seedField);
            Btn(row,"다시 뽑기",RollSeed);
            seedHint=Text(worldFields,"","seedHint");
            Box(right,"spacer");
            modeHint=Text(right,"","muted");
            createWorld=Btn(right,"만들고 입장",CreateWorld);
            createWorld.name="createWorld";
            createWorld.AddToClassList("primary");

            worldConfirm=Box(worldPanel,"worldDialog");
            deleteTitle=Text(worldConfirm,"","heading");
            deleteInfo=Text(worldConfirm,"","info");
            Text(worldConfirm,"지형 변경, 탐사 기록, 표식이 모두 사라집니다.\n삭제한 월드는 복구할 수 없습니다.","muted");
            var buttons=Box(worldConfirm,"horizontal");
            Box(buttons,"spacer");
            Btn(buttons,"취소   Esc",CancelWorlds,true);
            Btn(buttons,"영구 삭제",DeleteWorld).AddToClassList("danger");

            worldLoading=Box(worldPanel,"worldDialog");
            loadTitle=Text(worldLoading,"","heading");
            loadMessage=Text(worldLoading,"","info");
            Display(worldPanel,false);
        }
        static bool StorageIssue(Exception e)=>e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException;
        void SelectMode(bool practice)
        {
            practiceSelected=practice;
            practiceMode.EnableInClassList("chosen",practice);
            descentMode.EnableInClassList("chosen",!practice);
            Display(worldFields,!practice);
            modeHint.text=practice?"두 연습장에서 마법과 이동을 시험합니다. 연습 상태는 저장되지 않습니다.":"같은 시드는 같은 지형을 만듭니다. 탐사 기록은 월드별로 저장됩니다.";
            createWorld.text=practice?"연습장 입장":"만들고 입장";
            CheckSeed();
        }
        void RollSeed()=>seedField.value=WorldLibrary.Roll().ToString(CultureInfo.InvariantCulture);
        bool ReadSeed(out int seed)=>int.TryParse(seedField.value,NumberStyles.Integer,CultureInfo.InvariantCulture,out seed);
        void CheckSeed()
        {
            bool empty=string.IsNullOrWhiteSpace(seedField.value);
            bool valid=ReadSeed(out int seed);
            createWorld.SetEnabled(practiceSelected||valid||empty);
            seedHint.text=empty?"입장할 때 시드를 뽑습니다.":valid?
                "시작 지역    "+new Geology(seed).StartingArea():"−2147483648 ~ 2147483647 사이의 정수를 입력하세요.";
            seedHint.EnableInClassList("invalid",!empty&&!valid);
        }
        internal void ShowWorlds(bool open)
        {
            worldMotion.Set(open);
            if(!open)return;
            Display(hud,false);
            Display(worldBook,true);Display(worldConfirm,false);Display(worldLoading,false);
            removing=loading=null;
            worldName.value="";
            RollSeed();
            SelectMode(false);
            RefreshWorlds();
        }
        void SetWorldError(string message)
        {
            worldError.text=message;
            Display(worldError,message.Length>0);
        }
        void RefreshWorlds()
        {
            worldList.Clear();SetWorldError("");
            try{
                var slots=library.Scan(out int skipped);
                worldCount.text=$"{slots.Count}개    /    최근 저장순";
                if(skipped>0)SetWorldError($"월드 정보 {skipped}개를 읽지 못했습니다. 원본은 보존됩니다.");
                if(slots.Count==0){
                    var blank=Box(worldList,"worldEmpty");
                    blank.Add(new SpellGlyph("dash",RuneEtching.Mint,38));
                    Text(blank,"아직 저장된 월드가 없어요.","info");
                    Text(blank,"오른쪽에서 첫 월드를 만들어 보세요.","minor");
                }
                foreach(var slot in slots){
                    var item=Box(worldList,"worldEntry");
                    item.Add(new SpellGlyph("descent",new Color32(163,199,183,255),25));
                    var info=Box(item,"worldInfo");
                    Text(info,slot.name,"worldLabel").tooltip=slot.name;
                    Text(info,$"심층 원정    ·    시드 {slot.seed}     ·     {slot.saved:yyyy.MM.dd  HH:mm}","minor");
                    Btn(item,"입장",()=>LoadWorld(slot),true);
                    var remove=Btn(item,"삭제",()=>ConfirmWorld(slot));remove.AddToClassList("danger");
                }
                worldList.scrollOffset=Vector2.zero;
            }catch(Exception e) when(StorageIssue(e)){SetWorldError("월드 목록을 읽지 못했습니다. 저장 폴더를 확인하세요.");}
        }
        internal void CancelWorlds()
        {
            if(loading!=null)return;
            if(removing!=null){
                removing=null;Display(worldConfirm,false);Display(worldBook,true);
                return;
            }
            controls.Worlds(false);
        }
        void ConfirmWorld(WorldSlot slot)
        {
            removing=slot;
            deleteTitle.text="이 월드를 삭제할까요?";
            deleteInfo.text=$"{slot.name}    ·    시드 {slot.seed}\n마지막 저장   {slot.saved:yyyy.MM.dd  HH:mm:ss}";
            Display(worldBook,false);Display(worldConfirm,true);
        }
        void DeleteWorld()
        {
            var slot=removing;
            if(slot==null)return;
            CancelWorlds();
            try{library.Delete(slot);RefreshWorlds();}
            catch(Exception e) when(StorageIssue(e)){SetWorldError("월드를 삭제하지 못했습니다. 저장 폴더를 확인하세요.");}
        }
        void CreateWorld()
        {
            if(loading!=null)return;
            if(practiceSelected){
                guideUntil=Time.unscaledTime+7;
                controls.Navigate(LabControls.Menu.Play);
                return;
            }
            if(string.IsNullOrWhiteSpace(seedField.value))RollSeed();
            if(!ReadSeed(out int seed))return;
            try{LoadWorld(library.Create(worldName.value,seed));}
            catch(Exception e) when(StorageIssue(e)){SetWorldError("월드를 만들지 못했습니다. 저장 공간과 권한을 확인하세요.");}
        }
        void LoadWorld(WorldSlot slot)
        {
            if(loading!=null)return;
            loading=slot;loadFrame=Time.frameCount;
            Display(worldBook,false);Display(worldLoading,true);
            loadTitle.text=slot.name;
            loadMessage.text=$"심층 원정    ·    시드 {slot.seed}    ·    월드 준비 중…";
        }
        void PumpWorld()
        {
            if(loading==null||Time.frameCount<=loadFrame+1)return;
            if(!gate.Exploring){
                try{gate.EnterWorld(loading);}
                catch(Exception e) when(StorageIssue(e)){
                    loading=null;Display(worldLoading,false);Display(worldBook,true);
                    SetWorldError("월드를 열지 못했습니다. 저장 파일을 확인하세요.");
                }
                return;
            }
            var stream=gate.expedition.stream;
            loadMessage.text=$"시드 {loading.seed}    ·    주변 지형 불러오는 중…";
            if(caster.Motor.WaitingForGround||!stream.SurveyReady(caster.Motor.transform.position))return;
            loading=null;controls.Navigate(LabControls.Menu.Play);
        }
    }
}
