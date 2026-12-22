using System.Collections.Generic;
using Boxsand.Magic;
using UnityEngine;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    public sealed partial class ElementSurface
    {
        struct Source
        {
            public Inscription spec;
            public Vector3 at, direction;
            public int left, ticks;
        }
        readonly List<Source> sources=new(24);
        readonly int[] reservoir=new int[4];
        readonly Queue<int> flood=new();
        readonly HashSet<int> visited=new();
        public int StoredUnits(Medium m)=>m<=Medium.Acid?reservoir[(int)m]:0;
        public Transform Actor {get;set;}

        bool OccupiedByPlayer(int i)
        {
            if(!Actor)return false;
            var d=At(i)-Actor.position;
            return d.y>-.05f && d.y<1.95f && d.x*d.x+d.z*d.z<.23f;
        }

        static Site Create(Medium m,int temperature)
        {
            return new Site {kind=m, degrees=(short)temperature,
                until=Time.time+(m==Medium.Smoke?2.5f: m==Medium.Gas?12:6)};
        }

        int Add(int i,Site a,int units)
        {
            if(!Open(i) || (a.Solid && OccupiedByPlayer(i)))return 0;
            var b=sites[i];
            if(a.drop && b.fill>0)return 0;
            if(b.fill!=0 && (b.kind!=a.kind || a.Solid))return 0;
            if(b.fill==0 && Count>=Limit)return 0;
            int n=Mathf.Min(units,Capacity-b.fill);
            if(n<=0)return 0;
            if(b.fill>0)
            {
                a.degrees=(short)((b.degrees*b.fill+a.degrees*n)/(b.fill+n));
                a.charged=b.charged;
                a.Velocity=(b.Velocity*b.fill+a.Velocity*n)/(b.fill+n);
                a.held=b.held;
                a.burn=b.burn;a.combustion=b.combustion;
            }
            a.fill=(byte)(b.fill+n);
            Set(i,a);
            return n;
        }

        // Breadth-first source footprint stays connected on the emitting plane.
        // Subsequent transport (including falls) belongs to the solver.
        int Deposit(Vector3 at,float radius,Site a,int units,bool sphere=false)
        {
            var c=Grid(at+Vector3.up*.025f);
            c.y=Mathf.Clamp(c.y,2,Top-2);
            if(!Valid(c))return 0;
            int reach=Mathf.Clamp(Mathf.RoundToInt(radius/Size),1,20);
            int remain=units;
            if(sphere && a.Liquid)
            {
                // Expand in order of Euclidean distance, keeping a connected
                // footprint. A blocked face cannot seed the opposite room.
                return FillSphere(c,reach,a,units);
            }
            int perSite=a.Liquid && !sphere ? Mathf.Clamp(Mathf.CeilToInt(units/(3.14f*reach*reach)),52,255):255;
            int start=Id(c);
            if(!Open(start))return 0;
            flood.Clear();visited.Clear();flood.Enqueue(start);visited.Add(start);
            while(flood.Count>0 && remain>0 && visited.Count<5000)
            {
                int i=flood.Dequeue();
                var p=Coords(i);
                if(!Open(i) || (p-c).sqrMagnitude>reach*reach)continue;
                if(sites[i].fill>0 && sites[i].Solid && sites[i].kind!=a.kind)continue;
                remain-=Add(i,a,Mathf.Min(perSite,remain));
                foreach(int d in sphere?Faces:Horizontal)
                    if(visited.Add(i+d))flood.Enqueue(i+d);
                if(!sphere && (sites[i].fill>=250 || sites[i].kind!=a.kind) && visited.Add(i+Row))flood.Enqueue(i+Row);
            }
            // The base of a crater may only admit a handful of cells. Fill
            // free capacity in those columns before spilling above the lip.
            if(!sphere && remain>0)
            {
                for(int layer=0;layer<Top-1-c.y && remain>0;layer++)
                {
                    foreach(int baseId in visited)
                    {
                        var p=Coords(baseId);
                        if(p.y!=c.y || (p-c).sqrMagnitude>reach*reach)continue;
                        int i=baseId+layer*Row;
                        if(layer>0 && sites[i-Row].fill==0)continue;
                        remain-=Add(i,a,remain);
                        if(remain==0)break;
                    }
                }
            }
            return units-remain;
        }

        readonly List<int>[] shells=new List<int>[401];
        int FillSphere(Vector3Int center,int reach,Site value,int amount)
        {
            int left=amount;
            visited.Clear();
            int start=Id(center);
            if(!Open(start))return 0;
            visited.Add(start);
            (shells[0]??=new List<int>()).Add(start);
            int furthest=0;
            for(int d=0;d<=furthest;d++)
            {
                var ring=shells[d];
                if(ring==null)continue;
                for(int j=0;j<ring.Count && left>0;j++)
                {
                    int i=ring[j];
                    if(!Open(i) || sites[i].fill!=0 && sites[i].kind!=value.kind)continue;
                    left-=Add(i,value,left);
                    foreach(int step in Faces)
                    {
                        int next=i+step;
                        int dist=(Coords(next)-center).sqrMagnitude;
                        if(dist<=d || dist>reach*reach || !visited.Add(next))continue;
                        (shells[dist]??=new List<int>()).Add(next);
                        furthest=Mathf.Max(furthest,dist);
                    }
                }
                ring.Clear();
            }
            return amount-left;
        }

        public bool WaterOrb(Vector3 at,Vector3 direction,float litres)
        {
            int units=Mathf.RoundToInt(litres*Capacity/8);
            if(!LiquidBall(at,direction,Create(Medium.Water,18),units,8,out var center))return false;
            terrain.Sound.HitAt(Reaction.Splash,center,.78f);
            fx.Spray(center,12,1.65f);
            return true;
        }

        // Clear the emitting face on the caster's side. Scan only the six
        // axes, then use the connected sphere fill to respect irregular walls.
        bool LiquidBall(Vector3 at,Vector3 direction,Site liquid,int units,int maxReach,out Vector3 center)
        {
            center=at;
            int reach=Mathf.Clamp(Mathf.CeilToInt(Mathf.Pow(units*3f/(4*Mathf.PI*Capacity),1f/3)),1,maxReach);
            bool Free(Vector3Int p)=>Valid(p) && Open(Id(p)) && sites[Id(p)].fill==0;
            var c=Grid(at);
            c.y=Mathf.Min(c.y,Top-2);
            if(!Free(c))
            {
                var ray=direction.normalized;
                for(int k=0;k<=reach+1;k++)
                {
                    var q=Grid(at-ray*(.055f+k*Size));
                    if(!Free(q))continue;
                    c=q;break;
                }
                if(!Free(c))return false;
            }
            for(int axis=0;axis<3;axis++)
            {
                int spacing=reach+(axis==1?2:0);
                int lo=0,hi=0;
                var step=Vector3Int.zero;step[axis]=1;
                while(lo<spacing && Free(c-step*(lo+1)))lo++;
                while(hi<spacing && Free(c+step*(hi+1)))hi++;
                if(lo<spacing && hi<spacing)c[axis]+=Mathf.RoundToInt((hi-lo)*.5f);
                else c[axis]+=hi-lo;
            }
            center=Center(c);
            liquid.held=Time.time+.22f;
            // The outermost discrete shell can hold slightly less than its continuous volume.
            return FillSphere(c,Mathf.Min(reach+1,maxReach),liquid,units)>0;
        }

        public bool Pour(Vector3 at,float radius,bool frost=false)
        {
            float r=Mathf.Clamp(radius,.4f,4);
            if(frost){Chill(at,r,-25);return true;}
            int amount=Mathf.RoundToInt(Mathf.PI*r*r/(Size*Size)*118);
            if(at.y<-.2f)amount*=2;
            int added=Deposit(at,r,Create(Medium.Water,18),amount);
            if(added>0)
            {
                terrain.Sound.HitAt(Reaction.Splash,at,.87f);
                fire.Douse(at,r+.16f);
                fx.Ripple(at+Vector3.up*.1f,r);
                fx.Spray(at+Vector3.up*.13f,25,2.8f);
            }
            return added>0;
        }

        public bool Generate(Inscription n,Vector3 at,Vector3 dir)
        {
            if(n.origin==Boxsand.Magic.Origin.Above)
            {
                float clearance=n.pattern==Pattern.Sphere?Mathf.Min(n.radius,Size*Mathf.Pow(n.count*7.5f/Mathf.PI,1f/3)):0;
                at.y=(Top-Floor-2)*Size-clearance;
            }
            int amount=n.count*10*Capacity;
            if(n.pattern is Pattern.Stream or Pattern.Rain)
            {
                if(sources.Count>=24)return false;
                if(n.pattern==Pattern.Rain)at.y=Mathf.Min((Top-Floor-2)*Size,at.y+3);
                else if(n.origin==Boxsand.Magic.Origin.Aim){at.y+=.23f;dir=(dir+Vector3.up*.92f).normalized;}
                sources.Add(new Source{at=at,direction=dir,spec=n,left=amount,ticks=Mathf.CeilToInt(n.time/Tick)});
                return true;
            }
            if(n.pattern==Pattern.Pool && n.origin!=Boxsand.Magic.Origin.Above)at=terrain.GroundPoint(at,dir);
            var site=Create(n.medium,n.degrees);
            bool made=n.pattern==Pattern.Sphere && site.Liquid
                ? LiquidBall(at,dir,site,amount,Mathf.Clamp(Mathf.RoundToInt(n.radius/Size),1,20),out at)
                : Deposit(at,n.radius,site,amount,n.pattern==Pattern.Sphere)>0;
            if(made)MaterialArrival(n.medium,at);
            return made;
        }

        static void Kick(ref Site a,Vector3 dir,int power)
        {
            a.Velocity=Vector3.ClampMagnitude(a.Velocity+dir.normalized*power,15);
            a.drop=false;
        }

        void ProcessSources()
        {
            for(int k=sources.Count-1;k>=0;k--)
            {
                var s=sources[k];var n=s.spec;
                bool rain=n.pattern==Pattern.Rain;
                int due=Mathf.CeilToInt((float)s.left/s.ticks);
                int before=s.left;
                for(int attempt=0;attempt<32 && due>0;attempt++)
                {
                    Vector2 v=Random.insideUnitCircle*(rain?n.radius:n.radius*.32f);
                    var p=Grid(s.at+new Vector3(v.x,0,v.y));
                    if(!Valid(p))continue;
                    var a=Create(n.medium,n.degrees);
                    Kick(ref a,rain?Vector3.down:s.direction,Mathf.RoundToInt(n.speed));
                    if(rain && a.Liquid)a.drop=true;
                    int added=Add(Id(p),a,Mathf.Min(due,rain?70:255));
                    due-=added;s.left-=added;
                }
                if(before!=s.left && n.medium<=Medium.Acid && n.medium!=Medium.Lava)
                    terrain.Sound.Feed(rain?Bed.Rain:Bed.Flow,s.at,rain?4:2);
                if(--s.ticks<=0 || s.left==0)sources.RemoveAt(k);
                else sources[k]=s;
            }
            if(reverseUntil>0 && now>=reverseUntil)
            {
                Gather(reverseAt,Mathf.Sqrt(reverseSquare));
                foreach(int i in scratch)Wake(i);
                reverseUntil=0;
            }
        }

        void Gather(Vector3 at,float radius)
        {
            scratch.Clear();
            var lo=Grid(at-Vector3.one*radius);var hi=Grid(at+Vector3.one*radius);
            for(int z=Mathf.Max(0,lo.z/Edge);z<=Mathf.Min(Across-1,hi.z/Edge);z++)
            for(int x=Mathf.Max(0,lo.x/Edge);x<=Mathf.Min(Across-1,hi.x/Edge);x++)
                foreach(int i in buckets[x+z*Across])
                    if((At(i)-at).sqrMagnitude<=radius*radius)scratch.Add(i);
        }

        public void Alter(Inscription n,Vector3 at,Vector3 direction=default)
        {
            float r=Mathf.Min(n.radius,4);
            if(n.origin==Boxsand.Magic.Origin.Above)at.y=(Top-Floor-2)*Size;
            if(direction.sqrMagnitude<.001f)direction=Vector3.forward;
            if(n.process is Process.Invert or Process.Gravity)
            {
                Gather(reverseAt,Mathf.Sqrt(reverseSquare));
                foreach(int cell in scratch)Wake(cell);
                reverseAt=at;reverseSquare=r*r;reverseUntil=Time.time+n.time;
                gravityScale=n.process==Process.Invert?-1:Mathf.Clamp(n.strength,.2f,5);
            }
            if(MatterRules.Motion(n.process) || n.process is Process.Fireproof or Process.Flammable)
                terrain.AlterSolids(at,r,direction,n.process,n.strength,n.time);
            int units=n.count*10*Capacity;
            switch(n.process)
            {
                case Process.Charge:Electrify(at,r);return;
                case Process.Heat:case Process.Ignite:
                    int degrees=n.process==Process.Ignite?600:n.degrees;
                    if(degrees>=160)terrain.ApplyFire(at,r,degrees);
                    else Heat(at,r,degrees);
                    return;
                case Process.Cool: Chill(at,r,n.degrees);return;
                case Process.Shock:terrain.Explode(at,r,Aspect.Wind);return;

                case Process.Release:
                    if(n.medium>Medium.Acid)return;
                    int k=(int)n.medium;
                    int stored=Mathf.Min(reservoir[k],units);
                    if(stored>0)
                    {
                        int sent=Deposit(at,r,Create(n.medium,n.medium==Medium.Lava?1200:20),stored);
                        reservoir[k]-=sent;
                        if(sent>0)MaterialArrival(n.medium,at);
                    }
                    return;
            }
            Gather(at,r);
            int absorbed=0;
            foreach(int i in scratch)
            {
                var a=sites[i];
                switch(n.process)
                {
                    case Process.Convert:
                        if(a.kind!=n.medium)continue;
                        var b=Create(n.product,n.product==Medium.Ice?-20:n.product==Medium.Lava?1200:20);
                        if(b.Solid&&OccupiedByPlayer(i))continue;
                        b.fill=a.fill;a=b;
                        break;
                    case Process.Absorb:
                        if(!a.Liquid||a.kind!=n.medium||absorbed>=units)continue;
                        int take=Mathf.Min(a.fill,units-absorbed);
                        a.fill-=(byte)take;
                        absorbed+=take;
                        reservoir[(int)n.medium]+=take;
                        break;
                    case Process.Flammable:a.combustion=1;break;
                    case Process.Fireproof:a.combustion=-1;a.burn=0;break;
                    case Process.Thicken:a.drag=1;break;
                    case Process.Thin:a.drag=0;break;
                    case Process.Halt:a.held=Time.time+n.time;break;
                    case Process.Push:case Process.Pull:case Process.Launch:case Process.Accelerate:case Process.Reflect:
                        a.Velocity=MatterRules.Adjust(a.Velocity,At(i)-at,direction,n.process,n.strength,MatterRules.Get(a.kind).density);
                        if(n.process==Process.Launch)a.held=0;
                        break;
                    default:Wake(i);continue;
                }
                Set(i,a);
            }
            if(absorbed>0)
            {
                terrain.Sound.HitAt(Reaction.Drain,at,.72f);
                Notify(at,Condition.Absorb,absorbed);
            }
        }
    }
}
