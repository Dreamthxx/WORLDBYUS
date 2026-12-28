using UnityEngine;
using Cursor=UnityEngine.Cursor;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        // The visible thumb and track share one coordinate system. The Unity
        // slider remains responsible for capture, keyboard navigation and limits.
        static VisualElement Gauge(VisualElement slider){
            slider.AddToClassList("gauge");
            var thumb=slider.Q(className:"unity-base-slider__dragger");
            var face=new VisualElement{pickingMode=PickingMode.Ignore};
            face.StretchToParentSize();slider.Add(face);
            void Refresh()=>face.MarkDirtyRepaint();
            slider.RegisterCallback<ChangeEvent<float>>(_=>Refresh());
            slider.RegisterCallback<ChangeEvent<int>>(_=>Refresh());
            thumb.RegisterCallback<GeometryChangedEvent>(_=>Refresh());
            face.generateVisualContent+=ctx=>{
                var p=ctx.painter2D;
                float w=face.contentRect.width,y=face.contentRect.height*.5f;
                if(w<24)return;
                float t=slider is Slider f?Mathf.InverseLerp(f.lowValue,f.highValue,f.value):
                    slider is SliderInt i?Mathf.InverseLerp(i.lowValue,i.highValue,i.value):0;
                float x=Mathf.Lerp(8,w-8,t);
                var gold=RuneEtching.Gold;
                Color edge=new Color32(116,106,82,255),dark=new Color32(23,36,39,255);
                void Bar(float a,float b,float height,Color color){
                    p.lineCap=LineCap.Round;p.strokeColor=color;p.lineWidth=height;
                    p.BeginPath();p.MoveTo(new(a,y));p.LineTo(new(b,y));p.Stroke();
                }
                void Gem(float at,float r,Color fill,Color line){
                    p.BeginPath();p.MoveTo(new(at-r,y));p.LineTo(new(at,y-r));
                    p.LineTo(new(at+r,y));p.LineTo(new(at,y+r));p.ClosePath();
                    p.fillColor=fill;p.Fill();p.lineWidth=1.25f;p.strokeColor=line;p.Stroke();
                }
                Bar(4,w-4,5,dark);Bar(4,w-4,2,edge);
                Bar(4,x,2.5f,gold);
                for(int j=0;j<=4;j++)Gem(Mathf.Lerp(4,w-4,j*.25f),j%4==0?2.6f:1.6f,dark,t>=j*.25f?gold:edge);
                Gem(x,8,dark,gold);Gem(x,4.6f,new Color32(132,186,168,255),new Color32(247,220,165,255));
            };
            return face;
        }

        static void Facet(Button button){
            button.AddToClassList("faceted");
            button.generateVisualContent+=ctx=>{
                var pen=ctx.painter2D;
                float w=button.layout.width,h=button.layout.height;
                if(w<24||h<18)return;
                bool brass=button.ClassListContains("primary")||button.ClassListContains("save");
                pen.lineWidth=1;
                for(int i=0;i<2;i++){
                    Vector2 At(float x,float y)=>i==0?new(x,y):new(w-x,h-y);
                    pen.strokeColor=brass?new Color32(106,76,40,153):new Color32(214,188,139,178);
                    const float inset=3.5f;
                    pen.BeginPath();pen.MoveTo(At(inset,12));pen.LineTo(At(inset,7));
                    pen.LineTo(At(7,inset));pen.LineTo(At(Mathf.Min(18,w*.34f),inset));pen.Stroke();
                    pen.strokeColor=i==0?new Color32(255,234,184,59):new Color32(15,24,24,115);
                    pen.BeginPath();pen.MoveTo(At(8,1));pen.LineTo(At(w-8,1));pen.Stroke();
                }
            };
        }

        sealed class WindowMotion
        {
            readonly VisualElement panel,body;
            bool open;
            float progress;
            internal WindowMotion(VisualElement panel,VisualElement body){
                this.panel=panel;this.body=body;
                Display(panel,false);
            }
            internal void Set(bool visible){
                if(open==visible)return;
                open=visible;
                panel.SetEnabled(open);
                if(open){Display(panel,true);Apply();}
                else if(progress==0)Display(panel,false);
            }
            internal void Tick(float dt){
                float target=open?1:0;
                if(progress==target)return;
                progress=Mathf.MoveTowards(progress,target,dt/(open?.18f:.12f));
                if(progress==0)Display(panel,false);
                else Apply();
            }
            void Apply(){
                float amount=Mathf.SmoothStep(0,1,progress);
                panel.style.opacity=amount;
                float size=.967f+.033f*amount;
                body.style.scale=new Scale(new Vector3(size,size,1));
            }
        }

        sealed class WheelMotion
        {
            readonly ScrollView list;
            bool moving;
            float goal;
            internal WheelMotion(ScrollView list){
                this.list=list;
                list.RegisterCallback<WheelEvent>(Roll,TrickleDown.TrickleDown);
                list.RegisterCallback<PointerDownEvent>(_=>moving=false,TrickleDown.TrickleDown);
                list.RegisterCallback<KeyDownEvent>(_=>moving=false,TrickleDown.TrickleDown);
            }
            void Roll(WheelEvent e){
                var source=e.target as VisualElement;
                if(source==null||source!=list&&source.GetFirstAncestorOfType<ScrollView>()!=list)return;
                float limit=list.verticalScroller.highValue;
                if(limit<=0||e.delta.y==0)return;
                if(!moving)goal=list.scrollOffset.y;
                goal=Mathf.Clamp(goal+e.delta.y*37,0,limit);
                moving=true;e.StopImmediatePropagation();
            }
            internal void Tick(float dt){
                if(!moving)return;
                if(!list.enabledInHierarchy){moving=false;return;}
                goal=Mathf.Min(goal,Mathf.Max(0,list.verticalScroller.highValue));
                float y=Mathf.Lerp(list.scrollOffset.y,goal,1-Mathf.Exp(-23*dt));
                if(Mathf.Abs(goal-y)<.5f){moving=false;y=goal;}
                list.scrollOffset=new Vector2(0,y);
            }
        }

        WindowMotion forgeMotion,helpMotion,atlasMotion,worldMotion;
        WheelMotion[] wheels;
        void InitMotion(ScrollView detail){
            var sheet=root.Q("sheet");
            Facet(sheet.Q<Button>("resume"));
            root.Q("deathActions").Query<Button>().ForEach(Facet);
            forge.Query<Button>().ForEach(b=>{
                if(b.parent.ClassListContains("playback")||b.ClassListContains("unity-scroller__low-button")||
                    b.ClassListContains("unity-scroller__high-button"))return;
                Facet(b);
            });
            worldPanel.Query<Button>().ForEach(b=>{if(!string.IsNullOrEmpty(b.text))Facet(b);});
            Inscribe(sheet);Inscribe(root.Q("deathActions"));
            Inscribe(worldBook);Inscribe(worldConfirm);Inscribe(worldLoading);Inscribe(atlasPanel);
            forgeMotion=new WindowMotion(editor,forge);
            helpMotion=new WindowMotion(root.Q("help"),sheet);
            atlasMotion=new WindowMotion(atlasPanel,atlasPanel);
            worldMotion=new WindowMotion(worldPanel,worldBook);
            wheels=new[]{new WheelMotion(collection),new WheelMotion(detail),new WheelMotion(worldList)};
        }
        void AnimateMenus(){
            // Recorded frames can have highly variable wall times during shader warmup.
            float dt=Time.captureDeltaTime>0?Time.captureDeltaTime:Mathf.Min(.05f,Time.unscaledDeltaTime);
            forgeMotion.Tick(dt);helpMotion.Tick(dt);toolMotion.Tick(dt);atlasMotion.Tick(dt);worldMotion.Tick(dt);
            foreach(var wheel in wheels)wheel.Tick(dt);
        }

        // Only the insertion pointer is custom. Text editing, IME placement, cursor
        // blinking and selection remain in the panel's own text editor.
        Texture2D beam;
        TextField pointerField;
        void Inputs(){
            root.Query<TextField>().ForEach(field=>{
                field.RegisterCallback<FocusInEvent>(_=>field.parent.EnableInClassList("writing",true));
                field.RegisterCallback<FocusOutEvent>(_=>field.parent.EnableInClassList("writing",false));
                field.RegisterCallback<PointerEnterEvent>(_=>{
                    if(!field.enabledInHierarchy||Cursor.lockState==CursorLockMode.Locked||Application.isBatchMode)return;
                    if(!beam){
                        beam=new Texture2D(32,32,TextureFormat.RGBA32,false){name="Writing cursor",filterMode=FilterMode.Point};
                        var pixels=new Color32[1024];
                        for(int y=5;y<=26;y++)for(int x=10;x<=21;x++){
                            int dx=Mathf.Min(x-10,21-x),dy=Mathf.Min(y-5,26-y);
                            if(dx<4&&dy>3)continue;
                            pixels[32*y+x]=dx>=1&&dy>=1&&(dx>=5||dy<=2)?
                                new Color32(255,239,204,255):new Color32(24,32,35,240);
                        }
                        beam.SetPixels32(pixels);beam.Apply();
                    }
                    pointerField=field;
                    Cursor.SetCursor(beam,new Vector2(16,16),CursorMode.Auto);
                });
                field.RegisterCallback<PointerLeaveEvent>(_=>{if(pointerField==field)ClearPointer();});
            });
        }
        void ClearPointer(){
            if(pointerField==null)return;
            pointerField=null;
            Cursor.SetCursor(null,Vector2.zero,CursorMode.Auto);
        }

        // An inset hatch and a cut gem share the geometry of the original rune slots.
        static void Inscribe(VisualElement parent){
            var trim=new VisualElement{pickingMode=PickingMode.Ignore};
            trim.StretchToParentSize();parent.Add(trim);
            trim.generateVisualContent+=ctx=>{
                var p=ctx.painter2D;
                float w=trim.contentRect.width,h=trim.contentRect.height;
                if(w<120||h<100)return;
                Color gold=RuneEtching.Gold,shade=new Color32(154,132,91,187);
                void Line(Vector2 a,Vector2 b,Color c,float thickness){
                    p.BeginPath();p.MoveTo(a);p.LineTo(b);p.lineWidth=thickness;p.strokeColor=c;p.Stroke();
                }
                void Diamond(Vector2 c,float r,Color color){
                    p.BeginPath();p.MoveTo(c+Vector2.up*r);p.LineTo(c+Vector2.right*r*.74f);
                    p.LineTo(c-Vector2.up*r);p.LineTo(c-Vector2.right*r*.74f);p.ClosePath();
                    p.fillColor=color;p.Fill();
                }
                for(int i=0;i<4;i++){
                    Vector2 V(float x,float y)=>new(i%2==0?x:w-x,i<2?y:h-y);
                    Line(V(20,5),V(w*.5f-8,5),shade,1);
                    Line(V(5,20),V(5,h*.5f),shade,1);
                    Line(V(5,20),V(20,5),gold,1.5f);
                    Line(V(9,13),V(13,9),gold,2);
                    Line(V(9,35),V(9,23),shade,1);
                    Line(V(9,23),V(23,9),shade,1);
                    Line(V(23,9),V(54,9),shade,1);
                    Diamond(V(14,14),4,gold);
                    Diamond(V(59,9),2.5f,gold);
                    if(i%2==0)Diamond(V(w*.5f,5),4,gold);
                }
            };
        }

        static Label Caption(VisualElement panel,string name){
            var line=Box(panel,"captionRule");
            var label=Text(line,name,"section");
            Box(line,"hairline");return label;
        }
    }
}
