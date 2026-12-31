using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Boxsand.BodyProfile;

namespace Boxsand.EditorTools
{
    public sealed partial class MotionStudio : EditorWindow
    {
        [MenuItem("Boxsand/Motion Studio")]
        public static void Open()
        {
            var window=GetWindow<MotionStudio>("모션 스튜디오");
            window.minSize=new Vector2(820,490);
            window.Show();
        }

        static readonly Color Slate=new(.115f,.145f,.16f),Panel=new(.15f,.185f,.20f),
            Selected=new(.17f,.32f,.31f),Gold=new(.87f,.73f,.51f),Text=new(.88f,.90f,.88f),Muted=new(.66f,.73f,.73f);
        static readonly Vector3[] Hits={Vector3.left,Vector3.right,Vector3.back,Vector3.forward};
        static readonly string[] Directions={"왼쪽","오른쪽","뒤","앞"};
        static readonly float[] Speeds={.25f,.5f,1,1.5f,2};
        [SerializeField] int modelIndex,clipIndex,speed=2,hit;
        [SerializeField] bool loop=true;
        MotionPreset preset;
        bool HasOptions=>Motion.Directional||Motion.action is MotionId.Walk or MotionId.Jump or MotionId.Crouch or MotionId.Lift||Motion.action==MotionId.Push&&!Model.Quadruped;
        bool running=true,dirty=true;
        double previous,carry;
        int frame;
        string models="",clips="",failure;
        Vector2 modelScroll,clipScroll;
        [SerializeField] List<string> expanded=new(){"공통","고유"};
        readonly List<string> searchCollapsed=new();
        MotionStage stage;
        Texture preview;
        BodyProfile Model=>Models[modelIndex];
        MotionClip Motion=>Model.clips[clipIndex];
        GUIStyle label,heading,center,small;
        Font font;

        void OnEnable()
        {
            titleContent=new GUIContent("모션 스튜디오");
            modelIndex=Mathf.Clamp(modelIndex,0,Models.Count-1);
            clipIndex=Mathf.Clamp(clipIndex,0,Model.clips.Count-1);
            EditorApplication.playModeStateChanged+=Mode;
            wantsMouseMove=true;
            previous=EditorApplication.timeSinceStartup;
        }
        void OnDisable()
        {
            EditorApplication.playModeStateChanged-=Mode;
            Release();
            if(font)DestroyImmediate(font);
            label=null;
        }
        void Mode(PlayModeStateChange change){Release();Repaint();}
        void OnProjectChange(){Release();Repaint();}
        void Release()
        {
            stage?.Dispose();stage=null;preview=null;failure=null;dirty=true;
        }

        void Update()
        {
            double now=EditorApplication.timeSinceStartup;
            double elapsed=Math.Min(.1,now-previous);
            previous=now;
            if(!running||stage==null||failure!=null||EditorApplication.isPlayingOrWillChangePlaymode)return;
            carry+=elapsed*30*Speeds[speed];
            if(carry<1)return;
            int steps=(int)carry;
            carry-=steps;
            frame+=steps;
            if(frame>Motion.frames){
                if(loop)frame%=Motion.frames+1;
                else{frame=Motion.frames;running=false;}
            }
            dirty=true;Repaint();
        }
        void Seek(int next,bool play=false)
        {
            frame=Mathf.Clamp(next,0,Motion.frames);
            running=play;dirty=true;carry=0;
            previous=EditorApplication.timeSinceStartup;
            Repaint();
        }
        void Play()=>Seek(!running&&frame==Motion.frames?0:frame,!running);
        void Select(int model,int motion)
        {
            var last=Motion;
            if(modelIndex!=model){
                modelIndex=model;
                motion=Model.clips.FindIndex(c=>c.key==last.key);
                if(motion<0)motion=0;
                clips="";clipScroll=default;searchCollapsed.Clear();
            }
            if(Model.clips[motion].action!=last.action)preset=MotionPreset.Normal;
            clipIndex=motion;
            GUI.FocusControl(null);
            Seek(0,true);
        }
        void ResetView()
        {
            stage.yaw=155;stage.pitch=12;stage.pan=default;stage.zoom=1;dirty=true;
        }

