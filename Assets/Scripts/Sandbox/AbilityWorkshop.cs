using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        VisualElement forge,places,chart,work;
        ScrollView collection;
        readonly Label[] readings=new Label[7];
        Label slotSummary,headingInfo,statusLine,provider,price,report,abilityName,description;
        Button improved,untest,testAbility,saveAbility,changeAbility,deleteAbility,stopWork,generate,checkCode;
        TextField apiKey,request,scriptBox;
        Toggle repair;
        const string ModelPref="Lab.AbilityModel";
        int cloudModel;
        VisualElement settingsModels,workshopModels;
        Button clearKey;
        SpellRecipe design;
        AbilityTrial trialView;
        CancellationTokenSource job;
        AbilityGenerator generator;
        float chartStart;
        bool confirming;
        void InitAbilities()
        {
            Display(root.Q("bench"),false);
            forge=new VisualElement{name="forge"};editor.Add(forge);
            VisualElement Row(VisualElement parent,string css=""){
                var row=new VisualElement();row.AddToClassList("horizontal");
                if(css!="")row.AddToClassList(css);
                parent.Add(row);return row;
            }
            void Space(VisualElement parent){var s=new VisualElement();s.AddToClassList("spacer");parent.Add(s);}
            var head=Row(forge,"forgeHead");
            head.Add(new SpellGlyph("mirror",RuneEtching.Gold,30));
            Text(head,"능력 공방","title");Space(head);Text(head,"장착 슬롯","legend");
            places=Row(head,"placeBar");Space(head);
            untest=Btn(head,"시험 해제",()=>{book.EndPreview();RefreshShelf();statusLine.text="원래 장착 상태로 돌아갑니다.";});
            Btn(head,"+ 새 능력",()=>SelectDesign(null));
            Btn(head,"닫기   Tab",()=>controls.Edit(false));
            var main=Row(forge,"forgeMain");
            collection=new ScrollView{name="abilityShelf"};main.Add(collection);
            work=new VisualElement{name="abilityWork"};main.Add(work);
            var titleRow=Row(work,"designTitle");
            titleMark=new SpellGlyph("spark",RuneEtching.Gold,25);titleRow.Add(titleMark);
            abilityName=Text(titleRow,"","heading");Space(titleRow);
            price=Text(titleRow,"","price");
            description=Text(work,"","description");
            chart=new VisualElement{name="abilityChart",pickingMode=PickingMode.Ignore};
            work.Add(chart);
            modelImage=new Image{scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};
            modelImage.StretchToParentSize();chart.Add(modelImage);
            playhead=new VisualElement{name="playhead",pickingMode=PickingMode.Ignore};chart.Add(playhead);
            chart.schedule.Execute(RenderPage).Every(50);
            var note=Row(work,"playback");
            chartCaption=Text(note,"시전 미리보기","minor");Space(note);
            nextModel=Btn(note,"모델 보기",()=>SetPage(page+1));
            pausePlay=Btn(note,"일시 정지",PausePlay);
            Btn(note,"처음부터",RestartPlay);
            request=new TextField{multiline=true,maxLength=900,name="abilityPrompt"};
            request.verticalScrollerVisibility=ScrollerVisibility.Auto;
            request.textEdition.placeholder="예시 - 물 위를 걸으면 발밑이 얼게 해 줘.";
            var composer=Box(work,"composer");composer.Add(request);
            var actions=Row(composer,"promptActions");
            generate=Btn(actions,"새로 생성",()=>Generate(false));generate.AddToClassList("primary");
            changeAbility=Btn(actions,"수정 요청",()=>Generate(true));
            stopWork=Btn(actions,"중단",CancelWork);
            Space(actions);
            provider=Text(actions,"","minor");
            var detail=new ScrollView{name="abilityDetail"};main.Add(detail);
            InitFailurePanel(detail);
            Caption(detail,"장착 위치");
            slotSummary=Text(detail,"","slotSummary");
            saveAbility=Btn(detail,"저장 · 장착",()=>CommitAbility(false));saveAbility.AddToClassList("save");
            testAbility=Btn(detail,"시험 장착",()=>CommitAbility(true));
            headingInfo=Caption(detail,"검증 결과");
            string[] labels={"최대 적중","예상 피해","지속 시간","회복량","물질 변화","설치물 체력 합계","은신"};
            for(int i=0;i<labels.Length;i++){
                var row=Row(detail,"resultRow");
                Text(row,labels[i],"resultLabel");Space(row);
                readings[i]=Text(row,"","resultValue");
            }
            report=Text(detail,"","muted");report.name="effectReport";
            Caption(detail,"설계 도구");
            var config=new Foldout{text="AI 모델 · API 키",value=false};detail.Add(config);
            cloudModel=Application.isBatchMode?0:AbilityGenerator.ModelIndex(PlayerPrefs.GetString(ModelPref,""));
            var resume=root.Q<Button>("resume");
            settingsModels=ModelPicker(false);
            resume.parent.Insert(resume.parent.IndexOf(resume),settingsModels);
            workshopModels=ModelPicker(true);
            config.Add(workshopModels);
            apiKey=new TextField{isPasswordField=true,maxLength=400,name="abilityKey"};
            apiKey.textEdition.placeholder="OpenAI API 키 입력";config.Add(apiKey);
            apiKey.RegisterValueChangedCallback(_=>ShowProvider());
            Text(config,"키는 이번 실행 동안만 유지합니다. 비우면 이 PC에서 생성합니다.","muted");
            repair=new Toggle("실패 시 1회 추가 요청"){value=false};config.Add(repair);
            Text(config,"GPT는 요청마다 과금됩니다. 추가 요청을 켜면 검증 실패 시 최대 2회 호출합니다.","muted");
            clearKey=Btn(config,"키 지우기",()=>apiKey.value="");

            improved=Btn(detail,"",()=>SelectDesign(HasOldTurret()?AbilityExamples.Sentry():AbilityExamples.Veil()));
            var fold=new Foldout{text="Lua 보기 · 직접 편집",value=false};detail.Add(fold);
            scriptBox=new TextField{multiline=true,maxLength=5000,name="abilityLua"};
            scriptBox.verticalScrollerVisibility=ScrollerVisibility.Auto;
            fold.Add(scriptBox);
            scriptBox.RegisterValueChangedCallback(_=>{trialView=null;RefreshDesign();statusLine.text="변경한 Lua를 검증하세요.";});
            checkCode=Btn(fold,"Lua 검증",()=>Generate(false,true));
            deleteAbility=Btn(detail,"저장한 능력 삭제",DeleteAbility);deleteAbility.AddToClassList("danger");
            statusLine=Text(forge,"","muted");statusLine.name="abilityStatus";
            Inscribe(forge);InitMotion(detail);
            ShowProvider();RefreshDesign();
        }
        VisualElement ModelPicker(bool compact)
        {
            var row=new VisualElement();
            row.AddToClassList("modelPicker");
            if(!compact)Text(row,"공방 AI","minor");
            for(int i=0;i<AbilityGenerator.Models.Length;i++){
                int option=i;
                var model=AbilityGenerator.Models[i];
                var button=Btn(row,compact?model.name:model.title,()=>SelectModel(option),i==cloudModel);
                button.name=model.id;
                button.tooltip=model.title+" · API 키를 입력하면 사용합니다.";
            }
            return row;
        }
        void SelectModel(int index)
        {
            if(job!=null||cloudModel==index)return;
            cloudModel=index;
            var id=AbilityGenerator.Models[index].id;
            void Sync(VisualElement picker){
                foreach(var child in picker.Children())if(child is Button)
                    child.EnableInClassList("selected",child.name==id);
            }
            Sync(settingsModels);Sync(workshopModels);
            if(!Application.isBatchMode){
                PlayerPrefs.SetString(ModelPref,id);
                PlayerPrefs.Save();
            }
            ShowProvider();
        }
        void ShowProvider(){
            bool remote=!string.IsNullOrWhiteSpace(apiKey.value);
            provider.text=remote?"OpenAI  ·  "+AbilityGenerator.Models[cloudModel].title:"로컬  ·  Qwen3 4B";
            Display(fixOnce,remote);
        }
        void OpenAbilities()
        {
            book.Experiment(false);RefreshShelf();
            if(design==null&&string.IsNullOrEmpty(request.value)&&string.IsNullOrEmpty(scriptBox.value))SelectDesign(book.Current.Scripted?book.Current:AbilityExamples.Wings());
            else if(design?.Scripted==true&&trialView==null&&job==null&&scriptBox.value==design.lua)Generate(false,true);
            else RefreshDesign();
        }
        SpellGlyph titleMark;
        static SpellGlyph Glyph(SpellRecipe s){
            var glyph=new SpellGlyph("spark",Color.white,21);
            glyph.Set(s,Accent(s));return glyph;
        }
        readonly System.Collections.Generic.List<(Button button,SpellRecipe spell,bool sample)> shelfItems=new();
        VisualElement selection;
        int savedCount=-1;
        void RefreshShelf(){
            Display(untest,book.Testing);
            slotSummary.text=(book.Slot+1)+"번   /   "+book.Equipped(book.Slot).title;
            slotSummary.tooltip=slotSummary.text;
            for(int i=0;i<5;i++){
                int s=i;
                var recipe=book.Equipped(i);
                if(i==places.childCount){
                    var tile=Btn(places,"",()=>{book.Slot=s;RefreshShelf();});
                    RuneEtching.Plate(tile,RuneEtching.Gold,true);
                    void Light(bool on){tile.EnableInClassList("lit",on);tile.MarkDirtyRepaint();}
                    tile.RegisterCallback<PointerEnterEvent>(_=>Light(true));
                    tile.RegisterCallback<PointerLeaveEvent>(_=>Light(false));
                    Text(tile,(s+1).ToString(),"slotIndex");tile.Add(Glyph(recipe));
                }
                var b=places[i];
                if(b.userData!=recipe){
                    b.userData=recipe;b.tooltip=recipe.title;
                    b.Q<SpellGlyph>().Set(recipe,Accent(recipe));
                }
                b.EnableInClassList("active",i==book.Slot);
                b.EnableInClassList("selected",i==book.Slot);b.MarkDirtyRepaint();
            }
            if(savedCount!=book.Saved.Count)BuildShelf();
            Button chosen=null;
            foreach(var entry in shelfItems)
                if(entry.spell.key==design?.key){chosen=entry.button;break;}
            if(chosen==null&&design?.Scripted==true)
                foreach(var entry in shelfItems)
                    if(entry.sample&&entry.spell.lua==design.lua){chosen=entry.button;break;}
            foreach(var entry in shelfItems)entry.button.EnableInClassList("selected",entry.button==chosen);
            Display(selection,chosen!=null);
            if(chosen!=null)MoveSelection(chosen);
        }
        void MoveSelection(Button b){
            if(!float.IsNaN(b.layout.y))selection.style.translate=new Translate(0,b.layout.y+7);
        }
        void BuildShelf(){
            var scroll=collection.scrollOffset;
            savedCount=book.Saved.Count;
            collection.Clear();shelfItems.Clear();
            selection=Box(collection,"selectionMark");selection.pickingMode=PickingMode.Ignore;
            void Entry(SpellRecipe s,bool sample=false){
                var b=Btn(collection,"",()=>SelectDesign(s));
                shelfItems.Add((b,s,sample));
                b.RegisterCallback<GeometryChangedEvent>(_=>{if(b.ClassListContains("selected"))MoveSelection(b);});
                b.Add(Glyph(s));Text(b,s.title,"entryName");b.tooltip=s.title;
                if(s.Scripted)b.tooltip=s.title+"\n"+s.description+"\n"+s.prompt;
            }
            Caption(collection,"시연 마법");
            Entry(AbilityExamples.Wings(),true);Entry(AbilityExamples.Ballista(),true);
            Entry(AbilityExamples.Landing(),true);Entry(AbilityExamples.Gravity(),true);
            Entry(AbilityExamples.Sentry(),true);Entry(AbilityExamples.Veil(),true);
            Entry(AbilityExamples.Crawler(),true);
            Entry(AbilityExamples.Artillery(),true);
            Entry(AbilityExamples.Scout(),true);
            Entry(AbilityExamples.Hook(),true);
            Entry(AbilityExamples.Mirror(),true);
            if(book.Saved.Count>0)Caption(collection,"내 능력");
            foreach(var s in book.Saved)Entry(book.Playable(s));
            Caption(collection,"기본 마법");
            foreach(var s in book.Examples)Entry(s);
            collection.scrollOffset=scroll;
        }
        void SelectDesign(SpellRecipe s)
        {
            CancelWork();failurePanel.value=false;confirming=false;trialView=null;design=s;
            request.SetValueWithoutNotify("");
            scriptBox.SetValueWithoutNotify(s?.lua??"");
            RefreshShelf();RefreshDesign();
            if(s==null)request.Focus();
            if(s?.Scripted==true)Generate(false,true);
            else statusLine.text=s==null?"원하는 능력을 설명하거나 Lua를 직접 입력하세요.":"기존 주문을 장착하거나 새 능력을 생성할 수 있습니다.";
        }
        bool HasOldTurret()=>design?.Scripted==true&&design.title.Contains("포탑")&&design.lua.Contains("shape(")&&!design.lua.Contains("spawn(");
        bool HasOldVeil()=>design?.Scripted==true&&design.description?.Contains("은신")==true&&!design.lua.Contains("visibility");
        void RefreshDesign()
        {
            bool busy=job!=null,script=design?.Scripted==true,ok=!busy&&!failurePanel.value&&design!=null&&
                (script?design.Approved&&scriptBox.value==design.lua&&trialView!=null:string.IsNullOrWhiteSpace(scriptBox.value));
            string mode=design?.mode switch{"toggle"=>"전환형","passive"=>"자동","charge"=>"충전",_=>"시전"};
            Display(titleMark,design!=null);
            if(design!=null&&titleMark.userData!=design){titleMark.userData=design;titleMark.Set(design,Accent(design));}
            abilityName.text=design?.title??"새 능력";abilityName.tooltip=abilityName.text;
            description.text=script?mode+"   ·   "+design.description:design!=null?RuneSummary(design):"새 능력을 만들려면 아래에 원하는 동작을 입력하세요.";
            if(!script&&design!=null)chartStart=Time.unscaledTime;
            if(trialView==null)SetPage(0);
            Display(scriptBox.GetFirstAncestorOfType<Foldout>(),script||design==null);
            price.text=script&&ok?design.permit.Summary:"";
            headingInfo.text=!script&&design!=null?"작동 방식":"가상 실험 결과";
            report.text=!script&&design!=null?RuneDetails(design):
                trialView==null?"검증한 능력의 예상 효과와 비용을 표시합니다.":"";
            if(trialView==null){
                foreach(var label in readings)Display(label.parent,false);
            }else{
                var r=trialView.result;
                void ShowValue(int i,string value){
                    Display(readings[i].parent,value!=null);readings[i].text=value;
                }
                ShowValue(0,$"{r.targets}회");
                ShowValue(1,$"{r.damage:0.#}");
                ShowValue(2,$"{r.seconds:0.#}초");
                ShowValue(3,r.healing>0?$"{r.healing:0.#}":null);
                ShowValue(4,r.changed>0?$"{r.changed}개":null);
                ShowValue(5,r.deploys?$"{r.durability:0}":null);
                ShowValue(6,r.conceals?$"{r.hidden:0.#}초":null);
                void Note(string line)=>report.text+=report.text.Length==0?line:"\n"+line;
                if(r.steered)Note("WASD 이동   /   F 해제");
                if(r.spinClone)Note("분신 회전");
                if(r.overlap)Note("같은 크기의 부품이 겹칩니다.");
                if(r.buried)Note("모형 일부가 기준 지면 아래에 있습니다.");
                if(r.requestsLift)Note("고블린은 밀림만 지원합니다.");
            }
            Display(report,report.text.Length>0);
            Display(improved,!busy&&(HasOldTurret()||HasOldVeil()));
            improved.text=HasOldTurret()?"체력형 포탑 예제 열기":"은신·분신 예제 열기";
            Display(stopWork,busy);Display(deleteAbility,design!=null&&book.IsCustom(design.key));
            request.SetEnabled(!busy);scriptBox.SetEnabled(!busy);apiKey.SetEnabled(!busy);
            workshopModels.SetEnabled(!busy);settingsModels.SetEnabled(!busy);
            clearKey.SetEnabled(!busy);repair.SetEnabled(!busy);failurePanel.SetEnabled(!busy);
            generate.SetEnabled(!busy);changeAbility.SetEnabled(!busy&&script);
            checkCode.SetEnabled(!busy);saveAbility.SetEnabled(ok);testAbility.SetEnabled(ok);
            saveAbility.text=design!=null&&book.Lookup(design.key)!=null?"장착":"저장 · 장착";
            chart.MarkDirtyRepaint();
        }
        void CommitAbility(bool test)
        {
            if(job!=null||failurePanel.value||design==null||scriptBox.value!=(design.lua??""))return;
            if(design.Scripted&&(!design.Approved||scriptBox.value!=design.lua||trialView==null))return;
            if(test)book.Preview(design);
            else if(!(book.Lookup(design.key)!=null?book.Equip(design):book.Save(design,true))){
                statusLine.text=book.Status;return;
            }
            controls.Edit(false);
        }
        void DeleteAbility()
        {
            if(design==null||job!=null)return;
            if(!confirming){confirming=true;statusLine.text="한 번 더 누르면 저장한 능력과 장착 정보가 삭제됩니다.";return;}
            if(book.Remove(design.key))SelectDesign(null);else statusLine.text=book.Status;
        }
        void CancelWork()
        {
            if(job==null)return;
            job.Cancel();job=null;generator?.Dispose();generator=null;
            statusLine.text="작업을 중단했습니다.";RefreshDesign();
        }
