using System;
using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        readonly struct TipData
        {
            public readonly string title, family, body, stats;
            public readonly Color tint;
            public TipData(string title,string family,string body,string stats,Color tint)
            {
                this.title=title;this.family=family;this.body=body;this.stats=stats;this.tint=tint;
            }
        }
        VisualElement tooltip,tipOwner;
        Label tipName,tipGroup,tipBody,tipStats;
        Vector2 tipPoint;
        Action<Vector2> refreshTip;
        void InitHints()
        {
            tooltip=Box(editor,"runeHint");
            tooltip.name="runeHint";
            var top=Box(tooltip,"horizontal");
            tipName=Text(top,"","heading");
            Box(top,"spacer");
            tipGroup=Text(top,"","minor");
            tipBody=Text(tooltip,"","info");
            tipStats=Text(tooltip,"","tipStats");
            tooltip.pickingMode=PickingMode.Ignore;
            tooltip.Query().ForEach(el=>el.pickingMode=PickingMode.Ignore);
            tooltip.RegisterCallback<GeometryChangedEvent>(_=>PlaceHint());
            HideTip();
        }
        void HideTip()
        {
            tipOwner=null;refreshTip=null;
            if(tooltip!=null)Display(tooltip,false);
        }
        void PlaceHint()
        {
            if(tipOwner==null)return;
            Vector2 p=editor.WorldToLocal(tipPoint);
            float w=tooltip.layout.width,h=tooltip.layout.height;
            if(!(w>0&&h>0))return;
            float x=p.x+w+22>editor.layout.width?p.x-w-16:p.x+16;
            if(tipOwner.ClassListContains("socket"))
                x=editor.WorldToLocal(root.Q("inspector").worldBound.min).x-w-8;
            float y=p.y+h+24>editor.layout.height?p.y-h-16:p.y+18;
            tooltip.style.left=Mathf.Clamp(x,6,editor.layout.width-w-6);
            tooltip.style.top=Mathf.Clamp(y,6,editor.layout.height-h-6);
        }
        void UpdateTip()
        {
            if(tipOwner!=null && (tipOwner.panel==null || !tipOwner.visible || pointer>=0))HideTip();
        }
        void Tip(VisualElement item,Func<TipData> read)
        {
            item.focusable=true;
            void ShowTip(Vector2 point)
            {
                if(linkShade!=null||pointer>=0||!controls.Editing)return;
                var t=read();
                tipOwner=item;tipPoint=point;refreshTip=ShowTip;
                tipName.text=t.title;tipName.style.color=t.tint;
                tipGroup.text=t.family;tipBody.text=t.body;
                tipStats.text=t.stats;Display(tipStats,!string.IsNullOrEmpty(t.stats));
                Display(tooltip,true);PlaceHint();
            }
            item.RegisterCallback<PointerEnterEvent>(e=>ShowTip(e.position));
            item.RegisterCallback<PointerMoveEvent>(e=>{if(item==tipOwner){tipPoint=e.position;PlaceHint();}});
            item.RegisterCallback<PointerLeaveEvent>(_=>{if(item==tipOwner)HideTip();});
            item.RegisterCallback<FocusEvent>(_=>ShowTip(item.worldBound.center));
            item.RegisterCallback<BlurEvent>(_=>{if(item==tipOwner)HideTip();});
        }
        void RuneTip(VisualElement item,Rune kind,Inscription node=null)
        {
            Tip(item,()=>{
                var n=node??new Inscription(kind);
                string info=kind==Rune.Cast?Stats(n):Summary(n).Trim();
                if(node==null && selected!=null)
                    info+=(info.Length>0?"\n":"")+(!Allowed(selected,kind,null)?Reason(selected,kind):
                        Replaceable(selected,kind)?"선택한 조건과 교체":
                        RuneDefinition.Bridge(selected,kind)!=Rune.Cast?"연결 후 발동 조건 선택":"선택한 룬에 연결");
                if(Seal(node))info+="\n클릭  ·  조건 편집     +  ·  가지 추가";
                if(node!=null)
                    for(int i=0;i<Inscription.Capacity;i++)
                    {
                        var gem=n.At(i);
                        if(gem.kind!=Boost.Empty)info+="\n"+GemName(gem.kind)+"   "+Delta(gem);
                    }
                return new TipData(Name(kind),kind==Rune.Cast?"시작점":Families[(int)RuneDefinition.Group(kind)],
                    Hints[(int)kind],info,RuneColor(kind));
            });
        }
    }
}
