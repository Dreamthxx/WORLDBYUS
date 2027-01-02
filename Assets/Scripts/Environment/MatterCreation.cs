using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    // Added cells share damage, meshing and reset with the original terrain.
    public sealed partial class VoxelTerrain : ITerrainCells
    {
        float ITerrainCells.Pitch=>Size;
        float ITerrainCells.Datum=>0;
        (Medium? material,bool solid,bool unsafeCell) ITerrainCells.ReadCell(Vector3 at){
            var p=Vector3Int.FloorToInt((at-TerrainVolume.Origin)/Size);
            if((uint)p.x>=Width||(uint)p.z>=Width||p.y<0)return (null,false,true);
            if(p.y>=Top)return (null,false,false);
            var cell=terrain.cells[Index(p.x,p.y,p.z)];
            if(cell.Solid)return (MatterRules.Kind(cell.kind),true,false);
            var m=surface.SampleAt(at);
            return (m?.kind,false,m.HasValue);
        }
        bool ITerrainCells.WriteCell(Vector3 at,Medium? fill){
            var p=Vector3Int.FloorToInt((at-TerrainVolume.Origin)/Size);
            if(p.y<2||p.y>=Top||p.x<2||p.x>=Width-2||p.z<2||p.z>=Width-2||
                at.x*at.x+at.z*at.z>12.45f*12.45f||at.z>9&&Mathf.Abs(at.x)<3)return false;
            int i=Index(p.x,p.y,p.z);
            if(terrain.cells[i].kind==Substance.Foundation||InTransit(i))return false;
            if(fill.HasValue){
                TrackChange(i);
                terrain.cells[i]=new Cell(fill.Value==Medium.Wood?Substance.Timber:Substance.Stone){built=true};
            }else BreakCell(i);
            topologyChanged=true;
            Mark(p,p);
            return true;
        }
        [SerializeField] ElementSurface surface;
        public ElementSurface Surface => surface;

        public Vector3 GroundPoint(Vector3 at,Vector3 direction)
        {
            var horizontal=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            // For wall hits, walk a short distance back towards the caster to find clear ground.
            for(int n=0;n<6;n++)
            {
                Vector3 p=at-horizontal*(Size*n);
                Vector3Int q=Vector3Int.FloorToInt((p-TerrainVolume.Origin)/Size);
                if(q.x<1||q.z<1||q.x>=Width-1||q.z>=Width-1)continue;
                int y=Mathf.Clamp(q.y+1,2,Top-1);
                int limit=Mathf.Min(y+6,Top-1);
                while(y<limit&&terrain.cells[Index(q.x,y,q.z)].Solid)y++;
                if(terrain.cells[Index(q.x,y,q.z)].Solid)continue;
                while(y>2&&!terrain.cells[Index(q.x,y-1,q.z)].Solid)y--;
                p.y=(y-Floor)*Size;
                return p;
            }
            return at;
        }

        public bool Construct(Inscription spec,Vector3 at,Vector3 forward,Vector3 player)
        {
            if(budget>=12)return false;
            int half=Mathf.RoundToInt(Mathf.Clamp(spec.radius,.6f,4)/Size);
            int tall=Mathf.RoundToInt(Mathf.Clamp(spec.height,.4f,3.8f)/Size);
            int y0=Mathf.RoundToInt(at.y/Size)+Floor;
            if(y0<2 || y0+tall>Top-1)return false;
            int cx=Mathf.RoundToInt((at.x-TerrainVolume.Origin.x)/Size);
            int cz=Mathf.RoundToInt((at.z-TerrainVolume.Origin.z)/Size);
            bool across=Mathf.Abs(forward.z)>=Mathf.Abs(forward.x);
            int dx=across ? half : 2,dz=across ? 2 : half;
            if(spec.structure==Structure.Platform)dx=dz=half;
            if(spec.structure==Structure.Pillar)dx=dz=Mathf.Max(2,half/2);
            var lo=new Vector3Int(cx-dx,y0,cz-dz);
            var hi=new Vector3Int(cx+dx-1,y0+tall-1,cz+dz-1);
            Vector3 a=Center(lo)-Vector3.one*.1f,b=Center(hi)+Vector3.one*.1f;
            if(lo.x<2 || lo.z<2 || hi.x>=Width-2 || hi.z>=Width-2 ||
                new Vector2(Mathf.Max(Mathf.Abs(a.x),Mathf.Abs(b.x)),Mathf.Max(Mathf.Abs(a.z),Mathf.Abs(b.z))).magnitude>12.45f ||
                b.z>9 && a.x<3 && b.x>-3)return false;
            if(player.x>a.x-.55f&&player.x<b.x+.55f&&player.z>a.z-.55f&&player.z<b.z+.55f
                &&player.y<b.y+.1f&&player.y+1.95f>a.y)return false;

            bool support=false;
            for(int z=lo.z;z<=hi.z;z++)
            for(int x=lo.x;x<=hi.x;x++)
                if(terrain.cells[Index(x,y0-1,z)].Solid)support=true;
            if(!support)return false;
            var kind=spec.structure==Structure.TimberWall ? Substance.Timber : Substance.Stone;
            int built=0;
            for(int z=lo.z;z<=hi.z;z++)
            for(int y=y0;y<=hi.y;y++)
            for(int x=lo.x;x<=hi.x;x++)
            {
                int i=Index(x,y,z);
                if(terrain.cells[i].Solid || InTransit(i))continue;
                TrackChange(i);
                terrain.cells[i]=new Cell(kind){built=true};
                built++;
            }
            if(built==0)return false;
            topologyChanged=true;
            budget+=4;
            Mark(lo,hi);
            return true;
        }

        public void ApplyFire(Vector3 at,float radius,int temperature=500)
        {
            surface.Heat(at,radius,temperature);
            Vector3Int mid=Vector3Int.FloorToInt((at-TerrainVolume.Origin)/Size);
            int size=Mathf.Clamp(Mathf.CeilToInt(radius/Size),1,5);
            for(int z=Mathf.Max(0,mid.z-size);z<=Mathf.Min(Width-1,mid.z+size);z++)
            for(int y=Mathf.Max(0,mid.y-size);y<=Mathf.Min(Top-1,mid.y+size);y++)
            for(int x=Mathf.Max(0,mid.x-size);x<=Mathf.Min(Width-1,mid.x+size);x++)
            {
                int i=Index(x,y,z);
                if(terrain.cells[i].Rule.flammable && (at-Center(new Vector3Int(x,y,z))).sqrMagnitude<radius*radius)
                    fire.Ignite(i);
            }
        }
    }
}
