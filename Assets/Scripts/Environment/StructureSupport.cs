using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    // Only check neighbours of newly removed supports. Face-connected masonry
    // and timber can bridge gaps as long as a path to a foundation remains.
    public sealed partial class VoxelTerrain
    {
        readonly List<int> breaks=new();
        readonly List<int> island=new();
        readonly BitArray checkedCells=new(Row*SliceStride);
        int nextBreak,nextSide,front;
        bool topologyChanged,anchored;
        public int Collapsed { get; private set; }

        void LostSupport(int i)
        {
            breaks.Add(i);
            topologyChanged=true;
        }

        void RestartSearch()
        {
            nextBreak=nextSide=front=0;
            topologyChanged=anchored=false;
            checkedCells.SetAll(false);
            island.Clear();
        }

        void Visit(int index)
        {
            if(!terrain.cells[index].Solid)return;
            // The bed itself can be undercut. Stop the flood at an intact
            // vertical path to the foundation, including below-ground tunnels.
            if(terrain.cells[index].kind==Substance.Foundation){anchored=true;return;}
            if(index/Row%(Top+2)<=Floor)
            {
                for(int j=index-Row;terrain.cells[j].Solid;j-=Row)
                    if(terrain.cells[j].kind==Substance.Foundation){anchored=true;return;}
            }
            if(checkedCells[index])return;
            checkedCells[index]=true;
            island.Add(index);
        }

        void CheckSupports()
        {
            if(breaks.Count==0)return;
            if(topologyChanged)RestartSearch();
            int work=4800;
            while(work>0)
            {
                if(front<island.Count)
                {
                    int i=island[front++];
                    foreach(int delta in Steps){Visit(i+delta);Visit(i-delta);}
                    work--;
                    continue;
                }
                if(island.Count>0)
                {
                    if(!anchored)
                    {
                        if(!CanDetach(island.Count))return;
                        Crumble();
                    }
                    island.Clear();
                    front=0;
                }
                if(nextBreak>=breaks.Count)
                {
                    breaks.Clear();
                    return;
                }
                anchored=false;
                Visit(breaks[nextBreak]+Steps[nextSide/2]*(nextSide%2==0?1:-1));
                if(++nextSide==6){nextSide=0;nextBreak++;}
                work--;
            }
        }

        void Crumble()
        {
            var lo=Coords(island[0]);
            var hi=lo;
            foreach(int i in island)
            {
                var p=Coords(i);
                lo=Vector3Int.Min(lo,p);
                hi=Vector3Int.Max(hi,p);
            }
            Detach(island,lo,hi);
            Collapsed+=island.Count;
            Mark(lo,hi);
        }
    }
}
