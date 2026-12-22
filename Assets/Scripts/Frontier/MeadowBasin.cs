using System;
using static System.Math;

namespace Boxsand.Frontier
{
    // One authored watershed, feathered into the first procedural stratum.
    // Only the cross section is specified. Rock, water and breaches use the normal voxel store.
    internal static class MeadowBasin
    {
        internal const int Seed=87421;
        internal const float Lake=-34.5f;
        internal struct Section
        {
            public float weight,bed,ceiling,cliff,arch,light,rift,cut;
            public float trunkRadius,treeHeight;
        }
        internal readonly struct Tree
        {
            internal readonly float x,z,size;
            public Tree(float x,float z,float size){this.x=x;this.z=z;this.size=size;}
        }
        // Stands on the dry shoulders. Trunks occupy the same cells that burn and break.
        internal static readonly Tree[] Stand={
            new(3,10,1.03f),new(15,12,1.1f),new(19,18,.86f),new(15,26,1.03f),
            new(-8,14,1.28f),new(-7,19,.84f),new(-7,28,.83f),new(-4,32,.94f),
            new(16,33,.8f),new(-4,44,1.15f),new(13,42,1.35f),new(20,38,1.15f),
            new(-14,7,1.11f),new(-7,5,.64f),new(0,-4,1.43f),new(15,-6,.88f),
            new(8,45,.94f),new(10,40,1.27f)
        };
        static float Ramp(double v)
        {
            float t=Clamp((float)v,0,1);
            return t*t*(3-2*t);
        }
        static float Mix(float a,float b,float t)=>a+t*(b-a);
        static float Sq(float n)=>n*n;
        static float Len(float x,float z)=>(float)Sqrt(x*x+z*z);
        // Eroded shoulder above the right bank is the walkable route.
        internal static float Trail(float z)=>8.2f+4.4f*(float)Sin((z-8)*.131f)+1.5f*(float)Sin((z-8)*.259f);
        internal static Section Shape(in Geology.Column c)
        {
            float x=(float)c.x,z=(float)c.z;
            float weight=Ramp((51-Abs(x-6))/11)*Ramp((60-Abs(z-20))/13);
            if(weight<=0)return default;
            float q=c.rough,warp=c.warp;
            float lake=Len((x-2.1f+.33f*warp)*1.25f,(z-24)*.89f)-8.8f;
            float channel=Abs(x-1.4f-4.6f*(float)Sin((z-24)*.153f)-.32f*warp)-1.95f;
            float bank=Max(Min(lake,channel),Max(-z-12,z-55))+.48f*q;
            float shelf=Ramp((z-8)/13f);
            float roll=1.9f+.39f*warp+q*.45f+1.2f*(float)Sin(.24*x+.078*z);
            float crest=Mix(-30.1f+warp*.15f+q*.31f,-34+roll,shelf);
            float descent=Mix(-30.1f,-33.4f,shelf)+.65f*Ramp((z-30)/10);
            float path=Ramp((3.3f-Abs(x-Trail(z)))/2.1f);
            crest=Mix(crest,descent+q*.18f,path);
            float bed=Mix(Lake+Clamp(bank*.58f,-2.15f,.75f),Max(Lake+.46f,crest),Ramp(bank/4.3));
            // The stream closes on a sill at each end, leaving finite, drainable water.
            float side=x-5.4f+3.8f*(float)Sin(.11*z)+.35f*warp;
            float width=17+3.2f*(float)Sin(.235*z-1.2)+1.4f*(float)Sin(.45*z);
            float ledge=Abs(side)-width+q*.8f;
            bed+=Ramp((ledge+6)/2.7)*1.9f+Ramp((ledge+2)/1.25)*3.15f+Ramp((ledge-2)/2.4)*4.7f;
            float ceiling=-8.4f-5*Ramp((Abs(side)-4)/13)-2.3f*(float)Cos(z*.28)+q+warp*.43f;
            float arch=Max(Abs(z-35.7f+.18f*side+.45f*warp)-2.8f,Abs(side)-20);
            float aperture=Len((x-6.5f)*.73f,z-23.5f)-9+q+.29f*warp;
            float rift=Len(x+15,z-22)-6+q;
            float trunk=0,height=0;
            foreach(var t in Stand){
                if(Abs(t.x-x)>1.5f||Abs(t.z-z)>1.5f)continue;
                float radius=.56f*t.size-Len(t.x-x,t.z-z);
                if(radius>0){trunk=radius;height=t.size*4.6f;}
            }
            return new Section{weight=weight,bed=bed,ceiling=ceiling,cliff=6-ledge,arch=arch,trunkRadius=trunk,treeHeight=height,
                cut=Sq((side-1)*.094f),light=aperture,rift=rift};
        }
        // A single top voxel owns the branches, including at a chunk boundary.
        internal static UnityEngine.Vector3Int Tip(Geology map,int index)
        {
            var tree=Stand[index];
            int x=(int)(tree.x*2),z=(int)(tree.z*2);
            var section=Shape(map.Landscape(x,z));
            return new UnityEngine.Vector3Int(x,(int)Ceiling((section.bed+section.treeHeight)*2-.5f)-1,z);
        }
        internal static bool Timber(in Section s,float y)=>s.trunkRadius>0 && s.rift>.95f && s.bed>Lake && y>s.bed && y<s.bed+s.treeHeight;
        internal static float Density(in Section s,float y,float wav,float top)
        {
            float h=y-Lake;
            float bank=s.cliff+wav*.74f+.48f*(float)Sin(h*1.47f);
            float hall=Min(Min(y-s.bed,s.ceiling-y),bank);
            float underside=h-10.3f+5.8f*s.cut+wav*.47f;
            float bridge=Min(Min(underside,13.9f-h+wav),-s.arch+wav*.56f);
            hall=Min(hall,-bridge);
            hall=Max(hall,Min(h-13,-s.light+.7f*wav));
            hall=Max(hall,Min(-h+7,-s.rift+.5f*wav));
            if(Timber(s,y))hall=Min(hall,-s.trunkRadius);
            return Min(top-y,-hall);
        }
    }
}