        void OnGUI()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode){
                EditorGUILayout.HelpBox("모션 스튜디오는 편집 모드에서 사용할 수 있어요.",MessageType.Info);return;
            }
            if(failure!=null){
                EditorGUILayout.HelpBox(failure,MessageType.Error);
                if(GUILayout.Button("다시 불러오기"))Release();
                return;
            }
            try{
                stage??=new MotionStage();
                Draw();
            }catch(ExitGUIException){throw;}
            catch(Exception ex){
                Release();failure=ex.Message;Debug.LogException(ex);
            }
        }

        void Draw()
        {
            if(label==null){
                font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Apple SD Gothic Neo","Noto Sans CJK KR","Arial"},14);
                label=new GUIStyle(EditorStyles.label){font=font,fontSize=13,clipping=TextClipping.Clip};
                heading=new GUIStyle(label){fontStyle=FontStyle.Bold,fontSize=14};
                center=new GUIStyle(label){alignment=TextAnchor.MiddleCenter,fontSize=12};
                small=new GUIStyle(label){fontSize=11};
            }
            float w=position.width,h=position.height;
            if(w<755||h<395){EditorGUILayout.HelpBox("창을 넓혀 주세요.",MessageType.Info);return;}
            float left=Mathf.Clamp(w*.165f,148,226),right=Mathf.Clamp(w*.205f,184,290);
            Rect view=new(left+1,41,w-left-right-2,h-138);
            Fill(new Rect(0,0,w,h),Slate);
            Write(new Rect(16,0,left-16,40),"모션 스튜디오",heading,Gold);
            Write(new Rect(left+14,0,w-left-right-30,40),Model.name+"     /     "+Motion.title,heading,Text);
            if(Button(new Rect(w-right+8,6,right-16,28),"프로젝트에서 프리팹 찾기"))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(Model.path));
            List(new Rect(0,41,left,h-41),true,ref models,ref modelScroll);
            List(new Rect(w-right,41,right,h-41),false,ref clips,ref clipScroll);
            float tool=view.x+8,y=view.y+8;
            void Tool(string text,float width,System.Action click,bool on=false){
                if(Button(new Rect(tool,y,width,25),text,on)){click();dirty=true;}
                tool+=width+3;
            }
            Input(view);
            if(Event.current.type==EventType.Repaint){
                int width=Mathf.RoundToInt(view.width),rows=Mathf.RoundToInt(view.height);
                if(dirty||!preview||preview.width!=width||preview.height!=rows){
                    stage.Seek(Model,Motion,frame,Hits[hit],preset);
                    preview=stage.Render(width,rows);
                    dirty=false;
                }
                GUI.DrawTexture(view,preview);
            }
            Tool("정면",43,()=>{stage.yaw=180;stage.pitch=0;});
            Tool("측면",43,()=>{stage.yaw=90;stage.pitch=0;});
            Tool("후면",43,()=>{stage.yaw=0;stage.pitch=0;});
            Tool("위",32,()=>{stage.yaw=180;stage.pitch=90;});
            Tool(stage.orthographic?"직교":"원근",44,()=>stage.orthographic=!stage.orthographic,stage.orthographic);
            Tool("격자",42,()=>stage.grid=!stage.grid,stage.grid);
            Tool("초기화",56,ResetView);
            if(HasOptions){
                tool=view.x+8;y+=30;
                void Option(string name,MotionPreset value)=>
                    Tool(name,47,()=>{preset=value;Seek(0,true);},preset==value);
                for(int i=0;Motion.Directional&&i<Hits.Length;i++){
                    int index=i;
                    Tool(Directions[i],48,()=>{hit=index;Seek(0,true);},hit==i);
                }
                if(Motion.action==MotionId.Walk){
                    Option("저속",MotionPreset.Slow);Option("일반",MotionPreset.Normal);
                    Option("고속",MotionPreset.Fast);Option("후퇴",MotionPreset.Backward);
                    Option("측면",MotionPreset.Side);
                }else if(Motion.action==MotionId.Crouch){
                    Option("제자리",MotionPreset.Normal);
                    Option("이동",MotionPreset.Slow);
                }else if(Motion.action is MotionId.Push or MotionId.Lift){
                    Option("기본",MotionPreset.Normal);
                    Option("작게",MotionPreset.Small);
                    Option("큰 구",MotionPreset.Large);
                    Option("탁자 위",MotionPreset.Raised);
                }else if(Motion.action is MotionId.Jump or MotionId.Hit){
                    tool+=6;
                    Option("일반",MotionPreset.Normal);
                    Option(Motion.action==MotionId.Jump?"큰 낙차":"강함",MotionPreset.Strong);
                }
            }
            Timeline(view);
        }
        static void Fill(Rect rect,Color color)=>EditorGUI.DrawRect(rect,color);
        static void Write(Rect rect,string text,GUIStyle style,Color color)
        {
            style.normal.textColor=color;GUI.Label(rect,text,style);
        }
        bool Button(Rect rect,string text,bool active=false,bool row=false)
        {
            bool hover=rect.Contains(Event.current.mousePosition);
            Fill(rect,active?Selected:hover?new Color(.235f,.285f,.29f):row?Panel:Slate);
            if(active)Fill(new Rect(rect.x,rect.y,3,rect.height),Gold);
            if(row){rect.xMin+=10;Write(rect,text,label,active?Gold:Text);rect.xMin-=10;}
            else Write(rect,text,center,active?Gold:Text);
            EditorGUIUtility.AddCursorRect(rect,MouseCursor.Link);
            return GUI.Button(rect,GUIContent.none,GUIStyle.none);
        }

        // Preserve the registration order used by Lua and the selected clip index.
        // Build only the visible tree when the model, filter or fold state changes.
        readonly List<(string path,string label,int index,int depth,bool open)> rows=new();
        BodyProfile listedModel;
        string listedQuery;

        void Outline(string query)
        {
            if(listedModel==Model&&listedQuery==query)return;
            listedModel=Model;listedQuery=query;
            rows.Clear();
            bool searching=query.Length!=0;
            bool Open(string path)=>searching?!searchCollapsed.Contains(path):expanded.Contains(path);
            bool Match(string value)=>value.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
            void Branch(string scope,int start,int count)
            {
                bool Matches(int i){
                    var clip=Model.clips[i];
                    return !searching||Match(scope)||Match(clip.group)||Match(clip.title)||Match(clip.key);
                }
                var clips=Enumerable.Range(start,count).Where(Matches).OrderBy(i=>Model.clips[i].action).ToArray();
                if(clips.Length==0)return;
                rows.Add((scope,scope,-1,0,Open(scope)));
                if(!Open(scope))return;
                foreach(var group in clips.GroupBy(i=>Model.clips[i].group)){
                    string path=scope+"/"+group.Key;
                    rows.Add((path,group.Key,-1,1,Open(path)));
                    if(!Open(path))continue;
                    foreach(int i in group)rows.Add((path,Model.clips[i].title,i,2,false));
                }
            }
            Branch("공통",0,Model.requiredCount);
            Branch("공통 선택",Model.requiredCount,Model.commonCount-Model.requiredCount);
            Branch("고유",Model.commonCount,Model.clips.Count-Model.commonCount);
        }

        bool Section(Rect rect,string title,bool closed,bool primary,bool selected)
        {
            if(primary||rect.Contains(Event.current.mousePosition))Fill(rect,Slate);
            if(Event.current.type==EventType.Repaint){
                var old=Handles.color;
                Handles.color=selected?Gold:Muted;
                Vector3 c=new(rect.x+11,rect.center.y,0);
                var a=closed?new Vector3(-2,-4):new Vector3(-4,-2);
                var b=closed?new Vector3(2,0):new Vector3(0,2);
                var d=closed?new Vector3(-2,4):new Vector3(4,-2);
                Handles.DrawAAPolyLine(2,c+a,c+b,c+d);
                Handles.color=old;
            }
            Write(new Rect(rect.x+22,rect.y,rect.width-22,rect.height),title,primary?heading:label,selected?Gold:primary?Text:Muted);
            EditorGUIUtility.AddCursorRect(rect,MouseCursor.Link);
            return GUI.Button(rect,GUIContent.none,GUIStyle.none);
        }

        void List(Rect box,bool actors,ref string filter,ref Vector2 scroll)
        {
            Fill(box,Panel);
            float x=box.x+12,y=box.y+6,w=box.width-24;
            int count=actors?Models.Count:Model.clips.Count;
            string title=actors?"모델    "+count:"모션";
            Write(new Rect(x,y,w,26),title,heading,Text);
            EditorGUI.BeginChangeCheck();
            filter=EditorGUI.TextField(new Rect(x,y+32,w-24,20),filter,EditorStyles.toolbarSearchField);
            if(EditorGUI.EndChangeCheck()){scroll=default;if(!actors)searchCollapsed.Clear();}
            if(Button(new Rect(x+w-21,y+32,21,20),"×")){
                filter="";scroll=default;
                if(!actors)searchCollapsed.Clear();
                GUI.FocusControl(null);
            }
            Rect area=new(box.x+4,y+61,box.width-8,box.height-72);
            string query=filter.Trim();
            if(!actors)Outline(query);
            string toggle=null;
            string scope=clipIndex<Model.requiredCount?"공통":clipIndex<Model.commonCount?"공통 선택":"고유";
            string activePath=scope+"/"+Motion.group;
            int DrawRows(bool paint){
                int top=0;
                for(int i=0;i<(actors?count:rows.Count);i++){
                    int index=i,indent=0;
                    string name;
                    if(actors){
                        if(Models[i].name.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0&&
                            Models[i].key.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
                        name=Models[i].name;
                    }else{
                        var row=rows[i];
                        index=row.index;indent=12*row.depth;name=row.label;
                        if(index<0){
                            bool primary=row.depth==0;
                            int height=primary?30:26;
                            if(paint&&Section(new Rect(indent,top,area.width-16-indent,height),name,
                                !row.open,primary,row.path==(primary?scope:activePath)))toggle=row.path;
                            top+=height;
                            continue;
                        }
                    }
                    if(paint&&Button(new Rect(indent,top,area.width-16-indent,28),name,
                        index==(actors?modelIndex:clipIndex),true)){
                        if(actors)Select(index,0);
                        else Select(modelIndex,index);
                    }
                    top+=30;
                }
                return top;
            }
            int total=DrawRows(false);
            if(total==0){Write(area,"검색 결과 없음",center,Muted);return;}
            scroll=GUI.BeginScrollView(area,scroll,new Rect(0,0,area.width-16,total));
            DrawRows(true);GUI.EndScrollView();
            if(toggle!=null){
                var state=query.Length==0?expanded:searchCollapsed;
                if(!state.Remove(toggle))state.Add(toggle);
                listedModel=null;
                Outline(query);
                scroll.y=Mathf.Clamp(scroll.y,0,Mathf.Max(0,DrawRows(false)-area.height));
                GUI.FocusControl(null);Repaint();
            }
        }

        void Timeline(Rect view)
        {
            float x=view.x+10,y=view.yMax+4,w=view.width-20;
            Fill(new Rect(view.x,view.yMax,view.width,97),Panel);
            if(Button(new Rect(x,y,30,24),"|<"))Seek(0);
            if(Button(new Rect(x+33,y,30,24),"<"))Seek(frame-1);
            if(Button(new Rect(x+66,y,66,24),running?"정지":"재생",running))Play();
            if(Button(new Rect(x+135,y,30,24),">"))Seek(frame+1);
            if(Button(new Rect(x+168,y,46,24),"반복",loop))loop=!loop;
            if(Button(new Rect(x+217,y,52,24),Speeds[speed]+"×"))speed=(speed+1)%Speeds.Length;
            Write(new Rect(x+277,y,w-277,24),$"{frame} / {Motion.frames} f    {frame/30f:F2} s",small,Text);
            EditorGUI.BeginChangeCheck();
            float next=GUI.HorizontalSlider(new Rect(x,y+33,w,18),frame,0,Motion.frames);
            if(EditorGUI.EndChangeCheck())Seek(Mathf.RoundToInt(next));
            Write(new Rect(x,y+51,w,19),"드래그  회전     우클릭·중클릭  이동     휠  확대·축소     F  초기화",small,Muted);
            Write(new Rect(x,y+69,w,19),"Space  재생·정지     ← →  한 프레임     30 fps",small,Muted);
        }
        void Input(Rect view)
        {
            var e=Event.current;
            if(e.type==EventType.KeyDown&&!EditorGUIUtility.editingTextField){
                switch(e.keyCode){
                    case KeyCode.Space:Play();break;
                    case KeyCode.F:ResetView();break;
                    case KeyCode.LeftArrow:Seek(frame-1);break;
                    case KeyCode.RightArrow:Seek(frame+1);break;
                    default:return;
                }
                e.Use();Repaint();return;
            }
            int id=GUIUtility.GetControlID(FocusType.Passive);
            switch(e.GetTypeForControl(id)){
                case EventType.MouseDown when view.Contains(e.mousePosition):
                    if(e.mousePosition.y<view.y+(HasOptions?65:36))return;
                    GUI.FocusControl(null);GUIUtility.hotControl=id;break;
                case EventType.MouseDrag when GUIUtility.hotControl==id:
                    if(e.button==0&&!e.shift){
                        stage.yaw+=e.delta.x*.45f;
                        stage.pitch=Mathf.Clamp(stage.pitch-e.delta.y*.45f,-90,90);
                    }else stage.pan+=new Vector2(-e.delta.x,e.delta.y)*stage.zoom*1.32f/Mathf.Min(view.width,view.height);
                    break;
                case EventType.MouseUp when GUIUtility.hotControl==id:GUIUtility.hotControl=0;break;
                case EventType.ScrollWheel when view.Contains(e.mousePosition):
                    stage.zoom=Mathf.Clamp(stage.zoom*Mathf.Exp(e.delta.y*.055f),.1f,5);break;
                default:return;
            }
            e.Use();dirty=true;Repaint();
        }
    }
}
