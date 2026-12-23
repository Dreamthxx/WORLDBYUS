using static Boxsand.Frontier.Grid;
using System.Collections.Generic;
using UnityEngine;
using static System.Math;

namespace Boxsand.Frontier
{
    // Rebuilt only with the owning rock mesh. One vertex buffer per populated
    // chunk, no grass objects or per-frame placement queries.
    internal sealed partial class MeadowCover
    {
        readonly List<Vector3> vertices=new();
        readonly List<Vector4> colors=new();
        readonly List<int> faces=new(),details=new();
        bool fine;
        internal int DetailCount=>details.Count;

        readonly Vector3[] ring=new Vector3[12];
        static readonly Vector3 Up=Vector3.up;
        static readonly Vector3 gold=new(.76f,.49f,.11f),leaf=new(.23f,.36f,.115f),pine=new(.067f,.174f,.117f);
        Vector3 offset;
        uint state;
        float R()
        {
            unchecked {state=1664525*state+1013904223;}
            return (state>>8)*(1f/16777216);
        }
        static Vector3 Dir(float a)=>new((float)Cos(a),0,(float)Sin(a));
        static Vector3 Mix(Vector3 a,Vector3 b,float t)=>a+(b-a)*t;
        int V(Vector3 p,Vector3 col,float wave=0)
        {
            vertices.Add(p);colors.Add(new Vector4(col.x,col.y,col.z,wave));return vertices.Count-1;
        }
        void Tri(int i,int j,int k){
            var target=fine?details:faces;
            target.Add(i);target.Add(j);target.Add(k);
        }
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 col,float wave=0)
        {
            var n=Vector3.Cross(b-a,c-a).normalized;
            float light=.85f+.26f*n.y-.12f*n.x-.08f*n.z;
            // A softer version of the character ramp, baked once per crown face.
            if(HasCrown){
                float sun=.32f*n.x+.77f*n.y-.55f*n.z;
                light=light*.46f+.54f*(sun<-.24f?.52f:sun<.43f?.85f:1.21f);
            }
            int i=V(a,col*light,wave);V(b,col*light,wave);V(c,col*light,wave);Tri(i,i+1,i+2);
        }
        // A broken two-tier silhouette gives outcrops and crowns a common facet scale.
        void Mass(Vector3 p,float w,float h,float depth,Vector3 tone,float wave=0)
        {
            var top=p+Up*h+Dir(R()*6.28f)*w*.14f;
            var foot=p-Up*h;
            float angle=R()*6.28f;
            for(int k=0;k<6;k++){
                var d=Dir(angle+1.0472f*k+R()*.26f);d.x*=w;d.z*=depth;
                ring[k]=p+d*(.82f+.26f*R())+Up*h*(R()*.41f-.48f);
                ring[k+6]=p+d*(.52f+.35f*R())+Up*h*(.32f+.42f*R());
            }
            for(int k=0;k<6;k++){
                int j=(k+1)%6;
                var tint=tone*(.86f+R()*.28f);
                Face(ring[k+6],top,ring[j+6],tint*1.15f,wave);
                Face(ring[k],ring[k+6],ring[j+6],tint,wave);
                Face(ring[k],ring[j+6],ring[j],tint*.84f,wave);
                Face(ring[k],ring[j],foot,tint*.68f,wave);
            }
        }
        void Limb(Vector3 a,Vector3 b,float w,float end)
        {
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Vector3.forward).normalized;
            var v=Vector3.Cross(axis,u);
            for(int j=0;j<5;j++){
                float t=1.25664f*j;
                ring[j]=u*(float)Cos(t)+v*(float)Sin(t);
            }
            for(int j=0;j<5;j++){
                var d=ring[j];var e=ring[(j+1)%5];
                var bark=new Vector3(.123f,.075f,.05f);
                Face(a+d*w,a+e*w,b+d*end,bark);
                Face(a+e*w,b+e*end,b+d*end,bark);
            }
        }
        internal void DetachedCrown(Vector3 origin,Vector3 top,Valley.CrownSite site)
        {
            offset=origin;
            Crown(top,site);
        }
        internal bool HasCrown { get; private set; }
        internal void Crown(Vector3 top,Valley.CrownSite site)
        {
            HasCrown=true;
            int id=site.variant;
            state=(uint)(85+id*313);
            var tree=site.tree;
            Vector3 p=new(tree.x-offset.x,top.y-.32f,tree.z-offset.z);
            float s=tree.size;
            if(site.species!=Species.Oak){WildCrown(p,s,site.species);return;}
            Vector3 foliage=id%5==3?new Vector3(.61f,.34f,.098f):id%3==0?new Vector3(.265f,.345f,.09f):new Vector3(.107f,.26f,.14f);
            for(int j=0;j<8;j++){
                var dir=Dir(j*2.4f+id);
                var branch=p+dir*s*(2.36f-j*.237f)+Up*s*(-.42f+j*.367f+.62f*R());
                var elbow=Mix(p-Up*1.35f*s,branch,.64f)-Up*(s*.35f);
                Limb(p-Up*s*1.55f,elbow,.34f*s,.215f*s);
                Limb(elbow,branch,.23f*s,.12f*s);
                var tone=foliage*(.64f+.09f*j);
                Mass(branch,1.91f*s,.95f*s,1.76f*s,tone,.16f);
                for(int k=0;k<9;k++){
                    Vector3 scatter=Dir(k*2.4f)*s*(.58f+1.08f*R())+Up*s*(R()*.8f-.15f);
                    float width=s*(.54f+R()*.61f);
                    var tip=branch+scatter;
                    var tint=tone*(.8f+.72f*R());
                    Mass(tip,width,width*.6f,width,tint,.28f);
                    fine=true;
                    // Small leaf sprays break up the broad crown silhouette.
                    for(int l=0;l<13;l++){
                        var radial=Dir(l*2.4f+k);
                        var a=tip+radial*width*.71f+Up*(width*(R()*.6f-.3f));
                        var lateral=new Vector3(-radial.z,0,radial.x)*.095f;
                        int v=V(a-lateral,tint*.68f,.22f);
                        V(a+lateral,tint,.22f);
                        V(a+radial*(.22f+.32f*R())+Up*(R()*.47f-.19f),tint*1.31f,.67f);
                        Tri(v,v+1,v+2);
                    }
                    fine=false;
                }
                if(j%3==0)Drape(branch+dir*s*1.36f,.75f+s*1.42f);
            }
        }
        void Drape(Vector3 p,float length)
        {
            for(int j=0;j<4;j++){
                var a=p+Dir(R()*6.28f)*R()*.62f;
                float phase=6.28f*R();
                int n=(int)(length*(.4f+R())*5);
                for(int k=0;k<n;k++){
                    var d=Dir(2.4f*k+phase);var b=a-Up*.19f+d*.035f+Dir(phase+k*.24f)*.024f;
                    var w=new Vector3(.016f,0,.012f);
                    int i=V(a-w,pine,.28f);V(b-w,pine,.28f);V(a+w,pine,.28f);V(b+w,pine,.28f);
                    Tri(i,i+1,i+2);Tri(i+1,i+2,i+3);
                    V(a+d*.155f-Up*.21f,leaf*.8f,.4f);Tri(i,i+1,i+4);
                    a=b;
                }
            }
        }
        void Flower(Vector3 p,float size,Vector3 tone)
        {
            var stem=Dir(R()*6.28f);
            var top=p+Up*size+stem*.09f;
            int k=V(p-Vector3.right*.012f,pine);
            V(p+Vector3.right*.012f,pine);V(top,leaf,.8f);Tri(k,k+1,k+2);
            float width=.055f+R()*.047f;
            for(int i=0;i<5;i++){
                var d=Dir(1.2566f*i);
                var side=new Vector3(-d.z,0,d.x)*width*.55f;
                Vector3 outer=top+(d+Up*(.2f+R()*.6f))*width;
                int m=V(top,tone*.78f,.8f);
                V(outer-side,tone*1.35f,.8f);V(outer+side,tone,.8f);Tri(m,m+1,m+2);
            }
        }
        void Tuft(Vector3 p,Vector3 tint,float height,bool reed)
        {
            int count=reed?10:6;
            for(int k=0;k<count;k++){
                fine=k>=2;
                var d=Dir(k*2.4f+R()*.88f);
                var a=p+d*R()*.23f;
                var w=new Vector3(d.z,0,-d.x)*(.018f+R()*.035f);
                float h=height*(.5f+.68f*R());
                var b=a+(Up+d*(reed?.16f:.55f))*h;
                var color=tint*(.71f+R()*.68f);
                int i=V(a-w,color*.45f);V(a+w,color*.45f);V(b,color*1.35f,h*1.6f);
                Tri(i,i+1,i+2);
                if(reed&&k%4==1){
                    int tip=V(b-w*.53f,gold*.68f,h*1.6f);V(b+w*.53f,gold,h*1.6f);
                    V(b+Up*.18f,gold*1.4f,h*1.64f);Tri(tip,tip+1,tip+2);
                }
            }
            fine=false;
        }
        internal void Grow(RockMesh ground,Vector3Int id,Valley region,MeadowBasin.Section[] sections,Outpost lower,Outpost upper)
        {
            vertices.Clear();faces.Clear();details.Clear();fine=false;colors.Clear();lights.Clear();HasCrown=false;
            if(ground==null)return;
            if(id.y<0){CavernGarden(ground,id,lower,upper);return;}
            if(id.y>2&&!region.Wild)return;
            offset=(Vector3)id*(N*Step);

            for(int j=0;j<ground.points.Count;j++)
            {
                Vector3 p=ground.points[j],n=ground.normals[j],at=p+offset;
                float x=at.x,z=at.z;
                if(at.y<13 || ground.info[j].y>.5f || ground.info[j].z>0)continue;
                // Shared edge vertices need identical trail colours on both chunks.
                var section=sections[(int)Floor(p.x*Units)+1+((int)Floor(p.z*Units)+1)*(N+2)];
                if(section.climate){
                    if(at.y<section.bed-.65f)continue;
                    var info=ground.info[j];
                    info.y=section.birch&&info.x>12.5f?-4:-1-section.moisture;
                    info.w=-.45f*MeadowBasin.Ramp((3-Geology.Air(section,at.y))/6);
                    info.z=-1-section.rock;
                    ground.info[j]=info;
                }else if(region.home){
                    if(Abs(x-5)>32 || Abs(z-20)>34)continue;
                }else{
                    if(section.weight<.98f || section.cliff<1 || at.y<section.bed-.55f)continue;
                    var info=ground.info[j];
                    info.w=Clamp(1.4f-section.trail,0,1)*MeadowBasin.Ramp((section.bed+2-at.y)/1.4f);
                    ground.info[j]=info;
                }
                // Only the owner scatters grass and stones.
                if(p.x<0||p.x>=N*Step||p.y<0||p.y>=N*Step||p.z<0||p.z>=N*Step)continue;
                state=unchecked((uint)((int)(x*14)*786433 ^ (int)(z*14)*19349663 ^ 98561));
                if(ground.info[j].x>12.5f||lower?.UnderFootprint(at)==true||upper?.UnderFootprint(at)==true)continue;
                if(n.y<-.62f && R()<.022f && at.y>27){Drape(p,1.3f+R()*4);continue;}
                if(n.y<.64f||(!section.climate&&at.y>29))continue;
                float patch=(float)(.43*Sin(x*1.45+z*.8)+.32*Cos(z*.77-x*.63)+.25*Sin(z*2.42));
                float path=(region.home?Abs(x-MeadowBasin.Trail(z)):section.trail)+.31f*patch;
                bool margin=at.y<14.09f;
                p-=Up*.058f;
                float stones=margin?.16f:n.y<.85f?.32f:path<1?.085f:.028f;
                if(section.climate)stones=stones*.46f+section.rock*(.051f+.049f*patch);
                if(R()<stones){
                    float w=.036f+R()*R()*(path<1?.11f:n.y<.85f?.81f:.27f+section.rock*.68f);
                    Mass(p+Up*.047f,w,w*(.41f+.6f*R()),w*1.3f,new Vector3(.36f,.337f,.28f)*(.56f+.77f*R()));
                    continue;
                }
                if(at.y<13.43f || path<.88f+R()*.47f)continue;
                if(margin||section.climate&&section.moisture>.82f&&section.bank<2.1f){
                    if(patch>-.15f && R()<.74f)Tuft(p,Mix(pine,leaf,R()),.62f+.56f*R(),true);
                    continue;
                }
                float density=region.habitat switch{
                    Valley.Habitat.Gorge=>.29f,Valley.Habitat.Wetland=>.62f,Valley.Habitat.Woodland=>.7f,_=>.83f};
                if(section.climate){
                    density=.18f+.63f*section.soil-.19f*section.rock-.21f*section.woodland;
                    if(Geology.Air(section,at.y)<1)density-=.23f;
                    if(section.woodland>.46f&&section.moisture>.5f&&R()<.011f)Fern(p);
                }
                if(R()>density+.37f*patch)continue;
                float tone=(float)(.5+.31*Cos(x*.51+z*.71)+.18*Sin(z*1.34));
                var tint=tone<.6f?Mix(pine,leaf,tone/.6f):Mix(leaf,new Vector3(.56f,.49f,.135f),(tone-.6f)*2.5f);
                if(section.climate){
                    float dry=1-section.moisture;
                    tint=Mix(tint,new Vector3(.445f,.34f,.139f),dry*dry*.76f);
                    if(Geology.Air(section,at.y)<11)tint=Mix(tint,pine,.36f);
                }
                Tuft(p,tint,(.225f+.21f*R()+.125f*patch)*(section.climate?.59f+.69f*section.soil:1),false);
                if(patch>.08f)Tuft(p+Dir(R()*6.28f)*.14f,tint*.9f,.18f+.18f*R(),false);
                if(patch>.31f && R()<.53f&&(!section.climate||section.soil>.43f)){
                    Vector3 color=Sin(z*.47+x*.26)>.1?new Vector3(.56f,.37f,.77f):tone>.54f?gold:new Vector3(.93f,.83f,.57f);
                    for(int f=0;f<4;f++)Flower(p+Dir(f*2.4f)*R()*.24f,.3f+.27f*R(),color);
                }
            }

        }
        internal void Apply(Mesh mesh)
        {
            mesh.Clear();
            if(vertices.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetUVs(0,colors);
            // One draw in either mode. Distant tiles skip the detail index suffix.
            int count=faces.Count;
            faces.AddRange(details);
            mesh.SetTriangles(faces,0);
            faces.RemoveRange(count,details.Count);
        }
        internal bool Empty=>faces.Count==0;
    }
}
