using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    internal static class RuneEtching
    {
        internal static readonly Color Gold=new Color32(220,190,132,255);
        static readonly Color Bronze=new Color32(133,107,65,255);

        static void Segment(Painter2D p,Vector2 a,Vector2 b,Color c,float thickness=1)
        {
            p.strokeColor=c;p.lineWidth=thickness;p.BeginPath();p.MoveTo(a);p.LineTo(b);p.Stroke();
        }

        static void Rim(Painter2D p,Rect r,float cut,Color fill,Color line,float width=1)
        {
            float l=r.xMin,t=r.yMin,b=r.yMax,h=r.xMax;
            p.BeginPath();p.MoveTo(new(l+cut,t));p.LineTo(new(h-cut,t));p.LineTo(new(h,t+cut));
            p.LineTo(new(h,b-cut));p.LineTo(new(h-cut,b));p.LineTo(new(l+cut,b));
            p.LineTo(new(l,b-cut));p.LineTo(new(l,t+cut));p.ClosePath();
            if(fill.a>0){p.fillColor=fill;p.Fill();}
            p.strokeColor=line;p.lineWidth=width;p.Stroke();
        }
        internal static void Plate(VisualElement card)
        {
            card.generateVisualContent+=ctx=>{
                var p=ctx.painter2D;
                float w=card.contentRect.width+card.resolvedStyle.paddingLeft+card.resolvedStyle.paddingRight;
                float h=card.contentRect.height;
                if(w<16||h<16)return;
                bool chosen=card.ClassListContains("active");
                bool lit=card.ClassListContains("lit");
                Color edge=lit?Color.white:chosen?Gold:Bronze;
                var bg=Color.Lerp(new Color(.052f,.078f,.084f),edge,lit?.28f:chosen?.14f:.045f);
                Rim(p,new Rect(1,1,w-2,h-2),7,bg,edge,chosen||lit?2.2f:1.3f);
                edge.a=.39f;
                Rim(p,new Rect(4,4,w-8,h-8),5,Color.clear,edge);
                if(chosen)
                {
                    Segment(p,new(w*.5f-12,2),new(w*.5f+12,2),Gold,2);
                    Rim(p,new Rect(w*.5f-4,0,8,8),3.9f,Gold,Gold);
                }
            };
        }
    }
}
