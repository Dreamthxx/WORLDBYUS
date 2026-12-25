using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Vector3;

namespace Boxsand.Magic
{
    // One baked vertex palette and two meshes per turret, irrespective of the number of bands or bolts.
    internal sealed partial class ConstructMesh
    {
        readonly List<Vector3> vertices=new();
        readonly List<Color> colors=new();
        readonly List<int> indices=new();
        static readonly Color iron=new Color32(62,72,78,255),edge=new Color32(105,120,122,255),
            brass=new Color32(153,132,93,255),rim=new Color32(193,170,130,255),
            stone=new Color32(129,139,136,255),dark=new Color32(34,43,52,255);
        internal void Face(Vector3 a,Vector3 b,Vector3 c,Color col)
        {
            int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);
            var ink=col.linear;colors.Add(ink);colors.Add(ink);colors.Add(ink);
        }
        // Tapered closed prism along an arbitrary axis. Split vertices preserve the planes.
        internal int Triangles=>indices.Count/3;
        internal List<Vector3> Points=>vertices;
        internal Mesh Bake(string label,Vector3 pivot=default){
            var m=new Mesh{name=label};
            if(pivot==Vector3.zero)m.SetVertices(vertices);
            else{
                var local=new Vector3[vertices.Count];
                for(int i=0;i<vertices.Count;i++)local[i]=vertices[i]-pivot;
                m.vertices=local;
            }
            m.SetColors(colors);m.SetTriangles(indices,0);
            m.RecalculateNormals();InkNormals(m);m.UploadMeshData(true);return m;
        }
        internal void Plate(Vector3 a,Vector3 b,Vector3 c,float depth,Color color){
            var v=Cross(b-a,c-a).normalized*(depth*.5f);
            Face(a+v,b+v,c+v,color);Face(a-v,c-v,b-v,color);
            if(depth<=0)return;
            void Edge(Vector3 x,Vector3 y){
                Face(x-v,y-v,x+v,color);Face(y-v,y+v,x+v,color);
            }
            Edge(a,b);Edge(b,c);Edge(c,a);
        }
        internal void Band(Vector3 a,Vector3 b,float low,float high,int sides,Color col,float aspect=1)
        {
            var axis=(b-a).normalized;
            var u=Cross(Mathf.Abs(axis.y)>.98f?forward:up,axis).normalized;
            var v=Cross(axis,u)*aspect;
            Vector3 Ring(int i){
                float t=(i+.5f)*Mathf.PI*2/sides;return u*Mathf.Cos(t)+v*Mathf.Sin(t);
            }
            var left=Ring(0);
            for(int i=1;i<=sides;i++){
                var right=Ring(i);
                var l=a+left*low;var r=a+right*low;var s=b+right*high;var t=b+left*high;
                if(low>0){Face(a,r,l,col);Face(l,r,t,col);}
                if(high>0){Face(b,t,s,col);Face(t,r,s,col);}
                left=right;
            }
        }
        void Stack(float y,float top,float r,float end,Color col,int sides=10)=>Band(up*y,up*top,r,end,sides,col);
        void Stand()
        {
            Stack(0,.12f,.54f,.51f,iron,8);
            Stack(.12f,.2f,.51f,.42f,stone,8);
            Stack(.2f,.28f,.39f,.39f,brass,8);
            Stack(.28f,.64f,.35f,.25f,edge,8);
            Stack(.38f,.48f,.33f,.32f,iron,8);
            Stack(.62f,.74f,.31f,.36f,brass);
            Stack(.74f,.84f,.4f,.4f,dark);
            Stack(.84f,.9f,.4f,.34f,edge);
            for(int i=0;i<4;i++){
                var d=Quaternion.Euler(0,45+90*i,0)*forward;
                Band(.54f*d+up*.09f,.24f*d+up*.63f,.15f,.086f,5,iron);
                Band(.56f*d+up*.07f,.47f*d+up*.235f,.15f,.129f,5,brass);
                Band(.45f*d+up*.33f,.49f*d+up*.36f,.045f,.034f,6,rim);
            }
        }
        void Cannon(Color glass)
        {
            // Local pivot at the trunnions. The barrel runs along +Z.
            void Tube(float z,float end,float r,float taper,Color col)=>Band(forward*z,forward*end,r,taper,8,col);
            Tube(-.49f,-.3f,.2f,.335f,iron);
            Tube(-.515f,-.491f,.162f,.164f,brass);
            Tube(-.525f,-.516f,.118f,.118f,dark);
            Tube(-.545f,-.526f,.068f,.078f,glass);
            Tube(-.31f,.14f,.345f,.314f,edge);
            Tube(-.32f,-.25f,.36f,.36f,brass);
            Tube(.12f,.22f,.327f,.31f,brass);
            Tube(.22f,.83f,.245f,.15f,iron);
            Tube(.26f,.35f,.25f,.23f,edge);
            Tube(.71f,.86f,.21f,.235f,brass);
            Tube(.86f,.91f,.237f,.206f,rim);
            Tube(.911f,.92f,.169f,.169f,dark);
            Tube(.921f,.94f,.115f,.10f,glass);
            for(int j=-1;j<=1;j+=2){
                Vector3 side=right*j;
                Band(side*.24f-up*.32f,side*.35f+up*.06f,.155f,.19f,6,iron);
                Band(side*.32f,side*.46f,.19f,.16f,10,brass);
                Band(side*.46f,side*.48f,.113f,.1f,8,dark);
                Band(side*.481f,side*.525f,.07f,.035f,6,glass);
                Band(side*.18f+forward*.29f+up*.09f,side*.13f+forward*.72f+up*.07f,.043f,.026f,5,glass);
                Band(side*.16f+up*.19f-back*.02f,side*.3f+up*.47f+back*.22f,.095f,0,5,glass);
            }
            Band(up*.22f+back*.1f,up*.36f+back*.13f,.14f,.13f,6,brass);
            Band(up*.36f+back*.13f,up*.5f+back*.18f,.11f,.13f,6,glass);
            Band(up*.5f+back*.18f,up*.73f+back*.27f,.13f,0,6,Color.Lerp(glass,Color.white,.28f));
        }
        void Build(string form,Color hue)
        {
            if(form=="turret"){Stand();return;}
            if(form=="head"){Cannon(hue);return;}
            if(form=="decoy"){
                Stack(0,.13f,.36f,.34f,iron);
                Stack(.13f,1.16f,.37f,.21f,hue);
                Stack(1.05f,1.31f,.345f,.195f,edge);
                Stack(1.29f,1.6f,.21f,.225f,hue);
                Stack(1.6f,1.75f,.225f,.08f,hue);
                Band(up*1.47f+forward*.163f,up*1.47f+forward*.22f,.15f,.134f,7,dark);
                return;
            }
            if(form=="wall"){
                for(int j=-2;j<=2;j++){
                    var x=right*(j*.375f);float h=1.45f-.11f*Mathf.Abs(j);
                    Band(x,x+up*h,.26f,.26f,4,stone);
                    Band(x+up*h,x+up*(h+.12f),.265f,.21f,4,hue);
                }
                Band(left*.97f+up*.44f,right*.97f+up*.44f,.31f,.31f,4,iron,.38f);
                return;
            }
            Stack(0,.18f,.46f,.38f,stone,8);Stack(.18f,.26f,.38f,.32f,brass,8);
            if(form=="crystal"){
                Stack(.26f,.96f,.24f,.37f,hue,6);Stack(.96f,1.56f,.37f,0,hue,6);
            }else{
                Stack(.26f,1.1f,.31f,.31f,edge,8);Stack(1.1f,1.22f,.4f,.36f,brass,8);Stack(1.22f,1.3f,.36f,.34f,hue,8);
            }
        }
        internal static Mesh Make(string form,Aspect aspect)
        {
            var builder=new ConstructMesh();
            builder.Build(form,aspect==Aspect.Frost?new Color32(115,170,186,255):SpellVisual.Tint(aspect));
            return builder.Bake("Construct "+form);
        }
    }
}
