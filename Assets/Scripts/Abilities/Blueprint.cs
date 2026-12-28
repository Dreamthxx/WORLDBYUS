using System;
using MoonSharp.Interpreter;
using UnityEngine;

namespace Boxsand.Magic
{
    // Generated once in the trial. Only CPU data crosses to the renderer.
    internal sealed class Blueprint
    {
        internal sealed class Joint
        {
            internal readonly ConstructMesh geometry=new();
            internal int parent;
            internal RigSocket? socket;
            internal Vector3 anchor;
            internal Vector3 pivot,axis=Vector3.up;
            internal float low,high,frequency,phase;
        }
        internal const int MaxJoints=24;
        internal readonly Joint[] parts=new Joint[MaxJoints+1];
        internal int count,triangles;
        internal BodyProfile profile;
        internal bool actor=>profile!=null;
        internal bool Supports(RigSocket joint)=>profile!=null?
            profile.Supports(joint):roleParts!=null&&roleParts[(int)joint]!=0;
        internal bool TryMotion(string name,out int id){
            id=0;
            return profile!=null&&profile.TryMotion(name,out id);
        }
        internal bool skinOption,copySource;
        internal int[] roleParts;
        internal int number;
        internal Bounds bounds;
        internal readonly System.Collections.Generic.HashSet<(int,Vector3,Vector3,Quaternion)> blocks=new();
        internal bool overlap;
        internal readonly System.Collections.Generic.List<(float half,float radius,Color color)> posts=new();
        internal readonly System.Collections.Generic.List<(float y,float half)> rails=new();
        internal Vector3 collision;
        internal float muzzle;
        internal Blueprint(int id){number=id;parts[0]=new Joint();}
        internal void Finish(){
            // Centered assemblies snap near-misses to a crossbar. Raw bands stay exact.
            foreach(var post in posts){
                float min=-post.half,max=post.half;
                foreach(var rail in rails){
                    float gap=Mathf.Abs(rail.y)-rail.half-post.half;
                    if(gap<0||gap>.15f)continue;
                    min=Mathf.Min(min,rail.y);max=Mathf.Max(max,rail.y);
                }
                parts[0].geometry.Band(Vector3.up*min,Vector3.up*max,post.radius,post.radius,8,post.color);
            }
            bool any=actor;
            if(actor){
                bounds=profile.Bounds;
                if(collision.y<=0)collision=profile.Collision;
            }
            for(int j=0;j<=count;j++){
                var g=parts[j].geometry;
                triangles+=g.Triangles;
                foreach(var point in g.Points){
                    var part=parts[j];
                    if(part.socket.HasValue){
                        float radius=(point-part.pivot).magnitude+part.anchor.magnitude;
                        bounds.Encapsulate(new Vector3(.5f+radius,1.3f+radius,.5f+radius));
                        bounds.Encapsulate(new Vector3(-.5f-radius,0,-.5f-radius));
                    }else if(!any){bounds=new Bounds(point,Vector3.zero);any=true;}
                    else bounds.Encapsulate(point);
                }
            }
            if(!any)throw new InvalidOperationException("빈 모델입니다");
        }
    }

    internal static class Pigment
    {
        internal static Color Get(string name){
            if(name?.Length==7&&name[0]=='#'&&uint.TryParse(name.Substring(1),System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture,out uint rgb)){
                Color requested=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                return Color.Lerp(requested,Color.gray,.24f);
            }
            return name switch{
            "iron"=>new Color32(65,77,86,255),"steel"=>new Color32(142,160,165,255),
            "brass"=>new Color32(179,145,92,255),"gold"=>new Color32(218,190,125,255),
            "wood"=>new Color32(111,75,57,255),"leather"=>new Color32(83,57,49,255),
            "bone"=>new Color32(209,198,169,255),"cloth"=>new Color32(108,75,86,255),
            "stone"=>new Color32(126,131,128,255),"jade"=>new Color32(82,154,139,255),
            "ice"=>new Color32(135,201,213,255),"ember"=>new Color32(209,109,68,255),
            "ink"=>new Color32(39,46,57,255),"mist"=>new Color32(184,197,207,255),
            "red"=>new Color32(176,79,65,255),"orange"=>new Color32(213,133,69,255),
            "fire"=>new Color32(232,145,73,255),"blue"=>new Color32(96,133,170,255),
            "green"=>new Color32(113,157,120,255),"white"=>new Color32(221,221,209,255),
            "black"=>new Color32(41,40,47,255),"yellow"=>new Color32(219,183,89,255),
            "violet"=>new Color32(139,126,172,255),
            _=>throw new InvalidOperationException("지원하지 않는 재질 색 "+name)
            };
        }
    }

