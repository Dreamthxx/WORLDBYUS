using UnityEditor;
using UnityEngine;
using static UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace Boxsand.EditorTools
{
    // Boss-only half figure. The counter conceals the lower body.
    internal static class ChefBuilder
    {
        const int Linen=0x87878a, Cream=0xaba99e, Shade=0x63656a,
            Brass=0xb58b53, Glove=0x412f2d, Leather=0x654639;
        // Like the goblin sculpt, the brow, cheek, muzzle and chin are all
        // formed by one skin surface. No painted facial features.
        static KitchenMesh Head()
        {
            var m=new KitchenMesh();
            var rows=new (float y,float w,float front,float back,float nose,float brow,float cheek)[]{
                (-51,72,127,-14,0,0,0),(-41,101,168,-34,0,0,0),
                (-21,112,178,-54,0,0,3),(-3,120,183,-73,0,0,5),
                (11,124,175,-83,0,0,7),(20,124,175,-88,0,-5,6),
                (26,124,169,-91,0,-8,5),(32,125,175,-94,0,-7,5),
                (43,126,176,-98,1,0,7),(55,129,170,-102,6,0,12),
                (66,132,169,-105,29,1,16),(79,133,167,-107,39,5,17),
                (93,135,159,-108,37,10,14),(106,135,151,-109,30,17,8),
                (114,135,147,-110,26,22,6),(124,136,165,-111,14,25,8),
                (136,136,176,-111,6,22,7),(153,137,172,-109,0,13,4),
                (180,135,163,-106,0,4,0),(204,126,152,-98,0,0,0)
            };
            const int slices=56;
            m.Loft(rows.Length,slices,(i,j)=>{
                var r=rows[i];
                float a=2*PI*j/slices;
                a-=.41f*Sin(a);
                float x=Sin(a),z=Cos(a),front=Max(0,z);
                float bridge=SmoothStep(0,1,InverseLerp(.916f,1,z));
                float cheek=Exp(-12*(Abs(x)-.54f)*(Abs(x)-.54f))*front;
                float depth=Lerp(r.back,r.front,(1+z)*.5f)+r.nose*bridge+r.cheek*cheek;
                float y=r.y+r.brow*Min(1,Abs(x)*1.6f)*front-r.nose*.16f*bridge;
                return new Vector3(x*r.w,y,depth)*.001f;
            },(i,j)=>i<4?0x906450:i>12&&i<16?0x95664f:0xa8795e);
            foreach(int s in new[]{-1,1}){
                m.Oval(0x986853,new(s*.136f,.087f,.02f),.022f,.043f,.024f,14);
                m.Oval(0x765244,new(s*.144f,.091f,.034f),.012f,.027f,.013f);
                m.Turn(0x52433b,new(s*.125f,.106f,.062f),Quaternion.Euler(-11,0,0),12,true,
                    (-.047f,.008f,.009f,0),(.009f,.017f,.026f,0),(.087f,.02f,.047f,-.014f));
            }

            // A stiff, pinched band and broad knife pleats instead of a puffed crown.
            const int panels=16;
            Vector3 Fold(int j,float y,float radius,float dip,float offset)
            {
                float a=2*PI*j/panels;
                float z=Cos(a);
                return new(radius*Sin(a),y-dip*Pow(Max(0,z),5),offset+radius*1.08f*z);
            }
            for(int i=0;i<panels;i++){
                Vector3 Brim(int j)=>Fold(j,.187f,.157f,.032f,.041f);
                Vector3 Welt(int j)=>Fold(j,.2f,.157f,.032f,.041f);
                Vector3 Band(int j)=>Fold(j,.235f,.151f,.023f,.031f);
                Vector3 Lip(int j)=>Fold(j,.242f,.158f,.023f,.03f);
                Vector3 Top(int j)=>Fold(j,.487f+.017f*Sin(j*PI*.25f),.19f,.006f,-.014f);
                int k=i+1;
                m.Triangle(0x40393a,Brim(i),Brim(k),new(0,.17f,0));
                m.Face(0x82664a,Brim(i),Brim(k),Welt(k),Welt(i));
                m.Face(Cream,Welt(i),Welt(k),Band(k),Band(i));
                m.Face(Shade,Band(i),Band(k),Lip(k),Lip(i));
                var foot=(Lip(i)+Lip(k))*.5f;
                var crease=(Top(i)+Top(k))*.39f+up*.086f;
                m.Face(Linen,Lip(i),foot,crease,Top(i));
                m.Face(Cream,foot,Lip(k),Top(k),crease);
                var center=up*.44f;
                m.Face(Shade,Top(i),crease,Top(k),center);
            }
            return m;
        }

        // Heavy waxed canvas draped over the coat. The side seams wrap
        // around the ribs and the bib hangs from two riveted leather straps.
        static void Apron(KitchenMesh m)
        {
            const int canvas=0x705043, binding=0x412e2a, trim=0x966e51;
            var rows=new (float y,float w,float depth,float wrap)[]{
                (-.196f,.337f,.227f,.125f),(-.181f,.336f,.226f,.123f),(-.068f,.342f,.211f,.12f),
                (.022f,.344f,.208f,.15f),(.054f,.35f,.209f,.161f),(.09f,.332f,.207f,.123f),
                (.149f,.304f,.212f,.061f),(.231f,.254f,.222f,.042f),(.301f,.216f,.235f,.029f),
                (.36f,.191f,.243f,.02f),(.389f,.182f,.244f,.016f),(.403f,.182f,.244f,.016f)
            };
            Vector3 Bib(int i,float u){
                var r=rows[i];
                float drape=Sin(12*u+.42f*i)*.003f+Cos(19*u-i*.32f)*.002f;
                float lip=i>=10?.019f*(u*u-1):0;
                return new Vector3(u*r.w,r.y+lip,r.depth-r.wrap*(1-Sqrt(1-.94f*u*u))+drape);
            }
            m.Loft(rows.Length,33,(i,j)=>Bib(i,(j-16)/16f),
                (i,j)=>i==0||i==11||j==0||j==32?binding:canvas,false);
            for(int j=0;j<32;j++){
                var a=Bib(11,(j-16)/16f);var b=Bib(11,(j-15)/16f);
                m.Face(binding,a,b,b+back*.009f,a+back*.009f);
                m.Rod(trim,a,b,.0026f,-1,5);
            }
            foreach(int s in new[]{-1,1}){
                for(int i=1;i<rows.Length;i++){
                    var a=Bib(i-1,s);var b=Bib(i,s);
                    m.Face(binding,a,b,b+back*.014f,a+back*.014f);
                    m.Rod(trim,a,b,.0023f,-1,6);
                }
                var points=new Vector3[]{
                    new(.143f*s,.354f,.248f),new(.15f*s,.399f,.252f),
                    new(.169f*s,.457f,.208f),new(.17f*s,.513f,.181f),
                    new(.158f*s,.569f,.095f),new(.159f*s,.578f,.023f),
                    new(.165f*s,.558f,-.093f),new(.17f*s,.416f,-.196f)
                };
                for(int j=1;j<points.Length;j++){
                    var a=points[j-1];var b=points[j];
                    var w=right*.019f;
                    m.Face(binding,a-w,a+w,b+w,b-w);
                    m.Rod(Leather,a-w,b-w,.003f,-1,6);
                    m.Rod(Leather,a+w,b+w,.003f,-1,6);
                }
                m.Rod(Brass,points[0]-forward*.009f,points[0]+forward*.005f,.009f,.008f,10);
                m.Rod(Brass,points[1]-right*.021f,points[1]+right*.021f,.005f);
            }
            // Bound waist band and a low, slanted pocket.
            for(int j=0;j<32;j++){
                float u=(j-16)/16f,v=(j-15)/16f;
                var a=Bib(4,u)+forward*.01f;var b=Bib(4,v)+forward*.01f;
                m.Face(binding,a,b,b+down*.04f,a+down*.04f);
                m.Rod(trim,a,b,.0025f,-1,6);
                if(j<8||j>=23)continue;
                Vector3 Pocket(float t)=>Bib(7,t)+forward*.009f+up*(.017f*t);
                var c=Pocket(u);var d=Pocket(v);
                m.Face(0x624139,c,d,Bib(5,v)+forward*.007f,Bib(5,u)+forward*.007f);
                m.Rod(trim,c,d,.003f,-1,6);
            }
        }

        // Cross sections through a fitted, double-breasted coat. At each station
        // the outer flap, rolled edge and fasteners share the same cloth surface.
        static KitchenMesh Jacket()
        {
            var m=new KitchenMesh();
            const int twill=0x586067, fold=0x343d48, facing=0x64696a, welt=0x979083;
            var cut=new (float y,float w,float d,float flap,float ridge)[]{
                (0,339,169,146,0),(36,345,173,149,3),(74,346,171,152,0),
                (116,348,173,156,3),(144,356,174,159,-4),(165,363,177,162,5),
                (178,367,178,164,-3),(218,376,184,170,0),(246,385,188,177,-3),
                (273,393,191,185,4),(298,403,194,192,-2),(323,411,202,200,0),
                (372,429,209,208,3),(405,449,202,214,0),(432,465,188,196,0),
                (467,429,166,136,0),(493,364,149,104,0),(515,286,128,93,0),
                (544,207,115,78,0),(566,165,108,69,0),(579,118,99,62,0)
            };
            Vector3 Cloth(int i,float x,float z,float lift=0){
                var r=cut[i];
                float side=Abs(x), front=Max(0,z);
                float tension=r.ridge*(.16f+side)*front;
                // Bias folds from the armpits into the waist, away from the buttons.
                float drag=Clamp01((side-.34f)*2.6f);
                float foldLine=Sin(i*1.87f-4.5f*side+x);
                tension+=drag*front*Max(0,foldLine)*10;
                float rib=Max(0,1-Abs(r.y-257)/135);
                tension-=rib*front*8*Pow(Max(0,Sin(i*1.7f+x*3)),3);
                float hem=side*(r.y<300?Sin(i*1.1f+x)*13:7)+drag*30*Sin(i*.55f+x*.65f);
                float roll=i>=10?6*Sin(x*PI*2)*Sin(x*PI*2):0;
                // Keep the clavicle low at the deltoid, slope up toward
                // the nape. Leave creases below the shoulder seam.
                float slope=SmoothStep(0,1,InverseLerp(405,505,r.y));
                hem=Lerp(hem,8*side-15*front,slope);
                return new Vector3(x*r.w,r.y+hem,z*r.d+tension+front*roll+lift)*.001f;
            }
            Vector3 Panel(int i,float u,float lift=0){
                var r=cut[i];
                float x=r.flap/r.w*u;
                return Cloth(i,x,Sqrt(1-x*x),lift+12+2*Cos(u*PI));
            }
            int n=cut.Length;
            m.Loft(n,40,(i,j)=>Cloth(i,Sin(PI*j/20),Cos(PI*j/20)),
                (i,j)=>j>=8&&j<=32?fold:twill);
            const int lapelRows=16;
            m.Loft(lapelRows,25,(i,j)=>Panel(i,(j-12)/12f),(i,j)=>j==0||j==24?fold:facing,false);
            for(int i=1;i<lapelRows;i++){
                foreach(int s in new[]{-1,1}){
                    Vector3 Rim(int k,float t,float lift)=>Panel(k,s*t,lift);
                    m.Face(0x272932,Rim(i-1,1,-15),Rim(i,1,-15),Rim(i,1,0),Rim(i-1,1,0));
                    m.Face(fold,Rim(i-1,1,0),Rim(i,1,0),Rim(i,.936f,3),Rim(i-1,.936f,3));
                    m.Rod(s>0?welt:0x777574,Rim(i-1,.956f,3),Rim(i,.956f,3),.0018f,-1,6);
                }
            }
            Apron(m);
            // A tied kerchief behind an open standing collar.
            // Neck, including the two sternomastoid ridges that rise behind
            // the jaw. The base sinks into the collar and widens at the nape.
            var neck=new (float y,float w,float d,float centre)[]{
                (.512f,.142f,.12f,.008f),(.56f,.123f,.109f,.012f),
                (.594f,.107f,.1f,.023f),(.634f,.099f,.096f,.03f),
                (.674f,.104f,.096f,.017f),(.716f,.096f,.085f,.014f)
            };
            m.Loft(neck.Length,32,(i,j)=>{
                var row=neck[i];
                float a=j*PI/16;
                float tendon=Exp(-36*Pow(Abs(Sin(a))-(.26f+i*.115f),2))*Max(0,Cos(a));
                return new Vector3(row.w*Sin(a),row.y,row.centre+row.d*Cos(a)+.012f*tendon);
            },(i,j)=>i<2?0x724e43:0x936451);
            m.Form(0x282730,24,(.458f,.154f,.146f,.013f),(.54f,.149f,.144f,0),(.565f,.139f,.137f,0));
            m.Form(0x6f3831,24,(.421f,.106f,.16f,.024f),(.477f,.16f,.181f,.016f),(.53f,.157f,.148f,0));
            m.Form(0x8c4937,24,(.474f,.158f,.182f,.017f),(.49f,.169f,.179f,.015f),(.508f,.164f,.163f,.008f));
            for(int s=-1;s<=1;s+=2){
                Vector3 P(float x,float y,float z)=>new(s*x,y,z);
                var a=P(.025f,.414f,.231f);
                var b=P(.219f,.491f,.162f);
                var c=P(.148f,.551f,.091f);
                var d=P(.052f,.502f,.216f);
                var e=P(.161f,.503f,.183f);
                var f=P(.169f,.554f,-.078f);
                m.Face(fold,b,c,f,P(.208f,.48f,-.071f));
                m.Face(0x70777b,a,b,e,d);
                m.Face(0x535c64,d,e,c,P(.101f,.54f,.169f));
                m.Triangle(0x404751,e,b,c);
                m.Face(0x282c36,a,d,d-back*.006f+left*(s*.01f),a+left*(s*.01f));
                m.Rod(welt,b,a,.003f);
                m.Rod(welt,a,d,.003f);
                m.Rod(fold,d,e,.002f);
                var tip=P(.048f,.357f+s*.019f,.228f);
                var hem=tip+up*.014f+left*(s*.032f);
                var pinch=P(.028f,.405f,.242f);
                m.Face(0x67322c,P(0,.438f,.241f),P(.021f,.441f,.241f),pinch,hem);
                m.Triangle(0x914836,pinch,tip,hem);
                m.Face(0x552824,pinch,tip,tip+back*.013f,pinch+back*.012f);
                m.Face(0x552824,hem,tip,tip+back*.013f,hem+back*.013f);
                m.Rod(0x4c2828,tip,hem,.002f);
            }
            m.Form(0x874439,7,(.406f,.017f,.013f,.229f),(.443f,.036f,.023f,.227f),(.468f,.03f,.015f,.216f));
            return m;
        }
        // Glove pattern measured from the wrist. The grip centre is 64 mm
        // forward and 36 mm down. Finger stations follow the leather around
        // the handle, with a broader proximal joint and a flattened fingertip.
        static KitchenMesh Hand(int side,bool relaxed=false)
        {
            var m=new KitchenMesh();

            const int hide=0x724e3d, worn=0x7a5542;
            Vector3 P(float across,float drop,float reach){
                // Carry the palm obliquely out of the cuff. Leave the
                // finger stations on their common cylinder around the haft.
                float u=SmoothStep(0,1,InverseLerp(-9,63,reach+.52f*Max(0,drop)));
                return new Vector3(side*across,-drop,-reach)*.001f-
                    right*(ChefMotion.GripOffset(side).x*u);
            }
            // Each finger continues to the wrist as a strip of the glove. The
            // side edges coincide until the web, then taper around each knuckle.
            var palm=new (float v,float d,float w,float h)[]{
                (-21,0,36,27),(0,0,40,30),(16,-1,46,29),(37,-3,54,24),
                (56,-4,58,20),(67,-3,58,18)
            };
            float Bow(float u)=>.003f*u*u;
            Vector3 Palm(int k,int row,float a){
                var r=palm[row];
                float u=Sin(a), v=Cos(a);
                bool outer=(k==0&&u<0)||(k==3&&u>0);
                float across=(k-1.5f)*.5f+.25f*(outer?u:Clamp(u*1.155f,-1,1));
                float thick=outer?v:Clamp(v*2,-1,1);
                float x=r.w*across;
                float arch=Bow(x)*row/5;
                float height=r.h*(1-.22f*across*across);
                if(row>=2&&v<0)height+=1.4f*Pow(1-Abs(u),2);
                float web=r.v+row*(across*.8f-across*across*1.2f);
                return P(x,r.d+thick*height+arch,web);
            }
            void Digit(int k,Vector3 across,params (Vector3 p,float radius)[] path)
            {
                // Uncurl from the knuckles to the tips while keeping the web fixed.
                if(relaxed){
                    for(int i=1;i<path.Length;i++){
                        var p=path[i].p;
                        float u=(float)i/(path.Length-1);
                        if(k<0)path[i].p=p+new Vector3(side*.009f,-.004f,.042f)*u*u;
                        else{
                            float reach= -path[0].p.z;
                            float length=(k==0?.071f:k==2?.094f:.086f);
                            float a=1.34f*u;
                            path[i].p=new Vector3(p.x*(1+.07f*u),path[0].p.y-length*(1-Cos(a))*.87f,
                                -reach-length*Sin(a)*.83f);
                        }
                    }
                }
                int start=k<0?0:palm.Length;
                // Smooth along each strip of leather, not across neighbouring
                // fingers. At tight bends this also prevents the inner rings
                // from folding back through each other at the joint.
                const int sides=12;
                int rows=start+path.Length;
                var surface=new Vector3[rows,sides];
                for(int i=0;i<path.Length;i++){
                    var dir=(path[Min(i+1,path.Length-1)].p-path[Max(i-1,0)].p).normalized;
                    var width=ProjectOnPlane(across,dir).normalized*(path[i].radius*.001f);
                    var depth=Cross(dir,width)*(side*.92f);
                    for(int j=0;j<sides;j++){
                        float a=j*2*PI/sides;
                        surface[start+i,j]=path[i].p+width*Sin(a)+depth*Cos(a);
                    }
                }
                for(int j=0;j<sides;j++){
                    for(int i=0;i<start;i++)surface[i,j]=Palm(k,i,j*2*PI/sides);
                    var prev=surface[Max(0,start-1),j];
                    for(int i=Max(1,start);i<rows-1;i++){
                        var here=surface[i,j];
                        surface[i,j]=(prev+2*here+surface[i+1,j])*.25f;
                        prev=here;
                    }
                }
                m.Loft(rows,sides,(i,j)=>surface[i,j],(i,j)=>{
                    if(i<start)return j==6&&i>=2?worn:j<2||j>10?Glove:hide;
                    return j==6?worn:hide;
                },omit:(row,j)=>row<start&&((k<3&&j is 2 or 3)||(k>0&&j is 8 or 9)));
            }
            for(int k=0;k<4;k++){
                float u=-43.5f+29*k;
                float radius=new[]{12.9f,14.6f,15,14.4f}[k];
                float baseline=new[]{74,83,87,84}[k];
                float arch=Bow(u);
                float length=new[]{.71f,.92f,1,.93f}[k];
                Vector3 Joint(float drop,float reach,float spread=0)=>
                    P(u+spread,drop+arch,baseline+reach);
                var along=right*(side*.001f);
                {
                    float h=69+arch*.2f;
                    Digit(k,along,(Joint(-2,-2),radius*1.1f),(Joint(2,6),radius*1.1f),
                        (P(u,17+arch,95-length),radius),(P(u,25+arch,97),radius*.96f),
                        (P(u,33+arch,97),radius*.92f),(P(u,37+arch,97),radius*.94f),
                        (P(u,40+arch,98),radius*.96f),
                        (P(u,47,99),radius*1.01f),(P(u,51,97),radius*.92f),
                        (P(u,54,94),radius*.91f),(P(u,58,91),radius*.9f),
                        (P(u,h,73),radius*.88f),(P(u,h,65),radius*.87f),
                        (P(u,h-1,60),radius*.8f),(P(u,h-4,55),radius*.81f),
                        (P(u,h-11,56-14*length),radius*.74f),
                        (P(u,h-15,53-14*length),radius*.5f));
                }
            }
            Digit(-1,back*.001f,(P(26,6,21),24),(P(44,23,22),22),
                    (P(58,39,30),18),(P(64,56,46),16),
                    (P(65,60,52),14),(P(64,65,58),15),
                    (P(59,73,78),13),(P(57,73,83),9));
            // A folded leather guard follows the back of the hand at the wrist.
            Vector3 Guard(int i,int j){
                float a=(j-8)*PI/20;
                return P((43+i*2)*Sin(a),-(32-i)*Cos(a),5+i*5+3*Cos(a*3));
            }
            m.Loft(4,17,Guard,(i,j)=>i==0||i==3?Glove:Leather,false);
            for(int j=0;j<16;j++)m.Rod(0x946348,Guard(3,j),Guard(3,j+1),.0011f,-1,6);
            return m;
        }
        static KitchenMesh Sleeve(int side)
        {
            var m=new KitchenMesh();
            var cut=new (float y,float w,float d,float bias,int tint)[]{
                (-281,83,82,0,0x343643),(-274,91,92,4,0x94908a),(-264,97,95,5,0x716e6b),
                (-250,94,95,7,0x645e5b),(-246,92,94,7,0x393641),(-242,101,100,7,0x99968d),
                (-229,105,103,7,0x817f7a),(-204,106,104,9,0x767675),(-199,104,104,10,0x979186),
                (-192,92,91,10,0x3b4149),(-177,97,104,16,0x505860),(-147,106,112,25,0x646b70),
                (-129,103,108,23,0x4d545b),(-92,111,115,19,0x606a70),(-65,109,115,17,0x585f64),
                (-47,111,114,14,0x565e63),(-42,112,116,14,0x5d656a),(-4,115,117,0,0x5d656b),
                (38,105,107,0,0x5d656b),(73,81,79,0,0x5d656b),(99,49,53,0,0x596168),(109,21,24,0,0x525862)
            };
            m.Loft(cut.Length,24,(i,j)=>{
                var r=cut[i];
                float a=PI*j/12;
                float crease=Sin(4*a+.011f*r.y)*.026f+Cos(6*a)*.012f;
                if(i>=9&&i<17)crease+=.038f*Sin(3*a+i*.75f)+.021f*Cos(5*a+i);
                float bulk=1.23f-.16f*SmoothStep(0,1,InverseLerp(-100,58,r.y));
                return new Vector3((1+crease)*Sin(a)*r.w*bulk,r.y*1.01f+r.bias*Cos(a+side*.45f),
                    (1+crease)*Cos(a)*r.d*bulk)*.001f;
            },(i,j)=>cut[i].tint);
            return m;
        }
        static KitchenMesh Forearm(int side)
        {
            var m=new KitchenMesh();
            // The elbow tapers along the ulna, with most of the volume just below the cuff.
            var rows=new (float y,float w,float d,float offset,int color)[]{
                (-312,33,30,0,Glove),(-300,36,35,0,Glove),(-277,42,40,1,Leather),
                (-253,51,49,2,Leather),(-247,53,49,2,Glove),(-242,51,48,2,Glove),
                (-205,57,56,3,Leather),(-194,63,62,3,Glove),(-181,64,63,4,Leather),
                (-178,58,58,4,Glove),(-175,58,56,5,0x704f46),(-138,65,63,6,0x956e59),
                (-86,76,74,8,0xa27a62),(-47,77,73,6,0x966853),(-11,71,68,0,0x845e50),
                (30,64,59,-3,0x775247),(58,40,44,0,0x6a4d42)
            };
            m.Loft(rows.Length,18,(i,j)=>{
                var r=rows[i];float a=PI*j/9;
                float bulk=1+.27f*SmoothStep(0,1,InverseLerp(-204,-72,r.y));
                return new Vector3(r.w*Sin(a)*bulk+side*r.offset,r.y*1.13f,r.d*Cos(a)*bulk)*.001f;
            },(i,j)=>rows[i].color);
            m.Form(0x362b2c,18,(-.269f,.056f,.054f,0),(-.236f,.062f,.06f,0));
            m.Form(0x84533a,18,(-.265f,.057f,.055f,0),(-.24f,.063f,.061f,0));
            for(int i=0;i<8;i++){
                var d=Quaternion.Euler(0,i*45,0)*forward;
                m.Rod(Brass,down*.252f+d*.057f,down*.252f+d*.062f,.004f,.003f,8);
            }
            return m;
        }

        internal const string Path="Assets/Art/Galley/Chef.prefab";
        internal static void Bake()
        {
            if(!AssetDatabase.IsValidFolder("Assets/Art/Galley"))AssetDatabase.CreateFolder("Assets/Art","Galley");
            var material=GalleyBuilder.Paint("Cook",4);
            var rig=new GameObject("Chef");
            Transform Bone(Transform parent,string name,Vector3 pos){
                var t=new GameObject(name).transform;
                t.SetParent(parent,false);
                t.localPosition=pos;
                return t;
            }
            try{
                var waist=Bone(rig.transform,"Waist",up*.958f);
                var chest=Bone(waist,"Chest",zero);
                var head=Bone(chest,"Head",up*.681f+forward*.009f);
                var belt=new KitchenMesh();
                belt.Form(0x343d46,20,(-.48f,.313f,.16f,0),(-.18f,.334f,.167f,0),(.052f,.332f,.156f,0));
                belt.Form(Leather,24,(-.032f,.343f,.178f,0),(.034f,.348f,.17f,0));
                belt.Box(Brass,new(0,0,.169f),new(.088f,.056f,.012f));
                belt.Box(Glove,new(0,0,.175f),new(.063f,.034f,.01f));
                // Keep the garment under the apron when the chest twists.
                belt.Save(Bone(chest,"Belt",zero),"Chef belt",material);
                Jacket().Save(chest,"Chef jacket",material);
                Head().Save(head,"Chef toque",material);
                foreach(int s in new[]{-1,1}){
                    string side=s<0?" L":" R";
                    var arm=Bone(chest,"Shoulder"+side,new(s*.410f,.402f,0));
                    var elbow=Bone(arm,"Elbow",down*.329f);
                    var wrist=Bone(elbow,"Wrist",down*.346f);
                    Sleeve(s).Save(arm,"Chef sleeve"+side,material);
                    Forearm(s).Save(elbow,"Chef bracer"+side,material);
                    Hand(s).Save(wrist,"Chef hand"+side,material,Hand(s,true));
                }
                if(!PrefabUtility.SaveAsPrefabAsset(rig,Path))throw new System.Exception("Chef prefab");
            }finally{Object.DestroyImmediate(rig);}
        }
    }
}
