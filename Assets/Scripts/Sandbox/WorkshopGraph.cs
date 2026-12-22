using System.Collections.Generic;
using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        const float NodeWidth = 68, NodeHeight = 68, Column = 134, Row = 114;
        readonly Dictionary<int,Vector2> layout = new(), offsets = new();
        readonly Dictionary<Inscription,VisualElement> cards = new();
        float zoom = 1, nextRow;
        bool fit=true,vertical=true;
        Vector2 pan,start,before;
        int pointer = -1;
        Inscription held, hover;

        static Color RuneColor(Rune r)=>RuneEtching.Tint(r);

        void InitGraph()
        {
            tree.generateVisualContent += RuneEtching.Compass;
            tree.generateVisualContent += PaintGraph;
            tree.RegisterCallback<GeometryChangedEvent>(_=>PositionCards());
            tree.RegisterCallback<WheelEvent>(evt=>{
                if(pointer>=0)return;
                Magnify(evt.localMousePosition,evt.delta.y<0 ? 1.12f : 1/1.12f);
                evt.StopPropagation();
            });
            tree.RegisterCallback<PointerDownEvent>(Grab);
            editor.RegisterCallback<PointerMoveEvent>(Drag,TrickleDown.TrickleDown);
            editor.RegisterCallback<PointerUpEvent>(Drop,TrickleDown.TrickleDown);
            editor.RegisterCallback<PointerCaptureOutEvent>(e=>{if(e.target==editor && pointer>=0)CancelGesture();});
            editor.RegisterCallback<PointerCancelEvent>(_=>CancelGesture());
            Bind("axis",()=>{
                vertical=!vertical;
                ResetLayout();DrawTree();
            });
            Bind("paste",Paste);
            Bind("trace",PlayTrace);
            Bind("fit",()=>{ ResetLayout(); DrawTree(); });
            Bind("zoom",()=>{fit=true;PositionCards();});
            Bind("minus",()=>Magnify(tree.contentRect.center,1/1.15f));
            Bind("plus",()=>Magnify(tree.contentRect.center,1.15f));
        }

        void ResetLayout()
        {
            offsets.Clear();
            fit=true;
        }

        // Allocate one row per terminal branch and centre its ancestors between their children.
        static Vector2 NodeSize(Inscription n)=>Seal(n)?new Vector2(110,34):new Vector2(NodeWidth,NodeHeight);
        float Extent(Inscription n)=>(vertical?NodeSize(n).y:NodeSize(n).x)*.5f;
        readonly Dictionary<Inscription,Button> wireButtons=new();

        float LayoutBranch(Inscription n,float depth)
        {
            float first=-1,last=0;
            foreach(var child in draft.nodes)
            {
                if(child.parent!=n.id) continue;
                float gap=Seal(n)||Seal(child)?26:vertical?60:Column-NodeWidth;
                last=LayoutBranch(child,depth+Extent(n)+gap+Extent(child));
                if(first<0) first=last;
            }
            float y=first<0 ? nextRow++*Row : (first+last)*.5f;
            layout[n.id]=vertical?new Vector2(y*1.42f,depth):new Vector2(depth,y);
            return y;
        }

        Vector2 GraphPoint(Inscription n) => layout[n.id]+offsets.GetValueOrDefault(n.id)+(moving.Contains(n)?deltaGraph:Vector2.zero);
        Vector2 ScreenPoint(Inscription n) => pan+GraphPoint(n)*zoom;

        void Magnify(Vector2 pivot,float factor)
        {
            fit=false;
            float next=Mathf.Clamp(zoom*factor,.32f,1.65f);
            pan=pivot+(pan-pivot)*next/zoom;
            zoom=next;
            PositionCards();
        }

        void PositionCards()
        {
            var area=tree.contentRect;
            if(cards.Count==0 || !(area.width>0 && area.height>0)) return;
            if(fit && pointer<0)
            {
                Vector2 low=Vector2.positiveInfinity,high=Vector2.negativeInfinity;
                foreach(var n in cards.Keys)
                {
                    var p=GraphPoint(n);
                    low=Vector2.Min(low,p-NodeSize(n)*.5f);
                    high=Vector2.Max(high,p+NodeSize(n)*.5f);
                }
                zoom=Mathf.Clamp(Mathf.Min((area.width-54)/(high.x-low.x),
                    (area.height-40)/(high.y-low.y)),.42f,1.28f);
                pan=area.center-zoom*(high+low)*.5f;
                if ((high.x-low.x)*zoom>area.width) pan.x=26-zoom*low.x;
                if ((high.y-low.y)*zoom>area.height) pan.y=20-zoom*low.y;
            }
            root.Q<Button>("zoom").text=$"{zoom:P0}";
            foreach(var pair in cards)
            {
                var p=ScreenPoint(pair.Key);
                var card=pair.Value;
                card.style.left=p.x-NodeSize(pair.Key).x*.5f;
                card.style.top=p.y-NodeSize(pair.Key).y*.5f;
                card.style.scale=new Scale(new Vector3(zoom,zoom,1));
            }
            foreach(var pair in wireButtons)
            {
                Wire(pair.Key,out var a,out var b,out var bend);
                var pos=Along(a,b,bend,.5f);
                pair.Value.style.left=pos.x-10;pair.Value.style.top=pos.y-10;
                pair.Value.style.scale=new Scale(new Vector3(zoom,zoom,1));
            }
            tree.MarkDirtyRepaint();
        }

        void ScrollToSelected()
        {
            if(!cards.ContainsKey(selected))return;
            var area=tree.contentRect;
            Vector2 at=ScreenPoint(selected);
            if (area.width<=0 || area.height<=0) return;
            var pad=(NodeSize(selected)*.5f+Vector2.one*17)*zoom;
            var visible=Vector2.Min(area.size-pad,Vector2.Max(pad,at));
            if(at==visible) return;
            fit=false;
            pan+=visible-at;
            PositionCards();
        }

        void RefreshCaption()
        {
            if(Seal(selected) && cards.TryGetValue(selected,out var seal))
                seal.Q<Label>(className:"sealCaption").text=Caption(selected);
            RefreshStats();
            refreshTip?.Invoke(tipPoint);
        }

        void DrawTree()
        {
            HideTip();
            tree.Clear();
            cards.Clear();wireButtons.Clear();
            layout.Clear();
            nextRow=0;
            root.Q<Button>("axis").text=vertical?"가로 배치":"세로 배치";
            root.Q<Label>("count").text=$"{draft.nodes.Count} / {SpellRecipe.MaxNodes}";
            LayoutBranch(draft.Root,0);
            foreach(var n in draft.nodes)
            {
                if(n!=draft.Root && !Seal(n) && !Seal(draft.Find(n.parent)))
                {
                    var socket=Btn(tree,"◇",()=>InsertDelay(n));
                    socket.AddToClassList("wireSocket");
                    wireButtons[n]=socket;
                    Tip(socket,()=>new TipData("즉시","연결선","클릭해 지연 시간을 정하거나 선 위에 룬을 놓으세요.","",RuneEtching.Gold));
                }
                var color=Seal(n)?RuneEtching.Gold:RuneColor(n.rune);
                var card=Box(tree,"rune");
                cards[n]=card;
                card.userData=n;
                card.name="node"+n.id;
                card.style.width=NodeSize(n).x;
                card.style.height=NodeSize(n).y;
                card.EnableInClassList("chosen",selected==n);
                RuneEtching.Plate(card,color);
                if(Seal(n))
                {
                    card.AddToClassList("horizontal");
                    card.Add(pixels.Sign(n.rune,20));
                    Text(card,Caption(n),"sealCaption");
                }
                else card.Add(pixels.Sign(n.rune,40));
                if(n.Socketable)
                {
                    var track=Box(card,"socketTrack");
                    for(int j=0;j<Inscription.Capacity;j++)
                    {
                        var mark=Box(track,"socketMark");
                        mark.EnableInClassList("full",n.At(j).kind!=Boost.Empty);
                    }
                }
                RuneTip(card,n.rune,n);
                card.RegisterCallback<NavigationSubmitEvent>(evt=>{EditSeal(n);evt.StopPropagation();});
                if(!n.IsLeaf)
                {
                    var plus=Btn(card,"+",()=>{
                        Browse(false);Select(n);
                        feedback.text="밝게 표시된 룬을 누르거나 원하는 위치에 끌어 놓으세요";
                        Highlight(n);
                    });
                    plus.AddToClassList("outlet");
                    if(vertical)plus.AddToClassList("south");
                    if(Seal(n)){plus.style.top=7;plus.style.right=-11;}
                }
            }
            var actions=root.Q("actions");
            actions.Clear();
            if(selected!=draft.Root)
            {
                if(draft.nodes.Exists(n=>n!=selected&&n.parent==selected.parent))
                {
                    Btn(actions,vertical?"←":"↑",()=>Move(selected,-1)).tooltip="먼저 실행";
                    Btn(actions,vertical?"→":"↓",()=>Move(selected,1)).tooltip="나중에 실행";
                }
                Btn(actions,"복제",Duplicate);
                Btn(actions,"분리",()=>Cut(selected));
                Btn(actions,"삭제",Remove).AddToClassList("danger");
            }
            else Text(actions,"시전석은 고정됩니다","minor");
            Highlight(selected);
            Display(root.Q("paste"),cut!=null);
            PositionCards();
        }

        static void Light(VisualElement e,bool on)
        {
            e.EnableInClassList("lit",on);
            e.MarkDirtyRepaint();
            e.Q(className:"stone")?.MarkDirtyRepaint();
        }
        void Wire(Inscription n,out Vector2 a,out Vector2 b,out Vector2 bend)
        {
            var parent=draft.Find(n.parent);
            var axis=vertical?Vector2.up:Vector2.right;
            a=ScreenPoint(parent)+axis*(Extent(parent)*zoom);
            b=ScreenPoint(n)-axis*(Extent(n)*zoom);
            bend=axis*Mathf.Max(10*zoom,Vector2.Dot(b-a,axis)*.53f);
        }
        static Vector2 Along(Vector2 a,Vector2 b,Vector2 bend,float t)
        {
            float u=1-t;
            return u*u*u*a+3*u*u*t*(a+bend)+3*u*t*t*(b-bend)+t*t*t*b;
        }
        void PaintGraph(MeshGenerationContext ctx)
        {
            var p=ctx.painter2D;
            foreach(var n in cards.Keys)
            {
                if(n==draft.Root)continue;
                Wire(n,out var a,out var b,out var bend);
                bool hot=insert==n || pulse==n.id;
                Color c=hot || Seal(n) || Seal(draft.Find(n.parent))?RuneEtching.Gold:RuneColor(n.rune);
                for(int pass=0;pass<2;pass++)
                {
                    c.a=pass==0?.15f:hot || n==selected || n.parent==selected.id?1:.77f;
                    p.strokeColor=c;p.lineWidth=pass==0?8:hot?3.3f:2;
                    p.BeginPath();p.MoveTo(a);p.BezierCurveTo(a+bend,b-bend,b);p.Stroke();
                }
                if(!hot)continue;
                float u=pulse==n.id?Mathf.Clamp01((Time.unscaledTime-pulseStart)/.22f):.5f;
                var center=Along(a,b,bend,u);
                float size=hot?6:3.6f;
                p.fillColor=hot?Color.white:c;p.BeginPath();
                p.MoveTo(center+Vector2.up*size);p.LineTo(center+Vector2.right*size);
                p.LineTo(center+Vector2.down*size);p.LineTo(center+Vector2.left*size);
                p.ClosePath();p.Fill();
            }
        }
    }
}
