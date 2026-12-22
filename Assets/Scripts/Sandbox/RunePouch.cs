using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        const string Guide="밝은 룬으로 연결   ·   선의 조건을 눌러 편집   ·   강화는 소켓에";
        static readonly string[] Families={"발현","물질과 환경","발동 조건","흐름 제어","마법 간섭"};
        readonly VisualElement[] pieces=new VisualElement[RuneDefinition.All.Length];
        readonly RunePixels pixels=new();
        void InitPouch()
        {
            inventory.RegisterCallback<GeometryChangedEvent>(e=>inventory.EnableInClassList("short",e.newRect.height<641));
            Bind("runes",()=>Browse(false));
            Bind("books",()=>Browse(true));
            InitHints();
            for(int group=0;group<Families.Length;group++)
            {
                if(group==1)BuildBoostShelf();
                var head=Box(inventory,"groupHead");head.AddToClassList("horizontal");
                Text(head,Families[group],"section").style.color=RuneEtching.Tints[group];
                Box(head,"groupRule");
                var grid=Box(inventory,"palette");
                if(group==(int)RuneGroup.Trigger)grid.AddToClassList("six");
                foreach(var r in RuneDefinition.All)
                    if(r!=Rune.Cast && (int)RuneDefinition.Group(r)==group)
                        pieces[(int)r]=Piece(grid,r);
                Text(head,grid.childCount.ToString("D2"),"groupCount");
            }
        }
        void Click()=>world.Effects.Audio.Socket();
        void Browse(bool books)
        {
            browsing=books;
            Display(root.Q("shelfPage"),books);
            Display(root.Q("pouch"),!books);
            root.Q("runes").EnableInClassList("selected",!books);
            root.Q("books").EnableInClassList("selected",books);
            if(books)DrawShelf();
        }
        VisualElement Piece(VisualElement parent,Rune r)
        {
            var item=Box(parent,"piece");
            item.name=(details.Contains(parent)?"quick":"piece")+r;
            var stone=Box(item,"stone");
            stone.Add(pixels.Sign(r,32));
            RuneTip(item,r);
            item.RegisterCallback<NavigationSubmitEvent>(evt=>{ Attach(r,selected,null);evt.StopPropagation(); });
            item.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0 || pointer>=0)return;
                BeginGesture(e);supply=r;
                e.StopPropagation();
            });
            return item;
        }
        void Highlight(Inscription parent)
        {
            for(int i=1;i<GemNames.Length;i++)
            {
                var gem=inventory.Q("boost"+(Boost)i);
                gem.style.opacity=parent.AcceptsBoost((Boost)i,parent.Vacancy())?1:.28f;
            }
            foreach(var r in RuneDefinition.All)
                if(r!=Rune.Cast)pieces[(int)r].style.opacity=Allowed(parent,r,null)?1:.28f;
        }

        int pulse=-1,traceIndex=-1;
        float pulseStart;
        void TraceButton()
        {
            bool available=world.Trace.Count>0 && world.Matches(draft);
            root.Q<Button>("trace").SetEnabled(available);
        }
        void StopTrace()
        {
            if(traceIndex<0)return;
            traceIndex=pulse=-1;
            foreach(var card in cards.Values)
            {
                card.RemoveFromClassList("pulse");
                card.MarkDirtyRepaint();
            }
            tree.MarkDirtyRepaint();
            root.Q<Button>("trace").text="시전 기록";
        }
        void PlayTrace()
        {
            if(traceIndex>=0){StopTrace();feedback.text=Guide;return;}
            if(!world.Matches(draft))return;
            traceIndex=0;pulseStart=-10;
            root.Q<Button>("trace").text="재생 중지";
        }
        void AnimateTrace()
        {
            if(traceIndex<0)return;
            tree.MarkDirtyRepaint();
            if(Time.unscaledTime-pulseStart<.36f)return;
            if(traceIndex>=world.Trace.Count){StopTrace();feedback.text=Guide;return;}
            pulse=world.Trace[traceIndex++];
            pulseStart=Time.unscaledTime;
            foreach(var pair in cards)
            {
                pair.Value.EnableInClassList("pulse",pair.Key.id==pulse);
                pair.Value.MarkDirtyRepaint();
                if(pair.Key.id==pulse)feedback.text=$"최근 시전     {traceIndex} / {world.Trace.Count}     {Name(pair.Key.rune)}";
            }
        }
    }
}
