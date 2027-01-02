using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Boxsand.Frontier
{
    internal sealed class WorldSlot
    {
        internal readonly string folder,name;
        internal readonly int seed;
        internal readonly bool legacy,shapedCaves,landmarks,settlements,climate,subsurface,anchoredCaves;
        internal readonly DateTime saved;
        internal WorldSlot(string folder,string name,int seed,bool legacy=false,bool shapedCaves=true,bool landmarks=true,bool settlements=true,bool climate=true,bool subsurface=true,bool anchoredCaves=true)
        {
            this.folder=folder;this.name=name;this.seed=seed;this.legacy=legacy;
            this.shapedCaves=shapedCaves&&!legacy;
            this.landmarks=landmarks&&this.shapedCaves;
            this.settlements=settlements&&this.landmarks;
            this.climate=climate&&this.settlements;this.subsurface=subsurface&&this.climate;
            this.anchoredCaves=anchoredCaves&&this.subsurface;
            string file=Path.Combine(folder,"session.bin");
            saved=File.GetLastWriteTime(File.Exists(file)?file:Path.Combine(folder,"world.json"));
        }
        internal static WorldSlot Legacy(string root,int seed)=>new(
            Path.Combine(root,"Surface-1-"+seed),"기존 월드 "+seed,seed,true);
    }

    // Save identities are independent of the seed and the user-entered display name.
    internal sealed class WorldLibrary
    {
        [Serializable] sealed class Header
        {
            public int version,seed;
            public string mode;
            public string name;
        }
        readonly string root,worlds;
        readonly List<WorldSlot> slots=new();
        internal WorldLibrary(string root)
        {
            this.root=Path.GetFullPath(root);
            worlds=Path.Combine(this.root,"Worlds");
        }
        internal static int Roll()=>BitConverter.ToInt32(Guid.NewGuid().ToByteArray(),0)&int.MaxValue;
        static bool Linked(string dir)=>(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0;
        internal WorldSlot Create(string name,int seed)
        {
            name=name.Trim();
            if(name.Length==0)name="새 월드 "+seed;
            Directory.CreateDirectory(worlds);
            if(Linked(worlds))throw new IOException("Linked world folder");
            string path=Path.Combine(worlds,Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path,"world.json"),JsonUtility.ToJson(new Header{version=7,seed=seed,name=name,mode="descent"}));
            var entry=new WorldSlot(path,name,seed);
            slots.Add(entry);
            return entry;
        }
        internal IReadOnlyList<WorldSlot> Scan(out int skipped)
        {
            slots.Clear();skipped=0;
            Directory.CreateDirectory(root);
            if(Directory.Exists(worlds)&&!Linked(worlds)){
                foreach(var dir in Directory.EnumerateDirectories(worlds)){
                    if(!Guid.TryParseExact(Path.GetFileName(dir),"N",out _))continue;
                    try{
                        if(Linked(dir)){skipped++;continue;}
                        var header=JsonUtility.FromJson<Header>(File.ReadAllText(Path.Combine(dir,"world.json")));
                        if(header==null||(header.version<1||header.version>7)||string.IsNullOrWhiteSpace(header.name)){skipped++;continue;}
                        // Worlds predating mode selection use the same terrain, identity and session.
                        if(!string.IsNullOrEmpty(header.mode)&&header.mode!="descent"){skipped++;continue;}
                        slots.Add(new WorldSlot(dir,header.name,header.seed,shapedCaves:header.version>=2,landmarks:header.version>=3,settlements:header.version>=4,climate:header.version>=5,subsurface:header.version>=6,anchoredCaves:header.version>=7));
                    }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){skipped++;}
                }
            }
            const string prefix="Surface-1-";
            foreach(var dir in Directory.EnumerateDirectories(root,prefix+"*")){
                if(!int.TryParse(Path.GetFileName(dir).Substring(prefix.Length),NumberStyles.Integer,CultureInfo.InvariantCulture,out int seed)
                    ||Path.GetFileName(dir)!=prefix+seed||Linked(dir)||!File.Exists(Path.Combine(dir,"session.bin")))continue;
                slots.Add(WorldSlot.Legacy(root,seed));
            }
            slots.Sort((a,b)=>b.saved.CompareTo(a.saved));
            return slots;
        }
        internal void Delete(WorldSlot slot)
        {
            // Only entries read from this library may be removed. Never follow a
            // junction or use a display name as a directory component.
            if(!slots.Contains(slot)||Linked(slot.folder)||(!slot.legacy&&Linked(worlds)))
                throw new IOException("Unknown world");
            var parent=Path.GetDirectoryName(slot.folder);
            if(slot.legacy ? slot.folder!=WorldSlot.Legacy(root,slot.seed).folder :
                parent!=worlds||!Guid.TryParseExact(Path.GetFileName(slot.folder),"N",out _))
                throw new IOException("Invalid world path");
            foreach(var dir in Directory.EnumerateDirectories(slot.folder))
                if(Path.GetFileName(dir)!="Survey"||Linked(dir)||Directory.GetDirectories(dir).Length!=0)
                    throw new IOException("Unexpected world contents");
            Directory.Delete(slot.folder,true);
            slots.Remove(slot);
        }
    }
}
