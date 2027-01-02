using System.IO;
using UnityEngine;

namespace Boxsand
{
    // Save keys are the unique asset names under Resources/Items.
    public abstract class InventoryItem : ScriptableObject
    {
        public string displayName;
        public Sprite icon;
        public abstract bool TryUse(HumanMotor player);
    }

    public sealed class PlayerInventory
    {
        public const int Capacity=3;
        readonly InventoryItem[] items=new InventoryItem[Capacity];
        public InventoryItem this[int index]=>items[index];
        public int Selected {get;private set;}

        public bool TryAdd(InventoryItem item)
        {
            if(!item)return false;
            for(int i=0;i<Capacity;i++){
                if(items[i])continue;
                if(!items[Selected])Selected=i;
                items[i]=item;
                return true;
            }
            return false;
        }

        public void Select(int index)
        {
            if(index>=0&&index<Capacity)Selected=index;
        }

        public InventoryItem RemoveSelected()
        {
            var item=items[Selected];
            items[Selected]=null;
            for(int i=1;i<Capacity;i++){
                int next=(Selected+i)%Capacity;
                if(items[next]){Selected=next;break;}
            }
            return item;
        }

        internal bool Use(HumanMotor player)
        {
            var item=items[Selected];
            if(!item||!item.TryUse(player))return false;
            RemoveSelected();
            return true;
        }

        internal void Clear()
        {
            System.Array.Clear(items,0,Capacity);
            Selected=0;
        }

        internal void Write(BinaryWriter w)
        {
            w.Write((byte)Selected);
            foreach(var item in items)w.Write(item?item.name:"");
        }

        internal void Read(BinaryReader r,System.Func<string,InventoryItem> load)
        {
            Selected=r.ReadByte();
            if(Selected>=Capacity)throw new InvalidDataException("Invalid inventory selection");
            for(int i=0;i<Capacity;i++){
                string key=r.ReadString();
                items[i]=key.Length==0?null:load("Items/"+key);
                if(key.Length!=0&&!items[i])throw new InvalidDataException("Unknown inventory item "+key);
            }
        }
    }
}
