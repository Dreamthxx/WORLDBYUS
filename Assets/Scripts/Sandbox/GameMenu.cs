using System;
using System.IO;
using Boxsand.Frontier;
using UnityEngine;
using UnityEngine.UIElements;
using Menu = Boxsand.LabControls.Menu;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        VisualElement landscape,titlePage,pausePage,pausePane,exitPage;
        Button continueGame,saveGame,leaveGame,freeWorld;
        Label pauseMessage,continueHint;
        WorldSlot recent;
        float guideUntil=7;
        bool confirmingExit;
        VisualElement titleEmblem,modes;
        Label wordmark;
        const float IntroDuration=1.48f;
        float introTime=IntroDuration;

        void StartTitle()
        {
            controls.Navigate(Menu.Title);
            introTime=0;
            modes.SetEnabled(false);
            modes.style.opacity=titleEmblem.style.opacity=0;
            // First layout includes the optional saved world. Don't flash the final position.
            wordmark.style.opacity=0;
            ApplyTitleIntro();
        }

        void ApplyTitleIntro()
        {
            if(!(titlePage.layout.height>0&&wordmark.layout.height>0))return;
            float Ease(float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,introTime));
            float distance=titlePage.layout.height*.5f-wordmark.layout.center.y;
            wordmark.style.translate=new Translate(0,distance*(1-Ease(.40f,1.22f)));
            wordmark.style.opacity=1;
            titleEmblem.style.opacity=Ease(.92f,1.42f);
            float reveal=Ease(.88f,IntroDuration);
            modes.style.opacity=reveal;
            modes.style.translate=new Translate(0,10*(1-reveal));
            if(!modes.enabledSelf&&reveal>=.25f)modes.SetEnabled(true);
        }

        void TickTitleIntro(float dt)
        {
            if(introTime>=IntroDuration)return;
            if(wordmark.layout.height>0)introTime=Mathf.Min(IntroDuration,introTime+dt);
            ApplyTitleIntro();
        }

        void FinishTitleIntro()
        {
            if(introTime>=IntroDuration)return;
            introTime=IntroDuration;
            wordmark.style.translate=modes.style.translate=StyleKeyword.Null;
            wordmark.style.opacity=titleEmblem.style.opacity=modes.style.opacity=1;
            modes.SetEnabled(true);
        }

        void InitMenu()
        {
            var panel=root.Q("interface");
            landscape=new VisualElement { name="landscape", pickingMode=PickingMode.Ignore };
            panel.Insert(0,landscape);
            landscape.style.backgroundImage=Resources.Load<Texture2D>("TitleValley");
            Box(landscape,"dusk").pickingMode=PickingMode.Ignore;
            titlePage=Box(landscape,"titlePage");
            titlePage.pickingMode=PickingMode.Position;
            titleEmblem=new SpellGlyph("mirror",new Color32(222,242,232,255),46);
            titlePage.Add(titleEmblem);
            wordmark=Text(titlePage,"WORLDBYUS","wordmark");
            var titleFont=Resources.Load<Font>("Merienda");
            if(titleFont){
                wordmark.style.unityFontDefinition=FontDefinition.FromFont(titleFont);
                wordmark.style.unityFont=titleFont;
            }
            modes=Box(titlePage,"modes");
            titlePage.RegisterCallback<GeometryChangedEvent>(_=>{
                if(introTime<IntroDuration)ApplyTitleIntro();
            });
            continueGame=Btn(modes,"",()=>{
                controls.Worlds(true);
                LoadWorld(recent);
            });
            continueGame.name="continueGame";
            continueGame.AddToClassList("primary");
            var resumeText=Box(continueGame,"resumeText");
            resumeText.pickingMode=PickingMode.Ignore;
            Text(resumeText,"이어하기","resumeLabel").pickingMode=PickingMode.Ignore;
            continueHint=Text(resumeText,"","continueHint");
            continueHint.pickingMode=PickingMode.Ignore;
            var play=new SpellGlyph("play",new Color32(31,62,60,255),18);
            play.AddToClassList("resumeArrow");
            continueGame.Add(play);

            var choices=Box(modes,"modeChoices");
            Button Choice(string name,string icon,string caption,Action choose){
                var button=Btn(choices,"",choose);
                button.name=name;
                button.Add(new SpellGlyph(icon,RuneEtching.Mint,30));
                Text(button,caption,"modeLabel").pickingMode=PickingMode.Ignore;
                return button;
            }
            freeWorld=Choice("freeWorld","valley","자유 세계",()=>controls.Worlds(true));
            Box(choices,"modeRule").pickingMode=PickingMode.Ignore;
            Choice("practiceRange","target","연습장",()=>{
                guideUntil=Time.unscaledTime+7;
                controls.Navigate(Menu.Play);
            });
            Box(choices,"modeRule").pickingMode=PickingMode.Ignore;
            var depth=Choice("deepRun","descent","심층 원정",null);
            Text(depth,"준비 중","modeStatus").pickingMode=PickingMode.Ignore;
            depth.SetEnabled(false);

            var row=Box(modes,"titleUtilities");
            Btn(row,"설정",()=>controls.Help(true)).name="titleSettings";
            Btn(row,"종료",()=>ConfirmExit(true)).name="quitGame";
            pausePage=Box(panel,"pausePage");
            exitPage=Box(pausePage,"menuPane");
            Text(exitPage,"게임을 종료할까요?","heading");
            Btn(exitPage,"취소",()=>ConfirmExit(false)).name="cancelQuit";
            Btn(exitPage,"종료",Quit).AddToClassList("danger");
            pausePane=Box(pausePage,"menuPane");
            Text(pausePane,"게임 메뉴","heading");
            var resume=Btn(pausePane,"계속하기",()=>controls.Navigate(Menu.Play));
            resume.name="resumeGame";
            resume.AddToClassList("primary");
            saveGame=Btn(pausePane,"월드 저장",()=>SaveGame());
            saveGame.name="saveGame";
            Btn(pausePane,"설정",()=>controls.Help(true)).name="pauseSettings";
            leaveGame=Btn(pausePane,"시작 화면으로",ReturnToTitle);
            leaveGame.name="returnTitle";
            Btn(pausePane,"게임 종료",()=>ConfirmExit(true)).name="pauseQuit";
            pauseMessage=Text(pausePane,"","menuMessage");
            Display(landscape,false);
            Display(pausePage,false);
        }

        void Quit()
        {
            if(CanMap&&!SaveGame()){ConfirmExit(false);return;}
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }

        void ConfirmExit(bool open)
        {
            FinishTitleIntro();
            confirmingExit=open;
            bool title=controls.ScreenMenu==Menu.Title;
            Display(pausePage,!title||open);
            Display(pausePane,!title&&!open);
            Display(exitPage,open);
            Display(titlePage,title&&!open);
        }

        internal void MenuBack()
        {
            if(confirmingExit)ConfirmExit(false);
            else if(controls.ScreenMenu==Menu.Pause)controls.Navigate(Menu.Play);
            else ConfirmExit(true);
        }

        internal void ShowMenu(Menu page,bool covered)
        {
            FinishTitleIntro();
            bool title=page==Menu.Title;
            Display(landscape,title);
            Display(pausePage,false);
            if(page==Menu.Play||covered){
                Display(titlePage,false);
                Display(exitPage,false);
                return;
            }
            ConfirmExit(false);
            if(title){
                recent=null;
                try{
                    foreach(var slot in library.Scan(out _)){
                        if(!File.Exists(Path.Combine(slot.folder,"session.bin")))continue;
                        recent=slot;
                        break;
                    }
                }catch(Exception e) when(StorageIssue(e)){
                    // The world browser provides detailed storage errors and recovery.
                    Debug.LogWarning(e.Message);
                }
                Display(continueGame,recent!=null);
                continueHint.text=recent?.name??"";
                continueGame.tooltip=continueHint.text;
                freeWorld.SetEnabled(HasGate);
                continueGame.SetEnabled(HasGate);
                return;
            }
            Display(saveGame,CanMap);
            leaveGame.text=CanMap?"저장하고 시작 화면으로":"시작 화면으로";
            pauseMessage.text=CanMap?"월드 진행 상황이 저장됩니다.":"연습장을 나가면 훈련 상태가 초기화됩니다.";
        }

        bool SaveGame()
        {
            try{
                gate.expedition.Save();
                pauseMessage.text="월드 저장 완료";
                return true;
            }catch(Exception e) when(StorageIssue(e)){
                Debug.LogWarning(e.Message);
                pauseMessage.text="저장 실패 · 저장 공간과 권한을 확인하세요.";
                return false;
            }
        }

        void ReturnToTitle()
        {
            try{
                if(CanMap){
                    if(controls.DeathOpen)ReturnToSpawn();
                    gate.LeaveWorld();
                }else{
                    if(gate)gate.Dismiss();
                    world.Clear();
                    book.Experiment(false);
                    caster.Motor.ResetPractice();
                }
            }catch(Exception e) when(StorageIssue(e)){
                Debug.LogWarning(e.Message);
                var message=controls.DeathOpen?root.Q<Label>("deathKeys"):pauseMessage;
                message.text="저장 실패 · 저장 공간과 권한을 확인하세요.";
                return;
            }
            if(toolsOpen)SetTools(false);
            controls.Navigate(Menu.Title);
        }
    }
}
