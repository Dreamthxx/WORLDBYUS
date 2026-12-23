using System;
using Boxsand.Magic;
using UnityEngine;
using static System.Math;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    // Integer cell coordinates are authoritative. Unity transforms are relative to Anchor.
    internal static class Grid
    {
        public const int N=32,Units=2;
        public const float Step=1f/Units;
        public static Vector3Int Cell(Vector3 local)=>Vector3Int.FloorToInt(local*Units);
        public static Vector3 Center(Vector3Int p)=>((Vector3)p+Vector3.one*.5f)*Step;
        public static Vector3Int Chunk(Vector3Int p)=>new(p.x>>5,p.y>>5,p.z>>5);
        public static readonly Vector3Int[] Faces={Vector3Int.down,Vector3Int.up,Vector3Int.left,Vector3Int.right,Vector3Int.back,Vector3Int.forward};
    }

    internal enum DepthZone { Surface, Cave, Underworld, Crystal, Volcanic }

    // Geological layers keep their own seeds. A zone spans several of them.
    internal static class DepthBands
    {
        internal const int Height=44, FirstCeiling=3;
        const int WorldStart=1+3, CrystalStart=WorldStart+4, VolcanoStart=CrystalStart+3;
        internal static int Ceiling(int level)=>FirstCeiling-(level-1)*Height;
        internal static int Centre(int level)=>Ceiling(level)-Height/2;
        internal static DepthZone OfLevel(int level)=>level switch {
            <=0=>DepthZone.Surface,
            <WorldStart=>DepthZone.Cave,
            <CrystalStart=>DepthZone.Underworld,
            <VolcanoStart=>DepthZone.Crystal,
            _=>DepthZone.Volcanic
        };
        internal static DepthZone At(float y)=>OfLevel(Geology.Level(y));
        internal static string Name(this DepthZone zone)=>zone switch {
            DepthZone.Surface=>"지상",DepthZone.Cave=>"지하 동굴",
            DepthZone.Underworld=>"지하 세계",DepthZone.Crystal=>"수정 동굴",
            DepthZone.Volcanic=>"화산 지대",_=>throw new ArgumentOutOfRangeException(nameof(zone))
        };
        internal static readonly Vector4 Boundaries=new(Ceiling(WorldStart),Ceiling(CrystalStart),Ceiling(VolcanoStart),0);
    }

    // Seeded, continuous fields sampled on worker threads and by the physics solver.
    // The layer above and below a bed use the same fault to cut a continuous shaft.
    internal sealed partial class Geology
    {
        internal readonly int Seed;
        internal readonly bool authoredStart,settlements,climate,subsurface,anchoredCaves;
        readonly bool shapedCaves;
        internal readonly Outposts sites;
        // Thread-local direct-mapped cache bounds memory when travelling indefinitely.
        [ThreadStatic] static Valley[] regions;
        [ThreadStatic] static int regionSeed;
        [ThreadStatic] static bool regionStart,regionClimate;
        internal Geology(int seed=MeadowBasin.Seed,bool legacy=false,bool shapedCaves=true,bool landmarks=true,bool settlements=true,bool climate=true,bool subsurface=true,bool anchoredCaves=true)
        {
            Seed=seed;this.climate=climate&&settlements&&landmarks&&shapedCaves&&!legacy;
            this.subsurface=subsurface&&this.climate;
            this.anchoredCaves=anchoredCaves&&this.subsurface;
            authoredStart=legacy||(!this.climate&&seed==MeadowBasin.Seed);
            this.shapedCaves=shapedCaves&&!legacy;
            this.settlements=settlements&&landmarks&&this.shapedCaves;
            if(landmarks&&this.shapedCaves)sites=new Outposts(this);
        }
        internal Valley Region(int x,int z)
        {
            if(regions==null||regionSeed!=Seed||regionStart!=authoredStart||regionClimate!=climate){regionClimate=climate;regions=new Valley[16];regionSeed=Seed;regionStart=authoredStart;}
            int slot=(x&3)+4*(z&3);
            var region=regions[slot];
            if(region==null||region.x!=x||region.z!=z)regions[slot]=region=new Valley(this,x,z);
            return region;
        }
        internal Valley At(double x,double z)=>Region((int)Floor((x+64)/Valley.Span),(int)Floor((z+48)/Valley.Span));
        internal Valley At(Vector3Int cell)=>At(cell.x*(double)Step,cell.z*(double)Step);
        internal Valley.CrownSite[] Home=>Region(0,0).grove;
        internal static float Hash(int x,int z,int salt)
        {
            unchecked
            {
                uint h=(uint)x*0x9e3779b1u+(uint)z*0x85ebca77u+(uint)salt*0xc2b2ae3du;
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
            public float top,rough,warp;
            public double x,z;
        }
        public Column Landscape(int ix,int iz)
        {
            double x=(ix+.5)*Step,z=(iz+.5)*Step;
            float fine=Noise(x/3.8,z/3.8,Seed+2)*.67f+Noise(x/1.5,z/1.5,Seed+3)*.23f;
            float roll=Noise(x/19,z/19,Seed+9);
            float ridge=1-Abs(Noise(x/85+roll*.17,z/85,Seed));
            float top=20+Noise(x/133,z/133,Seed+1)*5+ridge*ridge*ridge*14+roll*5+fine;
            return new Column{x=x,z=z,top=top,rough=fine,warp=roll*4+fine*.6f};
        }
        public struct Stratum
        {
            public int index;
            public MeadowBasin.Section meadow;
            internal CaveField cave;
            internal bool anchored;
            public float floor,roof,wall,above,below,pond,phase,lean,spire;
        }
        float Shaft(Column c,int layer)
        {
            if(layer==1){
                var basin=climate?SurfaceField(c):At(c.x,c.z).Shape(c);
                return basin.weight>=.99f?basin.rift:12;
            }
            int k=Seed+layer*31;
            double x=c.x+c.warp*1.6,z=c.z-c.warp;
            int a=(int)Floor((x+52)/104),b=(int)Floor((z+52)/104);
            double dx=x-104*a-Hash(a,b,k+21)*29, dz=z-104*b-Hash(a,b,k+22)*29;
            float r=9+4*Hash(a,b,k+23);
            float d=Dist(dx*.77,dz)-r;
            return Max(d+c.rough*1.35f,-12);
        }
        // A single candidate per 224 m square. The blend dies out before
        // the cell edge, so neighbours never need to agree on load order.
        internal const int ChamberSpan=224;
        internal readonly struct Chamber
        {
            internal readonly double x,z;
            internal readonly float length,width,cos,sin;
            internal Chamber(int ix,int iz,int key,bool broad)
            {
                x=ix*ChamberSpan+Hash(ix,iz,key+52)*28;
                z=iz*ChamberSpan+Hash(ix,iz,key+53)*28;
                length=(broad?60:51)+Hash(ix,iz,key+54)*7;
                width=(broad?41:34)+Hash(ix,iz,key+55)*5;
                float angle=Hash(ix,iz,key+56)*3.14f;
                cos=(float)Cos(angle);sin=(float)Sin(angle);
            }
            internal float Weight(in Column c,float bend,float rock)
            {
                float dx=(float)(c.x-x),dz=(float)(c.z-z);
                float u=(dx*cos+dz*sin+c.warp*.47f)/length;
                float v=(dz*cos-dx*sin+c.warp*.68f)/width;
                float r=u*u+v*v;
                // Noisy rim around a continuous, column-free central span.
                return Smooth((1.16f-r+.16f*bend+.07f*rock)/.76f);
            }
        }
        internal bool TryChamber(int ix,int iz,int level,out Chamber room)
        {
            int key=unchecked(Seed+level*87);
            bool broad=DepthBands.OfLevel(level)==DepthZone.Underworld;
            if(!shapedCaves||level<1||Hash(ix,iz,key+51)>(broad?.30f:-.18f)){
                room=default;return false;
            }
            room=new Chamber(ix,iz,key,broad);return true;
        }

        public Stratum Layer(Column c,int level)
        {
            if(level==0&&climate){
                var surface=At(c.x,c.z).Shape(c);
                return new Stratum{index=0,meadow=surface,floor=surface.bed,phase=c.warp};
            }
            int k=Seed+level*87;
            double x=c.x+c.warp,z=c.z-c.warp*.53;
            float bend=Noise(x/16,z/16,k+6);
            float rock=Noise(x/9,z/9,k+7);
            if(level==0){
                var region=At(c.x,c.z);
                var meadow=region.Shape(c);
                float height=Mix(c.top,meadow.bed,meadow.weight);
                // Open saddles cut through the ridge between watersheds.
                float pass=region.Passage(c);
                if(meadow.trunkRadius<=0)
                    height=Mix(height,Min(height,16.6f+c.rough),Smooth((pass+3)/6));
                return new Stratum{index=0,meadow=meadow,floor=height,phase=bend*3+rock};
            }
            float h=DepthBands.Centre(level);
            float swell=Noise(x/36,z/36,k+5);
            float floor=h-11+9*swell+4*bend+1.6f*rock+c.rough;
            float roof=h+12+6*Noise(x/24,z/24,k+8)+3*rock+c.rough;
            float wall=11+22*Noise(x/28,z/28,k+25)+8*bend+6*rock;
            floor=Clamp(floor,h-20,h+3);
            roof=Clamp(roof,h+3,h+19);
            // Each lake has a closed raised rim. Water only wakes after a disturbance.
            double px=c.x-3,pz=c.z-23;
            int i=(int)Floor((px+42)/84),j=(int)Floor((pz+42)/84);
            float basin=Dist((px-i*84-Hash(i,j,k+14)*16+c.warp*.56)*.84,
                pz-j*84-Hash(i,j,k+15)*16+rock*1.4)+c.rough*1.25f;
            // Erosion leaves isolated fluted supports between the wider galleries.
            int sx=(int)Floor((x+18)/36),sz=(int)Floor((z+18)/36);
            float spire=Dist((x-sx*36-Hash(sx,sz,k+3)*9)*.83,z-sz*36-Hash(sx,sz,k+4)*10)
                -2-Hash(sx,sz,k+1)*2.5f;
            spire+=c.rough*.94f;
            float ribs=Smooth((3.9f-spire)*.22f);
            roof-=4*ribs+Max(0,rock)*2.6f;
            floor+=ribs*(2.8f+rock);
            // Modify the interior only. Both sides of every layer boundary
            // still use the same shaft and the same solid cap.
            float radius=7+Hash(i,j,k+16)*4;
            var surfaceAbove=subsurface&&level==1?SurfaceField(c):default;
            float above=subsurface&&level==1?surfaceAbove.rift:Shaft(c,level);
            CaveField cave=default;
            if(shapedCaves){
                switch(DepthBands.OfLevel(level)){
                    case DepthZone.Underworld:
                        // High vaults, broad valley floors and longer shorelines.
                        floor=Mix(floor,h-13+3*swell,.46f);
                        roof=Min(h+19,roof+5);
                        wall+=10;spire+=1.2f;radius+=4;
                        break;
                    case DepthZone.Crystal:
                        // A second, closer set of angled, six-sided rock columns.
                        int a=(int)Floor((x+9)/18),b=(int)Floor((z+9)/18);
                        float dx=Abs((float)(x-18*a)-Hash(a,b,k+41)*5);
                        float dz=Abs((float)(z-18*b)-Hash(a,b,k+42)*5);
                        float prism=Max(dx,.5f*dx+.8660254f*dz)-1.3f-Hash(a,b,k+43)*.85f;
                        spire=Min(spire,prism);
                        roof=Max(h+4,roof-2*ribs);
                        break;
                    case DepthZone.Volcanic:
                        // Broken basalt shelves and narrow channels.
                        float shelf=(floor-h+rock)/3;
                        float step=(float)Floor(shelf);
                        float ledge=step+Smooth((shelf-step-.35f)/.30f);
                        floor=Clamp(h+3*ledge+c.rough*.5f,h-20,h+1);
                        roof=Max(h+5,roof-3);
                        wall+=3*bend;radius*=.64f;
                        break;
                }
                if(subsurface){
                    double cx=3+i*84+Hash(i,j,k+14)*16,cz=23+j*84+Hash(i,j,k+15)*16;
                    cave=Erode(c,level,above,surfaceAbove,cx,cz,basin,rock,bend,
                        ref floor,ref roof,ref wall,ref spire,ref radius);
                }
                int ix=(int)Floor(c.x/ChamberSpan+.5),iz=(int)Floor(c.z/ChamberSpan+.5);
                if(TryChamber(ix,iz,level,out var room)){
                    float open=room.Weight(c,bend,rock);
                    if(open>0){
                        // Enlarge only the void. Keep the lake beds, rims and
                        // connecting shafts below on their original coordinates.
                        float dome=Min(h+19,h+14.8f+3*open+1.3f*bend+.8f*rock);
                        float bed=Max(h-19,h-14.6f+2*swell+1.35f*bend+rock+.6f*c.rough);
                        floor=Mix(floor,Min(floor,bed),open);
                        roof=Mix(roof,Max(roof,dome),open);
                        wall=Mix(wall,Max(wall,18),open);
                        // Leave buttresses near the mouth as a scale cue.
                        float core=Smooth((open-.61f)/.35f);
                        spire=Mix(spire,Max(spire,12),core);
                        float lip=4*open*(1-open);
                        floor+=lip*(2.4f+2.1f*rock);
                        roof-=lip*(1.9f+1.4f*bend);
                    }
                }
            }
            float w=Smooth((radius+5-basin)/5);
            float pond=h-12;
            floor=Mix(floor,pond+Clamp((basin-radius)*.72f,-2.7f,1.75f),w);
            wall=Mix(wall,12,w);
            float below=Shaft(c,level+1);
            if(w>0)below=Max(below,2+w*6);
            return new Stratum{index=level,cave=cave,anchored=anchoredCaves,floor=floor,roof=roof,wall=wall,above=above,below=below,spire=spire,
                pond=basin<radius?pond:float.MinValue,phase=bend*3+rock,lean=swell};
        }
        public static int Level(float y)=>Max(0,1+(int)Floor((DepthBands.FirstCeiling-(double)y)/DepthBands.Height));
        // Positive values are solid. Gradients locate the true surface between samples.
        public static float Sample(in Column c,in Stratum s,float y,out bool water)
        {
            water=false;
            if(y>48&&!s.meadow.climate)return -1;
            float t=y-DepthBands.Centre(s.index);
            float wav=1.2f*(float)Sin((y-48)*.48f+s.phase)+.5f*(float)Sin((y-48)*1.19f-s.phase);
            if(s.index==0){
                float value=MeadowBasin.Surface(s.meadow,y,wav,s.floor);
                water=value<0 && y<MeadowBasin.Lake && s.meadow.weight>.99f &&
                    s.floor<MeadowBasin.Lake && s.meadow.rift>1;
                return value;
            }
            float wall,pillar,up,down;
            if(s.anchored){
                // Warp height, never the sign of the rock thickness. q increases
                // with y (0.55 * (1.2 * .48 + .5 * 1.19) < 1). Both parabolas
                // therefore have a single open interval along a vertical line.
                float q=t+.55f*wav;
                wall=s.wall+c.rough*2+.14f*s.lean*q-.018f*q*q;
                pillar=s.spire+.09f*s.lean*q-.0125f*q*q;
                // Both widest points are within 5 m of the centre. Each shaft
                // reaches past them, flaring inward from its shared bed boundary.
                up=Min(t+6,-s.above+Clamp((22-t)*.04f,0,.64f));
                down=Min(6-t,-s.below+Clamp((22+t)*.04f,0,.64f));
            }else{
                // Saved tunnels and site foundations depend on the original field.
                wall=s.wall+c.rough*2+wav+s.lean*t*.32f-.018f*t*t;
                pillar=s.spire-.0125f*t*t+.52f*wav+.09f*t*s.lean;
                float ripple=wav*Clamp((22-Abs(t))*.2f,0,1);
                up=Min(t+5,-s.above+ripple);down=Min(-t+5,-s.below+ripple);
            }
            float cavern=Min(Min(y-s.floor,s.roof-y),Min(wall,pillar));
            float d=Min(c.top-y,-Max(cavern,Max(up,down)));
            water=d<0 && y<s.pond;
            return d;
        }
        internal static Medium Rock(in Stratum s,float y)=>
            s.index==0 && s.meadow.weight<.1f && y>s.floor-1.4f ? Medium.Sand:Medium.Rock;
        internal bool Molten(in Stratum s)=>subsurface?s.cave.lava:sites!=null&&DepthBands.OfLevel(s.index)==DepthZone.Volcanic;
        public Voxel Natural(Vector3Int p)
        {
            if(sites!=null&&sites.At(p,Level((p.y+.5f)*Step)).blocks.TryGetValue(p,out var part))
                return Outpost.Cell(part);
            return Terrain(p);
        }
        internal Voxel Terrain(Vector3Int p)
        {
            var c=Landscape(p.x,p.z);
            float y=(p.y+.5f)*Step;
            var s=Layer(c,Level(y));
            float d=Sample(c,s,y,out bool water);
            Voxel value;
            if(MeadowBasin.Timber(s.meadow,y))value=Voxel.Stone(Medium.Wood,false);
            else if(d>=0)value=Voxel.Stone(Rock(s,y),false);
            else if(water)value=Voxel.Liquid(Molten(s)?Medium.Lava:Medium.Water,1000);
            else return default;
            if(s.meadow.climate){
                float air=Air(s.meadow,y);
                value.heat=(short)Round(value.Fluid?Mix(air,14,.43f):air);
            }
            if(subsurface&&s.index>0){
                value.heat=(short)Round(value.Fluid?s.cave.waterTemp:s.cave.Temperature(y));
                if(value.Solid)value.health=(short)Round(value.health*(.68f+.68f*s.cave.hardness));
            }
            return value;
        }
    }
}
