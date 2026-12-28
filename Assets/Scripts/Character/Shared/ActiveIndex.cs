using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boxsand
{
    // One local grid for all living bodies in a play area. Each body owns its
    // link, so crossing a boundary never scans a bucket or allocates a new list.
    internal sealed class ActiveIndex<T> where T:class
    {
        const float CellSize=16;
        internal const float MaxRadius=64;
        readonly Dictionary<Vector3Int,Entry> heads=new(32);
        internal int Count {get;private set;}
        internal int CellsChecked {get;private set;}
        internal int CandidatesChecked {get;private set;}
        static Vector3Int Cell(Vector3 p)=>Vector3Int.FloorToInt(p/CellSize);

        internal sealed class Entry
        {
            readonly ActiveIndex<T> grid;
            internal readonly T actor;
            internal Vector3 position {get;private set;}
            internal Entry next {get;private set;}
            Entry previous;
            Vector3Int cell;
            bool linked;

            internal Entry(ActiveIndex<T> grid,T actor){this.grid=grid;this.actor=actor;}
            internal void Move(Vector3 point)
            {
                position=point;
                var key=Cell(point);
                if(linked&&key==cell)return;
                Remove();
                cell=key;
                grid.heads.TryGetValue(key,out var head);
                next=head;
                if(head!=null)head.previous=this;
                grid.heads[key]=this;
                linked=true;
                grid.Count++;
            }
            internal void Remove()
            {
                if(!linked)return;
                if(previous!=null)previous.next=next;
                else if(next!=null)grid.heads[cell]=next;
                else grid.heads.Remove(cell);
                if(next!=null)next.previous=previous;
                previous=next=null;
                linked=false;
                grid.Count--;
            }
        }

        // Return a snapshot so a reaction can move or kill a match during dispatch.
        internal void Query(Vector3 center,float radius,List<(T actor,float distanceSq)> results,T exclude=null)
        {
            results.Clear();
            CellsChecked=CandidatesChecked=0;
            if(!(radius>=0&&radius<=MaxRadius))throw new ArgumentOutOfRangeException(nameof(radius));
            if(Count==0)return;
            var extent=Vector3.one*radius;
            var lo=Cell(center-extent);
            var hi=Cell(center+extent);
            float limit=radius*radius;
            for(int x=lo.x;x<=hi.x;x++)
            for(int y=lo.y;y<=hi.y;y++)
            for(int z=lo.z;z<=hi.z;z++){
                CellsChecked++;
                if(!heads.TryGetValue(new Vector3Int(x,y,z),out var first))continue;
                for(var item=first;item!=null;item=item.next){
                    if(ReferenceEquals(item.actor,exclude))continue;
                    CandidatesChecked++;
                    float d=(item.position-center).sqrMagnitude;
                    if(d<=limit)results.Add((item.actor,d));
                }
            }
        }
    }
}
