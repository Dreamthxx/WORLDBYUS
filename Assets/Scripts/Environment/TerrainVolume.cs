using UnityEngine;

namespace Boxsand.Environment
{
    public enum Substance : byte { Air, Foundation, Stone, Soil, Timber }

    public readonly struct MaterialRule
    {
        public readonly int strength, resistance;
        public readonly bool flammable;
        public MaterialRule(int hp,int armor,bool burns=false)
        {
            strength=hp; resistance=armor; flammable=burns;
        }
    }

    public struct Cell
    {
        public Substance kind;
        public byte health, exposed;
        public bool built;
        public sbyte combustion;
        public bool Solid => kind!=Substance.Air;
        public MaterialRule Rule
        {
            get
            {
                if(kind is Substance.Air or Substance.Foundation)return new MaterialRule(255,255);
                ref readonly var rule=ref MatterRules.Get(MatterRules.Kind(kind));
                return new MaterialRule(rule.strength,rule.resistance,combustion>0 || combustion==0 && rule.fuel>0);
            }
        }
        public Cell(Substance type)
        {
            kind=type; exposed=0; built=false; combustion=0;
            health=0;
            health=(byte)Rule.strength;
        }
    }

    // Sample positions are cell centres. A one-cell halo permits the same edge
    // and corner accesses at the outer boundary as at interior chunk seams.
    public sealed class TerrainVolume
    {
        public const int Edge=16, Across=9, Height=2, Width=Edge*Across, Top=Height*Edge;
        public const int Floor=12, Row=Width+2, SliceStride=Row*(Top+2);
        public const float Size=.2f;
        public static readonly Vector3 Origin=new(-Width*.5f*Size,-Floor*Size,-Width*.5f*Size);
        public static readonly int[] Steps={1,Row,SliceStride};
        public readonly Cell[] cells=new Cell[Row*SliceStride];
        public static int Index(int x,int y,int z) => x+1+(y+1)*Row+(z+1)*SliceStride;
        public static Vector3Int Coords(int index) => new(index%Row-1,index/Row%(Top+2)-1,index/SliceStride-1);
        public static Vector3 Center(Vector3Int c) => Origin+((Vector3)c+Vector3.one*.5f)*Size;
        public static int Chunk(int x,int y,int z) => x+Across*(y+Height*z);
        public static Vector3Int Base(int id) => new Vector3Int(id%Across,id/Across%Height,id/(Across*Height))*Edge;

        public TerrainVolume()
        {
            for(int z=0;z<Width;z++)
            for(int x=0;x<Width;x++)
            {
                float u=(x+.5f-Width/2)*Size, v=(z+.5f-Width/2)*Size;
                bool safe=u*u+v*v>12.65f*12.65f || v>9 && Mathf.Abs(u)<3;
                for(int y=0;y<Floor;y++)
                    cells[Index(x,y,z)]=new Cell(safe||y<2 ? Substance.Foundation :
                        y>=Floor-2 ? Substance.Stone : Substance.Soil);
            }
            // Breakable masonry, side returns, and timber ignition tests.
            Wall(-4.6f,4.6f,3,4.2f,3.8f,Substance.Stone);
            for(int s=-1;s<=1;s+=2)
            {
                Wall(s*7-.5f,s*7+.5f,-3,5.4f,2.8f,Substance.Stone);
                Wall(s*4-.6f,s*4+.6f,-1,.2f,2.4f,Substance.Timber);
                Wall(s*4-.6f,s*4+.6f,-2.2f,-1,1.2f,Substance.Timber);
                Wall(s*6-.8f,s*6+.8f,7,8,2,Substance.Timber);
            }
        }

        void Wall(float left,float right,float near,float far,float height,Substance kind)
        {
            int ix=Mathf.RoundToInt((left-Origin.x)/Size), iz=Mathf.RoundToInt((near-Origin.z)/Size);
            int endX=Mathf.RoundToInt((right-Origin.x)/Size),endZ=Mathf.RoundToInt((far-Origin.z)/Size);
            int h=Floor+Mathf.RoundToInt(height/Size);
            for(int z=iz;z<endZ;z++)
            for(int y=Floor;y<h;y++)
            for(int x=ix;x<endX;x++) cells[Index(x,y,z)]=new Cell(kind);
        }
    }
}
