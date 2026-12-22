using System;
using Boxsand.Magic;
using UnityEngine;
using static System.Math;

namespace Boxsand.Frontier
{
    // Integer cell coordinates are authoritative. Unity transforms are relative to Anchor.
    internal static class Grid
    {
        public const int N=32;
        public const float Step=.5f;
        public static Vector3Int Chunk(Vector3Int p)=>new(p.x>>5,p.y>>5,p.z>>5);
        public static Vector3Int Cell(Vector3 local)=>Vector3Int.FloorToInt(local*2);
        public static Vector3 Center(Vector3Int p)=>((Vector3)p+Vector3.one*.5f)*Step;
        public static readonly Vector3Int[] Faces={Vector3Int.down,Vector3Int.up,Vector3Int.left,Vector3Int.right,Vector3Int.back,Vector3Int.forward};
    }

    // Seeded, continuous fields sampled on worker threads and by the physics solver.
    // The layer above and below a bed use the same fault to cut a continuous shaft.
    internal sealed class Geology
    {
        internal readonly int seed;
        internal readonly Vector3Int[] tips;
        public Geology(int seed)
        {
            this.seed=seed;
            if(seed!=MeadowBasin.Seed)return;
            tips=new Vector3Int[MeadowBasin.Stand.Length];
            for(int i=0;i<tips.Length;i++)tips[i]=MeadowBasin.Tip(this,i);
        }
        static float Hash(int x,int z,int seed)
        {
            unchecked
            {
                uint h=(uint)x*0x9e3779b1u+(uint)z*0x85ebca77u+(uint)seed*0xc2b2ae3du;
                h=(h^(h>>16))*0x7feb352du;
                h=(h^(h>>15))*0x846ca68bu;
                return ((h^(h>>16))&65535)*(2f/65535)-1;
            }
        }
        static float Ease(float a)=>a*a*(3-2*a);
        static float Mix(float a,float b,float f)=>a+(b-a)*f;
        static float Smooth(float a)=>Ease(Clamp(a,0,1));
        static float Noise(double x,double z,int salt)
        {
            int i=(int)Floor(x),j=(int)Floor(z);
            float u=Ease((float)(x-i)),v=Ease((float)(z-j));
            return Mix(Mix(Hash(i,j,salt),Hash(i+1,j,salt),u),Mix(Hash(i,j+1,salt),Hash(i+1,j+1,salt),u),v);
        }
        static float Dist(double x,double z)=> (float)Sqrt(x*x+z*z);
        public struct Column
        {
            public float top,rough,warp,spawn;
            public double x,z;
        }
        public Column Landscape(int ix,int iz)
        {
            double x=ix*.5+.25,z=iz*.5+.25;
            float fine=Noise(x/3.8,z/3.8,seed+2)*.67f+Noise(x/1.5,z/1.5,seed+3)*.23f;
            float roll=Noise(x/19,z/19,seed+9);
            float ridge=1-Abs(Noise(x/85+roll*.17,z/85,seed));
            float top=11+Noise(x/133,z/133,seed+1)*12+ridge*ridge*ridge*28+roll*6+fine;
            return new Column{x=x,z=z,top=top,rough=fine,warp=roll*4+fine*.6f,
                spawn=Smooth((23-Dist(x-8,z-11))/12)};
        }
        public struct Stratum
        {
            public int index;
            public MeadowBasin.Section meadow;
            public float floor,roof,wall,above,below,pond,phase,lean,spire;
        }
        float Shaft(Column c,int layer)
        {
            int k=seed+layer*31;
            double x=c.x+c.warp*1.6,z=c.z-c.warp;
            int a=(int)Floor((x+52)/104),b=(int)Floor((z+52)/104);
            double dx=x-104*a-Hash(a,b,k+21)*29, dz=z-104*b-Hash(a,b,k+22)*29;
            float r=9+4*Hash(a,b,k+23);
            float d=Dist(dx*.77,dz)-r;
            if(layer==0)d=Min(d,Dist((c.x-14)*.74,c.z-34)-10);
            if(layer==1)d=Min(d,Dist(c.x+15,c.z-22)-7);
            return Max(d+c.rough*1.35f,layer<2?c.spawn*15-12:-12);
        }
        public Stratum Layer(Column c,int level)
        {
            int k=seed+level*87;
            double x=c.x+c.warp,z=c.z-c.warp*.53;
            float swell=Noise(x/36,z/36,k+5), bend=Noise(x/16,z/16,k+6);
            float rock=Noise(x/9,z/9,k+7);
            float h=-23-level*44;
            float flat=level==0?c.spawn:0;
            float floor=h-11+9*swell+4*bend+1.6f*rock+c.rough;
            float roof=h+12+6*Noise(x/24,z/24,k+8)+3*rock+c.rough;
            float wall=11+22*Noise(x/28,z/28,k+25)+8*bend+6*rock;
            floor=Mix(Clamp(floor,h-20,h+3),h-10.8f+c.rough*.72f+rock,flat);
            roof=Mix(Clamp(roof,h+3,h+19),h+15+rock*2,flat);
            wall=Mix(wall,22,flat);
            // Each lake has a closed raised rim. Water only wakes after a disturbance.
            double px=c.x-3,pz=c.z-23;
            int i=(int)Floor((px+42)/84),j=(int)Floor((pz+42)/84);
            bool first=level==0&&i==0&&j==0;
            float basin=Dist((px-i*84-(first?0:Hash(i,j,k+14)*16)+c.warp*.56)*.84,
                pz-j*84-(first?0:Hash(i,j,k+15)*16)+rock*1.4)+c.rough*1.25f;
            // Erosion leaves isolated fluted supports between the wider galleries.
            int sx=(int)Floor((x+18)/36),sz=(int)Floor((z+18)/36);
            float spire=Dist((x-sx*36-Hash(sx,sz,k+3)*9)*.83,z-sz*36-Hash(sx,sz,k+4)*10)
                -2-Hash(sx,sz,k+1)*2.5f;
            if(level==0){
                spire=Max(spire,12-Dist(c.x-8,c.z-10));
                spire=Min(spire,Min(Dist((c.x+4)*.88,c.z-17)-2.7f,Dist(c.x-19,(c.z-21)*.77)-3.5f));
                spire=Min(spire,Dist(c.x-4,c.z-31)-1.8f);
            }
            spire+=c.rough*.94f;
            float ribs=Smooth((3.9f-spire)*.22f);
            roof-=4*ribs+Max(0,rock)*2.6f;
            floor+=ribs*(2.8f+rock);
            float radius=first?7.8f:7+Hash(i,j,k+16)*4;
            float w=Smooth((radius+5-basin)/5);
            float pond=h-12;
            floor=Mix(floor,pond+Clamp((basin-radius)*.72f,-2.7f,1.75f),w);
            wall=Mix(wall,12,w);
            float above=Shaft(c,level),below=Shaft(c,level+1);
            if(w>0)below=Max(below,2+w*6);
            return new Stratum{index=level,floor=floor,roof=roof,wall=wall,above=above,below=below,spire=spire,
                meadow=level==0 && seed==MeadowBasin.Seed?MeadowBasin.Shape(c):default,
                pond=basin<radius?pond:float.MinValue,phase=bend*3+rock,lean=swell};
        }
        public static int Level(float y)=>Max(0,(int)Floor((-y-1)/44));
        // Positive values are solid. Gradients locate the true surface between samples.
        public static float Sample(in Column c,in Stratum s,float y,out bool water)
        {
            water=false;
            if(y>c.top+1)return -1;
            float t=y+23+s.index*44;
            float wav=1.2f*(float)Sin(y*.48f+s.phase)+.5f*(float)Sin(y*1.19f-s.phase);
            float wall=s.wall+c.rough*2+wav+s.lean*t*.32f-.018f*t*t;
            float pillar=s.spire-.0125f*t*t+.52f*wav+.09f*t*s.lean;
            float cavern=Min(Min(y-s.floor,s.roof-y),Min(wall,pillar));
            float ripple=wav*Clamp((22-Abs(t))*.2f,0,1);
            float up=Min(t+5,-s.above+ripple),down=Min(-t+5,-s.below+ripple);
            float d=Min(c.top-y,-Max(cavern,Max(up,down)));
            if(s.meadow.weight>0){
                d=Mix(d,MeadowBasin.Density(s.meadow,y,wav,c.top),s.meadow.weight);
                water=d<0 && y<MeadowBasin.Lake && s.meadow.bed<MeadowBasin.Lake && s.meadow.weight>=1 && s.meadow.rift>1;
                return d;
            }
            water=d<0 && y<s.pond;
            return d;
        }
        public Voxel Natural(Vector3Int p)
        {
            var c=Landscape(p.x,p.z);
            float y=p.y*.5f+.25f;
            var s=Layer(c,Level(y));
            float d=Sample(c,s,y,out bool water);
            if(MeadowBasin.Timber(s.meadow,y))return Voxel.Stone(Medium.Wood,false);
            if(d>=0)return Voxel.Stone(y>c.top-1.4f?Medium.Sand:Medium.Rock,false);
            return water?Voxel.Liquid(Medium.Water,1000):default;
        }
    }
}
