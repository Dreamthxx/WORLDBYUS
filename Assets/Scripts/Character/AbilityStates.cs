using System.Collections.Generic;
using UnityEngine;
using Boxsand.Magic;

namespace Boxsand
{
    // Implement only on actors with a launch, airborne and landing response.
    internal interface ILaunchReaction { void Launch(float impulse); }

    internal sealed class AbilityStates
    {
        struct Entry {internal LuaCast source;internal string name;internal float value,end;}
        readonly List<Entry> entries=new(8);
        internal void Clear()=>entries.Clear();
        internal float Factor(string name)
        {
            float value=1;
            foreach(var e in entries)if(e.name==name&&e.end>Time.time)value*=e.value;
            return Mathf.Min(value,2);
        }
        internal void Set(LuaCast owner,string name,float value,float seconds)
        {
            for(int i=entries.Count-1;i>=0;i--)if(entries[i].source==owner&&entries[i].name==name)entries.RemoveAt(i);
            entries.Add(new Entry{source=owner,name=name,value=value,end=Time.time+seconds});
        }
        internal bool Prune(LuaCast owner=null)
        {
            int count=entries.Count;
            for(int i=count-1;i>=0;i--)if(entries[i].source==owner||entries[i].end<=Time.time)entries.RemoveAt(i);
            return entries.Count!=count;
        }
    }
}
