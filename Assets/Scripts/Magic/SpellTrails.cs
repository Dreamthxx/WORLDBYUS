using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand.Magic
{
    // Points belong to the scene clock, not the pooled projectile. Old points
    // keep drifting after a hit, a change of direction or a time stop.
    internal sealed class SpellTrails
    {
        const int Capacity=128, Samples=32;
        const float Interval=1f/64;
        struct Point
        {
            internal Vector3 at,right,up;
            internal float time;
            internal int index;
        }
        internal sealed class Path
        {
            readonly Point[] samples=new Point[Samples];
            int first,count,serial;
            float life,radius,priorTime;
            Vector3 prior,normal;
            Color light,dark;
            Wake kind;
            internal bool active;
            internal int Count=>count;
            internal Vector3 Oldest=>samples[first].at;
            internal void Start(Vector3 at,float now,float size,EffectStyle style){
                active=true;
                first=count=serial=0;
                prior=at;priorTime=now;normal=Vector3.zero;
                kind=style.wake;radius=Clamp(size,.07f,.46f);
                light=((Color)style.light).linear;dark=((Color)style.dark).linear;
                life=kind switch{Wake.Plume=>.39f,Wake.Sparks=>.36f,Wake.Beads=>.35f,
                    Wake.Veil=>.34f,Wake.Fork=>.2f,_=>.275f};
            }
            internal void RebaseTime(float dt){
                priorTime-=dt;
                for(int i=0;i<count;i++)samples[(first+i)%Samples].time-=dt;
            }
            internal void Shift(Vector3 delta){
                prior+=delta;
                for(int i=0;i<count;i++)samples[(first+i)%Samples].at+=delta;
            }
            void Add(Vector3 at,Vector3 up,float time){
                if(count==Samples){first=(first+1)%Samples;count--;}
                samples[(first+count++)%Samples]=new Point{at=at,right=normal,up=up,time=time,index=serial++};
            }
            internal void Sample(Vector3 at,float now){
                Vector3 d=at-prior;
                float dt=now-priorTime;
                if(dt<0||dt>.17f||d.sqrMagnitude>Max(.9025f,dt*dt*11025)){
                    // Warp, reset or seek. Never draw across a discontinuity.
                    first=count=0;
                }else if(d.sqrMagnitude>.0000001f){
                    var dir=d.normalized;
                    normal=Vector3.ProjectOnPlane(normal,dir).normalized;
                    if(normal.sqrMagnitude<.5f)normal=Vector3.Cross(dir,Abs(dir.y)>.94f?Vector3.right:Vector3.up).normalized;
                    var up=Vector3.Cross(normal,dir);
                    if(count==0)Add(prior,up,priorTime);
                    float t=samples[(first+count-1)%Samples].time;
                    // Convert irregular simulation steps into a stable sampling rate.
                    t=Max(t+Interval,priorTime);
                    for(int step=0;step<12&&t<now+.00001f;t+=Interval,step++){
                        float f=dt>.00001f?Clamp01((t-priorTime)/dt):1;
                        Add(Vector3.LerpUnclamped(prior,at,f),up,t);
                    }
                }
                prior=at;priorTime=now;
            }
            internal void Draw(SpellTrails target){
                float now=target.clock;
                while(count>0&&now-samples[first].time>life){first=(first+1)%Samples;count--;}
                if(count<2)return;
                int strands=kind is Wake.Spiral or Wake.Veil or Wake.Fork or Wake.Plume?2:1;
                for(int k=0;k<strands;k++){
                    Vector3 prev=default;
                    int last=-1;
                    for(int i=0;i<count;i++){
                        var p=samples[(first+i)%Samples];
                        float age=Max(0,now-p.time),f=age/life,fade=1-f;
                        float seed=Repeat(p.index*.618034f,1);
                        float angle=p.index*(kind==Wake.Spiral?.47f:.2f)+k*PI;
                        var radial=p.right*Cos(angle)+p.up*Sin(angle);
                        // Each sample has its own drift in the emission frame. Wind
                        // and buoyancy continue even after its source has stopped.
                        float lift=kind==Wake.Plume?1.14f:kind==Wake.Veil?.67f:.36f;
                        float eddy=Sin(p.index*.37f+1.7f*k+age*3.2f);
                        var pos=p.at+age*(Vector3.up*lift+p.right*(.52f*eddy)+p.up*(.27f*Sin(angle)));
                        float gap=Clamp01((age-.012f)/.055f);
                        float breakUp=Clamp01(.72f+.42f*Sin(p.index*.69f+k*2.8f-age*7));
                        float density=gap*Lerp(1,breakUp,Min(1,f*2.6f));
                        float w=.19f,alpha=.84f;
                        switch(kind){
                            case Wake.Veil:pos+=radial*radius*(.24f+1.24f*f);w=.32f;alpha=.38f;break;
                            case Wake.Spiral:pos+=radial*radius*(.29f+1.19f*f);w=.146f;break;
                            case Wake.Fork:pos+=radial*radius*(.17f+seed*.85f)*gap;w=.112f;break;
                            case Wake.Plume:
                                float curl=Sin(.51f*p.index-age*7);
                                pos+=Vector3.up*(age*(.21f+.35f*curl))+radial*radius*(.28f+.98f*f);
                                w=(k==0?.51f:.28f)*(.96f+.28f*curl);alpha=k==0?.81f:.61f;break;
                            case Wake.Stream:pos+=radial*radius*.16f;w=.195f;break;
                            case Wake.Sparks:case Wake.Beads:alpha=0;break;
                        }
                        var color=Color.Lerp(light,dark,Min(1,.08f+f*1.21f));
                        color.a=alpha*fade*(.45f+.55f*fade)*density;
                        if(kind==Wake.Plume)color=Color.Lerp(color,new Color(dark.r,dark.g,dark.b,color.a),.28f+f*.34f);
                        if(i>0&&alpha>0){
                            Vector3 tangent=pos-prev;
                            if(last<0)last=target.Pair(prev,tangent,0,color);
                            float end=active?1:Clamp01((count-1-i)*.38f);
                            int next=target.Pair(pos,tangent,radius*w*fade*end*(.53f+.47f*density),color);
                            target.Join(last,next);last=next;
                        }
                        if(k==0&&(kind==Wake.Sparks||p.index%(kind==Wake.Beads?4:3)==0)){
                            var scatter=p.right*Cos(p.index*2.4f)+p.up*Sin(p.index*2.4f);
                            float speed=kind==Wake.Beads?.55f:kind==Wake.Sparks?1.48f:1;
                            var mote=p.at+scatter*(speed*(radius*.23f+age*(1.69f+seed*1.79f)));
                            mote.y+=age*(lift+seed*.74f)-age*age*(kind==Wake.Plume?.45f:2.5f);
                            float show=Clamp01((age-.018f-.023f*seed)*16);
                            color=Color.Lerp(light,dark,f*.62f);color.a=fade*show*(.72f+.28f*seed);
                            target.Fleck(mote,radius*fade*(kind==Wake.Beads?.31f:.099f+.117f*seed),color);
                        }
                        prev=pos;
                    }
                }
            }
        }

        readonly List<Path> paths=new();
        readonly List<Vector3> vertices=new(),directions=new();
        readonly List<Vector2> widths=new();
        readonly List<Color32> colors=new();
        readonly List<int> indices=new();
        float clock;
        Mesh mesh;
        MeshRenderer renderer;
        static Material material;

        internal Path Begin(Vector3 at,float radius,EffectStyle style){
            if(style.wake==Wake.Bare)return null;
            Path path=null;
            foreach(var p in paths)if(!p.active&&p.Count==0){path=p;break;}
            if(path==null){
                if(paths.Count==Capacity){
                    foreach(var p in paths)if(!p.active){path=p;break;}
                    if(path==null)return null;
                }else paths.Add(path=new Path());
            }
            path.Start(at,clock,radius,style);
            return path;
        }
        internal void Sample(Path path,Vector3 at)=>path?.Sample(at,clock);
        internal void Advance(float dt){
            clock+=dt;
            if(clock<256)return;
            clock-=256;
            foreach(var p in paths)p.RebaseTime(256);
        }
        internal void Shift(Vector3 delta){foreach(var p in paths)p.Shift(delta);}
        internal void Hide(){if(renderer)renderer.enabled=false;}
        internal void Clear(){
            paths.Clear();clock=0;Hide();
        }
        internal void Dispose(){if(mesh)Object.Destroy(mesh);if(renderer)Object.Destroy(renderer.gameObject);}
        int Pair(Vector3 pos,Vector3 tangent,float width,Color32 tint,float offset=0){
            int id=vertices.Count;
            for(int j=-1;j<=1;j+=2){
                vertices.Add(pos);directions.Add(tangent);
                widths.Add(new Vector2(width*j,offset));colors.Add(tint);
            }
            return id;
        }
        void Join(int a,int b){
            indices.Add(a);indices.Add(a+1);indices.Add(b);
            indices.Add(b);indices.Add(a+1);indices.Add(b+1);
        }
        void Fleck(Vector3 p,float size,Color32 color){
            int a=Pair(p,Vector3.zero,size,color,-size);
            Join(a,Pair(p,Vector3.zero,size,color,size));
        }
        internal void Render(Transform root){
            if(paths.Count==0)return;
            vertices.Clear();directions.Clear();colors.Clear();widths.Clear();indices.Clear();
            foreach(var path in paths)path.Draw(this);
            if(vertices.Count==0){if(renderer)renderer.enabled=false;return;}
            if(!renderer){
                if(!material)material=new Material(Resources.Load<Shader>("SpellTrail"));
                renderer=SpellWeave.Create(root);renderer.name="Spell paths";
                renderer.sharedMaterial=material;
                mesh=new Mesh{name="Flight history"};mesh.MarkDynamic();
                renderer.GetComponent<MeshFilter>().sharedMesh=mesh;
            }
            renderer.enabled=true;
            mesh.Clear();
            mesh.SetVertices(vertices);mesh.SetUVs(0,widths);mesh.SetUVs(1,directions);
            mesh.SetColors(colors);mesh.SetTriangles(indices,0);
            var bounds=mesh.bounds;bounds.Expand(1);mesh.bounds=bounds;
        }
    }
}
