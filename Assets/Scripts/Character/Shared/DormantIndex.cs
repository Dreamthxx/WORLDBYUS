using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boxsand
{
    // A sleeping member stays in one absolute cell until it wakes. No Unity objects
    // or local coordinates are kept here, so moving the scene origin costs nothing.
    internal sealed class DormantIndex<T> where T:class
    {
        const float CellSize=32;
        internal const float WakeRadius=30, SleepRadius=36;
        readonly Dictionary<Vector3Int,List<(T member,Vector3 point)>> cells=new();
        readonly (Vector3Int cell,int slot,float distance)[] closest;
        readonly Func<Vector3,bool> ready;
        readonly Action<T> activate;
        internal int Count {get;private set;}
        internal int CellsChecked {get;private set;}
        internal int CandidatesChecked {get;private set;}

        internal DormantIndex(int limit,Func<Vector3,bool> ready,Action<T> activate)
        {
            closest=new (Vector3Int,int,float)[limit];
            this.ready=ready;
            this.activate=activate;
        }

        static Vector3Int Cell(Vector3 point)=>Vector3Int.FloorToInt(point/CellSize);

        internal void Add(T member,Vector3 absolute)
        {
            var key=Cell(absolute);
            if(!cells.TryGetValue(key,out var list))cells.Add(key,list=new());
            list.Add((member,absolute));
            Count++;
        }

        internal void Clear()
        {
            cells.Clear();
            Count=CellsChecked=CandidatesChecked=0;
        }

        // Only populated cells touching the birth area can contribute.
        internal int CountWithin(Vector3 center,float radius,Predicate<T> include)
        {
            if(!(radius>=0&&radius<=64))throw new ArgumentOutOfRangeException(nameof(radius));
            if(Count==0)return 0;
            var lo=Cell(center-Vector3.one*radius);
            var hi=Cell(center+Vector3.one*radius);
            int n=0;
            for(int x=lo.x;x<=hi.x;x++)
            for(int y=lo.y;y<=hi.y;y++)
            for(int z=lo.z;z<=hi.z;z++){
                if(!cells.TryGetValue(new Vector3Int(x,y,z),out var list))continue;
                foreach(var entry in list)
                    if((entry.point-center).sqrMagnitude<=radius*radius&&include(entry.member))n++;
            }
            return n;
        }

        // Select before removing. Only ready positions compete for the free slots.
        internal void Wake(Vector3 player,Vector3 origin,int free)
        {
            CellsChecked=CandidatesChecked=0;
            if(Count==0||free<=0)return;
            free=Mathf.Min(free,closest.Length);
            var center=player+origin;
            var lo=Cell(center-Vector3.one*WakeRadius);
            var hi=Cell(center+Vector3.one*WakeRadius);
            int count=0;
            for(int x=lo.x;x<=hi.x;x++)
            for(int y=lo.y;y<=hi.y;y++)
            for(int z=lo.z;z<=hi.z;z++){
                CellsChecked++;
                var key=new Vector3Int(x,y,z);
                if(!cells.TryGetValue(key,out var list))continue;
                for(int slot=0;slot<list.Count;slot++){
                    var entry=list[slot];
                    CandidatesChecked++;
                    float distance=(entry.point-center).sqrMagnitude;
                    if(distance>WakeRadius*WakeRadius||count==free&&distance>=closest[count-1].distance)continue;
                    if(!ready(entry.point-origin))continue;
                    int i=Mathf.Min(count,free-1);
                    while(i>0&&distance<closest[i-1].distance){
                        closest[i]=closest[i-1];
                        i--;
                    }
                    closest[i]=(key,slot,distance);
                    if(count<free)count++;
                }
            }
            for(int i=0;i<count;i++){
                var choice=closest[i];
                var list=cells[choice.cell];
                var member=list[choice.slot].member;
                int last=list.Count-1;
                list[choice.slot]=list[last];
                list.RemoveAt(last);
                // A swapped-in member may itself be waiting in the short selection.
                for(int j=i+1;j<count;j++)
                    if(closest[j].slot==last&&closest[j].cell==choice.cell)closest[j].slot=choice.slot;
                if(list.Count==0)cells.Remove(choice.cell);
                Count--;
                activate(member);
            }
        }
    }
}
