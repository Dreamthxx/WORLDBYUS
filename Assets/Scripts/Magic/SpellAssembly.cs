using System;
using System.Collections.Generic;

namespace Boxsand.Magic
{
    // SpellRecipe remains the portable, version-one blueprint. An assembly
    // provides its inventory bindings and produces an isolated cast snapshot.
    public sealed class SpellAssembly : IDisposable
    {
        readonly RuneInventory bag;
        readonly Dictionary<int,string> sockets=new();
        readonly Dictionary<(int,int),string> modifiers=new();
        readonly SpellRecipe blueprint;
        public bool MountBoost(int node,int slot,string id)
        {
            var host=blueprint.Find(node);
            if(Unlimited || host==null || string.IsNullOrEmpty(id))return false;
            var desired=host.At(slot).kind;
            if(desired==Boost.Empty)return false;
            if(modifiers.TryGetValue((node,slot),out var old)&&old==id)return true;
            if(!bag.Reserve(id,Rune.Cast,desired))return false;
            UnmountBoost(node,slot);
            modifiers.Add((node,slot),id);
            return true;
        }

        public void UnmountBoost(int node,int slot)
        {
            if(modifiers.Remove((node,slot),out string id))bag.Return(id);
        }
        public bool Unlimited=>bag==null;
        public SpellAssembly(SpellRecipe recipe,RuneInventory inventory=null)
        {
            blueprint=recipe ?? throw new ArgumentNullException(nameof(recipe));
            bag=inventory;
        }

        public bool Mount(int nodeId,string itemId)
        {
            var n=blueprint.Find(nodeId);
            if(Unlimited || n==null || n==blueprint.Root || string.IsNullOrEmpty(itemId))return false;
            if(sockets.TryGetValue(nodeId,out var old) && old==itemId)return true;
            if(!bag.Reserve(itemId,n.rune))return false;
            Unmount(nodeId);
            sockets.Add(nodeId,itemId);
            return true;
        }

        public void Unmount(int nodeId)
        {
            if(!sockets.TryGetValue(nodeId,out var id))return;
            sockets.Remove(nodeId);
            bag.Return(id);
        }

        public void Dispose()
        {
            foreach(string id in sockets.Values)bag.Return(id);
            sockets.Clear();
            foreach(string id in modifiers.Values)bag.Return(id);
            modifiers.Clear();
        }

        public bool TryCompile(out SpellRecipe cast,out int missingNode)
        {
            missingNode=-1;
            cast=null;
            if(!SpellCompiler.Valid(blueprint))return false;
            var snapshot=blueprint.Clone();
            if(!Unlimited)
            {
                foreach(var n in snapshot.nodes)
                {
                    for(int i=0;i<Inscription.Capacity;i++)
                    {
                        var desired=n.At(i).kind;
                        if(desired==Boost.Empty)continue;
                        if(!modifiers.TryGetValue((n.id,i),out var gem) ||
                            bag.Get(gem).Modifier.kind!=desired || !n.SetSocket(i,bag.Get(gem).Modifier))
                        {
                            missingNode=n.id;
                            return false;
                        }
                    }
                    if(n==snapshot.Root)continue;
                    if(!sockets.TryGetValue(n.id,out string id) || bag.Get(id).Kind!=n.rune)
                    {
                        missingNode=n.id;
                        return false;
                    }
                    bag.Get(id).Values.Apply(n);
                }
                if(!snapshot.Valid())return false;
            }
            cast=snapshot;
            return true;
        }
    }

    public static class SpellCompiler
    {
        public static bool Valid(SpellRecipe recipe)=>recipe!=null && recipe.Valid() && RuneDefinition.ConnectionsValid(recipe);
        public static SpellRecipe Practice(SpellRecipe recipe)
        {
            using var assembly=new SpellAssembly(recipe);
            return assembly.TryCompile(out var cast,out _)?cast:null;
        }
    }
}
