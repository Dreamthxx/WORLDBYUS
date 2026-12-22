using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    // Optional bench at the centre of sector 02. Uses the same breakable stone
    // and finite water volumes as spells. Never overwrites a user's experiment.
    public sealed partial class VoxelTerrain
    {
        public bool FillTank(Vector3 player)
        {
            if(changed.Count>0 || surface.Count>0 || Pending>0 || Mathf.Abs(player.x)<3.3f && Mathf.Abs(player.z)<2.5f)return false;
            const int half=Width/2;
            Vector3Int lo=new(half-14,Floor,half-10),hi=new(half+13,Floor+8,half+9);
            for(int z=lo.z;z<=hi.z;z++)
            for(int y=lo.y;y<=hi.y;y++)
            for(int x=lo.x;x<=hi.x;x++)
            {
                if(x>=lo.x+3 && x<=hi.x-3 && z>=lo.z+3 && z<=hi.z-3)continue;
                int i=Index(x,y,z);
                TrackChange(i);
                terrain.cells[i]=new Cell(Substance.Stone){built=true};
            }
            Mark(lo,hi);
            surface.FillVolume(lo+new Vector3Int(3,0,3),hi-new Vector3Int(3,2,3));
            return true;
        }
    }
    public sealed partial class ElementSurface
    {
        internal void FillVolume(Vector3Int lo,Vector3Int hi)
        {
            var waterSite=Create(Medium.Water,18);
            for(int z=lo.z;z<=hi.z;z++)
            for(int y=lo.y;y<=hi.y;y++)
            for(int x=lo.x;x<=hi.x;x++)Add(Index(x,y,z),waterSite,Capacity);
        }
    }
}
