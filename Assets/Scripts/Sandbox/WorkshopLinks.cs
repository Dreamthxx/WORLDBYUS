using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        // Conditions retain their IDs for saved recipes, shared branches and cast traces.
        static bool Seal(Inscription n)=>n!=null && (n.IsEvent || n.rune==Rune.Delay);
        static bool Trigger(Rune r)=>RuneDefinition.Group(r)==RuneGroup.Trigger;
        static bool Timed(Rune r)=>r is Rune.Delay or Rune.After or Rune.Pulse;
        static string Caption(Inscription n)=>n.rune switch {
            Rune.Delay=>n.time==0?"즉시":$"{n.time:0.##}초 후",
            Rune.After=>$"생존 {n.time:0.##}초",
            Rune.Pulse=>$"{n.time:0.##}초마다",
            Rune.Hit=>"적중", Rune.Expire=>"소멸", Rune.Enter=>"진입",
            Rune.Near=>"접근", Rune.OnMove=>"이동", Rune.Signal=>"수동",
            Rune.OnCast=>"다음 시전", Rune.Bounce=>"반사", Rune.Observe=>"환경 감지",
            _=>Name(n.rune)
        };
        static string HereLabel(Inscription link)=>link.rune switch {
            Rune.Hit=>"적중점", Rune.Expire=>"소멸점", Rune.Enter=>"진입한 탄",
            Rune.Observe=>"감지점", Rune.Delay=>"기준점", _=>"발동 지점"
        };
        string Reason(Inscription parent,Rune r)
        {
            if(parent==null)return "연결할 룬을 선택하세요";
            if(parent.IsLeaf)return "여기서 끝납니다. 앞 룬에서 새 가지를 만드세요";
            if(Replaceable(parent,r))return "아래에 연결된 룬이 현재 발동 조건을 필요로 합니다";
            if(r==Rune.Enter)return "마법 영역에만 연결할 수 있습니다";
            if(Trigger(r))return r is Rune.Hit or Rune.Bounce?"투사체에 연결하세요":"투사체나 마법 영역에 연결하세요";
            if(r is Rune.Release or Rune.Pull)return "마법 영역의 주기 등 발동 조건이 필요합니다";
            if(r==Rune.Copy)return "투사체의 적중 또는 마법 영역의 진입에 연결하세요";
            return "마법 영역 → 진입 조건이 필요합니다";
        }

        VisualElement linkShade,linkPanel;
        SpellRecipe proposal;
        Inscription edge,focusAfter;
        static readonly Rune[] Conditions={Rune.Delay,Rune.Hit,Rune.Expire,Rune.Pulse,Rune.After,
            Rune.Enter,Rune.Bounce,Rune.Near,Rune.Signal,Rune.OnCast,Rune.OnMove,Rune.Observe};

        internal bool CloseLink()
        {
            if(linkShade==null)return false;
            linkShade.RemoveFromHierarchy();
            linkShade=linkPanel=null;proposal=null;edge=focusAfter=null;
            feedback.text=Guide;
            return true;
        }

        void EditSeal(Inscription n)
        {
            Select(n);
            if(!Seal(n))return;
            var next=draft.Clone();
            OpenLink(next,next.Find(n.id),next.Find(n.id));
        }

        void InsertDelay(Inscription child)
        {
            if(draft.nodes.Count>=SpellRecipe.MaxNodes){feedback.text="룬 64개 제한에 도달했습니다";return;}
            var next=draft.Clone();
            var link=next.Add(Rune.Delay,next.Find(child.parent));
            link.time=1;
            var target=next.Find(child.id);
            target.parent=link.id;
            OpenLink(next,link,target);
        }

        void OpenLink(SpellRecipe next,Inscription link,Inscription focus)
        {
            HideTip();StopTrace();
            proposal=next;edge=link;focusAfter=focus;
            linkShade=Box(editor,"linkShade");
            linkShade.RegisterCallback<PointerDownEvent>(e=>{if(e.target==linkShade)CloseLink();});
            linkPanel=Box(linkShade,"linkPanel");
            DrawLink();
        }

        bool Permitted(Rune kind)=>RuneDefinition.CanReplace(proposal,edge,kind);

        void ChooseCondition(Rune kind,bool instant=false)
        {
            if(!Permitted(kind))return;
            bool wasDelay=edge.rune==Rune.Delay;
            if(edge.rune!=kind)
            {
                edge.rune=kind;
                RuneDefinition.Initialize(edge,kind);
                if(kind==Rune.Delay)edge.time=1;
                foreach(var child in proposal.nodes)
                    if(child.parent==edge.id && child.rune==Rune.Bolt)
                    {
                        if(kind==Rune.Delay && child.origin==Origin.Here)child.origin=Origin.Player;
                        if(wasDelay && child.origin==Origin.Player)child.origin=Origin.Here;
                    }
            }
            if(instant)edge.time=0;
            else if(edge.time==0)edge.time=1;
            DrawLink();
        }

        void DrawLink()
        {
            linkPanel.Clear();
            var parent=proposal.Find(edge.parent);
            var children=proposal.nodes.FindAll(c=>c.parent==edge.id);
            var head=Box(linkPanel,"horizontal");
            head.Add(pixels.Sign(parent.rune,28));
            Text(head,Name(parent.rune),"heading");
            Text(head,"  →  ","section");
            if(children.Count>0)
            {
                head.Add(pixels.Sign(children[0].rune,28));
                Text(head,Name(children[0].rune)+(children.Count>1?$" 외 {children.Count-1}개":""),"heading");
            }
            else Text(head,"다음 룬","minor");
            Box(head,"spacer");
            Text(head,"발동 조건","section");
            var grid=Box(linkPanel,"linkChoices");
            void Choice(Rune r,string caption,bool instant=false)
            {
                if(!parent.Accepts(r) || !RuneDefinition.CanConnect(proposal,parent,r))return;
                var b=Btn(grid,"",()=>ChooseCondition(r,instant),edge.rune==r && (edge.time==0)==instant);
                b.Add(pixels.Sign(r,20));
                Text(b,caption,"linkText");
                b.SetEnabled(Permitted(r));
            }
            Choice(Rune.Delay,"즉시",true);
            foreach(var kind in Conditions)
                Choice(kind,kind switch {Rune.Delay=>"지연",Rune.After=>"생존 시간",Rune.Pulse=>"주기",_=>Caption(new Inscription(kind))});
            string hint=edge.rune switch {
                Rune.Delay when edge.time==0=>"앞 룬이 발동하는 순간 함께 실행합니다.",
                Rune.Delay when parent.IsBody=>"첫 마법이 생긴 순간부터 시간을 셉니다. 먼저 사라져도 실행합니다.",
                Rune.Bounce when parent.motion!=PathMode.Ricochet && parent.Bonus(Boost.Bounce)==0=>"반사 경로나 도탄 강화를 적용해야 발동합니다.",
                _=>Hints[(int)edge.rune]
            };
            Text(linkPanel,hint,"info");
            if(Timed(edge.rune) && edge.time>0)
            {
                var row=Box(linkPanel,"horizontal");
                Text(row,edge.rune==Rune.Pulse?"간격":"시간","section");
                var less=Btn(row,"−",null);
                var slider=new Slider(.1f,30){value=edge.time};
                slider.AddToClassList("spacer");row.Add(slider);
                var more=Btn(row,"+",null);
                var value=Text(row,$"{edge.time:0.##}초","linkValue");
                slider.RegisterValueChangedCallback(e=>{
                    edge.time=Mathf.Clamp(Mathf.Round(e.newValue*10)*.1f,.1f,30);
                    value.text=$"{edge.time:0.##}초";
                    slider.SetValueWithoutNotify(edge.time);
                });
                less.clicked+=()=>slider.value-=.1f;
                more.clicked+=()=>slider.value+=.1f;
            }
            if(children.Count==1 && children[0].rune is Rune.Bolt or Rune.Field or Rune.Beam or Rune.Blast or Rune.Build or Rune.Flood or Rune.Matter or Rune.Alter)
            {
                var child=children[0];
                var row=Box(linkPanel,"horizontal");
                Text(row,"생성 위치","section");
                Box(row,"spacer");
                void Place(Origin origin,string label)=>Btn(row,label,()=>{child.origin=origin;DrawLink();},child.origin==origin);
                Place(Origin.Here,edge.rune==Rune.Delay && parent.IsBody?"출발점":HereLabel(edge));
                Place(Origin.Player,child.rune==Rune.Build?"시전자 앞":"시전자");
                Place(Origin.Aim,"조준점");
                if(child.rune is not (Rune.Build or Rune.Flood))Place(Origin.Above,"상공");
            }
            if(children.Count>1)Text(linkPanel,"같은 조건에서 갈라진 모든 가지에 적용됩니다. 위치는 각 룬에서 조정하세요.","info");
            var footer=Box(linkPanel,"horizontal");footer.AddToClassList("linkFooter");
            Text(footer,Caption(edge),"heading");
            Box(footer,"spacer");
            Btn(footer,"취소",()=>CloseLink());
            Btn(footer,"적용",ApplyLink).AddToClassList("primary");
            RuneEtching.Frame(linkPanel);
        }

        void ApplyLink()
        {
            if(!RuneDefinition.ConnectionsValid(proposal))return;
            var next=proposal;var focus=focusAfter;
            string label=Caption(edge);
            CloseLink();
            CommitBranch(next,focus,label+"   ·   연결선의 조건을 누르면 다시 편집합니다");
        }
    }
}
