using System;
using System.Collections.Generic;
using UnityEngine;
using static System.Math;
using static Boxsand.Frontier.Grid;
using static Boxsand.Frontier.MeadowBasin;
using Tree = Boxsand.Frontier.MeadowBasin.Tree;

namespace Boxsand.Frontier
{
    // A region spans eight chunks. The outer band blends back into the common cave field.
    internal sealed partial class Valley
    {
        internal const int Span=128;
        internal readonly int x,z;
        internal readonly bool home;
        readonly Geology weather;
        internal bool Wild=>weather!=null;
        internal readonly Vector2 center,side,along;
        internal readonly float aperture;
        internal readonly CrownSite[] grove;
        internal enum Habitat { Meadow, Wetland, Woodland, Gorge }
        internal readonly Habitat habitat;
        internal string Name=>habitat switch {
            Habitat.Wetland=>"갈대 습지",Habitat.Woodland=>"햇살 숲",Habitat.Gorge=>"석회 협곡",_=>"햇빛 초원"
        };
        readonly float phase,bend,width,pool,stream,bridge,skew,relief,island;
        readonly int seed;
        internal readonly struct CrownSite
        {
            internal readonly Vector3Int tip;
            internal readonly Tree tree;
            internal readonly int variant;
            internal readonly Species species;
            internal CrownSite(Tree tree,int variant,float bed,Species species=Species.Oak){
                this.species=species;
                this.tree=tree;this.variant=variant;
                tip=new Vector3Int((int)Floor(tree.x*Units),(int)Ceiling((bed+tree.size*4.6f)*Units-.5f)-1,(int)Floor(tree.z*Units));
            }
        }

        float Pick(int salt)=>Geology.Hash(x,z,unchecked(seed+salt));
        internal Valley(Geology map,int ix,int iz)
        {
            x=ix;z=iz;seed=map.Seed;
            if(map.climate){
                weather=map;trees=new ushort[256];
                center=new Vector2(x*Span,z*Span+16);side=Vector2.right;along=Vector2.up;aperture=12;
                grove=GrowWild(map);
                return;
            }
            home=map.authoredStart&&x==0&&z==0;
            if(home){
                center=new Vector2(6.5f,23.5f);side=Vector2.right;along=Vector2.up;aperture=9;
                grove=new CrownSite[Stand.Length];
                for(int i=0;i<Stand.Length;i++){
                    var t=Stand[i];
                    var c=map.Landscape((int)(t.x*Units),(int)(t.z*Units));
                    grove[i]=new CrownSite(t,i,MeadowBasin.Shape(c).bed);
                }
                return;
            }
            center=new Vector2(x*Span+Pick(100)*6,z*Span+16+Pick(101)*6);
            float angle=Pick(103)*1.28f;
            side=new Vector2((float)Cos(angle),(float)Sin(angle));
            along=new Vector2(-side.y,side.x);
            float wet=Pick(106);
            habitat=wet<-.36f?Habitat.Gorge:wet>.38f?Habitat.Wetland:Habitat.Woodland;
            phase=Pick(104)*3.14f;
            bend=3.6f+Pick(102)*2.2f;
            width=21+5*wet+Pick(105)*2;
            pool=9+5*wet+Pick(108)*1.5f;
            stream=2.2f+wet+.7f*Pick(109);
            aperture=9+wet*2.7f+Pick(110)*1.8f;
            relief=3.2f-wet*1.35f;
            island=Pick(107);
            bridge=(Pick(111)<0?1:-1)*(17+Pick(112)*4);
            skew=Pick(113)*.53f;
            grove=Plant(map);
        }