    internal sealed partial class LuaCast
    {
        internal Blueprint[] plans;
        Blueprint drawing;
        int repeats,designCalls,triangleBudget;
        bool mirroring,designing;
        Color paint;
        static int Index(CallbackArguments a,int i,int lo,int hi){
            float value=Num(a,i,lo,hi);
            if(value!=(int)value)throw Fault("정수 ID가 필요합니다");
            return (int)value;
        }
        internal Blueprint Plan(int number){
            if(plans==null||plans[number]==null)throw Fault("design()에서 model을 먼저 정의하세요");
            return plans[number];
        }
        void CompilePlans(){
            if(recipe.Approved){plans=recipe.blueprints;return;}
            var fn=vm.Globals.Get("design");
            if(fn.IsNil()){
                if(System.Text.RegularExpressions.Regex.IsMatch(recipe.lua,@"(?m)^\s*(?:local\s+)?function\s+design\s*\("))
                    throw Fault("Define global function design() BEFORE function on_cast(), never inside it. Use figure(x,y+1,z,1,2,0) for floating models.");
                return;
            }
            plans=new Blueprint[5];designing=true;
            try{Call(fn);}
            finally{designing=false;}
            foreach(var plan in plans)plan?.Finish();
            drawing=null;
            // Discard globals and captured locals modified during the bake.
            vm.Globals.Clear();
            foreach(var pair in api)vm.Globals.Set(pair.Key,pair.Value);
            metrics=new AbilityReport();callbacks=0;
            Initialize();
        }
        void DesignBind(string name,Action<CallbackArguments> action){
            var callback=DynValue.NewCallback((_,a)=>{
                if(!designing||++designCalls>180)throw Fault("design 함수 안에서만 설계 가능 · 최대 180회");
                if(name!="model"&&drawing==null)throw Fault("model 번호를 먼저 선언하세요");
                try{action(a);return DynValue.Nil;}
                catch(InvalidOperationException e){throw new InvalidOperationException(name+" · "+e.Message,e);}
            });
            api.Add(name,callback);vm.Globals.Set(name,callback);
        }
        static Vector3 LocalPoint(CallbackArguments a,int i){
            var p=Vec(a,i);
            if(p.sqrMagnitude>25)throw Fault("모델 좌표 반경 5m 제한");
            return p;
        }
        void RegisterDesign(){
            RegisterSculpt();
            DesignBind("model",a=>{
                int n=Index(a,0,1,4);
                if(plans[n]!=null)throw Fault("중복 모델");
                drawing=plans[n]=new Blueprint(n);repeats=1;mirroring=false;
            });
            // Short forms keep related dimensions aligned, especially on small generators.
            DesignBind("post",a=>{
                var col=Pigment.Get(a[0].String);
                float h=Num(a,1,.1f,4)*.5f,r=Num(a,2,.01f,1);
                Budget(32);
                drawing.posts.Add((h,r,col));
            });
            foreach(string name in new[]{"rail","caps"})DesignBind(name,a=>{
                var col=Pigment.Get(a[0].String);
                float y=Num(a,1,-3,3),w=Num(a,2,.1f,4),h=Num(a,3,.01f,2),d=Num(a,4,.01f,2);
                var g=drawing.parts[0].geometry;
                if(name=="rail"){
                    Budget(16);drawing.rails.Add((y,h*.5f));
                    g.Band(new Vector3(-w*.5f,y,0),new Vector3(w*.5f,y,0),d*.707107f,d*.707107f,4,col,h/d);
                }else{
                    float width=Num(a,5,.005f,w*.5f);
                    Budget(32);
                    for(int sign=-1;sign<=1;sign+=2){
                        var p=new Vector3(sign*(w*.5f+.006f),y,0);
                        g.Band(p,p-Vector3.right*(sign*width),(d+.025f)*.707107f,(d+.025f)*.707107f,4,col,(h+.025f)/(d+.025f));
                    }
                }
            });
            DesignBind("hull",a=>{
                drawing.collision=new Vector3(Num(a,0,.3f,4),Num(a,1,.3f,4),Num(a,2,.3f,4));
                drawing.muzzle=Num(a,3,.1f,drawing.collision.y);
            });
            DesignBind("block",a=>{
                if(a.Count!=8&&a.Count!=11)throw Fault("block(part,P,x,y,z,width,height,depth[,pitch,yaw,roll])");
                int part=GeometryPart(a);
                var g=drawing.parts[part].geometry;
                var p=LocalPoint(a,2);
                var half=new Vector3(Num(a,5,.005f,4),Num(a,6,.005f,4),Num(a,7,.005f,4))*.5f;
                var rotation=a.Count==8?Quaternion.identity:Quaternion.Euler(Vec(a,8));
                if(!drawing.blocks.Add((part,p,half,rotation)))drawing.overlap=true;
                var col=Pigment.Get(a[1].String);
                triangleBudget+=12*repeats*(mirroring?2:1);
                if(triangleBudget>4096)throw Fault("설계 삼각형 한도 4096개");
                for(int k=0;k<repeats;k++){
                    var yaw=Quaternion.AngleAxis(k*360f/repeats,Vector3.up);
                    for(int m=0;m<=(mirroring?1:0);m++){
                        Vector3 PointAt(int i){
                            var q=p+rotation*new Vector3((i&1)==0?-half.x:half.x,(i&2)==0?-half.y:half.y,(i&4)==0?-half.z:half.z);
                            if(m!=0)q.x=-q.x;
                            return yaw*q;
                        }
                        void Quad(int i,int j,int l,int n){
                            var x=PointAt(i);var y=PointAt(j);var z=PointAt(l);var w=PointAt(n);
                            if(m!=0)(w,y)=(y,w);
                            g.Face(x,y,z,col);g.Face(x,z,w,col);
                        }
                        Quad(0,2,3,1);Quad(4,5,7,6);Quad(0,1,5,4);
                        Quad(2,6,7,3);Quad(0,4,6,2);Quad(1,3,7,5);
                    }
                }
            });
            DesignBind("joint",a=>{
                int j=Index(a,0,1,Blueprint.MaxJoints);
                if(j!=drawing.count+1)throw Fault("joint는 1부터 순서대로 정의하세요");
                var part=new Blueprint.Joint{parent=Index(a,1,0,j-1),pivot=LocalPoint(a,2),axis=Vec(a,5).normalized,
                    low=Num(a,8,-720,720),high=Num(a,9,-720,720),frequency=Num(a,10,0,6,0),phase=Num(a,11,-360,360,0)};
                if(part.axis.sqrMagnitude<.5f||part.high<part.low)throw Fault("회전축 또는 각도 범위 오류");
                drawing.parts[j]=part;drawing.count=j;
            });
            DesignBind("symmetry",a=>{repeats=Index(a,0,1,16);mirroring=Num(a,1,0,1,0)>0;});
            foreach(var kind in new[]{"band","curve","face","plate"})
                DesignBind(kind,a=>Geometry(kind,a));
        }
        void Budget(int triangles){
            triangleBudget+=triangles;
            if(triangleBudget>4096)throw Fault("설계 삼각형 한도 4096개");
        }
        int GeometryPart(CallbackArguments a){
            int part=Index(a,0,0,Blueprint.MaxJoints);
            if(part>drawing.count)
                throw Fault("고정 부품의 첫 인수는 모두 0입니다. 움직이는 부품은 먼저 joint로 정의하세요. Use part 0 for every static block, band, curve, face or plate.");
            return part;
        }
        void Geometry(string type,CallbackArguments args){
            if(type=="curve"&&args.Count is not (14 or 15))throw Fault("curve requires 3 xyz points: curve(part,P,ax,ay,az,cx,cy,cz,bx,by,bz,r0,r1,sides[,ratio])");
            if(type=="band"&&args.Count is not (11 or 12))throw Fault("band(part,P,ax,ay,az,bx,by,bz,r0,r1,sides[,ratio])");
            int j=GeometryPart(args);
            var g=drawing.parts[j].geometry;
            paint=Pigment.Get(args[1].String);
            Vector3 a=LocalPoint(args,2),b=LocalPoint(args,5);
            bool straight=type=="band",face=type is "face" or "plate";
            Vector3 c=straight?default:LocalPoint(args,8);
            int i=straight?8:11;
            float start=face?0:Num(args,i,0,2),end=face?0:Num(args,i+1,0,2);
            int sides=face?0:Index(args,i+2,3,16);
            float ratio=face?0:Num(args,i+3,.04f,4,1);
            float depth=type=="plate"?Num(args,11,.005f,1):0;
            if((a-b).sqrMagnitude<.000001f||face&&Vector3.Cross(b-a,c-a).sqrMagnitude<.00000001f||
                !face&&((start+end<=0)||Mathf.Max(start,end)*ratio>2))throw Fault("면적이 없는 면 또는 단면 크기 오류");
            int segments=straight?1:6;
            triangleBudget+=(face?(depth>0?8:2):segments*sides*4)*repeats*(mirroring?2:1);
            if(triangleBudget>4096)throw Fault("설계 삼각형 한도 4096개");
            for(int n=0;n<repeats;n++){
                var yaw=Quaternion.AngleAxis(360f*n/repeats,Vector3.up);
                for(int copy=0;copy<=(mirroring?1:0);copy++){
                    Vector3 Map(Vector3 v){if(copy==1)v.x=-v.x;return yaw*v;}
                    var p=Map(a);var q=Map(b);var r=Map(c);
                    if(face){g.Plate(p,q,r,depth,paint);continue;}
                    if(straight){g.Band(p,q,start,end,sides,paint,ratio);continue;}
                    var last=p;
                    for(int k=1;k<=segments;k++){
                        float t=(float)k/segments,u=1-t;
                        var next=p*(u*u)+q*(2*u*t)+r*(t*t);
                        if((next-last).sqrMagnitude>.000001f)
                            g.Band(last,next,Mathf.Lerp(start,end,t-1f/segments),Mathf.Lerp(start,end,t),sides,paint,ratio);
                        last=next;
                    }
                }
            }
        }
    }
}
