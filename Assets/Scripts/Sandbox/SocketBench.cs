using System;
using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        static readonly string[] GemNames={"빈 소켓","신속","거대화","지속","확장","추가 발사","관통","도탄","가속 시전"};
        static readonly string[] GemHints={
            "강화 룬을 이 칸으로 끌어다 놓으세요.",
            "투사체의 이동 속도를 높입니다.\n최대 90 m/s.",
            "투사체와 광선의 굵기를 늘립니다. 최대 2.5 m.",
            "투사체와 마법 영역의 수명을 늘립니다. 최대 45초.",
            "폭발과 마법 영역의 반경을 늘립니다. 최대 15 m.",
            "투사체를 한 번에 더 쏩니다. 탄 사이의 각도는 6°입니다.",
            "충돌한 뒤에도 투사체가 계속 날아갑니다. 도탄이나 공전과 함께 쓸 수 없습니다.",
            "투사체가 충돌한 면에서 튕깁니다. 관통이나 공전과 함께 쓸 수 없습니다.",
            "시전석에 끼워 마법의 시전 간격을 줄입니다. 최대 60%."
        };
        static string GemName(Boost b)=>GemNames[(int)b];
        static string Delta(Socket s)=>(s.kind==Boost.Rapid?"−":"+")+s.value+(s.kind==Boost.Volley?"발":Socket.Counted(s.kind)?"회":"%");
        static string Stats(Inscription n)=>n.rune switch {
            Rune.Cast=>$"시전 간격  −{n.Faster}%",
            Rune.Bolt=>$"{n.Speed:0.#} m/s   ·   {n.Radius:0.##} m   ·   {n.Lifetime:0.#}초   ·   {n.Shots}발",
            Rune.Beam=>$"굵기   {n.Radius:0.##} m",
            Rune.Field=>$"반경   {n.Radius:0.#} m    ·    {n.Lifetime:0.#}초",
            Rune.Blast=>$"반경   {n.Radius:0.#} m",
            _=>""
        };
        readonly VisualElement[] slots=new VisualElement[Inscription.Capacity];
        int activeGem=-1,dropIndex=-1;
        Boost carry;
        Label finalStats;

        void BuildBoostShelf()
        {
            var head=Box(inventory,"groupHead");
            head.AddToClassList("horizontal");
            Text(head,"강화  ·  소켓","section").style.color=RunePixels.BoostInk;
            Box(head,"groupRule");
            Text(head,(GemNames.Length-1).ToString("D2"),"groupCount");
            var grid=Box(inventory,"palette");
            for(int i=1;i<GemNames.Length;i++)
            {
                Boost b=(Boost)i;
                var item=Box(grid,"piece");
                item.name="boost"+b;
                var stone=Box(item,"stone");
                stone.AddToClassList("gemStone");
                stone.Add(pixels.Gem(b,32));
                Tip(item,()=>GemTip(new Socket(b,Socket.Default(b)),false));
                item.RegisterCallback<PointerDownEvent>(e=>{
                    if(pointer>=0 || e.button!=0)return;
                    BeginGesture(e);carry=b;e.StopPropagation();
                });
                item.RegisterCallback<NavigationSubmitEvent>(e=>{
                    EquipBoost(selected,b,selected.Vacancy());e.StopPropagation();
                });
            }
        }
        TipData GemTip(Socket slot,bool mounted)
        {
            string help=mounted?"클릭  수치 조정    ·    우클릭  해제":
                "클릭  빈 칸에 장착    ·    드래그  교체";
            return new TipData(GemName(slot.kind),"강화   "+Delta(slot),GemHints[(int)slot.kind],help,RunePixels.BoostInk);
        }
        void RefreshStats()
        {
            if(finalStats!=null)finalStats.text=Stats(selected);
        }
        void DrawSockets(Inscription n)
        {
            finalStats=null;
            Array.Clear(slots,0,slots.Length);
            if(!n.Socketable)return;
            var line=Box(details,"socketRow");
            line.AddToClassList("horizontal");
            Text(line,"강화","section");Box(line,"spacer");
            for(int i=0;i<slots.Length;i++)
            {
                int k=i;
                var item=slots[i]=Box(line,"socket");
                item.name="socket"+i;
                var stone=n.At(k);
                bool full=stone.kind!=Boost.Empty;
                if(full)item.Add(pixels.Gem(stone.kind,32));
                else Text(item,"＋","minor");
                item.EnableInClassList("chosenGem",full && k==activeGem);
                Tip(item,()=>full?GemTip(n.At(k),true):new TipData("빈 소켓","강화",GemHints[0],"같은 종류를 여러 개 장착할 수 있습니다.",RunePixels.BoostInk));
                item.RegisterCallback<PointerDownEvent>(e=>{
                    if(pointer>=0)return;
                    e.StopPropagation();
                    if(!full){Browse(false);feedback.text="왼쪽 강화 룬을 클릭하거나 이 칸으로 끌어오세요.";return;}
                    if(e.button==1)
                    {
                        Remember();n.SetSocket(k,default);activeGem=-1;Rebuild();Click();
                        feedback.text=GemName(stone.kind)+" 해제";
                    }
                    else if(e.button==0)
                    {
                        activeGem=activeGem==k?-1:k;
                        HideTip();DrawProperties();
                    }
                });
            }
            Box(line,"spacer");
            finalStats=Text(details,Stats(n),"finalStats");
            var active=n.At(activeGem);
            if(active.kind==Boost.Empty)return;
            int index=activeGem;
            var kind=active.kind;
            Scale(GemName(kind)+(kind==Boost.Volley?" (발)":Socket.Counted(kind)?" (회)":" (%)"),1,Socket.Max(kind),1,active.value,
                value=>n.SetSocket(index,new Socket(kind,(int)value)));
            var release=Btn(details,"강화 해제",()=>{Remember();n.SetSocket(index,default);activeGem=-1;Rebuild();Click();});
            release.AddToClassList("releaseGem");
        }
        void AimSocket(Vector2 pos)
        {
            if(ghost==null)
            {
                ghost=Box(editor,"dragGhost");
                ghost.pickingMode=PickingMode.Ignore;
                ghost.Add(pixels.Gem(carry,32));Text(ghost,GemName(carry),"bold");
            }
            var at=editor.WorldToLocal(pos);
            ghost.style.left=at.x+15;ghost.style.top=at.y+12;
            hover=null;dropIndex=-1;
            for(int i=0;i<slots.Length;i++)
            {
                var cell=slots[i];
                if(cell==null)continue;
                bool on=cell.worldBound.Contains(pos)&&details.worldBound.Contains(pos);
                if(on){dropIndex=i;hover=selected;}
                cell.EnableInClassList("socketOk",selected.AcceptsBoost(carry,i));
                cell.EnableInClassList("socketTarget",on);
            }
            foreach(var pair in cards)
            {
                var n=pair.Key;
                bool on=pair.Value.worldBound.Contains(pos)&&tree.worldBound.Contains(pos);
                if(on){hover=n;dropIndex=n.Vacancy();}
                var ok=n.AcceptsBoost(carry,n.Vacancy());
                pair.Value.EnableInClassList("validDrop",ok);
                pair.Value.EnableInClassList("badDrop",on&&!ok);
                pair.Value.MarkDirtyRepaint();
            }
            feedback.text=hover==null?"밝은 룬에 장착  ·  오른쪽 소켓에 놓으면 교체":
                hover.AcceptsBoost(carry,dropIndex)?Name(hover.rune)+"   ←   "+GemName(carry):"이 위치에는 장착할 수 없습니다";
        }

        void ClearSocketDrag()
        {
            carry=Boost.Empty;dropIndex=-1;
            foreach(var cell in slots)
            {
                cell?.RemoveFromClassList("socketOk");
                cell?.RemoveFromClassList("socketTarget");
            }
        }
        void DropSocket()
        {
            var node=dragged?hover:selected;
            var index=dragged?dropIndex:selected.Vacancy();
            var kind=carry;
            CancelGesture();
            if(node!=null)EquipBoost(node,kind,index);
            else feedback.text=Guide;
        }

        void EquipBoost(Inscription node,Boost kind,int index)
        {
            if(!node.AcceptsBoost(kind,index))
            {
                world.Effects.Audio.Deny();
                feedback.text=!Socket.Fits(node.rune,kind)?Name(node.rune)+"에는 "+GemName(kind)+"을 장착할 수 없습니다":
                    index<0?"빈 소켓이 없습니다. 교체할 칸에 끌어 놓으세요.":"경로 또는 관통·도탄 강화와 충돌합니다.";
                return;
            }
            Remember();
            node.SetSocket(index,new Socket(kind,Socket.Default(kind)));
            selected=node;activeGem=index;
            Rebuild();
            ((ScrollView)details).scrollOffset=Vector2.zero;
            Click();
            feedback.text=Name(node.rune)+"   ·   "+GemName(kind)+" 장착     우클릭으로 해제";
        }
    }
}