        // Reject steep, flooded or shaded sites before growing trunks. No global RNG or load order.
        CrownSite[] Plant(Geology map)
        {
            var sites=new List<CrownSite>();
            for(int row=-5;row<=5;row++)for(int col=-3;col<=3;col++){
                int salt=200+((row+5)*7+col+3)*7;
                if(Pick(salt)>(habitat==Habitat.Woodland?.88f:habitat==Habitat.Wetland?.12f:-.21f))continue;
                var p=center+side*(col*6.7f+Pick(salt+1)*2)+along*(row*6.6f+Pick(salt+2)*2);
                int a=(int)Round(p.x)*Units,b=(int)Round(p.y)*Units;
                float size=.92f+.24f*Pick(salt+3)+(habitat==Habitat.Woodland?.14f:0);
                var column=map.Landscape(a,b);
                var s=Terrain(column);
                if(Passage(column)>-1 && s.bed>16 && s.cliff<10)continue;
                if(s.weight<1||s.bed<Lake+.65f||s.bed>22||s.cliff<5||s.trail<2.5f||
                    s.arch<2||s.rift<3)continue;
                bool clear=true;
                foreach(var f in Faces){
                    if(f.y!=0)continue;
                    var other=Terrain(map.Landscape(a+f.x*2,b+f.z*2));
                    if(Abs(other.bed-s.bed)>.85f)clear=false;
                }
                if(!clear)continue;
                sites.Add(new CrownSite(new Tree(a*Step,b*Step,size),18+(int)((Pick(salt+4)+1)*173),s.bed));
            }
            sites.Sort((a,b)=>Distance(a).CompareTo(Distance(b)));
            return sites.ToArray();
        }
        float Distance(CrownSite site)
        {
            return Sq(site.tree.x-center.x)+Sq(site.tree.z-center.y);
        }

        Section Terrain(in Geology.Column c)
        {
            float dx=(float)(c.x-center.x),dz=(float)(c.z-center.y);
            float u=dx*side.x+dz*side.y,v=dx*along.x+dz*along.y;
            float extent=Max(Abs((float)(c.x-x*Span)),Abs((float)(c.z-z*Span-16)));
            float weight=Ramp((60-extent)/12)*Ramp((55-Abs(v))/12);
            if(weight<=0)return default;
            float q=c.rough,w=c.warp;
            float curve=bend*(float)Sin(v*.132f+phase)+.35f*w;
            float river=u-curve;
            float channel=Abs(river)-stream-.55f*(float)Sin(v*.31f+phase);
            float basin=Len((u+.35f*w)*1.12f,v*.84f)-pool;
            if(habitat==Habitat.Wetland){
                basin=Min(basin,Len(u-8*island,v+14)-pool*.8f);
                basin=Max(basin,4.3f+island-Len(u+6*island,(v-5)*.76f));
            }else if(habitat==Habitat.Woodland){
                basin=Min(basin+2.2f,Len(u+curve+4,v-9)-pool*.62f);
            }else{
                basin=Len(u*1.55f,v*.65f)-pool*.86f;
            }
            float bank=Max(Min(channel,basin),Abs(v)-34)+q*.64f;
            float flank=Abs(u+.44f*w-curve*.52f);
            float ledge=flank-width-2.5f*(float)Sin(.21f*v+phase)+q;
            if(habitat==Habitat.Gorge)
                ledge+=5.4f+3.2f*(float)Cos(.26f*v+phase);
            float trail=Abs(u-(pool+3.1f+curve*.65f+1.2f*(float)Sin(v*.26f)));
            float rise=relief+.5f*w+.6f*q+1.35f*(float)Sin(.29f*u+.12f*v+phase);
            float crest=Mix(Max(.64f,rise),1.64f+.24f*q+.37f*(float)Sin(v*.18f),Ramp((3.6f-trail)/2.4f));
            float bed=Lake+Mix(Clamp(bank*.61f,-2.65f,.82f),crest,Ramp(bank/4.8f));
            bed+=Ramp((ledge+4)/3)*2.2f+Ramp((ledge+.65f)/1.65f)*3.4f+Ramp((ledge-3)/1.9f)*5;
            float arch=Abs(v-bridge+skew*u+.5f*w)-2.4f;
            if(habitat==Habitat.Gorge)arch=Min(arch,Abs(v+bridge-skew*u)-1.75f);
            if(habitat==Habitat.Wetland && island>0)arch=10;
            float rift=Len(u+width+2,v+bridge*.67f)-3.25f+q;
            return new Section{weight=weight,bed=bed,cliff=6-ledge,arch=Max(arch,flank-width-5),
                rift=rift,cut=Sq((u-curve*.4f)*1.47f/width),trail=trail};
        }
        internal Section Shape(in Geology.Column c)
        {
            if(weather!=null)return WildShape(c);
            var s=home?MeadowBasin.Shape(c):Terrain(c);
            if(s.weight<1)return s;
            foreach(var site in grove){
                var t=site.tree;
                float dx=(float)(t.x-c.x),dz=(float)(t.z-c.z);
                if(Abs(dx)>1||Abs(dz)>1)continue;
                float radius=.56f*t.size-Len(dx,dz);
                if(radius>0){s.trunkRadius=radius;s.treeHeight=4.6f*t.size;break;}
            }
            return s;
        }

