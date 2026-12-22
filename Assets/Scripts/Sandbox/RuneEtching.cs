using UnityEngine;
using UnityEngine.UIElements;
using Boxsand.Magic;

namespace Boxsand
{
    // The same cut stones appear in the tray, on the loom and in the inspector.
    internal static class RuneEtching
    {
        internal static readonly Color Gold=new Color32(220,190,132,255);
        static readonly Color Bronze=new Color32(133,107,65,255);
        internal static readonly Color[] Tints={
            new Color32(116,182,174,255),new Color32(134,170,196,255),
            new Color32(211,169,101,255),new Color32(168,144,191,255),new Color32(201,132,110,255)
        };
        public static Color Tint(Rune r)=>r==Rune.Cast?Gold:Tints[(int)RuneDefinition.Group(r)];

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
        internal static void Frame(VisualElement parent)
        {
            var frame=new VisualElement{pickingMode=PickingMode.Ignore};
            frame.StretchToParentSize();
            parent.Add(frame);
            frame.generateVisualContent+=ctx=>{
                var p=ctx.painter2D;
                float w=frame.contentRect.width,h=frame.contentRect.height;
                if(w<40||h<40)return;
                Rim(p,new Rect(4,4,w-8,h-8),8,Color.clear,Bronze);
                for(int i=0;i<4;i++)
                {
                    var v=new Vector2(i%2==0?1:-1,i<2?1:-1);
                    Vector2 V(float x,float y)=>new((v.x<0?w:0)+v.x*x,(v.y<0?h:0)+v.y*y);
                    Segment(p,V(1,18),V(18,1),Gold,2);
                    Segment(p,V(4,36),V(4,19),Gold,2);
                    Segment(p,V(19,4),V(36,4),Gold,2);
                    Rim(p,new Rect(V(8,8)-Vector2.one*4,Vector2.one*8),3.95f,Gold,Bronze);
                }
            };
        }
        internal static void Plate(VisualElement card,Color color,bool slot=false)
        {
            card.generateVisualContent+=ctx=>{
                var p=ctx.painter2D;
                float w=card.contentRect.width+card.resolvedStyle.paddingLeft+card.resolvedStyle.paddingRight;
                float h=card.contentRect.height;
                if(w<16||h<16)return;
                bool chosen=card.ClassListContains(slot?"active":"chosen");
                bool valid=card.ClassListContains("validDrop"),bad=card.ClassListContains("badDrop");
                bool lit=card.ClassListContains("lit")||card.ClassListContains("pulse");
                Color edge=bad?new Color(1,.29f,.24f):valid?new Color(.4f,1,.77f):lit?Color.white:
                    chosen?Gold:slot?Bronze:Color.Lerp(color,Color.black,.34f);
                var bg=Color.Lerp(new Color(.052f,.078f,.084f),edge,valid||bad||lit?.28f:chosen?.14f:.045f);
                Rim(p,new Rect(1,1,w-2,h-2),7,bg,edge,chosen||valid||lit?2.2f:1.3f);
                edge.a=.39f;
                Rim(p,new Rect(4,4,w-8,h-8),5,Color.clear,edge);
                if(chosen)
                {
                    Segment(p,new(w*.5f-12,2),new(w*.5f+12,2),Gold,2);
                    Rim(p,new Rect(w*.5f-4,0,8,8),3.9f,Gold,Gold);
                }
            };
        }

        static Vector2 Axis(float a)=>new(Mathf.Cos(a),Mathf.Sin(a));
        internal static void Compass(MeshGenerationContext ctx)
        {
            var p=ctx.painter2D;
            Rect r=ctx.visualElement.contentRect;
            float radius=Mathf.Min(r.width,r.height)*.428f;
            if(radius<16)return;
            var center=r.center;
            Color brass=new(.82f,.68f,.39f,.22f);
            Color faint=new(.48f,.74f,.66f,.125f);
            void Circle(float size,Color tint)
            {
                p.strokeColor=tint;p.lineWidth=1;p.BeginPath();p.Arc(center,radius*size,0,360);p.Stroke();
            }
            Circle(1,brass);Circle(.97f,faint);Circle(.88f,brass);Circle(.86f,faint);
            Circle(.56f,faint);Circle(.22f,brass);
            for(int j=0;j<96;j++)
            {
                float a=j*Mathf.PI/48;
                var d=Axis(a)*radius;
                Segment(p,center+d*.97f,center+d*(j%4==0?.894f:.94f),j%4==0?brass:faint);
                if(j%12!=0)continue;
                Segment(p,center+d*.86f,center+Axis(a+Mathf.PI*.75f)*radius*.86f,faint);
                Segment(p,center+d*.86f,center+Axis(a+Mathf.PI*.5f)*radius*.86f,faint);
                Rim(p,new Rect(center+d*.88f-Vector2.one*4,Vector2.one*8),3.95f,brass,brass);
                if(j%24==0)
                {
                    Segment(p,center+d*.25f,center+d*1.12f,faint);
                    Rim(p,new Rect(center+d*1.06f-Vector2.one*6,Vector2.one*12),5.9f,Color.clear,brass);
                }
            }
            Rim(p,new Rect(11,11,r.width-22,r.height-22),13,Color.clear,brass);
            for(int j=0;j<4;j++)
            {
                var corner=new Vector2(j%2==0?22:r.width-22,j<2?22:r.height-22);
                Rim(p,new Rect(corner-Vector2.one*4,Vector2.one*8),3.9f,brass,brass);
            }
        }
    }
}
