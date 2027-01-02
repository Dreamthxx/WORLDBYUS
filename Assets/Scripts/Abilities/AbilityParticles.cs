using System.Collections.Generic;
using UnityEngine;
namespace Boxsand.Magic
{
    // One dynamic mesh for all casts. Visual particles do not instantiate physics objects.
    internal sealed class AbilityParticles
    {
        const int Limit=256;
        internal const string Forms="shard flake streak ember chip leaf drop spark needle petal cinder prism quill curl cross split scale crescent dart feather";
        internal const string Paths="cone ring vortex flame inward helix burst fan wave fountain orbit return curtain rain braid scatter";
        static readonly Dictionary<string,(string form,string path)> styles=BuildStyles();
        static Dictionary<string,(string,string)> BuildStyles(){
            var table=new Dictionary<string,(string,string)>();
            foreach(var form in Forms.Split(' '))
                foreach(var path in Paths.Split(' '))table.Add(form+":"+path,(form,path));
            foreach(var legacy in new[]{"flame","ring","vortex","shard","flake","streak"})
                table.Add(legacy,(legacy,legacy));
            return table;
        }
        internal static bool Supports(string style)=>style!=null&&styles.ContainsKey(style);
        struct Particle
        {
            internal Vector3 start,axis,radial,side;
            internal float age,life,delay,speed,size,gravity,swirl,angle,spread;
            internal Color first,last;
            internal string kind,path;
            internal Vector3 Point(float time){
                float t=time*swirl;
                var d=radial*Mathf.Cos(t)+side*Mathf.Sin(t);
                float r=speed*time;
                float f=time/life;
                var origin=start+Vector3.up*(gravity*time*time*.5f);
                return path switch{
                    "orbit"=>origin+d*(speed*life*.62f)+axis*(.14f*speed*life*Mathf.Sin(angle*3+t)),
                    "return"=>origin+(axis*.44f+d)*speed*life*Mathf.Sin(f*Mathf.PI),
                    "curtain"=>origin+radial*speed*life*.52f+axis*(r*(1.33f-.34f*Mathf.Cos(angle*3))),
                    "rain"=>origin+radial*speed*life*(.12f+.61f*Mathf.Abs(Mathf.Cos(angle*7)))-axis*r*f,
                    "braid"=>origin+axis*r+(radial*Mathf.Cos(12*f+t)+side*Mathf.Sin(12*f+t))*
                        (speed*life*.36f*Mathf.Sin(f*Mathf.PI)),
                    "scatter"=>origin+radial*(r*(1.8f-f))+axis*(speed*life*.48f*Mathf.Abs(Mathf.Sin(f*8))*(1-f)),
                    "flame"=>origin+d*(r*.31f*(1-f))+axis*r,
                    "vortex"=>origin+d*(.12f+r*.55f)+axis*(r*.78f),
                    "ring"=>origin+d*r+axis*(spread*r*.06f),
                    "inward"=>origin+d*(speed*life*(1-f)*(1-f))+axis*(r*.12f),
                    "helix"=>origin+d*(speed*life*.18f)+axis*r,
                    "burst"=>origin+(axis*Mathf.Cos(angle)+d*Mathf.Sin(angle))*r*(2-f),
                    "fan"=>origin+(axis*Mathf.Cos(spread)+
                        (radial*Mathf.Cos(angle)-side*Mathf.Sin(angle))*Mathf.Sign(Mathf.Sin(angle))*Mathf.Sin(spread))*r,
                    "wave"=>origin+d*r+axis*(.15f*speed*life*Mathf.Sin(f*6.283185f)),
                    "fountain"=>origin+d*(r*.5f)+axis*(r*(1-f)*1.7f),
                    _=>origin+(axis*Mathf.Cos(spread)+d*Mathf.Sin(spread))*r
                };
            }
        }
        struct Arc
        {
            internal AbilityCommand c;
            internal Vector3 u,v;
            internal float age;
        }
        readonly Arc[] arcs=new Arc[16];
        int arcCount;
        void Draw(in Arc a){
            var c=a.c;
            float t=a.age/c.duration;
            var center=c.at+c.direction*(a.age*c.speed);
            float phase=(c.size.x+c.spin*a.age)*Mathf.Deg2Rad;
            float lead=Mathf.SmoothStep(0,1,Mathf.Min(1,t*4.4f));
            float erosion=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,1,t));
            float sweep=c.size.y*Mathf.Deg2Rad;
            var left=Vector3.zero;var right=Vector3.zero;
            float radius=c.radius*(.86f+.14f*Mathf.Min(1,t*5));
            for(int i=0;i<=32;i++){
                float f=i/32f;
                // Leave the base behind the tip. The arc is drawn, then unravels.
                float theta=phase+f*sweep-c.spin*Mathf.Deg2Rad*Mathf.Min(.1f,a.age)*(1-f);
                var radial=a.u*Mathf.Cos(theta)+a.v*Mathf.Sin(theta);
                float q=c.shape switch{
                    "wave"=>1+.16f*Mathf.Sin(f*20+t*7),
                    "coil"=>.23f+f*.77f,
                    "blade"=>1-.27f*Mathf.Sin(f*Mathf.PI),
                    _=>1};
                var p=center+radial*(radius*q)+c.direction*(c.power*f);
                float front=Mathf.Clamp01((lead-f)*9);
                float tail=Mathf.Clamp01((f-erosion*.94f)*8);
                float width=c.size.z*(1-t*t)*Mathf.Sin(Mathf.PI*f)*(.38f+.62f*f)*front*tail;
                if(c.shape=="chain")width*=Mathf.Abs(Mathf.Sin(f*8*Mathf.PI));
                var side=(radial+c.direction*(c.shape=="wave"?Mathf.Cos(f*20+t*7):.55f))*width;
                if(i!=0){
                    var ink=Color.Lerp(c.startColor,c.endColor,f)*(.88f+.12f*Mathf.Sin(18*f-10*t));
                    int first=vertices.Count;
                    var prior=Color.Lerp(c.startColor,c.endColor,(i-1)/32f)*(.88f+.12f*Mathf.Sin(18*(i-1)/32f-10*t));
                    vertices.Add(left);vertices.Add(right);vertices.Add(p-side);vertices.Add(p+side);
                    colors.Add(prior*.66f);colors.Add(prior);colors.Add(ink*.66f);colors.Add(ink);
                    for(int k=0;k<4;k++)normals.Add(Vector3.up);
                    indices.Add(first);indices.Add(first+1);indices.Add(first+2);
                    indices.Add(first+2);indices.Add(first+1);indices.Add(first+3);
                }
                left=p-side;right=p+side;
            }
        }
        readonly Particle[] items=new Particle[Limit];
        List<Vector3> vertices,normals;
        List<Color> colors;
        List<int> indices;
        internal int Count {get;private set;}
        internal int ArcCount=>arcCount;
        Mesh mesh;
        MeshRenderer renderer;
        Material paint;
        void Create(Transform root){
            int capacity=36*Limit+arcs.Length*128;
            vertices=new(capacity);normals=new(capacity);colors=new(capacity);
            indices=new(36*Limit+arcs.Length*192);
            var go=new GameObject("Ability fragments");go.transform.SetParent(root,false);if(root.gameObject.layer==31)go.layer=31;
            mesh=new Mesh{name="Ability fragments"};mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            paint=new Material(Resources.Load<Shader>("EntityCel"));paint.SetFloat("_Palette",1);
            renderer.sharedMaterial=paint;
        }
        internal void Impact(Transform root,Vector3 at,Vector3 normal,Aspect aspect,EffectStyle look=default,Layer surface=Layer.Count){
            if(Count>=Limit)return;
            if(normal.sqrMagnitude<.01f)normal=Vector3.up;
            if(surface!=Layer.Count&&Count<Limit/2){
                // A few local chips or drops carry the surface colour, even when
                // the spell has a very different palette.
                var (debris,local)=surface switch{
                    Layer.Water=>("drop:fountain",new Color(.44f,.7f,.76f)),
                    Layer.Wood=>("quill:cone",new Color(.55f,.39f,.22f)),
                    Layer.Metal=>("needle:cone",new Color(.82f,.75f,.61f)),
                    Layer.Dust=>("flake:cone",new Color(.62f,.54f,.38f)),
                    _=>("chip:cone",new Color(.49f,.48f,.44f))};
                Burst(root,new AbilityCommand{op=Op.Emit,at=at+normal*.033f,direction=normal,shape=debris,
                    count=8,speed=3.4f,radius=.061f,power=67,spin=46,duration=.58f,
                    size=Vector3.down*9.8f,startColor=Color.Lerp(local,look.Light(aspect),.33f).linear,endColor=local.linear});
            }
            var tint=look.Painted?look.Dark(aspect):SpellVisual.Tint(aspect);
            string style=look.bloom switch{
                Bloom.Star=>"cross:burst",Bloom.Splinter=>"quill:fan",Bloom.Break=>"chip:scatter",
                Bloom.Ripple=>"drop:wave",Bloom.Gust=>"feather:braid",Bloom.Fold=>"curl:inward",
                Bloom.Corona=>"scale:ring",Bloom.Flare=>"dart:fountain",Bloom.Fracture=>"split:burst",
                Bloom.Rise=>"petal:curtain",_=>aspect switch{
                Aspect.Fire=>"ember:fountain",Aspect.Frost=>"prism:cone",Aspect.Void=>"cinder:inward",
                Aspect.Storm=>"needle:burst",Aspect.Wind=>"leaf:helix",Aspect.Water=>"drop:fountain",
                Aspect.Sun=>"spark:ring",Aspect.Neutral=>"chip:cone",_=>"petal:wave"}
            };
            // Separate the direction of the impact from the slower falling debris.
            // Reserve capacity for scripted emit() calls in multi-hit situations.
            if(Count<Limit/2){
                string remnant=aspect switch{
                    Aspect.Fire=>"cinder:flame",Aspect.Frost=>"flake:fountain",Aspect.Void=>"spark:vortex",
                    Aspect.Storm=>"spark:cone",Aspect.Wind=>"petal:wave",Aspect.Water=>"flake:wave",
                    Aspect.Sun=>"ember:helix",Aspect.Neutral=>"shard:fountain",_=>"prism:inward"
                };
                Burst(root,new AbilityCommand{op=Op.Emit,at=at,direction=(normal+Vector3.up*.35f).normalized,shape=remnant,count=surface==Layer.Count?9:4,
                    radius=aspect==Aspect.Storm?.055f:.035f,duration=.68f,speed=aspect==Aspect.Storm?4.8f:1.85f,
                    power=74,spin=aspect is Aspect.Wind or Aspect.Sun?420:96,
                    size=Vector3.down*(aspect is Aspect.Fire or Aspect.Wind?0:4),
                    startColor=look.Light(aspect).linear,endColor=tint.linear*.74f});
            }
            Burst(root,new AbilityCommand{op=Op.Emit,at=at,direction=normal,shape=style,count=12,
                radius=aspect==Aspect.Storm?.07f:.056f,duration=.46f,speed=4.3f,power=68,spin=aspect==Aspect.Wind?620:85,
                size=Vector3.down*(aspect==Aspect.Void?0:3),
                startColor=look.Light(aspect).linear,
                endColor=tint.linear*.57f});
        }
        internal void Burst(Transform root,in AbilityCommand c,string pathOverride=null){
            if(!mesh)Create(root);
            var axis=c.direction;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.97f?Vector3.forward:Vector3.up).normalized;
            var v=Vector3.Cross(axis,u);
            if(c.op==Op.Ribbon){
                if(arcCount<arcs.Length)arcs[arcCount++]=new Arc{c=c,u=u,v=v};
                return;
            }
            if(!styles.TryGetValue(c.shape,out var style))return;
            if(pathOverride!=null)style.path=pathOverride;
            for(int i=0;i<c.count&&Count<Limit;i++){
                float seed=Mathf.Repeat((i+1)*.618034f,1);
                float theta=2*Mathf.PI*(i+.25f+.42f*(seed-.5f))/c.count;
                bool circle=style.path is "ring" or "wave" or "orbit" or "return" or "braid";
                float delay=c.duration*seed*(style.path is "flame" or "rain" or "curtain" or "orbit"?.23f:circle?.052f:.087f);
                if(i==0)delay=0;
                items[Count++]=new Particle{start=c.at,axis=axis,radial=u*Mathf.Cos(theta)+v*Mathf.Sin(theta),
                    side=v*Mathf.Cos(theta)-u*Mathf.Sin(theta),delay=delay,life=c.duration*(circle?.94f+.06f*seed:.79f+.21f*seed)-delay,
                    speed=c.speed*(circle?.96f+.08f*seed:.62f+.38f*seed),size=c.radius*(.65f+.35f*seed),
                    first=c.startColor,last=c.endColor,kind=style.form,path=style.path,swirl=c.spin*Mathf.Deg2Rad,
                    // Independent polar and azimuth angles keep bursts on both sides of the impact.
                    spread=c.power*Mathf.Deg2Rad*Mathf.Sqrt(seed),
                    angle=style.path=="burst"?Mathf.Acos(1-2*seed):theta,gravity=c.size.y};
            }
        }
        void Tri(Vector3 a,Vector3 b,Vector3 c,Color color){
            int i=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);
            // Lift shadowed facets of the sparks without changing lighting on actors.
            var normal=Vector3.Cross(b-a,c-a).normalized;
            normal=(Vector3.up*1.2f+normal*.68f).normalized;
            normals.Add(normal);normals.Add(normal);normals.Add(normal);
            colors.Add(color);colors.Add(color);colors.Add(color);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);
        }
        internal void Tick(float dt){
            if(Count==0&&arcCount==0)return;
            vertices.Clear();indices.Clear();colors.Clear();normals.Clear();
            for(int j=arcCount-1;j>=0;j--){
                ref var arc=ref arcs[j];
                if((arc.age+=dt)>=arc.c.duration)arc=arcs[--arcCount];
                else Draw(arc);
            }
            for(int i=Count-1;i>=0;i--){
                ref var p=ref items[i];
                if(p.delay>0){
                    p.delay-=dt;
                    if(p.delay>0)continue;
                    p.age=-p.delay;
                }else p.age+=dt;
                if(p.age>=p.life){p=items[--Count];continue;}
                float t=p.age/p.life;
                var center=p.Point(p.age);var back=p.Point(Mathf.Max(0,p.age-.065f));
                var tangent=(center-back).normalized;
                if(tangent.sqrMagnitude<.1f)tangent=p.axis;
                var u=Vector3.Cross(tangent,Mathf.Abs(tangent.y)>.95f?Vector3.forward:Vector3.up).normalized;
                var v=Vector3.Cross(tangent,u);
                float s=p.size*(1-t*t)*(.58f+.42f*Mathf.Clamp01(t*12));
                float a=p.angle+p.age*(p.kind=="flake"?8:2)*(1+.46f*Mathf.Sin(p.angle*13));
                var width=(u*Mathf.Cos(a)+v*Mathf.Sin(a))*s;
                var lift=Vector3.Cross(tangent,width);
                var col=Color.Lerp(p.first,p.last,Mathf.SmoothStep(0,1,t));
                if(p.kind is "curl" or "crescent" or "feather" or "quill"){
                    // Curved ridge, not a stretched diamond. Both sides share a continuous spine.
                    var prevL=center;var prevR=center;
                    for(int j=0;j<=6;j++){
                        float k=j/6f,bow=Mathf.Sin(k*Mathf.PI),x=2*k-1;
                        var at=p.kind switch{
                            "crescent"=>center+width*(2*x)+tangent*(s*(1.55f*bow-.8f)),
                            "curl"=>center+tangent*(2.2f*s*x)+width*Mathf.Sin(6.28f*k+t*4)+lift*bow,
                            "quill"=>center+tangent*(2.9f*s*x)+width*(.6f*bow),
                            _=>center+tangent*(2.4f*s*x)+width*(bow*1.14f)};
                        var edge=(p.kind=="crescent"?tangent*s:width)+lift*.42f;
                        edge*=bow*(p.kind=="feather"?(j%2==0?.92f:.58f):p.kind=="quill"?.27f:.48f);
                        if(j>0){
                            Tri(prevL,prevR,at-edge,col*.82f);Tri(at-edge,prevR,at+edge,col);
                        }
                        prevL=at-edge;prevR=at+edge;
                    }
                    continue;
                }
                var tip=center+tangent*s*(p.kind=="shard"?3:p.kind=="flame"?2.3f:1);
                var tail=p.kind is "streak" or "vortex"?back-tangent*s:center-tangent*s;
                if(p.kind=="flake"){tip=center+lift;tail=center-lift;lift*=.08f;lift+=tangent*(.18f*s);}
                switch(p.kind){
                    case "cross":
                        Tri(center-width*1.85f,center+lift*.39f,center+width*1.85f,col);
                        Tri(center+width*1.85f,center-lift*.39f,center-width*1.85f,col);
                        tip+=tangent*s;tail-=tangent*s;width*=.32f;lift*=.36f;break;
                    case "split":
                        Tri(center-width,center+lift,tip+width*1.38f+tangent*s,col);
                        tip+=tangent*s-width*1.38f;tail-=tangent*s;lift*=.61f;break;
                    case "scale":width*=1.48f;tip-=tangent*s*.34f;tail+=lift*.6f;lift*=.23f;break;
                    case "dart":tip+=tangent*s*3.3f;lift*=.45f;tail+=tangent*s*.74f;break;
                    case "ember":tail=back-tangent*s*.6f;lift*=.5f;width*=.63f;break;
                    case "chip":tip+=width*.7f;tail-=lift*.5f;width*=1.3f;lift*=.45f;break;
                    case "leaf":tip+=tangent*s;tail-=tangent*s*1.5f;tip+=lift*Mathf.Sin(t*7);lift*=.24f;break;
                    case "drop":tail-=tangent*s*2;tip=center+tangent*s*.6f;break;
                    case "spark":width*=.32f;lift*=.32f;tail=back-tangent*s*2;break;
                    case "needle":tip+=tangent*s*3;tail-=tangent*s*3;width*=.4f;lift*=.4f;break;
                    case "petal":width*=1.45f;tail-=tangent*s;tip+=lift;lift*=.3f;break;
                    case "cinder":tip+=width*.45f;tail+=lift*.35f;width*=.8f;break;
                    case "prism":tip+=tangent*s*1.5f;tail-=tangent*s*1.5f;lift*=1.4f;break;
                }
                var b=center-width;var d=center+width;
                // Closed facets give fine fragments a legible silhouette from any angle.
                var ridge=center+lift*.85f;
                Tri(tip,b,ridge,col);Tri(tip,ridge,d,col*.86f);
                Tri(b,tail,ridge,col*.76f);Tri(d,ridge,tail,col*.84f);
                Tri(b,tip,d,col*.8f);Tri(d,tail,b,col*.76f);
            }
            renderer.enabled=vertices.Count>0;
            mesh.Clear();
            if(vertices.Count==0)return;
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
            mesh.SetNormals(normals);
        }
        internal void Shift(Vector3 delta){for(int j=0;j<arcCount;j++)arcs[j].c.at+=delta;for(int i=0;i<Count;i++)items[i].start+=delta;}
        internal void Clear(){Count=arcCount=0;if(renderer)renderer.enabled=false;}
        internal void Dispose(){if(mesh)Object.Destroy(mesh);if(paint)Object.Destroy(paint);}
    }
}
