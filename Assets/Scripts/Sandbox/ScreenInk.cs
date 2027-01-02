using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Boxsand
{
    // One non-interactive layer behind the HUD. Only the outer strips and individual
    // pen strokes have triangles, so the centre never needs a screen texture.
    sealed class ScreenInk : VisualElement
    {
        enum Stroke { None, Wind, Warp, Strike, Hurt }
        Stroke effect;
        float burnAt=-10,heat;
        float hurtAt=-10, force, strikeAt=-10, warpAt=-10, distance;
        Vector2 incoming, contact, target, drift;
        float red, wound, weight, phase, clock, wind, previousGain;
        internal float Gain {get;set;}=1;
        internal bool Active=>heat>0||red>0||wound>0||effect!=Stroke.None;
        internal bool Focused=>effect==Stroke.Hurt||effect==Stroke.Strike;
        internal bool Warping=>effect==Stroke.Warp;
        internal bool Rushing=>effect==Stroke.Wind;
        internal float Danger=>red;

        public ScreenInk()
        {
            pickingMode=PickingMode.Ignore;
            style.position=Position.Absolute;
            style.left=style.right=style.top=style.bottom=0;
            generateVisualContent+=Draw;
        }

        internal void ResetEffects()
        {
            bool wasVisible=Active;
            heat=0;burnAt=hurtAt=strikeAt=warpAt=-10;
            wind=red=wound=weight=0;
            effect=Stroke.None;
            if(wasVisible)MarkDirtyRepaint();
        }

        // A frontal blow belongs at the top even with the camera pitched down.
        internal static Vector2 Bearing(Vector3 source,Transform camera)
        {
            var right=Vector3.ProjectOnPlane(camera.right,Vector3.up).normalized;
            return new Vector2(Vector3.Dot(source,right),Vector3.Dot(source,Vector3.Cross(Vector3.up,right))).normalized;
        }
        internal void Burn()=>burnAt=Time.time;
        internal void Hurt(Vector3 source,Vector3 point,float power,Camera camera)
        {
            incoming=Bearing(source,camera.transform);
            var p=camera.WorldToViewportPoint(point);
            contact=p.z>0?Vector2.ClampMagnitude(new Vector2(2*p.x-1,1-2*p.y),.6f):Vector2.zero;
            force=power;
            hurtAt=Time.time;
        }
        internal void Strike(Vector3 point,Camera camera)
        {
            // One accent per burst, even if an explosion contacts several targets.
            if(Time.time-strikeAt<.32f)return;
            var p=camera.WorldToViewportPoint(point);
            if(p.z<=0||p.x<0||p.x>1||p.y<0||p.y>1)return;
            target=new Vector2(2*p.x-1,1-2*p.y);
            strikeAt=Time.time;
        }
        internal void Warp(float metres)
        {
            if(metres<.4f||Time.time-warpAt<.25f)return;
            distance=Lerp(.45f,1,InverseLerp(1,18,metres));
            warpAt=Time.time;
        }
        static float Beat(float t)=>Max(0,1-Abs(t))*Max(0,1-Abs(t));

        internal void Tick(HumanMotor player,Camera camera)
        {
            if(Gain<=0||player.Vitals.Defeated){
                ResetEffects();
                return;
            }
            float dt=Time.deltaTime;
            if(dt<=0)return;
            float now=Time.time,age=now-hurtAt;
            float fraction=player.Vitals.Health/player.Vitals.Stats.maxHealth;
            float danger=InverseLerp(.30f,.025f,fraction);
            var speed=player.WaitingForGround?Vector3.zero:player.Travel;
            float fall=player.Grounded?0:.64f*InverseLerp(11,14,-speed.y)+.36f*InverseLerp(14,25,-speed.y);
            float flight=player.Flying&&player.Sprinting?InverseLerp(6,10,speed.magnitude)*.62f:0;
            float rush=player.WaitingForGround?0:player.DashActive?1:Max(fall,flight);
            if(!Active&&now-burnAt>.43f&&fraction>.30f&&rush==0&&age>.36f&&now-warpAt>.26f&&now-strikeAt>.12f)return;

            float oldRed=red;
            bool animated=heat>0||wound>0||effect!=Stroke.None;
            heat=.49f*SmoothStep(1,0,(now-burnAt)/.42f);
            float beat=Repeat(now,1.12f);
            float pulse=(Beat((beat-.12f)/.12f)+.56f*Beat((beat-.34f)/.13f))*InverseLerp(.15f,.045f,fraction);
            float tint=fraction<=.30f?.066f+.42f*danger+.15f*pulse:0;
            red=MoveTowards(red,tint,dt*(red<tint?2.7f:1.25f));
            wound=SmoothStep(1,0,age/Lerp(.2f,.35f,force))*(.47f+.26f*force);
            wind=MoveTowards(wind,rush,dt*(player.DashActive?30:7));
            if(rush>0){
                var travel=camera.transform.InverseTransformDirection(player.DashActive?player.BurstDirection:speed.normalized);
                drift=Vector2.ClampMagnitude(new Vector2(travel.x,-travel.y),1);
            }
            // A hit always wins over a movement cue. A fading border can coexist
            // with one set of strokes, never multiple layers of speed lines.
            effect=Stroke.None;
            if(age<.14f&&force>.65f){
                effect=Stroke.Hurt;phase=age/.14f;weight=.76f;
            }else if(now-warpAt<.25f){
                effect=Stroke.Warp;phase=(now-warpAt)/.25f;weight=distance;
            }else if(now-strikeAt<.115f&&wound==0){
                effect=Stroke.Strike;phase=(now-strikeAt)/.115f;weight=.62f;
            }else if(wind>0&&wound==0){
                effect=Stroke.Wind;clock=Repeat(clock+dt*(2+3*wind),1);weight=wind;
            }
            if(animated||heat>0||wound>0||effect!=Stroke.None||red!=oldRed||previousGain!=Gain)MarkDirtyRepaint();
            previousGain=Gain;
        }

        // Clockwise in panel coordinates. Integer noise keeps the same strokes
        // from frame to frame and never advances gameplay's random generator.
        static float Noise(int n)=>((n*7919+n*n*131+47)&1023)/1023f;
        static Vector2 Edge(float u)
        {
            if(u<1)return new Vector2(2*u-1,-1);
            if(u<2)return new Vector2(1,2*u-3);
            if(u<3)return new Vector2(5-2*u,1);
            return new Vector2(-1,7-2*u);
        }
        static void Point(MeshWriteData mesh,Vector2 point,Color32 ink,float opacity)
        {
            ink.a=(byte)(255*Clamp01(opacity));
            mesh.SetNextVertex(new Vertex{position=new Vector3(point.x,point.y,Vertex.nearZ),tint=ink});
        }
        static void Triangle(MeshWriteData mesh,int a,int b,int c)
        {
            mesh.SetNextIndex((ushort)a);mesh.SetNextIndex((ushort)b);mesh.SetNextIndex((ushort)c);
        }
        void Draw(MeshGenerationContext context)
        {
            if(!Active||Gain<=0)return;
            var half=contentRect.size*.5f;
            if(half.x<1||half.y<1)return;
            if(heat>0||red>0||wound>0||Warping)Wash(context,half);
            if(effect!=Stroke.None)Strokes(context,half);
        }

        void Wash(MeshGenerationContext context,Vector2 half)
        {
            const int count=96;
            var mesh=context.Allocate(count*4,count*18);
            float fold=Warping?weight*Sin(PI*Sqrt(phase)):0;
            for(int i=0;i<count;i++){
                var edge=Edge(i*(4f/count));
                var p=Vector2.Scale(edge,half);
                float corner=edge.sqrMagnitude-1;
                float facing=Max(0,Vector2.Dot(incoming,edge.normalized));
                float hit=wound*facing*facing*facing*facing;
                float low=red*(.48f+.52f*corner);
                float opacity=Min(.79f,low+hit+heat*(.72f+.28f*edge.y)+.29f*fold)*Gain;
                Color32 ink=heat>0&&hit<.1f?new Color32(184,53,29,255):red>0||wound>0?new Color32(137,44,36,255):new Color32(94,83,130,255);
                float depth=(.16f+.20f*corner+.15f*hit+.23f*heat+.09f*fold)*(.91f+.16f*Noise(i));
                var outer=half+p;
                var reach=p*depth;
                Point(mesh,outer,ink,opacity);
                Point(mesh,outer-reach*.23f,ink,opacity*.64f);
                Point(mesh,outer-reach*.60f,ink,opacity*.19f);
                Point(mesh,outer-reach,ink,0);
                for(int j=0;j<3;j++){
                    int a=i*4+j,b=(i+1)%count*4+j;
                    Triangle(mesh,a,b,a+1);Triangle(mesh,b,b+1,a+1);
                }
            }
        }

        void Strokes(MeshGenerationContext context,Vector2 half)
        {
            const int count=48;
            bool windLines=Rushing,warp=Warping;
            int steps=warp?5:2;
            int vertices=steps*2+1;
            var mesh=context.Allocate(count*vertices,count*(steps*6-3));
            float fold=warp?Sin(PI*Sqrt(phase)):0;
            var focus=effect==Stroke.Strike?target:effect==Stroke.Hurt?contact:Vector2.zero;
            float unit=Min(half.x/720,half.y/450);
            for(int i=0;i<count;i++){
                float seed=Noise(i+51),size=Noise(i+134);
                // Pair a short hairline with some of the wider marks, leaving gaps.
                float slot=i%3==1?i-.82f:i;
                var rim=Edge((slot+Noise(i/3+20)*.65f)*(4f/count));
                var edge=half+Vector2.Scale(rim,half);
                var ray=Vector2.Scale(rim-focus,half);
                float alpha=Gain*weight*(.45f+.55f*seed);
                float length=.10f+.21f*size;
                float width=(i%3==1?.8f:1.25f+size*2.5f)*unit;
                float inset=0,bend=0;
                Color32 ink;
                if(windLines){
                    float cycle=Repeat(clock+seed,1);
                    ray-=Vector2.Scale(drift,half)*.75f;
                    alpha*=.96f*Sin(PI*cycle);
                    length*=.86f+.26f*weight;
                    width*=1.15f;
                    inset=(.43f-cycle)*length;
                    ink=i%3==0?new Color32(64,87,103,255):new Color32(244,246,236,255);
                }else if(warp){
                    alpha*=fold;
                    length*=.60f+fold*.62f;
                    inset=(fold-.68f)*.17f;
                    bend=(6+8*seed)*unit*fold;
                    ink=i%3==0?new Color32(101,87,139,255):new Color32(231,216,245,255);
                }else{
                    alpha*=1-phase*phase;
                    length*=1-.65f*phase;
                    ink=i%4==1?new Color32(240,223,184,255):new Color32(46,42,51,255);
                }
                // Keep oblique dashes and dives out of the aiming area.
                float extent=Max(Abs(ray.x)/half.x,Abs(ray.y)/half.y);
                if(extent>1.18f)ray*=1.18f/extent;
                var normal=new Vector2(-ray.y,ray.x).normalized;
                var basePoint=edge-ray*inset;
                int k=i*vertices;
                for(int j=0;j<steps;j++,k+=2){
                    float t=(float)j/steps;
                    var p=basePoint-ray*(length*t)+normal*(4*t*(1-t)*bend);
                    var w=normal*(width*(1-t)*(windLines&&j>0?1.65f:1));
                    float a=alpha*(windLines&&j==0?.22f:1);
                    Point(mesh,p-w,ink,a);
                    Point(mesh,p+w,ink,a);
                    Triangle(mesh,k,k+1,k+2);
                    if(j<steps-1)Triangle(mesh,k+1,k+3,k+2);
                }
                Point(mesh,basePoint-ray*length,ink,alpha*.12f);
            }
        }
    }
}
