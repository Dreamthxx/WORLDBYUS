using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand.Frontier
{
    internal sealed partial class RockMesh
    {
        static readonly Vector3 cord=new(.38f,.255f,.119f),cut=new(.48f,.31f,.149f),
            brass=new(.42f,.282f,.105f),copper=new(.21f,.116f,.079f),linen=new(.47f,.363f,.205f);

        // A tapered length of round stock with closed ends. Retain per-piece
        // ownership in the damage grid even for angled spars and curved roofs.
        void Round(Vector3 a,Vector3 b,float radius,float end,Vector3 color,int sides=9)
        {
            var d=(b-a).normalized;
            var axis=Vector3.Cross(d,Abs(d.y)<.9f?Vector3.up:Vector3.right).normalized;
            var side=Vector3.Cross(d,axis);
            var previous=axis;
            for(int j=1;j<=sides;j++){
                float t=2*PI*j/sides;
                var next=axis*Cos(t)+side*Sin(t);
                var a0=a+previous*radius;var a1=a+next*radius;
                var b0=b+previous*end;var b1=b+next*end;
                Panel(a0,a1,b1,b0,color);
                Panel(a,a1,a0,a0,color*.81f,true);
                Panel(b,b0,b1,b1,color*1.04f,true);
                previous=next;
            }
        }
        void Panel(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 tone,bool triangle=false)
        {
            int start=points.Count;
            var normal=Vector3.Cross(b-a,c-a).normalized;
            var tint=new Vector4(tone.x,tone.y,tone.z,-1);
            points.Add(a);points.Add(b);points.Add(c);
            if(!triangle)points.Add(d);
            for(int i=0;i<(triangle?3:4);i++){info.Add(tint);normals.Add(normal);}
            indices.Add(start);indices.Add(start+1);indices.Add(start+2);
            if(triangle)return;
            indices.Add(start);indices.Add(start+2);indices.Add(start+3);
        }
        // Keep the vessel's adjoining sectors coincident at every height.
        void Sector(Vector3 basePoint,Vector3 u,Vector3 v,float start,float arc,
            float bottom,float top,float inner,float outer,float taper,Vector3 tone)
        {
            var y=Vector3.up;
            Vector3 Radial(float t)=>u*Cos(t)+v*Sin(t);
            for(int i=0;i<3;i++){
                var a=Radial(start+arc*i/3);
                var b=Radial(start+arc*(i+1)/3);
                var lo=basePoint+y*bottom;var hi=basePoint+y*top;
                var l=lo+a*outer;var r=lo+b*outer;
                var L=hi+a*(outer*taper);var R=hi+b*(outer*taper);
                var h=lo+a*inner;var k=lo+b*inner;
                var H=hi+a*(inner*taper);var K=hi+b*(inner*taper);
                Panel(l,L,R,r,tone);Panel(k,K,H,h,tone*.78f);
                Panel(L,H,K,R,tone);Panel(r,k,h,l,tone);
                if(i==0)Panel(h,H,L,l,tone);
                if(i==2)Panel(r,R,K,k,tone);
            }
        }
        void Furnace(Vector3 p,Vector3 u,Vector3 v,int x,int h,int z,Vector3 tone)
        {
            int depth=z-1;
            var centre=p-(u*x+v*depth)*.5f;
            bool neck=h>=5;
            float step=neck?PI/4:PI/8;
            float angle=RoundToInt(Atan2(depth,x)/step)*step;
            if(h==4&&Max(Abs(x),Abs(depth))==1)return;
            float outer=neck?.642f:h==4?1.206f:1.18f;
            Sector(centre,u,v,angle-step*.5f,step,-.25f,.249f,neck?.32f:.735f,outer,h==4?.54f:1,tone);
        }
        void Craft(MeadowCover trim,SiteKind kind,Part part,Vector3 p,Vector3 u,Vector3 v,
            int x,int h,int z,float variation,bool foot)
        {
            var y=Vector3.up;
            var floor=p-y*(foot?.526f:.25f);
            var hub=p-(x*u+z*v)*.5f;
            float tilt=variation*.042f;
            void Pole(Vector3 a,Vector3 b,float r,Vector3 c)=>Round(a,b,r,r,c);
            void Band(float at,float radius,Vector3 color)=>Pole(p+y*(at-.022f),p+y*(at+.022f),radius,color);
            switch(part){
                case Part.Drum:
                    Round(floor,p+y*.087f,.284f,.357f,oak,14);
                    Round(p+y*.087f,p+y*.508f,.357f,.284f,oak,14);
                    Band(-.15f,.342f,iron);Band(.32f,.337f,iron);Band(.493f,.309f,bark);
                    Pole(p+y*.505f,p+y*.513f,.264f,cut);
                    for(int j=0;j<12;j++){
                        var d=u*Cos(j*PI/6)+v*Sin(j*PI/6);
                        trim.Line(floor+d*.283f,p+y*.084f+d*.354f,.008f,bark);
                        trim.Line(p+y*.084f+d*.354f,p+y*.49f+d*.284f,.008f,bark);
                    }
                    break;
                case Part.Basket:
                    Round(floor,p+y*.214f,.172f,.269f,cord,12);
                    for(int i=0;i<4;i++)Band(.218f-.107f*i,.281f-.014f*i,bark);
                    Pole(p+y*.214f,p+y*.23f,.227f,bark*.44f);
                    trim.Arc(p+y*.214f,u*.248f,y*.301f,.024f,iron);
                    if(kind==SiteKind.Hoist)trim.Ore(p+y*.23f);
                    break;
                case Part.Log:
                    var end=p+u*.253f;var start=p-u*.253f;
                    if(x==-4)start-=u*(.068f+tilt);
                    Pole(start,end,.246f,bark*(1.05f+variation*.14f));
                    if(x==-4||x==2||x==3){
                        var d=x==-4?-u:u;
                        var face=x==-4?start:end;
                        Pole(face,face+d*.017f,.213f,cut);
                        Pole(face+d*.017f,face+d*.021f,.127f,oak*1.3f);
                    }
                    if(z>=1&&Abs(x)==2)Pole(p-u*.029f,p+u*.029f,.26f,cord);
                    break;
                case Part.Sawbuck:
                    for(int j=-1;j<=1;j+=2)
                        Pole(floor+v*(j*.53f)-y*.65f,p+y*.51f-v*(j*.22f),.079f,oak);
                    Pole(p-u*.134f,p+u*.134f,.052f,iron);
                    break;
                case Part.Stump:
                    Round(floor,p+y*.27f,.46f,.342f,bark,12);
                    Band(.266f,.298f,cut);
                    var blade=p+y*.415f;
                    Pole(blade,blade+u*.49f+y*.45f,.046f,oak);
                    Box(blade,u*.157f,y*.132f,v*.052f,iron);
                    break;
                case Part.Masonry:
                    float theta=Atan2(z,x);
                    // The twelve pieces are spaced by 30 degrees.
                    theta=RoundToInt(theta*6/PI)*PI/6;
                    Sector(hub,u,v,theta-PI/12,PI/6,foot?-.56f:-.25f,.248f,.70f,1.17f+tilt,1,stone*(.94f+tilt*3));
                    if(h==0)Sector(hub,u,v,theta-PI/12,PI/6,.246f,.366f,.64f,1.24f,1,stone*1.17f);
                    break;
                case Part.Windlass:
                    var axle=kind==SiteKind.Well?u:v;
                    float width=kind==SiteKind.Well?.272f:.34f;
                    Pole(p-axle*width,p+axle*width,.158f,bark);
                    for(int i=-3;i<=3;i++)
                        Pole(p+axle*(i*.061f-.025f),p+axle*(i*.061f+.025f),.194f,cord);
                    if(x==1||kind==SiteKind.Hoist){
                        var dir=kind==SiteKind.Hoist?-v:u;
                        var handle=p+dir*(kind==SiteKind.Hoist?.37f:.91f);
                        Pole(p,handle,.053f,iron);
                        Pole(handle,handle-y*.34f,.048f,iron);
                        Pole(handle-y*.34f,handle-y*.34f+dir*.24f,.063f,oak);
                    }
                    break;
                case Part.Net:
                    var tie=p+y*(.18f-.038f*(9-x*x)*(h==4?1:.46f));
                    if(h==4){
                        Vector3 Peg(float k)=>p+u*k+y*(.18f-.038f*(9-(x+2*k)*(x+2*k)));
                        float a=x==-3?-.51f:-.25f,b=x==3?.51f:.25f;
                        Pole(Peg(a),Peg(b),.034f,cord);
                        if(x%2==0)Round(tie-y*.095f,tie+y*.087f,.078f,.054f,cut);
                    }
                    trim.MeshNet(tie,u,v,h,x,variation);
                    break;
                case Part.Canvas:
                    Canvas(trim,p,u,v,x,h,z,foot);
                    break;
                case Part.Curtain:
                    Box(p+v*.178f,u*.251f,y*(foot?.46f:.253f),v*.024f,linen*.67f);
                    break;
                case Part.Bedding:
                    Box(p-y*.166f,u*.38f,y*.123f,v*.251f,new Vector3(.19f,.21f,.125f));
                    if(z==4)Pole(p-u*.37f,p+u*.37f,.158f,linen);
                    break;
                case Part.Bed:
                    Box(p,u*.371f,y*.168f,v*.253f,bark);
                    foreach(int side in new[]{-1,1}){
                        var edge=p+u*(side*.36f);
                        Pole(edge-v*.253f+y*.155f,edge+v*.253f+y*.155f,.066f,oak);
                    }
                    trim.Crop(p+y*.164f,u,variation,z);
                    break;
                case Part.Pulley:
                    Pole(p-v*.111f,p+v*.111f,.29f,iron);
                    Pole(p-v*.15f,p+v*.15f,.19f,brass);
                    Pole(p-v*.19f,p+v*.19f,.074f,iron);
                    trim.Line(p+y*.174f,hub-u*1.5f-y*2.42f-v*.52f,.024f,cord);
                    break;
                case Part.Rope:
                    Pole(p-y*.26f,p+y*.36f,.026f,cord);
                    break;
                case Part.Pipe:
                    if(x==0||x==5){
                        var axis=x==0||h!=3?.255f:.03f;
                        Pole(floor,p+y*axis,.134f,copper);
                        Band(-.224f,.173f,iron);
                        if(h==8)Band(.228f,.175f,brass);
                    }
                    if(x!=0&&h==3){
                        Pole(p-u*.26f,p+u*(x==5?.08f:.26f),.132f,copper);
                        Pole(p-u*.245f,p-u*.19f,.173f,iron);
                    }
                    break;
                case Part.Vessel:
                case Part.Cap:
                    if(x==0&&z==0){
                        Pole(p-y*.25f,p+y*.25f,.143f,iron);break;
                    }
                    float t=Atan2(z,x)-PI/8;
                    Sector(hub,u,v,t,PI/4,-.25f,.25f,.22f,.823f,h==5?.24f:1,copper*(1+tilt));
                    if(h<5){
                        Sector(hub,u,v,t,PI/4,.164f,.249f,.788f,.864f,1,iron);
                        var d=(u*x+v*z).normalized;
                        Pole(hub+d*.859f+y*.207f,hub+d*.897f+y*.207f,.034f,brass);
                    }
                    break;
                case Part.Gauge:
                    Pole(p+v*.21f,p-v*.09f,.199f,brass);
                    Pole(p-v*.09f,p-v*.105f,.151f,linen);
                    trim.Line(p-v*.114f,p-v*.114f+y*.088f+u*.057f,.014f,iron);
                    break;
            }
        }
        void Canvas(MeadowCover trim,Vector3 p,Vector3 u,Vector3 v,int x,int h,int z,bool foot)
        {
            var y=Vector3.up;
            var c=p-x*.5f*u-h*.5f*y;
            var tint=(z%2==0?linen:linen*.93f);
            float sign=Sign(x);
            if(h<1){
                Box(p,u*.038f,y*(foot?.42f:.25f),v*.252f,tint);return;
            }
            // Each arc meets its neighbour on the same endpoint, even across chunk edges.
            int j=Abs(x) switch {3=>h,2=>h,1=>5,_=>6};
            Vector3 Point(float i){
                float a=(i-1)*PI/11;
                return c+u*(1.5f*sign*Cos(a))+y*(-.25f+2.86f*Sin(a));
            }
            var a=Point(j);var b=Point(j+1);
            var tangent=(a-b)*.51f;
            var normal=Vector3.Cross(v,tangent).normalized;
            Box((a+b)*.5f,tangent,normal*.036f,v*.252f,tint);
            if(z==0||z==5||z==2){
                float off=z==0?-.245f:z==5?.245f:0;
                Round(a+v*off,b+v*off,.061f,.061f,bark,7);
            }
            if(z==5&&j>=2&&j<=5){
                var hem=c+v*.19f+y*(j<4?-.35f:1.21f);
                trim.DrapePanel(a+v*.18f,b+v*.18f,hem,linen*.67f);
            }
            if(z==0&&j==3)trim.Line(a-v*.25f,c+u*sign*2.36f-v*.93f-y*1.18f,.022f,cord);
        }
    }

    internal sealed partial class MeadowCover
    {
        internal void DrapePanel(Vector3 a,Vector3 b,Vector3 basePoint,Vector3 tone)
        {
            var left=a+Up*(basePoint.y-a.y);var right=b+Up*(basePoint.y-b.y);
            Face(a,b,right,tone);Face(a,right,left,tone*.98f);
        }
        internal void SeedPiece(Vector3Int key)=>state=unchecked((uint)(key.x*73856093^key.y*83492791^key.z*19349663));
        internal void Herbs(Vector3 p)
        {
            for(int j=0;j<5;j++){
                var d=Dir(j*2.4f);
                var tip=p+d*.164f-Up*(.22f+.25f*R());
                Face(p,tip,tip+Vector3.Cross(d,Up)*.118f,new Vector3(.21f,.32f,.118f));
            }
        }
        internal void Line(Vector3 a,Vector3 b,float width,Vector3 color)
        {
            var d=b-a;
            var x=Vector3.Cross(d,Abs(d.normalized.y)<.9f?Up:Vector3.forward).normalized;
            Board((a+b)*.5f,d*.511f,x*width,Vector3.Cross(d,x).normalized*width,color);
        }
        internal void Arc(Vector3 p,Vector3 u,Vector3 v,float width,Vector3 tone)
        {
            var a=p+u;
            for(int i=1;i<=12;i++){
                var b=p+u*Cos(i*PI/12)+v*Sin(i*PI/12);
                Line(a,b,width,tone);
                a=b;
            }
        }
        internal void Crop(Vector3 p,Vector3 u,float r,int z)
        {
            if(z%3!=0)Mushrooms(p+u*.11f*r,.56f+.29f*r,true,z==1);
            else Fern(p-u*.1f);
        }
        internal void Ore(Vector3 p)
        {
            for(int i=0;i<6;i++)Mass(p+Dir(i*2.4f)*.11f,.112f,.155f,.113f,new Vector3(.22f,.32f,.423f));
        }
        internal void MeshNet(Vector3 p,Vector3 u,Vector3 v,int h,int x,float r)
        {
            var hemp=new Vector3(.21f,.166f,.096f);
            for(int j=-1;j<=1;j++){
                var a=p+u*(j*.166f);
                for(int k=0;k<2;k++){
                    var top=a-Up*(k*.24f);
                    if(h==1&&r>.15f&&k==1)continue;
                    var middle=top-Up*.126f-v*.034f;
                    Line(top,middle+u*.086f,.009f,hemp);
                    Line(top,middle-u*.086f,.009f,hemp);
                    Line(middle+u*.086f,top-Up*.25f,.009f,hemp);
                    Line(middle-u*.086f,top-Up*.25f,.009f,hemp);
                }
            }
            if(h==3&&x%2==0){
                var fish=p-v*.112f-Up*.34f;
                Mass(fish,.085f,.243f,.062f,new Vector3(.28f,.365f,.337f));
                var tip=fish+Up*.196f;
                Face(tip,tip+Up*.124f+u*.097f,tip+Up*.108f-u*.102f,hemp);
            }
        }
        internal void Tripod(Vector3 p,Vector3 u,Vector3 v)
        {
            var top=p+Up*1.56f;
            var tone=new Vector3(.191f,.098f,.046f);
            for(int j=0;j<3;j++){
                float a=j*PI*2/3;
                var axis=v*Cos(a)+u*Sin(a);
                Line(p+axis*.84f-Up*.61f,top-axis*.12f+Up*.29f,.048f,tone);
            }
            var black=new Vector3(.051f,.048f,.042f);
            Line(top,top-Up*.43f,.017f,black);
            Arc(p+Up*.934f,u*.287f,Up*.239f,.019f,black);
            Mass(p+Up*.803f,.345f,.221f,.33f,black);
            var rim=p+Up*.947f;
            Arc(rim,u*.29f,v*.29f,.029f,black);
            Arc(rim,u*.29f,-v*.29f,.029f,black);
        }
    }
}