#if UNITY_EDITOR
        internal Func<string,string> probeResponse;
#endif
        // A failed answer stays separate from the equipped recipe and its validation permit.
        // Only a new successful generation or an explicit dismissal discards the draft.
        Foldout failurePanel;
        Label failureReason,draftRequest;
        TextField failedCode;
        Button fixOnce;
        string failedPrompt;
        bool failedLocal;
        int failedVersion;

        void InitFailurePanel(ScrollView detail)
        {
            failurePanel=new Foldout{text="실패한 초안",value=false};
            detail.Add(failurePanel);
            failurePanel.RegisterValueChangedCallback(_=>RefreshDesign());
            draftRequest=Text(failurePanel,"","muted");
            failureReason=Text(failurePanel,"","muted");
            failedCode=new TextField{multiline=true,name="failedLua"};
            failedCode.verticalScrollerVisibility=ScrollerVisibility.Auto;
            failurePanel.Add(failedCode);
            Btn(failurePanel,"직접 수정 후 검증 · 무료",()=>Generate(false,recover:true)).AddToClassList("primary");
            fixOnce=Btn(failurePanel,"AI 수정 · 유료 1회",()=>Generate(false,recover:true,paidFix:true));
            Btn(failurePanel,"초안 버리기",ClearFailure);
            Display(failurePanel,false);
        }
        void ClearFailure(){
            failedPrompt=null;failedCode.SetValueWithoutNotify("");failureReason.text=draftRequest.text="";
            draftRequest.tooltip="";failurePanel.value=false;Display(failurePanel,false);
        }
        void KeepFailure(string raw,string prompt,string issue,bool local,int version){
            failedPrompt=prompt;failedLocal=local;failedVersion=version;
            draftRequest.text=prompt.Length>60?prompt.Substring(0,char.IsHighSurrogate(prompt[59])?59:60)+"…":prompt;
            draftRequest.tooltip=prompt;
            failedCode.SetValueWithoutNotify(raw);
            failureReason.text=issue;
            Display(failurePanel,true);
            failurePanel.value=true;
            failurePanel.GetFirstAncestorOfType<ScrollView>().scrollOffset=Vector2.zero;
        }
        static string FixRequest(string prompt,string raw,string issue)=>
            prompt+"\nRepair this failed program:\n"+raw+"\nValidation: "+issue;

        async void Generate(bool revise,bool direct=false,bool recover=false,bool paidFix=false)
        {
            if(job!=null||recover&&failedPrompt==null)return;
            bool offline=direct||recover&&!paidFix;
            string prompt=recover?failedPrompt:request.value.Trim(),key=apiKey.value.Trim(),code=scriptBox.value.Trim();
            if(!offline&&prompt.Length==0){statusLine.text="만들거나 바꿀 동작을 입력하세요.";return;}
            if(!offline&&key.Length>0&&(key.Contains(" ")||key.Contains("\n")||key.Contains("\r"))){statusLine.text="키 입력란을 확인하세요.";return;}
            if(paidFix&&key.Length==0){statusLine.text="AI 수정에는 API 키가 필요합니다.";return;}
            if(recover&&string.IsNullOrWhiteSpace(failedCode.value)){statusLine.text="검증할 초안을 입력하세요.";return;}
            if(paidFix&&failedCode.value.Length>6500){statusLine.text="수정할 초안을 6,500자 이내로 줄여 주세요.";return;}
            if(direct&&code.Length==0){statusLine.text="Lua를 입력하세요.";return;}
            if(direct)failurePanel.value=false;
            var source=design;
            int version=recover?failedVersion:revise&&source?.Scripted==true?source.version+1:1;
            var cancel=job=new CancellationTokenSource();var token=cancel.Token;
            var client=generator=offline?null:new AbilityGenerator(Path.GetFullPath(Path.Combine(Application.dataPath,"../Build/AbilityAI")),cloudModel);
            confirming=false;RefreshDesign();
            string input=paidFix?FixRequest(prompt,failedCode.value,failureReason.text):
                revise?"Modify this program.\n"+code+"\nRequest: "+prompt:prompt;
            int attempts=offline||recover||!repair.value?1:2;
            string stage="",previous="";
            int requests=0;
            string Calls()=>requests==0?"":$"API 요청 {requests}회  ·  ";
            try{
                for(int i=0;i<attempts;i++){
                    string raw=recover?failedCode.value:"";
                    if(!offline){
                        stage="응답";
                        if(key.Length>0)requests++;
                        statusLine.text=Calls()+provider.text+(i==0&&!paidFix?"   ·   능력을 설계하고 있습니다.":"   ·   검증 오류를 수정하고 있습니다.");
#if UNITY_EDITOR
                        if(probeResponse!=null)raw=probeResponse(input);
                        else
#endif
                            raw=await client.Request(key,input,token);
                        token.ThrowIfCancellationRequested();
                    }
                    SpellRecipe next;
                    AbilityTrial trial;
                    string warning=null;
                    try{
                        stage="응답 형식";
                        if(direct){
                            if(source?.Scripted==true&&code==source.lua.Trim())next=source;
                            else next=AbilityExamples.Make(source?.title??"직접 만든 능력",source?.description??"Lua 주문",
                                source?.mode??"active",code,source!=null?SpellVisual.First(source):Aspect.Arcane);
                            if(!ReferenceEquals(next,source)&&source?.Scripted==true){
                                next.version=source.version+1;next.prompt=source.prompt;
                            }
                        }else{
                            next=AbilityGenerator.Parse(raw,prompt,local:offline?failedLocal:key.Length==0);
                            next.version=version;
                        }
                        stage="Lua 실행";
                        statusLine.text=Calls()+"가상 실험장에서 검증하고 있습니다.";
                        trial=await Task.Run(()=>AbilityTrial.Run(next,token),token);
                        token.ThrowIfCancellationRequested();
                        stage="요청 일치";
                        try{AbilityGenerator.VerifyIntent(direct?next.prompt:prompt,next,trial.result);}
                        catch(InvalidOperationException issue)when(direct){warning=issue.Message;}
                    }catch(Exception e)when(!direct&&!token.IsCancellationRequested&&
                        e is InvalidOperationException or MoonSharp.Interpreter.InterpreterException){
                        string error=stage+" · "+(e is MoonSharp.Interpreter.InterpreterException lua?lua.DecoratedMessage??lua.Message:e.Message);
                        KeepFailure(raw,prompt,previous+error,offline?failedLocal:key.Length==0,version);
                        if(i+1>=attempts||raw.Length>6500){
                            statusLine.text=Calls()+error;
                            return;
                        }
                        previous="첫 시도 · "+error+"\n자동 수정 · ";
                        input=FixRequest(input,raw,error);
                        continue;
                    }
                    stage="시연";
                    trial.Approve(next);trial.Warm(world);trialView=trial;design=next;
                    scriptBox.SetValueWithoutNotify(next.lua);
                    if(!direct){
                        ClearFailure();
                        if(!recover||request.value.Trim()==prompt)request.SetValueWithoutNotify("");
                    }
                    chartStart=Time.unscaledTime;SetPage(0);RefreshShelf();
                    statusLine.text=Calls()+(HasOldTurret()?"이 주문은 시간제 장식으로 포탑을 표현합니다. 오른쪽에서 체력이 있는 포탑 예제를 열 수 있습니다.":
                        HasOldVeil()?"이 주문에는 실제 은신 판정이 없습니다. 오른쪽에서 은신·분신 예제를 열 수 있습니다.":
                        warning!=null?"실행 검증 완료   /   설명 확인 필요   "+warning:
                        "검증 완료    /    시험 장착 후 시전하면 실제 월드에 적용됩니다.");
                    return;
                }
            }catch(OperationCanceledException){if(!token.IsCancellationRequested)statusLine.text=Calls()+"요청 시간 초과";}
            catch(System.Net.Http.HttpRequestException){if(!token.IsCancellationRequested)statusLine.text=Calls()+"모델 연결 실패 · 네트워크 또는 로컬 설치를 확인하세요.";}
            catch(Exception e){if(!token.IsCancellationRequested)statusLine.text=Calls()+stage+" 실패   ·   "+e.Message;}
            finally{
                client?.Dispose();cancel.Dispose();
                if(job==cancel){generator=null;job=null;RefreshDesign();}
            }
        }
    }
}
