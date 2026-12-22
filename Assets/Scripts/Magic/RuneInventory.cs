using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    // A pickup owns its rolled numbers, never a parent, a slot or a spell reference.
    [Serializable]
    public struct RuneValues
    {
        public float speed,radius,time,angle,strength,height;
        public int count,degrees,thermalOffset;

        public RuneValues(Inscription n)
        {
            speed=n.speed;radius=n.radius;time=n.time;angle=n.angle;strength=n.strength;
            height=n.height;count=n.count;degrees=n.degrees;thermalOffset=n.thermalOffset;
        }

        public void Apply(Inscription n)
        {
            n.speed=speed;n.radius=radius;n.time=time;n.angle=angle;n.strength=strength;
            n.height=height;n.count=count;n.degrees=degrees;n.thermalOffset=thermalOffset;
        }
    }

    [Serializable]
    public sealed class RuneInstance
    {
        [SerializeField] string id;
        [SerializeField] Rune kind;
        [SerializeField] RuneValues values;
        [SerializeField] Socket modifier;
        public Socket Modifier=>modifier;
        public RuneInstance(Socket roll)
        {
            id=Guid.NewGuid().ToString("N");
            modifier=roll;
        }
        public string Id=>id;
        public Rune Kind=>kind;
        public RuneValues Values=>values;
        public RuneInstance(Rune rune,RuneValues roll)
        {
            id=Guid.NewGuid().ToString("N");
            kind=rune;values=roll;
        }
    }

    // One inventory is shared by all equipped assemblies. A reservation is
    // local to the player's loadout and must never be exported in a blueprint.
    public sealed class RuneInventory
    {
        readonly Dictionary<string,RuneInstance> items=new();
        readonly HashSet<string> mounted=new();
        public IEnumerable<RuneInstance> Items=>items.Values;
        public bool Collect(RuneInstance item)
        {
            if(item==null || string.IsNullOrEmpty(item.Id))return false;
            if(item.Kind==Rune.Cast && (item.Modifier.kind==Boost.Empty || item.Modifier.value<1 ||
                item.Modifier.value>Socket.Max(item.Modifier.kind)))return false;
            return items.TryAdd(item.Id,item);
        }
        public bool Available(string id)=>items.ContainsKey(id) && !mounted.Contains(id);
        internal bool Reserve(string id,Rune kind,Boost boost=Boost.Empty)
        {
            return items.TryGetValue(id,out var item) && item.Kind==kind && item.Modifier.kind==boost && mounted.Add(id);
        }
        internal void Return(string id)=>mounted.Remove(id);
        internal RuneInstance Get(string id)=>items[id];
    }
}
