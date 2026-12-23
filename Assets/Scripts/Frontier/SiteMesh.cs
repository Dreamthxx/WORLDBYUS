using System.Collections.Generic;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    // Static beams use the same cell ownership as rock but keep cut edges.
    // Trims, handles, flame and spokes are batched into the cover mesh.
    internal sealed partial class RockMesh
    {
        static readonly Vector3 oak=new(.252f,.154f,.086f),bark=new(.175f,.083f,.041f),
            iron=new(.092f,.10f,.106f),stone=new(.35f,.31f,.259f);
        void Box(Vector3 p,Vector3 x,Vector3 y,Vector3 z,Vector3 color)
        {
            void Side(Vector3 normal,Vector3 u,Vector3 v){
                var q=p+normal;
                int j=points.Count;
                points.Add(q-u-v);points.Add(q+u-v);points.Add(q+u+v);points.Add(q-u+v);
                var tint=new Vector4(color.x,color.y,color.z,-1);
                var n=Vector3.Cross(u,v).normalized;
                for(int i=0;i<4;i++){normals.Add(n);info.Add(tint);}
                indices.Add(j);indices.Add(j+1);indices.Add(j+2);
                indices.Add(j+2);indices.Add(j+3);indices.Add(j);
            }
            Side(x,y,z);Side(-x,z,y);Side(y,z,x);Side(-y,x,z);Side(z,x,y);Side(-z,y,x);
        }
        void BuildSite(Request job,Outpost plan,HashSet<Vector3Int> replaced,HashSet<Vector3Int> cold)
        {
            Vector3 u=plan.right,v=plan.forward,y=Vector3.up;
            var trim=job.cover;
            foreach(var pair in plan.blocks){
                var key=pair.Key;
                if(Chunk(key)!=job.id||replaced.Contains(key))continue;
                var p=Center(key-job.id*N);
                int X=(int)Vector3.Dot(key-plan.origin,plan.right);
                int Z=(int)Vector3.Dot(key-plan.origin,plan.forward);
                int Y=key.y-plan.origin.y;
                float r=Geology.Hash(key.x,key.z,key.y);
                float shade=.94f+.085f*r;
                bool foot=Y<=0&&!plan.blocks.ContainsKey(key-Vector3Int.up);
                void Block(float w,float h,float d,Vector3 tone,float lift=0){
                    Box(p+y*lift,u*(w*.5f),y*(h*.5f),v*(d*.5f),tone*shade);
                }
                trim.SeedPiece(key);
                switch(pair.Value){
                    case Part.Wall:
                        var log=Mathf.Abs(X)==4?v:u;
                        Round(p-log*.252f,p+log*.252f,.274f,.274f,oak*(.93f+.08f*(Y&1)),10);
                        if(Mathf.Abs(X)==4){
                            if(Y==2||Y==5)trim.Board(p+u*(X*.063f),u*.043f,y*.059f,v*.25f,bark);
                            if(Y==2&&Z==0){
                                var window=p+u*(X*.0625f)+y*.75f+v*.25f;
                                trim.Board(window,u*.04f,y*.51f,v*.035f,bark);
                                trim.Board(window,u*.04f,y*.034f,v*.51f,bark);
                            }
                        }else if(Y==6||Y==1)trim.Board(p,u*.25f,y*.072f,v*.272f,bark);
                        if(Y==8&&X==0&&Z==-3){
                            trim.Board(p-v*.256f,u*.34f,y*.162f,v*.03f,bark);
                            for(int i=-1;i<=1;i++)trim.Board(p-v*.295f+y*(i*.10f),u*.31f,y*.025f,v*.034f,oak);
                        }
                        break;
                    case Part.Post:
                        float width=plan.kind==SiteKind.Lodge&&Y>0?.512f:.402f;
                        float radius=width*.53f;
                        Round(p-y*(foot?.55f:.25f),p+y*.25f,radius,radius,bark,10);
                        if(Y==1||Y==6)Round(p+y*.106f,p+y*.184f,radius+.016f,radius+.016f,iron,10);
                        if(Y==5&&plan.kind is SiteKind.Mine or SiteKind.Quarry or SiteKind.Lodge){
                            var beam=p-u*(Mathf.Sign(X)*.91f)+y*.87f;
                            if(plan.kind!=SiteKind.Lodge||Z==-5)
                                trim.Line(p,beam,.094f,oak);
                        }
                        if(plan.kind==SiteKind.Hoist&&Y==4)
                            Round(p,p+u*2.12f+y*2.48f,.148f,.123f,oak);
                        if(plan.kind==SiteKind.Nursery&&Y==3){
                            for(int i=1;i<=5;i++){
                                var hook=p-u*Mathf.Sign(X)*i*.249f;
                                trim.Line(hook,hook-y*.42f,.015f,cord);
                                trim.Herbs(hook-y*.46f);
                            }
                        }
                        break;
                    case Part.Seat:
                        Block(.516f,.156f,.50f,oak,.126f);
                        if(Z==-1||Z==2)Block(.295f,.596f,.223f,bark,-.24f);
                        break;
                    case Part.Beam:
                        bool truss=plan.kind==SiteKind.Lodge&&Mathf.Abs(X)%2==1;
                        Block(.501f,truss?.83f:.50f,.501f,bark,truss?.165f:0);
                        if(Mathf.Abs(X)==4)trim.Board(p,u*.12f,y*.235f,v*.26f,iron);
                        break;
                    case Part.Plank:
                        Block(.501f,.18f,.489f,oak,.16f);
                        Block(.49f,foot?.63f:.326f,.49f,bark,foot?-.24f:-.09f);
                        break;
                    case Part.Ramp:
                        float dz=Mathf.Sign(Z);
                        int end=plan.kind==SiteKind.Bridge?12:plan.kind==SiteKind.Lodge?5:4;
                        float top=((Mathf.Abs(Z)-end)%2==1)?.125f:-.125f;
                        var along=v-y*(.5f*dz);
                        float depth=foot?.459f:.3f;
                        Box(p+y*(top-depth),u*.25f,y*depth,along*.25f,stone*shade);
                        trim.Board(p+y*top,u*.249f,y*.012f,along*.225f,oak*shade);
                        break;
                    case Part.Fence:
                        Vector3 RopeEnd(float dz,float drop){
                            float t=Mathf.Clamp01(Mathf.Abs(Z+dz)/11);
                            return p+v*(dz*.5f)-y*(drop+.74f*t*(1-t));
                        }
                        Round(RopeEnd(-.5f,0),RopeEnd(.5f,0),.047f,.047f,cord,8);
                        trim.Line(RopeEnd(-.5f,.31f),RopeEnd(.5f,.31f),.027f,cord);
                        if(Z%11==0)Round(p-y*.25f,p+y*.251f,.155f,.155f,bark);
                        else if(Z%3==0)trim.Line(RopeEnd(0,0),p-y*.79f,.022f,cord);
                        break;
                    case Part.Roof:
                        // Overlapping slates follow the two pitches of the roof.
                        float slope=-Mathf.Sign(X)*.5f;
                        if(X==0)slope=0;
                        var run=u+y*slope;
                        var axis=(y-slope*u).normalized;
                        var slate=p+y*((X&1)==1?.125f:-.125f);
                        if(X==0)Round(slate-v*.262f+y*.137f,slate+v*.262f+y*.137f,.132f,.132f,bark);
                        if(Mathf.Abs(X)>0){
                            var lip=slate+run*(Mathf.Sign(X)*.236f)+axis*.137f;
                            trim.Board(lip,run*.075f,axis*.034f,v*.248f,new Vector3(.093f,.12f,.111f)*shade);
                        }
                        if(Mathf.Abs(Z)==5)trim.Board(slate-y*.088f+v*(Z*.049f),run*.267f,y*.159f,v*.056f,bark);
                        if(Mathf.Abs(X)==5)trim.Board(slate+u*(X*.047f)-y*.175f,u*.073f,y*.128f,v*.251f,bark);
                        Box(slate,run*.266f,axis*.148f,v*.251f,
                            new Vector3(.107f,.143f,.132f)*shade);
                        break;
                    case Part.Stone:
                        if(plan.kind==SiteKind.Forge&&Y>0&&Mathf.Abs(X)<=2&&Mathf.Abs(Z-1)<=2){
                            Furnace(p,u,v,X,Y,Z,stone*(.93f+.08f*r));break;
                        }
                        if(plan.kind is SiteKind.Hoist or SiteKind.Boiler){
                            var radial=new Vector3(X,0,Z);
                            if(plan.kind==SiteKind.Hoist)radial.x+=3;
                            if(radial!=Vector3.zero){
                                float turn=Mathf.Atan2(radial.z,radial.x);
                                Sector(p-u*(radial.x*.5f)-v*(radial.z*.5f),u,v,turn-Mathf.PI/8,Mathf.PI/4,
                                    foot?-.58f:-.25f,.25f,.217f,Y==0?.826f:.875f,Y==0?.95f:1,stone*shade*.66f);
                            }else Round(p-y*(foot?.54f:.25f),p+y*.25f,.226f,.226f,stone*.72f);
                            break;
                        }
                        Block(.496f,foot?.817f:.497f,.496f,stone*(.96f+.14f*r),foot?-.16f:0);
                        if(Y==11)trim.Board(p+y*.185f,u*.331f,y*.077f,v*.331f,stone*.61f);
                        break;
                    case Part.Iron:
                        if(plan.kind==SiteKind.Forge&&Y>0&&Mathf.Abs(X)<=2)Furnace(p,u,v,X,Y,Z,iron);
                        else Block(.50f,.50f,.50f,iron);
                        break;
                    case Part.Rail:
                        Block(.501f,.21f,.383f,bark,-.11f);
                        if(Mathf.Abs(X)==1)Block(.225f,foot?.51f:.166f,.501f,bark,foot?-.37f:-.174f);
                        if(Mathf.Abs(X)==1)Box(p+y*.06f,u*.055f,y*.075f,v*.252f,iron);
                        break;
                    case Part.Cart:
                        Block(.50f,.18f,.50f,iron,-.075f);
                        void Rim(Vector3 edge){
                            var side=Vector3.Cross(y,edge);
                            Box(p+edge*.198f+y*.284f,side*.275f,y*.30f,edge*.065f,oak*.71f);
                            trim.Board(p+edge*.20f+y*.58f,side*.27f,y*.044f,edge*.089f,iron);
                        }
                        if(Mathf.Abs(X)==1)Rim(u*X);
                        if(Z==0||Z==2)Rim(v*(Z-1));
                        if(Mathf.Abs(X)==1&&Z!=1){
                            trim.Wheel(p-y*.105f,u*X);
                            trim.Board(p-y*.105f,u*.28f,y*.043f,v*.043f,iron);
                        }
                        break;
                    case Part.Crate:
                        Block(.48f,foot?.76f:.48f,.48f,oak,foot?-.14f:0);
                        foreach(int sign in new[]{-1,1}){
                            trim.Board(p+y*(sign*.185f),u*.255f,y*.033f,v*.255f,bark);
                            trim.Board(p+v*(sign*.25f),(u+y)*.177f,(u-y)*.026f,v*.02f,bark);
                        }
                        break;
                    case Part.Lantern:
                        Block(.315f,.091f,.315f,iron,-.205f);
                        if(plan.kind!=SiteKind.Bridge){
                            var mount=plan.kind==SiteKind.Lodge?v:-u;
                            var tangent=Vector3.Cross(y,mount);
                            trim.Board(p+mount*.158f+y*.358f,tangent*.04f,y*.043f,mount*.212f,iron);
                            trim.Board(p+y*.30f,u*.028f,y*.071f,v*.028f,iron);
                        }
                        trim.Lantern(p,u,v,!cold.Contains(key));break;
                    case Part.Torch:
                        Round(p-y*.32f,p+y*.34f,.068f,.085f,bark);
                        trim.Flame(p+y*.31f,false,!cold.Contains(key));break;
                    case Part.Forge:
                    case Part.Fire:
                        Block(.44f,foot?.515f:.2f,.44f,bark,foot?-.301f:-.16f);
                        trim.Flame(p,true,!cold.Contains(key),plan.kind==SiteKind.Boiler);
                        if(plan.kind==SiteKind.Shelter)trim.Tripod(p,u,v);
                        break;
                    default:
                        Craft(trim,plan.kind,pair.Value,p,u,v,X,Y,Z,r,foot);
                        break;
                }
            }
        }
    }

    internal sealed partial class MeadowCover
    {
        internal void Board(Vector3 p,Vector3 a,Vector3 b,Vector3 c,Vector3 tone)
        {
            void Side(Vector3 d,Vector3 u,Vector3 v){
                Face(p+d-u-v,p+d+u-v,p+d+u+v,tone);
                Face(p+d+u+v,p+d-u+v,p+d-u-v,tone);
            }
            Side(a,b,c);Side(-a,c,b);Side(b,c,a);Side(-b,a,c);Side(c,a,b);Side(-c,b,a);
        }
        internal void Wheel(Vector3 p,Vector3 axle)
        {
            var radial=Vector3.Cross(axle,Up);
            Vector3 Rim(float angle)=>.249f*(Up*Mathf.Cos(angle)+radial*Mathf.Sin(angle));
            var rim=new Vector3(.08f,.079f,.068f);
            for(int j=0;j<12;j++){
                var a=Rim(j*.523599f);var b=Rim((j+1)*.523599f);
                Board(p+(a+b)/2,(b-a)*.54f,axle*.05f,(a+b)*.063f,rim);
                if(j%2==0)Board(p+a*.5f,a*.5f,axle*.021f,Vector3.Cross(a,axle)*.089f,rim*1.8f);
            }
        }
        internal void Lantern(Vector3 p,Vector3 u,Vector3 v,bool lit)
        {
            Vector3 dark=new(.083f,.077f,.061f);
            Mass(p,.158f,.224f,.158f,lit?new Vector3(1.43f,.83f,.255f):new Vector3(.23f,.21f,.15f),lit?-1:0);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                Board(p+u*(i*.116f)+v*(j*.116f),u*.014f,Up*.203f,v*.014f,dark);
            Board(p+Up*.178f,u*.177f,Up*.029f,v*.177f,dark);
            Board(p+Up*.24f,u*.095f,Up*.043f,v*.095f,dark);
            if(lit)AddGlow(p,GlowKind.Lamp);
        }
        internal void Flame(Vector3 p,bool large,bool lit,bool boiler=false)
        {
            var coal=new Vector3(.13f,.074f,.036f);
            if(large){
                if(!boiler)for(int i=0;i<10;i++)
                    Mass(p+Dir(i*.6283f)*.431f-Up*.19f,.19f,.293f,.19f,new Vector3(.255f,.238f,.22f));
                for(int i=0;i<4;i++){
                    var axis=Dir(i*1.51f);
                    Board(p+axis*.169f,Up*.074f,axis*.071f,Vector3.Cross(Up,axis)*.38f,coal);
                }
            }else Mass(p-Up*.055f,.113f,.12f,.113f,coal);
            if(!lit)return;
            float s=boiler?.61f:large?1:.49f;
            for(int j=0;j<6;j++){
                var a=p+Dir(j*2.4f)*(j==0?0:.159f*s);
                float h=(j==0?.63f:.29f+.17f*R())*s;
                Mass(a+Up*h*.45f,.116f*s,h*.7f,.102f*s,new Vector3(1.42f,.376f,.06f),-2);
                Mass(a+Up*h*.21f,.12f*s,h*.43f,.11f*s,new Vector3(1.58f,.91f,.237f),-2);
            }
            AddGlow(p+Up*.32f*s,boiler?GlowKind.Boiler:large?GlowKind.Camp:GlowKind.Torch);
        }
    }
}
