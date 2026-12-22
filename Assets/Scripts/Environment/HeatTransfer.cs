using System.Collections.Generic;
using Boxsand.Magic;
using UnityEngine;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    // Cold, untouched terrain has no thermal work list. The material of a
    // moving block keeps the temperature and unused fuel of its original cell.
    internal struct Cargo
    {
        public Medium kind;
        public float heat, fuel, charge;
        public sbyte combustion;
        public byte fill;
        public bool Flammable=>combustion>0 || combustion==0 && MatterRules.Get(kind).fuel>0;
        public void SetTemperature(float t)
        {
            heat=t;
            if(t<100)fuel=0;
            if(Flammable && t>=(combustion>0?160:MatterRules.Get(kind).ignition) && fuel<=0)
                fuel=Mathf.Max(1,MatterRules.Get(kind).fuel*.05f);
        }
        public void Quench(){fuel=0;heat=20;}
    }

    public sealed partial class VoxelTerrain
    {
        readonly Dictionary<int,float> heat=new(512);
        readonly Queue<int> thermalWork=new(512);
        readonly HashSet<int> thermalQueued=new(512);
        internal void Warm(int i,float degrees)
        {
            if(!terrain.cells[i].Solid || terrain.cells[i].kind==Substance.Foundation)return;
            if(heat.TryGetValue(i,out float old) && old>=degrees)return;
            if(heat.Count>=4096 && !heat.ContainsKey(i))return;
            heat[i]=degrees;
            if(thermalQueued.Add(i))thermalWork.Enqueue(i);
        }

        internal void Temper(Vector3 p,float radius,int temperature)
        {
            debris.Temper(p,radius,temperature);
            AffectMasses(p,radius,Vector3.zero,Process.Heat,temperature,0);
            var lo=Vector3Int.Max(Vector3Int.zero,GridCell(p-Vector3.one*radius));
            var hi=Vector3Int.Min(new Vector3Int(Width-1,Top-1,Width-1),GridCell(p+Vector3.one*radius));
            for(int z=lo.z;z<=hi.z;z++)
            for(int y=lo.y;y<=hi.y;y++)
            for(int x=lo.x;x<=hi.x;x++)
            {
                int i=Index(x,y,z);
                if(!terrain.cells[i].Solid || (Center(new Vector3Int(x,y,z))-p).sqrMagnitude>radius*radius)continue;
                if(temperature<100){heat.Remove(i);fire.Take(i);}
                else Warm(i,temperature);
            }
        }

        internal void ExchangeHeat()
        {
            int n=Mathf.Min(160,thermalWork.Count);
            while(n-->0)
            {
                int i=thermalWork.Dequeue();
                thermalQueued.Remove(i);
                if(!heat.Remove(i,out float t) || !terrain.cells[i].Solid)continue;
                if(surface.Damp(i))
                {
                    if(t>100)surface.ContactHeat(i,t);
                    continue;
                }
                ref readonly var mat=ref MatterRules.Get(MatterRules.Kind(terrain.cells[i].kind));
                if(terrain.cells[i].Rule.flammable && t>=(terrain.cells[i].combustion>0?160:mat.ignition))
                    fire.Ignite(i);
                float lost=0;
                foreach(int d in Steps)
                for(int s=-1;s<=1;s+=2)
                {
                    int j=i+d*s;
                    if(!terrain.cells[j].Solid){surface.ReceiveHeat(j,t);continue;}
                    float other=heat.TryGetValue(j,out var old)?old:20;
                    if(t-other<35)continue;
                    float delta=(t-other)*mat.conductivity*.09f;
                    if(other==20 && delta<4)continue;
                    Warm(j,other+delta);
                    lost+=delta;
                }
                t-=lost+Mathf.Max(1,(t-20)*.018f);
                if(t>28)Warm(i,t);
            }
        }

        internal Cargo TakeCargo(int i)
        {
            var c=terrain.cells[i];
            var cargo=new Cargo {kind=MatterRules.Kind(c.kind),combustion=c.combustion,fill=255,heat=20};
            if(heat.Remove(i,out float t))cargo.heat=t;
            float remaining=fire.Take(i);
            if(remaining>0)
            {
                cargo.heat=Mathf.Max(320,cargo.heat);
                if(cargo.Flammable)cargo.fuel=remaining;
            }
            return cargo;
        }
    }

    public sealed partial class ElementSurface
    {
        internal void ContactHeat(int block,float temperature)
        {
            foreach(int d in Faces)ReceiveHeat(block+d,temperature);
        }

        internal void ReceiveHeat(int i,float t)
        {
            var a=sites[i];
            if(a.fill==0 || t<=a.degrees+4 || a.burn!=0)return;
            if(Fuel(a) && t>=(a.combustion>0?160:MatterRules.Get(a.kind).ignition))
            {Ignite(i,(int)t);return;}
            a.degrees=(short)Mathf.Min(1600,Mathf.RoundToInt(a.degrees+
                (t-a.degrees)*Mathf.Max(.12f,MatterRules.Get(a.kind).conductivity)));
            if(a.kind==Medium.Water && t>270)a.degrees=110;
            Set(i,a);
        }

        void ExchangeSiteHeat(int i,ref Site a)
        {
            ref readonly var mat=ref MatterRules.Get(a.kind);
            if(a.degrees>=mat.melt || a.kind==Medium.Water && a.degrees>=100 || Fuel(a))return;
            int loss=0;
            foreach(int d in Faces)
            {
                int j=i+d;
                if(grid.cells[j].Solid)
                {
                    if(a.degrees>110)terrain.Warm(j,20+(a.degrees-20)*mat.conductivity);
                    continue;
                }
                ref var b=ref sites[j];
                if(b.fill==0 || b.degrees>=a.degrees-10 || b.burn!=0)continue;
                int flow=Mathf.RoundToInt((a.degrees-b.degrees)*mat.conductivity*.13f);
                if(flow<=0)continue;
                b.degrees+=(short)flow;
                loss+=flow;
                Wake(j);
            }
            a.degrees=(short)Mathf.Max(20,a.degrees-loss-1);
            sites[i].degrees=a.degrees;
            Wake(i);
        }

        internal bool Contact(int i,ref Cargo cargo)
        {
            ref var site=ref sites[i];
            if(site.fill==0)return false;
            if(site.kind is Medium.Water or Medium.Ice)
            {
                if(cargo.heat>100 || cargo.fuel>0)
                {
                    ReceiveHeat(i,cargo.heat);
                    fx.Cloud(At(i),Medium.Steam);
                    terrain.Sound.HitAt(Reaction.Quench,At(i),.54f);
                    cargo.Quench();
                }
            }
            else if(site.kind==Medium.Lava || site.burn>0)cargo.SetTemperature(500);
            else if(cargo.heat>80)ReceiveHeat(i,cargo.heat);
            if(site.Conductor && cargo.charge>Time.time && site.charged<Time.time)
                Electrify(At(i),.22f);
            if(site.Conductor && MatterRules.Get(cargo.kind).conductor)
                cargo.charge=Mathf.Max(cargo.charge,site.charged);
            return site.Solid;
        }

        internal bool DepositFragment(int i,Cargo cargo)
        {
            if(!Open(i) || sites[i].fill!=0 || OccupiedByPlayer(i) || Count>=Limit)return false;
            var a=Create(cargo.kind,Mathf.RoundToInt(cargo.heat));
            a.fill=cargo.fill;
            a.burn=(byte)Mathf.Clamp(Mathf.CeilToInt(cargo.fuel/Tick),0,255);
            a.charged=cargo.charge;
            a.combustion=cargo.combustion;
            Set(i,a);
            return true;
        }
    }
}
