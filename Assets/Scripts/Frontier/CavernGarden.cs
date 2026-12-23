using System;
using System.Collections.Generic;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    internal enum GlowKind { Lamp,Torch,Camp,Boiler,Spore,Quartz,Vent,Molten }
    internal readonly struct Glow
    {
        internal readonly Vector3 local;
        internal readonly GlowKind kind;
        internal Glow(Vector3 local,GlowKind kind){this.local=local;this.kind=kind;}
    }
    internal sealed partial class MeadowCover
    {
        internal readonly List<Glow> lights=new();
        void AddGlow(Vector3 p,GlowKind kind)=>lights.Add(new Glow(p,kind));
        // Pick scattered clusters on actual, exposed triangles. Rebuild with
        // their supporting rock so mined-away ceilings never leave hanging roots.
        void CavernGarden(RockMesh mesh,Vector3Int chunk,Outpost lower,Outpost upper)
        {
            offset=(Vector3)chunk*(N*Step);
            for(int j=0;j<mesh.points.Count;j++){
                var p=mesh.points[j];var n=mesh.normals[j];
                if(p.x<0||p.y<0||p.z<0||p.x>=16||p.y>=16||p.z>=16||mesh.info[j].y>.4f)continue;
                var w=p+offset;
                int level=Geology.Level(w.y);
                if(level==0)continue;
                state=unchecked((uint)(Mathf.FloorToInt(w.x*4)*73856093^Mathf.FloorToInt(w.z*4)*19349663^
                    Mathf.FloorToInt(w.y*4)*83492791));
                float roll=R();
                if(roll>.067f||lower?.UnderFootprint(w)==true||upper?.UnderFootprint(w)==true)continue;
                var zone=DepthBands.OfLevel(level);
                float patch=Mathf.Sin(w.x*.283f+w.z*.19f)+Mathf.Cos(w.z*.46f-w.x*.127f);
                if(mesh.motion.Count!=0){
                    GrowCave(p,n,zone,mesh.motion[j],roll,patch);
                    continue;
                }
                if(zone==DepthZone.Cave&&n.y<-.74f&&roll<.007f&&patch>-.22f){
                    Root(p+Up*.12f,.86f+R()*1.8f);continue;
                }
                if(n.y<.70f||w.y<DepthBands.Centre(level)-12.1f)continue;
                p-=Up*.073f;
                if(zone==DepthZone.Crystal){
                    if(roll<.012f&&patch>-.28f)Quartz(p,.68f+R()*R()*2.48f);
                    else if(roll<.027f)Mass(p,.29f,.18f,.22f,new Vector3(.17f,.192f,.27f));
                }else if(zone==DepthZone.Volcanic){
                    if(roll<.0038f&&patch>0)Vent(p);
                    else if(roll<.044f){
                        float a=.12f+R()*.49f;
                        Mass(p,a,a*(.48f+R()),a*.84f,new Vector3(.139f,.107f,.095f));
                    }
                }else{
                    bool large=zone==DepthZone.Underworld;
                    if(roll<(large?.013f:.003f)&&patch>.29f)
                        Mushrooms(p,large?.58f+R()*R()*1.97f:.42f+R()*.37f);
                    else if(patch>-.12f){
                        Tuft(p,Mix(pine,new Vector3(.22f,.32f,.149f),R()),.14f+R()*.41f,false);
                        if(large&&roll<.018f)Fern(p);
                    }
                }
            }
        }
        void GrowCave(Vector3 p,Vector3 n,DepthZone zone,Vector4 field,float roll,float patch)
        {
            float wet=field.x,heat=field.y,stone=field.z,sky=field.w;
            if(sky<0)return;
            if(n.y<-.74f&&zone==DepthZone.Cave&&roll<.012f*(wet+sky)&&patch>-.25f){
                Root(p+Up*.12f,(.62f+R()*1.72f)*(.7f+.65f*wet));return;
            }
            if(n.y<.70f)return;
            p-=Up*.073f;
            float vein=Mathf.Clamp01((stone+.24f*wet+.14f*patch-.29f)*1.8f);
            bool basalt=zone==DepthZone.Volcanic;
            bool crystal=zone==DepthZone.Crystal;
            if(heat>.52f&&roll<.012f*(heat-.4f)&&patch>-.3f){
                Vent(p);return;
            }
            if((crystal||stone>.76f&&wet>.44f)&&roll<(crystal?.024f:.003f)*vein){
                Quartz(p,(.41f+R()*R()*2.77f)*(.55f+.66f*vein));return;
            }
            float growth=Mathf.Clamp01((wet-.13f)*1.52f+.12f*patch)*(1-heat);
            if(crystal||basalt)growth*=.32f;
            if(sky>.18f&&roll<growth*.11f){
                Tuft(p,Mix(pine,leaf,sky),.22f+R()*.51f,false);
                if(roll<.016f)Fern(p);
            }else if(growth>.12f&&roll<growth*.126f){
                bool large=zone==DepthZone.Underworld;
                if(roll<(large?.032f:.011f)*growth&&patch>-.15f)
                    Mushrooms(p,large?.51f+R()*R()*2.17f:.35f+R()*.61f);
                else if(growth>.43f&&roll<.024f)Fern(p);
                else Tuft(p,Mix(pine,new Vector3(.16f,.29f,.18f),wet),.13f+R()*.48f*growth,false);
            }else if(roll<.013f+.027f*(1-wet)+.009f*patch){
                float a=.1f+R()*(.22f+.24f*stone);
                var tone=basalt?new Vector3(.139f,.107f,.095f):crystal?
                    new Vector3(.17f,.192f,.27f):new Vector3(.27f,.253f,.21f);
                Mass(p,a,a*(.43f+.64f*stone),a*.84f,tone);
            }
        }
        void Root(Vector3 p,float s)
        {
            var dir=Dir(6.28f*R());
            for(int j=0;j<6;j++){
                var q=p+(dir*(.35f-R()*.48f)-Up*(.17f+R()*.20f))*s;
                Limb(p,q,(.154f-j*.022f)*s,(.132f-j*.022f)*s);
                if(j<4){
                    var b=q+(Dir(j*2.4f)*.38f-Up*.36f)*s;
                    Limb(q,b,.065f*s,.026f*s);
                    Limb(b,b-Up*.64f*s,.026f*s,.004f*s);
                }
                p=q;
            }
        }
        void Fern(Vector3 p)
        {
            for(int j=0;j<7;j++){
                var d=Dir(j*2.4f);var side=Vector3.Cross(Up,d);
                var tip=p+d*.49f+Up*(.4f+R()*.41f);
                var knee=(tip+p)*.5f+Up*.16f;
                var tone=new Vector3(.115f,.327f,.204f)*(.69f+.75f*R());
                Face(p,knee-side*.096f,tip,tone);Face(p,tip,knee+side*.096f,tone*.72f);
                Mass(tip,.046f,.077f,.046f,new Vector3(.19f,.69f,.46f),-1);
            }
        }
        void Mushrooms(Vector3 p,float size,bool cultivated=false,bool glow=true)
        {
            Vector3 skin=new(.235f,.443f,.397f),gill=new(.198f,.699f,.56f);
            for(int j=0;j<5;j++){
                float s=j==0?size:size*(.13f+R()*.35f);
                var a=j==0?p:p+Dir(j*2.4f)*(cultivated?.136f:(.23f+.38f*R())*Mathf.Min(size,1.3f));
                var b=a+Up*s*.54f+Dir(j*1.5f)*.135f*s;
                var cap=a+Up*s;
                for(int i=0;i<9;i++){
                    var u=Dir(i*.698132f);var v=Dir((i+1)*.698132f);
                    var root=a-Up*(cultivated?.046f:j==0?.12f:.43f);
                    var l=root+u*s*.097f;var r=root+v*s*.097f;
                    var left=b+u*s*.057f;var right=b+v*s*.057f;
                    Face(l,left,r,skin);Face(r,left,right,skin);
                    var neck=cap+u*s*.043f;var nextNeck=cap+v*s*.043f;
                    Face(left,neck,right,skin*.84f);Face(right,neck,nextNeck,skin*.84f);
                    var edge=cap+u*.405f*s;var next=cap+v*.405f*s;
                    var top=cap+Up*s*.275f;
                    var m=Vector3.Lerp(edge,top,.42f)+Up*s*.081f;
                    var k=Vector3.Lerp(next,top,.42f)+Up*s*.081f;
                    var color=skin*(.78f+.49f*R());
                    Face(edge,m,k,color,-.31f);Face(edge,k,next,color*.8f,-.31f);
                    Face(m,top,k,color*1.4f,-.46f);
                    Face(edge,next,cap-Up*s*.11f,gill,-1);
                    Face(edge,edge+Up*s*.032f,next,gill,-1);
                    Face(next,edge+Up*s*.032f,next+Up*s*.032f,gill,-1);
                    if(j==0&&i%2==0)Mass(m,.025f*s,.031f*s,.025f*s,gill*1.4f,-1);
                }
            }
            if(glow)AddGlow(p+Up*size*.78f,GlowKind.Spore);
        }
        void Quartz(Vector3 p,float s)
        {
            for(int j=0;j<6;j++){
                float h=j==0?s:s*(.25f+.44f*R());
                var dir=Dir(2.4f*j);
                var start=p+dir*(j==0?0:.185f*s)-Up*(.16f+.09f*s);
                var shoulder=start+(Up*.84f+dir*(j==0?.09f:.38f))*h;
                var top=Vector3.LerpUnclamped(start,shoulder,1.32f);
                float r=h*(.104f+.063f*R());
                for(int i=0;i<6;i++){
                    var u=Dir(i*1.0472f)*r;var v=Dir((i+1)*1.0472f)*r;
                    var tone=Mix(new Vector3(.22f,.239f,.45f),new Vector3(.27f,.641f,.729f),R());
                    Face(start+u,start+v,shoulder+u,tone*.83f,-.48f);
                    Face(shoulder+u,start+v,shoulder+v,tone,-.48f);
                    Face(shoulder+u,shoulder+v,top,tone*1.38f,-.78f);
                }
            }
            AddGlow(p+Up*s*.69f,GlowKind.Quartz);
        }
        void Vent(Vector3 p)
        {
            for(int i=0;i<9;i++){
                var a=p+Dir(i*.698132f)*.36f;
                Mass(a,.23f,.18f+.26f*R(),.23f,new Vector3(.208f,.135f,.081f));
            }
            Mass(p+Up*.105f,.29f,.06f,.29f,new Vector3(.94f,.21f,.034f),-1);
            AddGlow(p+Up*.26f,GlowKind.Vent);
        }
    }
}
