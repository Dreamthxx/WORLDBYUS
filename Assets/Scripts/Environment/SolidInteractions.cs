using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    public sealed partial class VoxelTerrain
    {
        struct Sample { public Cargo cargo; public Vector3 point; }
        readonly Sample[] samples=new Sample[16];
        int sampled,hotSamples;
        internal static Vector3Int GridCell(Vector3 p)=>Vector3Int.FloorToInt((p-TerrainVolume.Origin)/Size);
        internal static bool InBounds(Vector3Int c)=>c.x>=1 && c.x<Width-1 && c.y>=1 &&
            c.y<Top-1 && c.z>=1 && c.z<Width-1;
        internal bool Distant(Vector3 p)=>surface.Actor && (surface.Actor.position-p).sqrMagnitude>18*18;
        internal bool SenseDebris(Vector3 at,float r,Inscription n,out Vector3 point)
        {
            point=at;
            if(n.condition is not (Condition.Touch or Condition.Fire or Condition.Hot or Condition.Cold))return false;
            if(debris.Active!=0 && debris.Observe(at,r,n,out point))return true;
            if(moving.Count==0)return false;
            foreach(var m in masses)
            {
                if(m==null || m.cells.Count==0)continue;
                foreach(var b in m.cells)
                {
                    var p=Center(Coords(b.source))+m.offset;
                    if((p-at).sqrMagnitude>r*r)continue;
                    if(n.condition switch {
                        Condition.Touch=>b.cargo.kind==n.medium,Condition.Hot=>b.cargo.heat>=n.degrees,
                        Condition.Cold=>b.cargo.heat<=n.degrees,Condition.Fire=>b.cargo.fuel>0,_=>false
                    }){point=p;return true;}
                }
            }
            return false;
        }

        internal void AlterSolids(Vector3 p,float r,Vector3 dir,Process process,float power,float duration)
        {
            debris.Affect(p,r,dir,process,power,duration);
            AffectMasses(p,r,dir,process,power,duration);
            if(process is not (Process.Flammable or Process.Fireproof))return;
            var lo=Vector3Int.Max(Vector3Int.zero,GridCell(p-Vector3.one*r));
            var hi=Vector3Int.Min(new Vector3Int(Width-1,Top-1,Width-1),GridCell(p+Vector3.one*r));
            for(int z=lo.z;z<=hi.z;z++)
            for(int y=lo.y;y<=hi.y;y++)
            for(int x=lo.x;x<=hi.x;x++)
            {
                int i=Index(x,y,z);
                ref var c=ref terrain.cells[i];
                if(!c.Solid || c.kind==Substance.Foundation || (Center(Coords(i))-p).sqrMagnitude>r*r)continue;
                TrackChange(i);
                c.combustion=(sbyte)(process==Process.Fireproof?-1:1);
                if(c.combustion<0)fire.Take(i);
            }
        }

        internal void ChargeLoose(Vector3 at,float r)=>debris.Affect(at,r,Vector3.zero,Process.Charge,0,0);
        internal void Impulse(Vector3 at,float r,Aspect aspect)
        {
            AlterSolids(at,r*1.5f,Vector3.up,Process.Push,4+r*2,0);
            if(aspect==Aspect.Fire)debris.Temper(at,r,540);
            if(aspect==Aspect.Frost)debris.Temper(at,r,-30);
        }

        internal void StrikeCell(int i,Cargo cargo,float energy)
        {
            ref var c=ref terrain.cells[i];
            if(!c.Solid || c.kind==Substance.Foundation)return;
            if(cargo.heat>90 && !surface.Damp(i))
            {
                Warm(i,cargo.heat*.78f);
                if(c.Rule.flammable && cargo.heat>=(c.combustion>0?160:MatterRules.Get(MatterRules.Kind(c.kind)).ignition))
                    fire.Ignite(i);
            }
            int damage=Mathf.FloorToInt(energy-c.Rule.resistance);
            if(damage<=0 || budget>=12)return;
            TrackChange(i);
            if(c.health>damage){c.health-=(byte)damage;return;}
            budget++;
            var pos=Coords(i);
            BreakCell(i);Mark(pos,pos);
            surface.Notify(Center(pos),Condition.Destroy);
        }

        internal void Eject(Vector3 p,ElementSurface.Site a,Vector3 center,Aspect aspect)
        {
            var cargo=new Cargo {kind=a.kind,heat=a.degrees,fuel=a.burn*.05f,
                charge=a.charged,combustion=a.combustion,fill=a.fill};
            if(aspect==Aspect.Fire)cargo.SetTemperature(500);
            debris.Spawn(p,(p-center+Vector3.up*.4f).normalized*5+a.Velocity,cargo);
        }

        // Sample the cells that were actually destroyed. Reserve the first
        // slots for hot fragments so a single ember survives a masonry blast.
        void SampleCell(int i,Aspect aspect)
        {
            var cargo=TakeCargo(i);
            if(aspect==Aspect.Fire)cargo.SetTemperature(500);
            if(aspect==Aspect.Frost)cargo.Quench();
            bool hot=cargo.fuel>0;
            int k=sampled<samples.Length?sampled:Random.Range(hotSamples,sampled+1);
            if(hot && hotSamples<4)
            {
                if(k<samples.Length)samples[k]=samples[hotSamples];
                k=hotSamples++;
            }
            sampled++;
            if(k>=samples.Length)return;
            cargo.fill=(byte)Random.Range(74,225);
            samples[k]=new Sample{point=Center(Coords(i)),cargo=cargo};
        }

        void Scatter(Vector3 at,Vector3 normal,float radius)
        {
            int n=Mathf.Min(sampled,Mathf.Clamp(Mathf.RoundToInt(radius*5),4,16));
            for(int k=0;k<n;k++)
            {
                var s=samples[k];
                float factor=1/Mathf.Sqrt(MatterRules.Get(s.cargo.kind).density);
                var dir=(s.point-at).normalized*.48f+normal*.62f+Vector3.up*.93f+Random.insideUnitSphere*.66f;
                debris.Spawn(s.point,dir.normalized*Random.Range(4,8)*factor,s.cargo);
            }
            debris.Dust(at,n*2);
        }
    }
}
