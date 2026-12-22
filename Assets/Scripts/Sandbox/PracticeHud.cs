using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        sealed class Tile
        {
            public VisualElement box, fill;
            public SpellGlyph glyph;
        }

        sealed class Popup
        {
            public TrainingTarget target;
            public Label label;
            public int amount;
            public float born = -5;
        }

        [SerializeField] Environment.RangeGate gate;
        readonly Tile[] belt = new Tile[5];
        readonly Popup[] popups = new Popup[8];
        Label equipped;
        VisualElement guide,manual,movement,monitor;
        Label hits, stats, history, notice, chainCount, dashLabel;
        VisualElement cross, chain, chainBar, dashBar;
        float hitTime = -5, switchTime, refresh;
        bool experimentBar;
        SpellRecipe displayedSpell;
        int lastSlot = -1, targetSlot;
        string tip;
        static readonly Color Ink = new(.12f,.18f,.22f);
        static readonly Color Jade = new(.47f,.86f,.76f);

        static VisualElement Box(VisualElement parent, string css)
        {
            var box = new VisualElement();
            box.AddToClassList(css);
            parent.Add(box);
            return box;
        }

        static void Display(VisualElement el, bool on) =>
            el.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        static Color Accent(SpellRecipe recipe) => Color.Lerp(SpellVisual.Tint(SpellVisual.First(recipe)),new Color(1,.94f,.8f),.28f);

        void InitHud()
        {
            equipped=root.Q<Label>("equippedName");
            guide=root.Q("guide");manual=root.Q("manual");movement=root.Q("movement");monitor=root.Q("monitor");
            hits = root.Q<Label>("hits");
            stats = root.Q<Label>("stats");
            history = root.Q<Label>("history");
            notice = root.Q<Label>("notice");
            cross = root.Q("reticle");
            chain = root.Q("chain");
            chainBar = root.Q("chainBar");
            chainCount = root.Q<Label>("chainCount");
            dashBar = root.Q("dashBar");
            dashLabel = root.Q<Label>("dashLabel");
            root.Q("dashIcon").Add(new SpellGlyph("dash",RuneEtching.Gold,24));
            root.Q("scopeIcon").Add(new SpellGlyph("target",Jade,26));
            root.Q("brand").Add(new SpellGlyph("mirror",RuneEtching.Gold,36));
            for (int i=0;i<belt.Length;i++)
            {
                var tile = belt[i] = new Tile();
                tile.box = Box(root.Q("slots"),"slot");
                RuneEtching.Plate(tile.box,RuneEtching.Gold,true);
                tile.glyph = new SpellGlyph("spark",Color.white,34);
                tile.box.Add(tile.glyph);
                Text(tile.box,(i+1).ToString(),"number");
                tile.fill = Box(Box(tile.box,"cooldown"),"progress");
            }
            for (int i=0;i<popups.Length;i++)
            {
                popups[i] = new Popup { label = Text(hud,"","hitText") };
                Display(popups[i].label,false);
            }
            cross.generateVisualContent += DrawCross;
            world.Struck += OnHit;
            world.Cleared += ClearHits;
            InitSettings();
        }

        void ClearHits()
        {
            hitTime = -5;
            foreach (var p in popups) { p.born = -5; Display(p.label,false); }
        }

        void OnHit(TrainingTarget t, bool direct)
        {
            hitTime = Time.unscaledTime;
            Popup pop = null;
            foreach (var candidate in popups)
                if (candidate.target == t && hitTime - candidate.born < .24f) { pop = candidate; break; }
            if (pop == null)
            {
                pop = popups[targetSlot++%popups.Length];
                pop.target = t;
                pop.amount = 0;
            }
            pop.born = hitTime;
            pop.amount++;
            pop.label.text = pop.amount > 1 ? $"{pop.amount} HIT" : "HIT";
            Display(pop.label,true);
            refresh = 0;
        }

        float HitPulse => Mathf.Clamp01(1 - (Time.unscaledTime-hitTime)/.21f);

        void DrawCross(MeshGenerationContext context)
        {
            var p = context.painter2D;
            var center = new Vector2(36,36);
            float hit = HitPulse;
            float gap = (controls.CameraRig.Precision ? 4 : 7) + caster.Recovery*5;
            void Tick(Vector2 a,Vector2 b,Color color,float width)
            {
                p.lineWidth = width;
                p.strokeColor = color;
                p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
            }
            for (int i=0;i<4;i++)
            {
                var dir = i==0 ? Vector2.right : i==1 ? Vector2.up : i==2 ? Vector2.left : Vector2.down;
                var side = new Vector2(-dir.y,dir.x);
                Tick(center+dir*(gap-1),center+dir*(gap+7),Ink,4);
                Tick(center+dir*gap,center+dir*(gap+6),caster.OverTarget ? new Color(1,.65f,.17f) : Color.white,2);
                if (hit > 0)
                {
                    var diagonal = (dir+side)*.7071f;
                    float r = 9 + (1-hit)*6;
                    Tick(center+diagonal*r,center+diagonal*(r+12),new Color(.09f,.1f,.14f,hit),5);
                    Tick(center+diagonal*r,center+diagonal*(r+11),new Color(1,1,1,Mathf.Sqrt(hit)),2.8f);
                }
            }
            Tick(center-Vector2.right*2,center+Vector2.right*2,Ink,4);
            Tick(center-Vector2.right,center+Vector2.right,Color.white,2);
        }

        static string Hint(SpellRecipe recipe)
        {
            foreach (var n in recipe.nodes)
                if (n.rune is Rune.Field or Rune.Warp or Rune.Flood or Rune.Build or Rune.Matter or Rune.Alter || n.motion == PathMode.Orbit) return "좌클릭  ·  단발";
            return "좌클릭  ·  연사";
        }

        void SelectSlot()
        {
            experimentBar=book.Experimenting;
            displayedSpell=book.Current;
            lastSlot = book.Slot;
            switchTime = Time.unscaledTime;
            tip = book.Current.key switch
            {
                "lab-water" => "조준점에 물구슬을 만들어 떨어뜨립니다",
                "lab-storm" => "물에 맞히면 연결된 웅덩이 전체에 전기가 퍼집니다",
                "lab-ice" => "냉기 -25°C   ·   물과 지면을 얼립니다",
                "lab-wall" => "빈 지면을 조준하면 석벽이 생깁니다",
                "starter-mirror" => "거울을 설치한 뒤 투사체를 통과시키세요",
                "starter-vault" => "투사체를 저장한 뒤 F로 방출하세요",
                "starter-time" => "영역에 진입한 탄을 3초 동안 정지합니다",
                "starter-inject" => "통과한 탄이 소멸할 때 서리 파편이 나옵니다",
                "starter-echo" => "직전에 쓴 마법을 다시 시전합니다",
                _ => ""
            };
            for (int i=0; i<5; i++)
            {
                bool on = lastSlot == i;
                var tile = belt[i];
                var recipe = book.Equipped(i);
                var color = Accent(recipe);
                tile.glyph.Set(SpellGlyph.Shape(recipe),color);
                if(on)equipped.text=recipe.title+"    ·    "+Hint(recipe);
                tile.box.EnableInClassList("active",on);
                tile.box.MarkDirtyRepaint();
                tile.fill.style.backgroundColor = color;
                tile.fill.style.width = Length.Percent(100);
                tile.box.style.scale = new Scale(Vector3.one);
            }
        }

        void LateUpdate()
        {
            if (controls.Editing || controls.HelpOpen) return;
            if (lastSlot != book.Slot || experimentBar!=book.Experimenting || displayedSpell!=book.Current) SelectSlot();
            float now = Time.unscaledTime;
            var size = new Vector2(hud.resolvedStyle.width, hud.resolvedStyle.height);
            Vector2 point = caster.Reticle;
            cross.style.left = point.x*size.x/Screen.width - 36;
            cross.style.top = (1-point.y/Screen.height)*size.y - 36;
            cross.MarkDirtyRepaint();
            foreach (var pop in popups)
            {
                if (!pop.target || now-pop.born > .55f)
                {
                    if (pop.label.style.display.value != DisplayStyle.None) Display(pop.label,false);
                    continue;
                }
                float t = (now-pop.born)/.55f;
                var pos = caster.View.WorldToViewportPoint(pop.target.Point+Vector3.up*.93f);
                pop.label.style.left = size.x*pos.x-52;
                pop.label.style.top = size.y*(1-pos.y)-26-36*t;
                pop.label.style.opacity = pos.z > 0 ? 1-Mathf.SmoothStep(0,1,(t-.52f)*2.1f) : 0;
                pop.label.style.scale = new Scale(Vector3.one*(1+.31f*Mathf.Exp(-t*10)));
            }
            var active = belt[book.Slot];
            active.fill.style.width = Length.Percent((1-caster.Recovery)*100);
            active.box.style.scale = new Scale(Vector3.one*(1-.045f*Mathf.Exp(-(now-switchTime)*18)));
            dashBar.style.width = Length.Percent(100*caster.Motor.DashReady);
            Display(chain,world.ChainLife>0);
            chain.EnableInClassList("recording",controls.Inspecting);
            chainBar.style.width = Length.Percent(world.ChainLife*100);
            if (now < refresh) return;
            refresh = now+.08f;
            bool guideOn=controls.Inspecting || now<7;
            Display(guide,guideOn);
            Display(monitor,guideOn || now-hitTime<2.7f || gate && gate.Inside && now-switchTime<3);
            Display(manual,controls.Inspecting || world.Stored>0 || book.Current.nodes.Exists(n=>n.rune==Rune.Signal));
            Display(movement,guideOn || caster.Motor.DashReady<1);
            Display(equipped,controls.Inspecting || now-switchTime<2.8f);
            hits.text = world.Hits.ToString("D2");
            stats.text = gate && gate.Exploring ? gate.expedition.Stats : gate && gate.Inside ?
                $"파괴  {gate.Ground.Removed:N0}    연소  {gate.Ground.Burning}    B  수조    R  복원    G  {(book.Experimenting?"내 마법":"실험 슬롯")}" : $"활성  {world.Active} / {world.Limit}";
            chainCount.text = $"{world.Chain}   COMBO";
            dashLabel.text = caster.Motor.DashReady >= 1 ? "Q   대시" : "회복 중";
            Display(history,controls.Inspecting);
            if (controls.Inspecting) history.text = world.History + (gate && gate.Exploring?"\nR   시전 정리      P   일시 정지      T   감속":"\nR   초기화      P   일시 정지      T   감속");
            notice.text = world.Limited ? "실행 한도 도달    R  초기화" :
                controls.Paused ? "일시 정지    .  한 프레임    P  재개" :
                gate && gate.Hint!=null ? gate.Hint :
                caster.Motor.LimitedFlight && caster.Motor.Fuel<1 ? $"비행  {caster.Motor.Fuel:P0}    착지 시 충전" :
                world.Stored > 0 ? $"저장한 마법  {world.Stored}    F  방출" :
                world.Frozen > 0 ? $"시간 정지  {world.Frozen}" :
                book.Testing ? "임시 시험    Tab  편집 계속" :
                Time.timeScale < .99f && Time.timeScale >= .1f && HitPulse == 0 ? $"×{Time.timeScale:0.##}    T  시간 조절" :
                now-switchTime < 3 ? tip : "";
            Display(notice,notice.text.Length>0);
        }

        void InitSettings()
        {
            var grid = root.Q("settings");
            var keys = Box(grid,"settingsColumn");
            var options = Box(grid,"settingsColumn");
            void Key(string name,string action)
            {
                var row = Box(keys,"shortcut");
                Text(row,name,"bold"); Text(row,action,"minor");
            }
            Key("WASD  /  Shift","이동  /  달리기");
            Key("Space  /  Q","점프·길게 비행 / 대시");
            Key("좌클릭","시전 · 누르면 연사");
            Key("우클릭  /  C","조준 / 앉기·공중 급강하");
            Key("휠 · 1 – 5  /  E","슬롯 선택  /  직전 슬롯");
            Key("F  /  R","수동 발동  /  초기화");
            Key("Tab  /  H","마법 공방  /  발동 기록");
            Key("T  /  P  /  .","감속  /  정지  /  한 프레임");
            Key("Esc","마우스 해제 · 클릭으로 복귀");

            var rig = controls.CameraRig;
            void Adjust(string name,float min,float max,float value,System.Action<float> apply)
            {
                var label = Text(options,$"{name}     {value:P0}","section");
                var slider = new Slider(min,max) { value = value };
                slider.RegisterValueChangedCallback(e => { label.text = $"{name}     {e.newValue:P0}"; apply(e.newValue); });
                options.Add(slider);
            }
            void Switch(string name,bool state,System.Action<bool> apply)
            {
                var toggle = new Toggle(name) { value = state };
                toggle.RegisterValueChangedCallback(e => apply(e.newValue));
                options.Add(toggle);
            }
            Adjust("시점 감도",.2f,2.5f,rig.Sensitivity,v=>rig.Sensitivity=v);
            Adjust("화면 반동",0,1.5f,rig.Feedback,v=>rig.Feedback=v);
            Adjust("효과음",0,1.5f,world.Effects.Gain,v=>world.Effects.Gain=v);
            Switch("직격 순간 감속",controls.HitPause,v=>controls.HitPause=v);
            Switch("비행 시간 제한",caster.Motor.LimitedFlight,v=>caster.Motor.LimitedFlight=v);
            Switch("자유 조준",rig.FreeAim,v=>rig.FreeAim=v);
            Text(options,"자유 조준을 켜면 커서가 조준점이 되고 우클릭을 누르는 동안만 시점이 회전합니다.","info");
            Bind("resume",()=>controls.Help(false));
        }

        public void ShowHelp(bool active) => Display(root.Q("help"),active);
    }
}
