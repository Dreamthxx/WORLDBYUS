using Boxsand.Magic;
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        static readonly string[] Names = {
            "시전", "투사체", "마법 영역", "폭발", "광선", "순간이동",
            "적중할 때", "소멸할 때", "시간 경과", "주기마다", "마법 진입", "수동 발동", "다른 마법 시전", "반사될 때", "표적 접근", "이동할 때",
            "부채꼴", "확률", "횟수 조건", "지연", "반복", "마법 호출", "메아리", "복제", "흡수", "방출", "시간 정지",
            "역반사", "소거", "효과 주입", "인력", "증폭", "자기 호출", "표적 조준", "물 생성", "구조물", "물질 생성", "물리 조작", "환경 감지"
        };
        static readonly string[] Materials={"물","기름","용암","산","모래","유리","금속","화약","가스","증기","연기","얼음","암석","목재"};
        static readonly string[] Liquids={"물","기름","용암","산"};
        static readonly string[] Shapes={"웅덩이","분출","비","구체"};
        static readonly string[] Actions={"가열","냉각","통전","밀기","당기기","반중력","변환","액체 흡수","액체 방출","점도 증가","착화","충격","점도 감소","가연성 부여","불연 처리","운동 정지","속도 배율","속도 반전","조준 발사","중력 배율"};
        static readonly string[] Events={"접촉","파괴","발화","온도 이하","감전","흡수량","온도 이상","결빙"};
        static readonly string[] Styles = { "마력", "화염", "서리", "번개", "공허", "빛", "바람", "물" };
        static readonly string[] Structures = { "석벽", "나무벽", "발판", "기둥" };
        static readonly string[] Paths = { "직진", "추적", "공전", "반사", "관통", "가속", "낙하" };
        static readonly string[] Origins = { "현재 위치", "조준점", "플레이어", "조준점 위" };
        static readonly string[] Hints = {
            "여기서 마법이 시작됩니다. 첫 룬을 시전석 위에 놓거나 왼쪽에서 선택하세요.",
            "다음 룬을 여기에 놓은 뒤 언제, 어디서 발동할지 고르세요.",
            "지정한 위치에 머물며 들어오는 투사체를 감지합니다. 현재 위치로 시전하면 전방에 설치합니다.",
            "범위 안에 있는 모든 표적에 적중합니다.", "즉시 광선을 쏩니다. 번개 외형은 불규칙하게 꺾입니다.", "바닥의 조준 지점으로 이동합니다.",
            "벽이나 표적에 닿을 때 실행합니다.", "수명이 끝나거나 충돌로 사라질 때 실행합니다. 흡수와 소거는 제외됩니다.",
            "지정한 시간이 지나면 한 번 실행합니다. 마법의 수명보다 짧게 설정하세요.", "마법이 살아 있는 동안 반복합니다.",
            "영역에 처음 들어온 투사체마다 실행합니다. 이 영역이 만든 탄은 제외됩니다.", "F를 누르면 살아 있는 마법에서 실행합니다.",
            "다음에 다른 마법을 시전하면 이 위치에서 발동합니다.", "반사 경로의 투사체가 튕길 때 실행합니다.",
            "표적 근처로 접근할 때 실행합니다.", "플레이어가 약 1m 이동할 때마다 실행합니다.",
            "아래 가지를 각도를 나누어 발사합니다. 360도로 설정하면 원형이 됩니다.", "설정한 확률로 아래 가지를 실행합니다.",
            "지정 횟수마다 한 번 실행합니다. 마법마다 별도로 셉니다.", "원본이 사라져도 이 위치에서 나중에 실행합니다.",
            "첫 실행은 즉시, 나머지는 일정한 간격으로 실행합니다.", "다른 설계도를 현재 위치와 방향으로 실행합니다.",
            "직전에 시전한 마법을 다시 실행합니다.", "원본의 트리거를 유지해 지정한 각도로 새 탄을 복제합니다.",
            "진입한 투사체의 설계도와 속도를 저장합니다. 영역 하나당 최대 24개입니다.", "이 영역이 흡수한 탄을 다시 발사합니다.",
            "진입한 투사체의 이동과 내부 시간을 잠시 멈춥니다.", "진입한 탄의 진행 방향을 반대로 돌립니다.",
            "들어온 투사체를 소멸 효과 없이 지웁니다.", "진입한 투사체가 소멸할 때 실행할 가지를 덧붙입니다.",
            "주변 투사체를 중심으로 휘게 합니다. 주기마다 조건과 함께 사용하세요.", "진입한 탄의 속도와 크기를 곱합니다.",
            "이 설계도를 처음부터 다시 실행합니다. 지연이나 확률 조건과 함께 사용하세요.", "가장 가까운 표적을 향해 아래의 가지를 실행합니다.",
            "02 구역에서 물구슬을 만듭니다. 잠시 떠 있다가 떨어져 지형을 따라 흐릅니다.",
            "02 구역의 지면에 생성합니다. 플레이어나 관문과 겹치면 생성할 수 없습니다.",
            "02 구역에서 물질을 만듭니다. 비와 분출은 설정한 시간 동안 총량을 나눠서 생성합니다.",
            "02 구역의 주변 물질을 바꿉니다. 액체는 종류별로 저장하고 R로 비웁니다.",
            "투사체나 영역이 조건에 들어설 때 한 번 발동합니다. 아래 가지의 현재 위치는 감지한 지점입니다."
        };

        static string Name(Rune r) => Names[(int)r];
        string Summary(Inscription n) => n.rune switch
        {
            Rune.Matter => $"{Materials[(int)n.medium]} · {Shapes[(int)n.pattern]}",
            Rune.Alter => Actions[(int)n.process],
            Rune.Observe => Events[(int)n.condition]+(n.condition==Condition.Touch?" · "+Materials[(int)n.medium]:""),
            Rune.Flood => $"물구슬  ·  {n.FloodLitres:0} L",
            Rune.Build => $"{Structures[(int)n.structure]} · {n.height:0.#}m",
            Rune.Bolt or Rune.Field or Rune.Blast or Rune.Beam=>Styles[(int)n.aspect]+
                (n.aspect==Aspect.Frost ? $"  {n.Temperature}°C":"")+
                (n.rune==Rune.Bolt?"   ·   "+Paths[(int)n.motion]:"")+"\n"+Stats(n),
            Rune.Near=>$"반경 {n.radius:0.#} m",
            Rune.Amplify=>$"속도와 크기  ×{n.strength:0.#}",
            Rune.Pull=>$"세기 {n.strength:0.#}",
            Rune.After or Rune.Pulse or Rune.Delay or Rune.Freeze => $"    {n.time:0.##}초",
            Rune.Repeat => $"{n.count}회   ·   {n.time:0.##}초 간격",
            Rune.Fan => $"{n.count}갈래   ·   {n.angle:0}°",
            Rune.Every => $"{n.count}번째마다",
            Rune.Invoke => "    " + (book.Lookup(n.link)?.title ?? "선택 필요"),
            Rune.Copy => $"    {n.angle:0}°",
            Rune.Chance => $"    {n.strength:P0}",
            _ => ""
        };

        VisualElement Choices(string label)
        {
            var line=Box(details,"settingRow");
            Text(line,label,"section");
            var group = new VisualElement();
            group.AddToClassList("choices");
            line.Add(group);
            return group;
        }

        void Options(string label, string[] names, int value, Action<int> set)
        {
            var group = Choices(label);
            group.AddToClassList(names.Length==3?"three":names.Length==4||names.Length==2?"pairs":"four");
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                Btn(group,names[i],() => { Remember(); set(index); Rebuild(); }, i == value);
            }
        }

        void Scale(string name, float min, float max, float step, float value, Action<float> set)
        {
            var line=Box(details,"settingRow");
            var header=Box(line,"horizontal");
            Text(header,name,"section");
            Box(header,"spacer");
            var less=Btn(header,"−",null);
            less.AddToClassList("nudge");
            var label=new TextField {isDelayed=true,maxLength=9,value=value.ToString("0.##")};
            label.AddToClassList("value");
            header.Add(label);
            var more=Btn(header,"＋",null);
            more.AddToClassList("nudge");
            var s = new Slider(min,max) { value = value };
            bool changed = false;
            s.RegisterCallback<PointerDownEvent>(_ => changed = false,TrickleDown.TrickleDown);
            s.RegisterValueChangedCallback(e => {
                if (!changed) { Remember(); changed = true; }
                float v = Mathf.Clamp(Mathf.Round(e.newValue / step)*step,min,max);
                set(v);
                s.SetValueWithoutNotify(v);
                label.SetValueWithoutNotify(v.ToString("0.##"));
                RefreshCaption();
            });
            label.RegisterValueChangedCallback(e=>{
                changed=false;
                if(float.TryParse(e.newValue,out float number) && float.IsFinite(number))
                    s.value=Mathf.Clamp(number,min,max);
                label.SetValueWithoutNotify(s.value.ToString("0.##"));
            });
            void Nudge(int sign)
            {
                changed=false;
                s.value=Mathf.Clamp(s.value+step*sign,min,max);
            }
            less.clicked+=()=>Nudge(-1);
            more.clicked+=()=>Nudge(1);
            s.RegisterCallback<WheelEvent>(e=>{
                Nudge(e.delta.y<0?1:-1);
                e.StopPropagation();
            },TrickleDown.TrickleDown);
            line.Add(s);
        }

        void DrawProperties()
        {
            details.Clear();
            var n = selected;
            var k = n.rune;
            var head = root.Q("inspectorHead");
            head.Clear();
            Box(head,"stone").Add(pixels.Sign(k,48));
            var words=Box(head,"descriptor");
            Text(words,k==Rune.Cast?"시작점":Families[(int)RuneDefinition.Group(k)]+"   /   "+n.id.ToString("D2"),"section").style.color=RuneColor(k);
            Text(words,Name(k),"heading");
            if(n.IsLeaf)Btn(details,"끝 룬   ·   앞 룬으로 돌아가기",()=>Select(draft.Find(n.parent)));
            else if(Seal(n))Btn(details,"발동 조건 편집   ·   "+Caption(n),()=>EditSeal(n));
            else Text(details,n.IsBody?"다음 룬을 놓으면 발동 조건을 고릅니다":"왼쪽의 밝은 룬을 이어 붙일 수 있습니다","info");
            DrawSockets(n);
            if(!n.Socketable) Text(details,Hints[(int)k],"info");
            if(!HasParameters(k))
            {
                if(n.IsLeaf)return;
                Text(details,"연결 가능한 룬","section");
                var picks=Box(details,"palette");
                foreach(var r in RuneDefinition.All)
                    if(Allowed(n,r,null))Piece(picks,r);
                return;
            }
            if(k is Rune.Matter or Rune.Alter or Rune.Observe)
            {
                if(k!=Rune.Observe)
                {
                    Options("위치",Origins,(int)n.origin,i=>n.origin=(Origin)i);
                    Scale("반경 (m)",.4f,4,.2f,n.radius,v=>n.radius=v);
                }
                if(k==Rune.Alter)Options("조작",Actions,(int)n.process,i=>{
                    n.process=(Process)i;
                    n.degrees=n.process==Process.Cool?-30:180;
                    if(n.process is Process.Accelerate or Process.Gravity)n.strength=2;
                    if(n.process==Process.Launch)n.strength=10;
                    if(n.process is Process.Absorb or Process.Release && n.medium>Medium.Acid)n.medium=Medium.Water;
                });
                if(k==Rune.Observe)Options("조건",Events,(int)n.condition,i=>n.condition=(Condition)i);
                if(k==Rune.Matter || k==Rune.Observe && n.condition==Condition.Touch ||
                    k==Rune.Alter && n.process is Process.Convert or Process.Absorb or Process.Release)
                    Options("물질",k==Rune.Alter && n.process is Process.Absorb or Process.Release?Liquids:Materials,(int)n.medium,i=>{
                        n.medium=(Medium)i;
                        if(k==Rune.Matter)n.aspect=n.medium switch {
                            Medium.Water or Medium.Steam=>Aspect.Water,Medium.Ice=>Aspect.Frost,
                            Medium.Powder or Medium.Lava=>Aspect.Fire,Medium.Acid=>Aspect.Wind,
                            Medium.Gas or Medium.Oil=>Aspect.Sun,_=>Aspect.Arcane};
                        n.degrees=n.medium switch {Medium.Lava=>1250, Medium.Steam=>110, Medium.Ice=>-25,_=>20};
                    });
                if(k==Rune.Matter)
                {
                    Options("형태",Shapes,(int)n.pattern,i=>n.pattern=(Pattern)i);
                    if(n.pattern is Pattern.Stream or Pattern.Rain)
                    {
                        Scale("지속 (초)",.2f,10,.2f,n.time,v=>n.time=v);
                        Scale("초속 (m)",1,12,1,n.speed,v=>n.speed=v);
                    }
                }
                if(k==Rune.Matter || k==Rune.Alter && n.process is Process.Absorb or Process.Release ||
                    k==Rune.Observe && n.condition==Condition.Absorb)
                    Scale("부피 (L)",80,1920,80,n.count*80,v=>n.count=(int)v/80);
                if(k==Rune.Matter || k==Rune.Alter && n.process is Process.Heat or Process.Cool ||
                    k==Rune.Observe && n.condition is Condition.Cold or Condition.Hot)
                    Scale("온도 (°C)",k==Rune.Alter&&n.process==Process.Heat?20:-100,
                        k==Rune.Alter&&n.process==Process.Cool?0:1600,5,n.degrees,v=>n.degrees=(int)v);
                if(k==Rune.Alter)
                {
                    if(n.process==Process.Convert)Options("바꿀 물질",Materials,(int)n.product,i=>n.product=(Medium)i);
                    if(n.process is Process.Invert or Process.Halt or Process.Gravity)Scale("지속 (초)",.2f,10,.2f,n.time,v=>n.time=v);
                    if(n.process is Process.Accelerate or Process.Gravity)Scale("배율",.2f,5,.2f,n.strength,v=>n.strength=v);
                    if(n.process is Process.Push or Process.Pull or Process.Launch)Scale("세기",1,12,1,n.strength,v=>n.strength=v);
                }
                return;
            }
            if(k is Rune.Build or Rune.Flood)
            {
                Options("생성 위치",new[]{"현재 위치","조준점",k==Rune.Build?"플레이어 앞":"플레이어"},Mathf.Min(2,(int)n.origin),i=>n.origin=(Origin)i);
                if(k==Rune.Build)
                {
                    Options("형태",Structures,(int)n.structure,i=>n.structure=(Structure)i);
                    Scale("높이 (m)",.4f,3.8f,.2f,n.height,v=>n.height=v);
                }
                if(k==Rune.Flood)
                    Scale("물의 양 (L)",110,4650,10,n.FloodLitres,v=>n.radius=Mathf.Sqrt(v*255/(118*8*Mathf.PI))*.2f);
                else Scale("반경 (m)",.6f,4,.2f,n.radius,v=>n.radius=v);
                return;
            }
            if (k is Rune.Bolt or Rune.Field or Rune.Blast or Rune.Beam or Rune.Warp)
                Options("속성",Styles,(int)n.aspect,i => n.aspect = (Aspect)i);
            if(n.aspect==Aspect.Frost && k is Rune.Bolt or Rune.Field or Rune.Blast or Rune.Beam)
                Scale("온도 (°C)  ≤ -10",-80,0,1,n.Temperature,v=>n.thermalOffset=(int)v+25);
            if (k is Rune.Bolt or Rune.Field or Rune.Blast or Rune.Beam)
                Options("생성 위치",Origins,(int)n.origin,i => n.origin = (Origin)i);
            if (k == Rune.Bolt)
            {
                Options("경로",Paths,(int)n.motion,i => {
                    var old = n.motion;
                    n.motion=(PathMode)i;
                    if(!n.SocketsValid())
                    {
                        n.motion=old;
                        feedback.text="경로를 바꾸려면 관통·도탄 강화를 먼저 빼세요.";
                    }
                });
                Scale("속도 (m/s)",1,60,.5f,n.speed,v => n.speed=v);
            }
            if (k is Rune.Bolt or Rune.Beam)
                Scale("굵기 (m)",.05f,1.4f,.01f,n.radius,v => n.radius=v);
            if (k is Rune.Field or Rune.Blast or Rune.Near)
                Scale("반경 (m)",.5f,10,.1f,n.radius,v => n.radius=v);
            if (k is Rune.Field or Rune.Bolt or Rune.Freeze or Rune.Pulse or Rune.Delay or Rune.After or Rune.Repeat)
                Scale(k is Rune.Pulse or Rune.Repeat ? "간격 (초)" : "시간 (초)",k==Rune.Delay?0:.1f,30,.1f,n.time,v => n.time=v);
            if (k is Rune.Fan or Rune.Repeat or Rune.Every) Scale("개수",1,24,1,n.count,v => n.count=(int)v);
            if (k is Rune.Fan or Rune.Copy) Scale("각도 (°)",k == Rune.Copy ? -180 : 0,k == Rune.Copy ? 180 : 360,1,n.angle,v => n.angle=v);
            if (k == Rune.Chance) Scale("확률 (%)",0,100,1,n.strength*100,v => n.strength=v*.01f);
            if (k == Rune.Amplify) Scale("배율",.1f,4,.1f,n.strength,v => n.strength=v);
            if (k == Rune.Pull) Scale("세기",1,18,.5f,n.strength,v => n.strength=v);
            if (k == Rune.Invoke)
            {
                var list = Choices("호출할 설계도");
                void Link(SpellRecipe skill) => Btn(list,skill.title,() => { Remember(); n.link=skill.key; Rebuild(); },skill.key==n.link);
                foreach (var skill in book.Saved) Link(skill);
                foreach (var skill in book.Examples) Link(skill);
            }
        }

        static bool HasParameters(Rune k) => k is Rune.Bolt or Rune.Field or Rune.Beam or Rune.Blast or Rune.Warp
            or Rune.Matter or Rune.Alter or Rune.Observe or Rune.Flood or Rune.Build or Rune.Near or Rune.Copy or Rune.Amplify or Rune.Invoke or Rune.Freeze or Rune.After or Rune.Pulse
            or Rune.Pull or Rune.Delay or Rune.Repeat or Rune.Chance or Rune.Every or Rune.Fan;

        bool CanConnect(Inscription n,Rune r)=>RuneDefinition.CanConnect(draft,n,r);
    }
}
