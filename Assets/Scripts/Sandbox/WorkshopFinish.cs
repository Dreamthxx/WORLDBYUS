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
                void Bar(float a,float b,float height,Color color){
                    p.lineCap=LineCap.Round;p.strokeColor=color;p.lineWidth=height;
                    p.BeginPath();p.MoveTo(new(a,y));p.LineTo(new(b,y));p.Stroke();
                }
                Bar(8,w-8,4,new Color32(215,234,232,65));
                if(x>8)Bar(8,x,4,RuneEtching.Mint);
                p.BeginPath();p.Arc(new Vector2(x,y),6,0,360);
                p.fillColor=RuneEtching.Mint;p.Fill();
                p.lineWidth=1;p.strokeColor=Color.white;p.Stroke();
            };
            return face;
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
            forgeMotion=new WindowMotion(editor,forge);
            helpMotion=new WindowMotion(root.Q("help"),sheet);
            atlasMotion=new WindowMotion(atlasPanel,atlasPanel);
            worldMotion=new WindowMotion(worldPanel,worldBook);
            wheels=new[]{new WheelMotion(collection),new WheelMotion(detail),new WheelMotion(worldList)};
        }
        void AnimateMenus(){
            // Recorded frames can have highly variable wall times during shader warmup.
            float dt=Time.captureDeltaTime>0?Time.captureDeltaTime:Mathf.Min(.05f,Time.unscaledDeltaTime);
            TickTitleIntro(dt);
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

        static Label Caption(VisualElement panel,string name){
            var line=Box(panel,"captionRule");
            return Text(line,name,"section");
        }
    }
}
