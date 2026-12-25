using Boxsand.Frontier;
using UnityEngine;
using UnityEngine.UIElements;
using static Boxsand.Frontier.Grid;

namespace Boxsand
{
    // Both maps sample the same remembered surfaces. The texture is north-up, at
    // one metre per texel when close, reduced to a bounded grid when zoomed out.
    internal sealed class SurveyMap : VisualElement
    {
        static readonly Color32[] palette={
            new(162,176,120,255),new(180,162,128,255),new(80,155,164,255),
            new(72,83,80,255),new(71,105,71,255),new(153,193,205,255),
            new(187,104,65,255),new(16,29,35,255)
        };
        readonly bool mini;
        readonly Image sheet;
        readonly VisualElement ink;
        Texture2D chart;
        Color32[] pixels,smoothed;
        int density;
        byte[] ranks;
        sbyte[] heights;
        Survey.Land[] types;
        int width,height,left,bottom,unit;
        float next,heading;
        int revision=-1;
        Vector2 paintedAt;
        bool dirty=true;
        internal int Y;
        internal float scale;
        internal Vector2 centre;
        internal Survey data;
        static readonly Color gold=new(.96f,.79f,.47f);
        static readonly Color dark=new(.08f,.14f,.14f);
        public SurveyMap(bool small)
        {
            mini=small;
            scale=mini?3.25f:9;
            style.overflow=Overflow.Hidden;
            sheet=new Image{pickingMode=PickingMode.Ignore,scaleMode=ScaleMode.StretchToFill};
            sheet.style.position=Position.Absolute;
            Add(sheet);
            ink=new VisualElement{pickingMode=PickingMode.Ignore};
            ink.StretchToParentSize();Add(ink);
            ink.generateVisualContent+=Overlay;
            RegisterCallback<GeometryChangedEvent>(_=>Invalidate());
        }
        internal void Release()
        {
            sheet.image=null;
            if(chart)Object.Destroy(chart);
            chart=null;data=null;
        }
        internal void Invalidate(){dirty=true;ink.MarkDirtyRepaint();}
        static Vector2 XZ(Vector3Int p)=>new((p.x+.5f)*Step,(p.z+.5f)*Step);
        internal void Home()
        {
            centre=XZ(data.feet);Y=mini?data.mapY:Mathf.RoundToInt(data.feet.y*Step);
            Invalidate();
        }
        internal Vector2 ScreenPoint(Vector2 metres)=>contentRect.center+Vector2.Scale(metres-centre,new Vector2(scale,-scale));
        internal Vector2 Metres(Vector2 at)=>centre+Vector2.Scale(at-contentRect.center,new Vector2(1/scale,-1/scale));
        internal void Zoom(Vector2 pointer,float factor)
        {
            var at=Metres(pointer);
            scale=Mathf.Clamp(scale*factor,1.5f,25);
            centre+=at-Metres(pointer);Invalidate();
        }
        internal void Pin(Vector2 at)
        {
            var point=Metres(at);
            data.TogglePin(Cell(new Vector3(point.x,Y,point.y)),12/scale);
            Invalidate();
        }
        internal void Refresh(Survey survey,float yaw)
        {
            if(data!=survey){data=survey;Home();}
            if(mini){
                var point=XZ(data.feet);
                if(Y!=data.mapY){Y=data.mapY;dirty=true;}
                if(point!=centre||Mathf.Abs(Mathf.DeltaAngle(heading,yaw))>.25f||dirty||revision!=data.Revision){
                    heading=yaw;centre=point;ink.MarkDirtyRepaint();
                }
            }else heading=yaw;
            var size=contentRect.size;
            if(!(size.x>1&&size.y>1))return;
            if(dirty||mini&&Time.unscaledTime>=next&&
               (revision!=data.Revision||centre!=paintedAt)){
                revision=data.Revision;paintedAt=centre;
                next=Time.unscaledTime+.16f;dirty=false;Paint(size);
            }
            if(!chart)return;
            var edge=ScreenPoint(new Vector2(left,bottom+height*unit));
            sheet.style.left=edge.x;sheet.style.top=edge.y;
        }
        void Paint(Vector2 size)
        {
            unit=scale>=3?1:scale>=2?2:4;
            int w=Mathf.CeilToInt(size.x/(unit*scale))+8,h=Mathf.CeilToInt(size.y/(unit*scale))+8;
            int detail=!mini&&scale>=9?4:1;
            if(!chart||width!=w||height!=h||density!=detail){
                density=detail;
                if(chart)Object.Destroy(chart);
                width=w;height=h;
                chart=new Texture2D(w*detail,h*detail,TextureFormat.RGBA32,false){name="Survey chart",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                sheet.image=chart;pixels=new Color32[w*h];
                smoothed=detail>1?new Color32[w*h*detail*detail]:null;ranks=new byte[w*h];
                heights=new sbyte[w*h];types=new Survey.Land[w*h];
            }
            sheet.style.width=w*scale*unit;sheet.style.height=h*scale*unit;
            left=(Mathf.FloorToInt(centre.x/unit)-w/2)*unit;
            bottom=(Mathf.FloorToInt(centre.y/unit)-h/2)*unit;
            System.Array.Clear(ranks,0,ranks.Length);
            System.Array.Fill(pixels,new Color32(29,48,54,255));
            data.Visit(left,left+w*unit-1,bottom,bottom+h*unit-1,Plot);
            // Light the remembered relief from the north-west. No height
            // differences are inferred across an undiscovered boundary.
            for(int j=1;j<h-1;j++)for(int i=1;i<w-1;i++){
                int k=j*w+i;
                if(ranks[k]==0){
                    if(!mini&&(ranks[k-1]>0||ranks[k+1]>0||ranks[k+w]>0||ranks[k-w]>0))
                        pixels[k]=new Color32(48,72,77,255);
                    continue;
                }
                int rise=0;
                if(ranks[k-1]>0)rise+=heights[k-1]-heights[k];
                if(ranks[k+w]>0)rise+=heights[k+w]-heights[k];
                int variation=unchecked((left+i*unit)*73856093^(bottom+j*unit)*19349663)&7;
                float shade=1.04f-.004f*variation-Mathf.Clamp(rise*.053f,-.18f,.22f);
                if(types[k]==Survey.Land.Water)shade=1.06f-.007f*variation;
                Color c=(Color)pixels[k]*shade;c.a=1;pixels[k]=c;
            }
            // Interpolate the known cells separately from fog. The softened contour
            // occupies a fraction of one cell even at the closest zoom level.
            if(detail>1){
                int stride=w*detail;
                for(int j=0;j<h*detail;j++){
                    float y=Mathf.Max(0,(j+.5f)/detail-.5f);
                    int row=(int)y*w,below=Mathf.Min(row+w,(h-1)*w);
                    float v=y-(int)y;
                    for(int i=0;i<stride;i++){
                        float x=Mathf.Max(0,(i+.5f)/detail-.5f);
                        int l=(int)x,r=Mathf.Min(l+1,w-1);
                        float u=x-l;
                        int a=row+l,b=row+r,c=below+l,d=below+r;
                        float weight=0;Color ink=Color.clear;
                        void Blend(int k,float f){
                            if(ranks[k]==0)return;
                            weight+=f;ink+=(Color)pixels[k]*f;
                        }
                        Blend(a,(1-u)*(1-v));Blend(b,u*(1-v));Blend(c,(1-u)*v);Blend(d,u*v);
                        smoothed[i+j*stride]=weight<.42f?new Color32(29,48,54,255):
                            weight<.55f?new Color32(77,103,101,255):(Color32)(ink/weight);
                    }
                }
            }
            chart.SetPixels32(smoothed??pixels);chart.Apply(false);
        }
        void Plot(Vector3Int p,Survey.Sample sample)
        {
            int dy=sample.y-Y*Units;
            if(dy>5||dy< -14)return;
            int idx=(p.x-left)/unit+width*((p.z-bottom)/unit);
            int rank=60-Mathf.Abs(dy)*3+(sample.visited?2:0);
            if(rank<=ranks[idx])return;
            ranks[idx]=(byte)rank;
            heights[idx]=(sbyte)dy;types[idx]=sample.land;
            var c=palette[(int)sample.land];
            float tint=Mathf.Clamp(1+dy*.021f,.52f,1.14f);
            Color tone=(Color)c*tint;
            if(!sample.visited){
                float grey=tone.grayscale;
                tone=Color.Lerp(new Color(.14f,.21f,.22f),Color.Lerp(tone,new Color(grey,grey,grey),.52f),.53f);
            }
            tone.a=1;pixels[idx]=tone;
        }
        void Overlay(MeshGenerationContext gc)
        {
            if(data==null)return;
            var pen=gc.painter2D;
            var box=contentRect;
            bool Inside(Vector2 v)=>mini?(v-box.center).sqrMagnitude<box.width*box.width*.23f:box.Contains(v);
            void Line(Vector2 a,Vector2 b,Color c,float w){
                pen.BeginPath();pen.MoveTo(a);pen.LineTo(b);pen.strokeColor=c;pen.lineWidth=w;pen.Stroke();
            }
            void Dot(Vector2 at,float radius,Color c){
                pen.BeginPath();pen.Arc(at,radius,0,360);pen.fillColor=c;pen.Fill();
            }
            if(!mini){
                float step=scale*16;
                while(step<58)step*=2;
                var origin=ScreenPoint(Vector2.zero);
                Color lines=new(.74f,.82f,.76f,.054f);
                for(float x=Mathf.Repeat(origin.x,step);x<box.width;x+=step)Line(new Vector2(x,0),new Vector2(x,box.height),lines,1);
                for(float z=Mathf.Repeat(origin.y,step);z<box.height;z+=step)Line(new Vector2(0,z),new Vector2(box.width,z),lines,1);
            }
            if(!mini&&unit==1){
                for(int i=0;i<types.Length;i++){
                    if(ranks[i]==0||types[i]!=Survey.Land.Wood)continue;
                    var q=ScreenPoint(new Vector2(left+i%width+.5f,bottom+i/width+.5f));
                    if(!Inside(q))continue;
                    float r=Mathf.Clamp(scale*.8f,3,11);
                    Dot(q+Vector2.one*r*.2f,r,new Color(.16f,.26f,.2f,.68f));
                    Dot(q,r*.85f,new Color(.32f,.45f,.28f));
                    Dot(q-Vector2.one*r*.18f,r*.54f,new Color(.46f,.55f,.32f));
                }
            }
            if(data.showTrail){
                Vector2 prev=new(-1000,-1000);
                for(int j=data.trail.Count-1,count=0;j>=0&&count<650;j--){
                    var cell=data.trail[j];
                    if(Mathf.Abs(cell.y*Step-Y)>4)continue;
                    var q=ScreenPoint(XZ(cell));
                    if(!Inside(q)||(prev-q).sqrMagnitude<22)continue;
                    Dot(q,mini?1.4f:2,gold);prev=q;count++;
                }
            }
            foreach(var pin in data.pins){
                var at=ScreenPoint(XZ(pin));
                if(!Inside(at)||Mathf.Abs(pin.y*Step-Y)>2)continue;
                pen.BeginPath();pen.MoveTo(at+Vector2.up*10);pen.LineTo(at+Vector2.right*7);
                pen.LineTo(at+Vector2.down*10);pen.LineTo(at+Vector2.left*7);pen.ClosePath();
                pen.fillColor=dark;pen.Fill();pen.strokeColor=gold;pen.lineWidth=2;pen.Stroke();
                Dot(at,2,gold);
            }
            var a=ScreenPoint(XZ(data.feet));
            if(!Inside(a))return;
            if(!mini){
                pen.BeginPath();pen.Arc(a,22,0,360);pen.strokeColor=new Color(.98f,.88f,.61f,.65f);pen.lineWidth=1.5f;pen.Stroke();
            }
            Dot(a,14,gold);Dot(a,12,dark);
            if(Mathf.Abs(data.feet.y*Step-Y)>3&&!mini)return;
            float angle=heading*Mathf.Deg2Rad;
            Vector2 dir=new(Mathf.Sin(angle),-Mathf.Cos(angle)),side=new(-dir.y,dir.x);
            pen.BeginPath();pen.MoveTo(a+dir*9);pen.LineTo(a-dir*6+side*6);
            pen.LineTo(a-dir*3);pen.LineTo(a-dir*6-side*6);pen.ClosePath();
            pen.fillColor=new Color(.97f,.94f,.84f);pen.Fill();
        }
    }
}
