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
        Label headingInfo,statusLine,provider,price,report,abilityName,description;
        Button improved,untest,testAbility,saveAbility,changeAbility,deleteAbility,stopWork,generate,checkCode;
        TextField apiKey,request,scriptBox;
        Toggle repair;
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
            Text(head,"능력 공방","title");Text(head,"장착 위치","legend");
            places=Row(head);Space(head);
            untest=Btn(head,"시험 해제",()=>{book.EndPreview();RefreshShelf();statusLine.text="원래 장착 상태로 돌아갑니다.";});
            Btn(head,"새 능력",()=>SelectDesign(null));
            Btn(head,"닫기   Tab",()=>controls.Edit(false));
            var main=Row(forge,"forgeMain");
            collection=new ScrollView{name="abilityShelf"};main.Add(collection);
            work=new VisualElement{name="abilityWork"};main.Add(work);
            var titleRow=Row(work);
            abilityName=Text(titleRow,"","heading");Space(titleRow);
            price=Text(titleRow,"","section");
            description=Text(work,"","muted");
            chart=new VisualElement{name="abilityChart",pickingMode=PickingMode.Ignore};
            work.Add(chart);chart.generateVisualContent+=Plot;
            modelImage=new Image{scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};
            modelImage.StretchToParentSize();chart.Add(modelImage);
            chart.schedule.Execute(RenderPage).Every(80);
            var note=Row(work);
            chartCaption=Text(note,"가상 실험장   /   위에서 본 경로","minor");Space(note);
            nextModel=Btn(note,"모델 보기",()=>SetPage(page+1));
            Btn(note,"다시 보기",()=>chartStart=Time.unscaledTime);
            request=new TextField{multiline=true,maxLength=900,name="abilityPrompt"};
            request.verticalScrollerVisibility=ScrollerVisibility.Auto;
            request.textEdition.placeholder="예시   물 위를 걸으면 발밑이 얼게 해 줘.";
            work.Add(request);
            var actions=Row(work);
            generate=Btn(actions,"새로 생성",()=>Generate(false));generate.AddToClassList("primary");
            changeAbility=Btn(actions,"수정 요청",()=>Generate(true));
            stopWork=Btn(actions,"중단",CancelWork);
            Space(actions);
            testAbility=Btn(actions,"시험 장착",()=>CommitAbility(true));
            saveAbility=Btn(actions,"저장 · 장착",()=>CommitAbility(false));saveAbility.AddToClassList("save");
            var detail=new ScrollView{name="abilityDetail"};main.Add(detail);
            Text(detail,"생성 모델","section");
            provider=Text(detail,"","bold");
            apiKey=new TextField{isPasswordField=true,maxLength=400,name="abilityKey"};
            apiKey.textEdition.placeholder="OpenAI API 키 입력";detail.Add(apiKey);
            apiKey.RegisterValueChangedCallback(_=>ShowProvider());
            Text(detail,"키는 이번 실행 동안만 유지합니다. 비우면 이 PC에서 생성합니다.","muted");
            repair=new Toggle("검증 실패 시 1회 자동 수정"){value=true};detail.Add(repair);
            Text(detail,"GPT 사용 시 요청·수정할 코드가 전송되며 호출마다 비용이 발생할 수 있습니다.","muted");
            Btn(detail,"키 지우기",()=>apiKey.value="");
            headingInfo=Text(detail,"검증 결과   /   추정치","section");
            report=Text(detail,"","muted");
            improved=Btn(detail,"",()=>SelectDesign(HasOldTurret()?AbilityExamples.Sentry():AbilityExamples.Veil()));
            var fold=new Foldout{text="Lua 보기 · 직접 편집",value=false};detail.Add(fold);
            scriptBox=new TextField{multiline=true,maxLength=5000,name="abilityLua"};
            scriptBox.verticalScrollerVisibility=ScrollerVisibility.Auto;
            fold.Add(scriptBox);
            scriptBox.RegisterValueChangedCallback(_=>{trialView=null;RefreshDesign();statusLine.text="변경한 Lua를 검증하세요.";});
            checkCode=Btn(fold,"Lua 검증",()=>Generate(false,true));
            deleteAbility=Btn(detail,"저장한 능력 삭제",DeleteAbility);deleteAbility.AddToClassList("danger");
            statusLine=Text(forge,"","muted");statusLine.name="abilityStatus";
            ShowProvider();RefreshDesign();
        }
        void ShowProvider()=>provider.text=string.IsNullOrWhiteSpace(apiKey.value)?"로컬  ·  Qwen3 4B":"OpenAI  ·  GPT-6.1 Sol";
        void OpenAbilities()
        {
            book.Experiment(false);RefreshShelf();
            if(design==null&&string.IsNullOrEmpty(request.value)&&string.IsNullOrEmpty(scriptBox.value))SelectDesign(book.Current.Scripted?book.Current:AbilityExamples.Gravity());
            else if(design?.Scripted==true&&trialView==null&&job==null&&scriptBox.value==design.lua)Generate(false,true);
            else RefreshDesign();
        }
        void RefreshShelf()
        {
            Display(untest,book.Testing);
            places.Clear();collection.Clear();
            for(int i=0;i<5;i++){
                int s=i;
                var b=Btn(places,(s+1).ToString(),()=>{book.Slot=s;RefreshShelf();},i==book.Slot);
                b.tooltip=book.Equipped(i).title;
            }
            Text(collection,"대표 시연","section");
            Btn(collection,"비취 노포",()=>SelectDesign(AbilityExamples.Ballista()));
            Btn(collection,"겨울 날개",()=>SelectDesign(AbilityExamples.Wings()));
            Btn(collection,"돌개 착지",()=>SelectDesign(AbilityExamples.Landing()));
            Btn(collection,"중력의 씨앗",()=>SelectDesign(AbilityExamples.Gravity()));
            Btn(collection,"서리 포탑 · 수호대",()=>SelectDesign(AbilityExamples.Sentry()));
            Btn(collection,"서리 분신 연계",()=>SelectDesign(AbilityExamples.Veil()));
            void Entry(SpellRecipe s){
                var b=Btn(collection,s.title,()=>SelectDesign(s),s.key==design?.key);
                b.enableRichText=false;
                if(s.Scripted)b.tooltip=s.description+"\n"+s.prompt;
            }
            Text(collection,"내 능력","section");
            foreach(var s in book.Saved)Entry(s);
            Text(collection,"기본 마법","section");
            foreach(var s in book.Examples)Entry(s);
        }
        void SelectDesign(SpellRecipe s)
        {
            CancelWork();confirming=false;trialView=null;design=s;
            request.SetValueWithoutNotify("");
            scriptBox.SetValueWithoutNotify(s?.lua??"");
            RefreshShelf();RefreshDesign();
            if(s?.Scripted==true)Generate(false,true);
            else statusLine.text=s==null?"원하는 능력을 설명하거나 Lua를 직접 입력하세요.":"기존 주문을 장착하거나 새 능력을 생성할 수 있습니다.";
        }
        bool HasOldTurret()=>design?.Scripted==true&&design.title.Contains("포탑")&&design.lua.Contains("shape(")&&!design.lua.Contains("spawn(");
        bool HasOldVeil()=>design?.Scripted==true&&design.description?.Contains("은신")==true&&!design.lua.Contains("visibility");
        void RefreshDesign()
        {
            bool busy=job!=null,script=design?.Scripted==true,ok=!busy&&design!=null&&
                (script?design.Approved&&scriptBox.value==design.lua&&trialView!=null:string.IsNullOrWhiteSpace(scriptBox.value));
            string mode=design?.mode switch{"toggle"=>"전환형","passive"=>"자동","charge"=>"충전",_=>"시전"};
            abilityName.text=design?.title??"새 능력";
            description.text=script?mode+"   ·   "+design.description:design!=null?RuneSummary(design):"새 능력을 만들려면 아래에 원하는 동작을 입력하세요.";
            if(!script&&design!=null)chartStart=Time.unscaledTime;
            if(trialView==null)SetPage(0);
            Display(scriptBox.GetFirstAncestorOfType<Foldout>(),script||design==null);
            price.text=script&&ok?design.permit.Summary:"";
            report.text=trialView?.result.Details??"검증한 능력의 예상 효과와 비용을 표시합니다.";
            headingInfo.text=!script&&design!=null?"작동 방식":"검증 결과   /   추정치";
            if(!script&&design!=null)report.text=RuneDetails(design);
            if(trialView!=null){
                var r=trialView.result;
                if(r.triangles>0||r.particles>0||r.ribbons>0)report.text+=$"\n삼각형 {r.triangles}   ·   파편 {r.particles}   ·   리본 {r.ribbons}";
                if(r.overlap)report.text+="\n같은 크기의 부품이 겹칩니다.";
                if(r.buried)report.text+="\n모형 일부가 기준 지면 아래에 있습니다.";
                if(r.deploys)report.text+=$"\n설치물 체력 합계 {r.durability:0}";
                if(r.conceals)report.text+=$"\n은신 {r.hidden:0.#}초";
                if(r.requestsLift)report.text+="\n고블린은 밀림만 지원합니다.";
            }
            Display(improved,!busy&&(HasOldTurret()||HasOldVeil()));
            improved.text=HasOldTurret()?"체력형 포탑 예제 열기":"은신·분신 예제 열기";
            Display(stopWork,busy);Display(deleteAbility,design!=null&&book.IsCustom(design.key));
            request.SetEnabled(!busy);scriptBox.SetEnabled(!busy);apiKey.SetEnabled(!busy);
            generate.SetEnabled(!busy);changeAbility.SetEnabled(!busy&&script);
            checkCode.SetEnabled(!busy);saveAbility.SetEnabled(ok);testAbility.SetEnabled(ok);
            saveAbility.text=design!=null&&book.Lookup(design.key)!=null?"장착":"저장 · 장착";
            chart.MarkDirtyRepaint();
        }
        void CommitAbility(bool test)
        {
            if(job!=null||design==null||scriptBox.value!=(design.lua??""))return;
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
        async void Generate(bool revise,bool direct=false)
        {
            if(job!=null)return;
            string prompt=request.value.Trim(),key=apiKey.value.Trim(),code=scriptBox.value.Trim();
            if(!direct&&prompt.Length==0){statusLine.text="만들거나 바꿀 동작을 입력하세요.";return;}
            if(!direct&&key.Length>0&&(key.Contains(" ")||key.Contains("\n")||key.Contains("\r"))){statusLine.text="키 입력란을 확인하세요.";return;}
            if(direct&&code.Length==0){statusLine.text="Lua를 입력하세요.";return;}
            var source=design;
            var cancel=job=new CancellationTokenSource();var token=cancel.Token;
            var client=generator=new AbilityGenerator(Path.GetFullPath(Path.Combine(Application.dataPath,"../Build/AbilityAI")));
            confirming=false;RefreshDesign();
            string input=revise?"Modify this program.\n"+code+"\nRequest: "+prompt:prompt;
            int attempts=direct||!repair.value?1:2;
            try{
                for(int i=0;i<attempts;i++){
                    string raw="";
                    if(!direct){
                        statusLine.text=provider.text+(i==0?"   ·   능력을 설계하고 있습니다.":"   ·   검증 오류를 수정하고 있습니다.");
                        raw=await client.Request(key,input,token);
                        token.ThrowIfCancellationRequested();
                    }
                    try{
                        SpellRecipe next;
                        if(direct){
                            if(source?.Scripted==true&&code==source.lua.Trim())next=source;
                            else next=AbilityExamples.Make(source?.title??"직접 만든 능력",source?.description??"Lua 주문",
                                source?.mode??"active",code,source!=null?SpellVisual.First(source):Aspect.Arcane);
                        }else next=AbilityGenerator.Parse(raw,prompt);
                        if(!ReferenceEquals(next,source)&&(revise||direct)&&source?.Scripted==true){
                            next.version=source.version+1;
                            next.prompt=direct?source.prompt:prompt;
                        }
                        statusLine.text="가상 실험장에서 검증하고 있습니다.";
                        var trial=await Task.Run(()=>AbilityTrial.Run(next,token),token);
                        token.ThrowIfCancellationRequested();
                        if(!direct)AbilityGenerator.VerifyIntent(prompt,next,trial.result);
                        trial.Approve(next);trial.Warm(world);trialView=trial;design=next;
                        scriptBox.SetValueWithoutNotify(next.lua);
                        chartStart=Time.unscaledTime;SetPage(1);RefreshShelf();
                        if(!direct)request.SetValueWithoutNotify("");
                        statusLine.text=HasOldTurret()?"이 주문은 시간제 장식으로 포탑을 표현합니다. 오른쪽에서 체력이 있는 포탑 예제를 열 수 있습니다.":
                            HasOldVeil()?"이 주문에는 실제 은신 판정이 없습니다. 오른쪽에서 은신·분신 예제를 열 수 있습니다.":
                            "검증 완료   ·   시험 장착 후 시전하면 실제 월드가 바뀝니다.   ·   자동·전환형은 반복할 때마다 기력을 씁니다.";
                        return;
                    }catch(Exception e)when(i+1<attempts&&e is not (OperationCanceledException or NotSupportedException)){
                        input+="\nRepair this failed program:\n"+raw+"\nValidation: "+e.Message;
                    }
                }
            }catch(OperationCanceledException){if(!token.IsCancellationRequested)statusLine.text="요청 시간 초과";}
            catch(System.Net.Http.HttpRequestException){if(!token.IsCancellationRequested)statusLine.text="모델 연결 실패 · 네트워크 또는 로컬 설치를 확인하세요.";}
            catch(Exception e){if(!token.IsCancellationRequested)statusLine.text="생성·검증 실패   ·   "+e.Message;}
            finally{
                client.Dispose();cancel.Dispose();
                if(job==cancel){generator=null;job=null;RefreshDesign();}
            }
        }
        void Plot(MeshGenerationContext context)
        {
            if(page!=0)return;
            var p=context.painter2D;var rect=chart.contentRect;
            float scale=Mathf.Min(rect.width/17,rect.height/14);
            if(scale<=0)return;
            Vector2 At(float x,float z)=>new(rect.center.x+x*scale,rect.center.y+(4-z)*scale);
            void Segment(Vector2 a,Vector2 b,Color color,float width){
                p.lineWidth=width;p.strokeColor=color;p.BeginPath();p.MoveTo(a);p.LineTo(b);p.Stroke();
            }
            void Circle(Vector2 center,float radius,Color color,float width){
                p.lineWidth=width;p.strokeColor=color;p.BeginPath();p.Arc(center,radius,Angle.Degrees(0),Angle.Degrees(360));p.Stroke();
            }
            var grid=new Color(.29f,.36f,.32f,.38f);
            for(int i=-8;i<=8;i+=2)Segment(At(i,-2),At(i,10),grid,1);
            for(int i=-2;i<=10;i+=2)Segment(At(-8,i),At(8,i),grid,1);
            Circle(At(0,0),5,new Color(.89f,.78f,.51f),3);
            Circle(At(0,8),7,new Color(.78f,.48f,.38f),3);
            var traceInk=new Color(.7f,.67f,.8f,.52f);

            if(design is {Scripted:false}){PlotRunes(p,rect,scale,design);return;}
            if(trialView==null)return;
            float time=(Time.unscaledTime-chartStart)%(trialView.result.seconds+1.6f);
            Span<Vector2> tracks=stackalloc Vector2[25];tracks.Clear();
            foreach(var m in trialView.preview){
                float life=time-m.time;
                if(m.op==Op.Bolt&&life>=0){
                    var next=At(m.at.x,m.at.z);
                    if(tracks[m.id]!=Vector2.zero)Segment(tracks[m.id],next,traceInk,1.5f);
                    tracks[m.id]=next;
                }
                if(m.op==Op.Spawn&&life>=0&&(m.duration==0||life<=m.duration)){
                    var basePoint=At(m.at.x,m.at.z);
                    Circle(basePoint,10,new Color(.79f,.65f,.43f),4);
                    if(m.form=="turret")Segment(basePoint,basePoint+Vector2.up*17,new Color(.49f,.77f,.81f),6);
                    continue;
                }
                if(m.op is Op.Ribbon or Op.Emit){
                    if(life<0||life>=m.duration)continue;
                    var ink=m.tint.gamma;ink.a=1-life/m.duration;
                    float r=scale*(m.op==Op.Ribbon?m.radius:Mathf.Lerp(.12f,1,life/m.duration));
                    var anchor=At(m.at.x,m.at.z);
                    for(int j=0;j<8;j++){
                        float theta=j*Mathf.PI*.25f+life*m.spin*Mathf.Deg2Rad;
                        var tip=new Vector2(Mathf.Cos(theta),Mathf.Sin(theta))*r;
                        var tail=m.op==Op.Ribbon?tip+new Vector2(tip.y,-tip.x)*.4f:tip*.8f;
                        Segment(anchor+tip,anchor+tail,ink,2);
                    }
                    continue;
                }
                if(m.op==Op.Line&&life>=0&&life<.22f){
                    var a=At(m.at.x,m.at.z);var b=At(m.end.x,m.end.z);
                    Segment(a,Vector2.Lerp(a,b,life/.2f),SpellVisual.Tint(m.color),2);
                }
                if(life<0||life>1.2f)continue;
                var color=Color.Lerp(SpellVisual.Tint(m.color),new Color(.8f,.79f,.7f),.52f);
                color.a=1-life/1.2f;
                float radius=m.op==Op.Bolt?3:Mathf.Max(3,m.radius*scale*(.4f+.6f*life));
                var center=At(m.at.x,m.at.z);
                if(m.op==Op.Draw){
                    for(int i=0;i<8;i++){
                        float angle=i*.7854f+life*1.7f;
                        var d=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                        var tip=center+d*(m.radius*scale*Mathf.Clamp01(1-life));
                        Segment(tip,tip+d*scale*.36f,color,2);
                    }
                }
                Circle(center,radius,color,m.op==Op.Blast?4:2);
            }
        }
    }
}
