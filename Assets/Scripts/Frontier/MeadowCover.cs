using static Boxsand.Frontier.Grid;
using System.Collections.Generic;
using UnityEngine;
using static System.Math;

namespace Boxsand.Frontier
{
    // Rebuilt only with the owning rock mesh. One vertex buffer per populated
    // chunk, no grass objects or per-frame placement queries.
    internal sealed class MeadowCover
    {
        readonly List<Vector3> vertices=new();
        readonly List<Vector4> colors=new();
        readonly List<int> faces=new();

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
        void Tri(int i,int j,int k){faces.Add(i);faces.Add(j);faces.Add(k);}
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 col,float wave=0)
        {
            var n=Vector3.Cross(b-a,c-a).normalized;
            float light=.85f+.26f*n.y-.12f*n.x-.08f*n.z;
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
        internal void Crown(Vector3 top,int id)
        {
            state=(uint)(85+id*313);
            var tree=MeadowBasin.Stand[id];
            Vector3 p=new(tree.x-offset.x,top.y-.32f,tree.z-offset.z);
            float s=tree.size;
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
        }
        internal void Grow(RockMesh ground,Vector3Int id)
        {
            vertices.Clear();faces.Clear();colors.Clear();
            if(ground==null||id.y< -3||id.y> -1||id.x< -2||id.x>2||id.z< -1||id.z>3)return;
            offset=(Vector3)id*(N*Step);

            for(int j=0;j<ground.points.Count;j++)
            {
                Vector3 p=ground.points[j],n=ground.normals[j],at=p+offset;
                if(p.x<0||p.x>=N*Step||p.y<0||p.y>=N*Step||p.z<0||p.z>=N*Step)continue;
                float x=at.x,z=at.z;
                if(at.y< -35 || Abs(x-5)>32 || Abs(z-20)>34 || ground.info[j].y>.5f || ground.info[j].z>0)continue;
                state=unchecked((uint)((int)(x*14)*786433 ^ (int)(z*14)*19349663 ^ 98561));
                if(ground.info[j].x>12.5f)continue;
                if(n.y<-.62f && R()<.022f && at.y> -21){Drape(p,1.3f+R()*4);continue;}
                if(n.y<.64f||at.y> -19)continue;
                float patch=(float)(.43*Sin(x*1.45+z*.8)+.32*Cos(z*.77-x*.63)+.25*Sin(z*2.42));
                float path=Abs(x-MeadowBasin.Trail(z))+.31f*patch;
                bool margin=at.y< -33.91f;
                p-=Up*.058f;
                if(R()<(margin?.16f:n.y<.85f?.32f:path<1?.085f:.028f)){
                    float w=.036f+R()*R()*(path<1?.11f:n.y<.85f?.81f:.27f);
                    Mass(p+Up*.047f,w,w*(.41f+.6f*R()),w*1.3f,new Vector3(.36f,.337f,.28f)*(.56f+.77f*R()));
                    continue;
                }
                if(at.y< -34.57f || path<.88f+R()*.47f)continue;
                if(margin){
                    if(patch>-.15f && R()<.74f)Tuft(p,Mix(pine,leaf,R()),.62f+.56f*R(),true);
                    continue;
                }
                if(R()>.83f+.37f*patch)continue;
                float tone=(float)(.5+.31*Cos(x*.51+z*.71)+.18*Sin(z*1.34));
                var tint=tone<.6f?Mix(pine,leaf,tone/.6f):Mix(leaf,new Vector3(.56f,.49f,.135f),(tone-.6f)*2.5f);
                Tuft(p,tint,.225f+.21f*R()+.125f*patch,false);
                if(patch>.08f)Tuft(p+Dir(R()*6.28f)*.14f,tint*.9f,.18f+.18f*R(),false);
                if(patch>.31f && R()<.53f){
                    Vector3 color=Sin(z*.47+x*.26)>.1?new Vector3(.56f,.37f,.77f):tone>.54f?gold:new Vector3(.93f,.83f,.57f);
                    for(int f=0;f<4;f++)Flower(p+Dir(f*2.4f)*R()*.24f,.3f+.27f*R(),color);
                }
            }

        }
        internal void Apply(Mesh mesh)
        {
            mesh.Clear();
            if(vertices.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetUVs(0,colors);mesh.SetTriangles(faces,0);
        }
        internal bool Empty=>faces.Count==0;
    }
}