        // Choose a dry bank with headroom, away from trunks, arches and shafts.
        // The same seed always starts at the same point, facing its own river.
        internal Vector3 Landing(Geology map,out float yaw)
        {
            if(map.climate)return WildLanding(map,out yaw);
            var best=new Vector2(8.25f,8.25f);
            float score=float.MaxValue;
            if(!home){
                for(int v=-22;v<=22;v+=2)for(int u=-20;u<=20;u+=2){
                    Vector2 p=center+side*u+along*v;
                    int x=(int)Floor(p.x*Units),z=(int)Floor(p.y*Units);
                    var c=map.Landscape(x,z);
                    var floor=map.Layer(c,0);
                    var s=floor.meadow;
                    if(s.weight<1||s.arch<3||s.rift<3||s.cliff<4||floor.floor<Lake+1||floor.floor>19)continue;
                    bool tree=false;
                    foreach(var t in grove)
                        if(Sq(t.tree.x-p.x)+Sq(t.tree.z-p.y)<9){tree=true;break;}
                    if(tree)continue;
                    float slope=0;
                    foreach(var d in Faces){
                        if(d.y!=0)continue;
                        var q=map.Layer(map.Landscape(x+d.x*Units,z+d.z*Units),0);
                        slope=Max(slope,Abs(q.floor-floor.floor));
                    }
                    float rank=4*slope+s.trail*.36f+Abs(v+10)*.16f+Abs(u-11)*.18f
                        +Max(0,16.5f-floor.floor)*1.7f;
                    if(rank>=score)continue;
                    // Penalise raised banks behind the shoulder camera and
                    // obstructions between the player's eye and the water.
                    Vector2 forward=(center-p).normalized;
                    Vector2 right=new(forward.y,-forward.x);
                    for(int i=-7;i<=12 && rank<score;i+=2){
                        var q=p+i*forward+right*(i<0?-i*.16f:0);
                        var view=map.Layer(map.Landscape((int)Floor(q.x*Units),(int)Floor(q.y*Units)),0);
                        float margin=i<0?.35f-.1f*i:.5f;
                        rank+=Max(0,view.floor-floor.floor-margin)*2;
                        if(view.meadow.trunkRadius>0)rank+=5;
                        if(i<0&&view.meadow.arch<1)rank+=2;
                    }
                    if(rank>=score)continue;
                    score=rank;best=new Vector2((x+.5f)*Step,(z+.5f)*Step);
                }
            }
            yaw=home?-5:Mathf.Atan2(center.x-best.x,center.y-best.y)*Mathf.Rad2Deg;
            var cell=Cell(new Vector3(best.x,home?24.5f:32,best.y));
            while(cell.y>3*Units&&!map.Terrain(cell).Solid)cell+=Vector3Int.down;
            return Center(cell)+Vector3.up*1.35f;
        }

        // Both sides of a border use the same world-space meander and cross section.
        internal float Passage(in Geology.Column c)
        {
            float dx=(float)(c.x-x*Span),dz=(float)(c.z-z*Span-16);
            float north=Abs(dx-8-3*(float)Sin(c.z*.107)-c.warp*.48f);
            float east=Abs(dz+7-3.4f*(float)Sin(c.x*.104)+c.warp*.41f);
            float wall=Min(Max(north,(home?32:19)-Abs(dz)),Max(east,(home?22:17)-Abs(dx)));
            return 5.8f-wall+c.rough*.75f;
        }
    }
}
