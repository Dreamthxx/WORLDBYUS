using System.Collections.Generic;
using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    public sealed partial class ElementSurface
    {
        struct Signal { public Vector3 at;public float end;public Condition type;public int units; }
        readonly Signal[] events=new Signal[128];
        readonly Queue<Vector3> chain=new();
        readonly List<int> conductors=new();
        readonly Dictionary<int,float> wet=new();
        int cursor;
        float arcUntil;
        public void Notify(Vector3 at,Condition type,int amount=1)
        {
            events[cursor++%events.Length]=new Signal{at=at,type=type,end=Time.time+.27f,units=amount};
        }
        void ResetReactions()
        {
            cursor=0;arcUntil=0;
            System.Array.Clear(events,0,events.Length);
            System.Array.Clear(reservoir,0,reservoir.Length);
            chain.Clear();conductors.Clear();wet.Clear();sources.Clear();
        }

        internal float WaterDepth(Vector3 foot)
        {
            var cell=Grid(foot+Vector3.up*.035f);
            float depth=0;
            for(int y=0;y<11&&Valid(cell);y++,cell.y++){
                var v=sites[Id(cell)];
                if(v.kind!=Medium.Water||v.fill==0||v.drop)break;
                depth=Center(cell).y+Size*(v.fill/255f-.5f)-foot.y;
                if(v.fill<240)break;
            }
            return Mathf.Max(0,depth);
        }
        internal MatterSample? SampleAt(Vector3 at){
            var q=Grid(at);if(!Valid(q))return null;
            int i=Id(q);var a=sites[i];
            if(a.fill>0)return new MatterSample(a.kind,a.degrees,a.Velocity,a.charged>now,a.burn>0);
            var cell=grid.cells[i];
            return cell.Solid?new MatterSample(MatterRules.Kind(cell.kind),18,Vector3.zero):null;
        }
        public bool Sense(Vector3 center,float radius,Inscription n,out Vector3 point)
        {
            if(terrain.SenseDebris(center,radius,n,out point))return true;
            point=center;
            radius=Mathf.Min(8,radius+.18f);
            if(n.condition is Condition.Touch or Condition.Hot or Condition.Cold)
            {
                Gather(center,radius);
                foreach(int i in scratch)
                {
                    var a=sites[i];
                    if(n.condition==Condition.Touch?a.kind==n.medium:
                        n.condition==Condition.Hot?a.degrees>=n.degrees:a.degrees<=n.degrees)
                    {point=At(i);return true;}
                }
                if(n.condition==Condition.Touch && n.medium is Medium.Wood or Medium.Rock)
                {
                    var p=Grid(center);
                    if(!Valid(p))return false;
                    int i=Id(p);
                    foreach(int d in Faces)
                        if(grid.cells[i+d].kind==(n.medium==Medium.Wood?Substance.Timber:Substance.Stone))
                        {point=At(i+d);return true;}
                }
                return false;
            }
            foreach(var e in events)
            {
                if(e.end<=Time.time || e.type!=n.condition || (e.at-center).sqrMagnitude>radius*radius)continue;
                if(e.type==Condition.Absorb && e.units<n.count*10*Capacity)continue;
                point=e.at;return true;
            }
            return false;
        }

        internal void Kindle(int i)
        {
            foreach(int d in Faces)Ignite(i+d,360);
        }
        public bool Damp(int i)
        {
            foreach(int d in Faces)
                if(sites[i+d].fill>0 && sites[i+d].kind==Medium.Water)
                {
                    wet[i]=Time.time+3;
                    return true;
                }
            return wet.TryGetValue(i,out float end)&&end>Time.time;
        }

        float nextRipple;
        Vector3 lastRipple;
        public void Footing(Vector3 at,out bool slippery,out bool shocked)
        {
            slippery=shocked=false;
            var p=Grid(at+Vector3.up*.04f);
            if(!Valid(p))return;
            int center=Id(p);
            for(int y=-1;y<=2;y++)
            {
                int i=center+y*Row;
                var a=sites[i];if(a.fill==0)continue;
                float surface=At(i).y-.1f+Size*a.fill/255f;
                if(surface<at.y-.12f)continue;
                slippery|=a.kind==Medium.Ice && surface<at.y+.24f;
                if(a.kind==Medium.Water && Time.time>=nextRipple && (lastRipple-at).sqrMagnitude>.06f)
                {
                    nextRipple=Time.time+.19f;
                    lastRipple=at;
                    at.y=surface+.019f;
                    terrain.Sound.HitAt(Reaction.Step,at,.34f);
                    fx.Ripple(at,.68f);
                    fx.Spray(at,4,1.3f);
                }
                shocked|=a.Conductor && a.charged>Time.time;
            }
        }

        public void Chill(Vector3 at,float radius,int temperature)
        {
            terrain.Temper(at,radius,temperature);
            int beforeIce=Frozen;
            fire.Douse(at,radius);
            Gather(at,radius);
            foreach(int i in scratch)
            {
                var a=sites[i];
                a.degrees=(short)temperature;
                a.burn=0;
                if(a.kind==Medium.Steam)a.kind=Medium.Water;
                if(a.kind==Medium.Lava)a.kind=Medium.Rock;
                if(a.kind==Medium.Water && temperature<=freezingPoint)
                {
                    a.charged=0;a.kind=Medium.Ice;a.drop=false;
                    a.Stop();
                    a.until=Time.time+.04f+Vector3.Distance(at,At(i))*.09f;
                }
                Set(i,a);
            }
            if(temperature>freezingPoint)return;
            // Dry ground gets a thin, walkable frost film.
            var c=Grid(at+Vector3.up*.08f);
            int span=Mathf.Min(20,Mathf.CeilToInt(radius/Size));
            for(int z=-span;z<=span;z++)
            for(int x=-span;x<=span;x++)
            {
                var p=c+new Vector3Int(x,0,z);
                if(!Valid(p) || (Center(p)-at).sqrMagnitude>radius*radius)continue;
                int i=Id(p);
                if(!grid.cells[i-Row].Solid || sites[i].fill>0)continue;
                var frost=Create(Medium.Ice,temperature);
                frost.film=true;
                frost.until=Time.time+Mathf.Sqrt(x*x+z*z)*.018f;
                Add(i,frost,28);
            }
            if(Frozen>beforeIce)terrain.Sound.HitAt(Reaction.Freeze,at,.91f);
            Notify(at,Condition.Freeze);
            fx.Spray(at,20,2.1f,true);
        }

        static bool Fuel(Site a)=>a.combustion>0 || a.combustion==0 &&
            MatterRules.Get(a.kind).fuel>0;
        void Ignite(int i,int degrees)
        {
            var a=sites[i];
            if(a.fill==0 || a.burn>0 || !Fuel(a))return;
            a.degrees=(short)Mathf.Max(a.degrees,degrees);
            int fuel=Mathf.Max(2,MatterRules.Get(a.kind).fuel);
            a.burn=(byte)(fuel<5?1+i%fuel:fuel/2+i%fuel);
            Notify(At(i),Condition.Fire);
            Set(i,a);
        }

        public void Heat(Vector3 at,float radius,int temperature=500)
        {
            terrain.Temper(at,radius,temperature);
            Gather(at,radius);
            foreach(int i in scratch)
            {
                var a=sites[i];
                a.degrees=(short)temperature;
                if(a.film){Set(i,default);continue;}
                if(temperature>=160 && a.combustion>0){Ignite(i,temperature);continue;}
                if(a.kind==Medium.Ice && temperature>0){a.kind=Medium.Water;a.degrees=4;}
                else if(a.kind==Medium.Water && temperature>=100)
                {
                    if(sites[i+Row].kind==Medium.Water && sites[i+Row].fill>0){a.degrees=65;}
                    else {a.kind=Medium.Steam;a.drop=false;a.until=Time.time+4;}
                }
                else if(a.kind==Medium.Sand && temperature>=900)a.kind=Medium.Glass;
                else if(temperature>=160 && Fuel(a)){Ignite(i,temperature);continue;}
                Set(i,a);
            }
            if(temperature>=160)Notify(at,Condition.Fire);
        }

        public int Electrify(Vector3 at,float radius)
        {
            terrain.ChargeLoose(at,radius);
            Gather(at,Mathf.Max(.32f,radius));
            flood.Clear();visited.Clear();conductors.Clear();
            foreach(int i in scratch)if(sites[i].Conductor && visited.Add(i))flood.Enqueue(i);
            bool fresh=false;
            arcUntil=Time.time+3;
            while(flood.Count>0)
            {
                int i=flood.Dequeue();
                if(sites[i].charged<=Time.time)fresh=true;
                sounding.Add(i);
                sites[i].charged=arcUntil;
                conductors.Add(i);
                (sites[i].Solid?ice:water).Dirty(Coords(i));
                foreach(int d in Faces)
                {
                    int j=i+d;
                    if(sites[j].fill==0)continue;
                    if(sites[j].Conductor && visited.Add(j))flood.Enqueue(j);
                    else if(sites[j].kind is Medium.Gas or Medium.Powder)Ignite(j,500);
                }
            }
            LastSpread=conductors.Count;
            if(LastSpread>0)
            {
                terrain.Sound.HitAt(fresh?Reaction.Charge:Reaction.Flick,at,fresh?1.08f:.52f);
                Notify(at,Condition.Shock);
            }
            return LastSpread;
        }

        public void Impact(Vector3 at,float radius,Aspect aspect)
        {
            terrain.Impulse(at,radius,aspect);
            Gather(at,radius);
            int spray=0,shards=0;
            foreach(int i in scratch)
            {
                var a=sites[i];
                if(a.kind==Medium.Ice && aspect!=Aspect.Frost)
                {shards++;if(a.film){Set(i,default);continue;}a.kind=Medium.Water;a.degrees=1;}
                if(a.kind==Medium.Glass || a.kind==Medium.Rock && radius>1.5f ||
                   a.kind==Medium.Wood && radius>.9f || a.kind==Medium.Metal && radius>2.8f)
                {terrain.Eject(At(i),a,at,aspect);Set(i,default);shards++;continue;}
                if((a.kind==Medium.Powder || aspect==Aspect.Fire) && Fuel(a))
                {Ignite(i,450);continue;}
                if(!a.Solid || a.kind is Medium.Powder or Medium.Sand or Medium.Metal or Medium.Wood or Medium.Rock)
                {
                    if(a.Liquid)spray++;
                    Kick(ref a,At(i)-at+Vector3.up*radius*.72f,Random.Range(2,6));
                    Set(i,a);
                }
            }
            if(shards>0)terrain.Sound.HitAt(Reaction.Shatter,at,.9f);
            if(spray>0)terrain.Sound.HitAt(Reaction.Splash,at,.66f);
            if(shards>0)fx.Spray(at,Mathf.Min(45,shards),4,true);
            if(spray>0)fx.Spray(at,Mathf.Min(65,spray),5);
            if(shards>0)Notify(at,Condition.Destroy);
        }

        public void Wind(Vector3 at,float radius,Vector3 direction)
        {
            terrain.AlterSolids(at,radius,direction,Process.Launch,6,0);
            Gather(at,radius);
            foreach(int i in scratch)
            {
                Kick(ref sites[i],direction,5);
                if(sites[i].burn>0){sites[i].burn=0;sites[i].degrees=20;}
                Wake(i);
            }
            fire.Douse(at,radius,false);
        }

        bool React(int i)
        {
            var a=sites[i];
            if(a.degrees>40 && !a.Gas && a.burn==0 && a.kind!=Medium.Lava)
                ExchangeSiteHeat(i,ref a);
            if(a.burn==0 && a.degrees>=(a.combustion>0?160:MatterRules.Get(a.kind).ignition) && Fuel(a))
            {Ignite(i,a.degrees);return true;}
            if(a.burn>0)
            {
                Wake(i);
                if((tick+i)%4==0)terrain.Sound.Feed(Bed.Fire,At(i),.35f);
                if(--sites[i].burn==0)
                {
                    Set(i,default);
                    if(a.kind is Medium.Gas or Medium.Powder && chain.Count<24)
                    {
                        foreach(var v in chain)if((At(i)-v).sqrMagnitude<.9f)return true;
                        chain.Enqueue(At(i));
                    }
                    return true;
                }
                if((i+tick)%4==0)
                {
                    fire.Flare(At(i));
                    foreach(int d in Faces)
                    {
                        Ignite(i+d,400);
                        if(grid.cells[i+d].Rule.flammable)fire.Ignite(i+d);
                    }
                }
            }
            if(a.Gas)
            {
                if(a.until<=now){Set(i,default);return true;}
                Wake(i);
                if(a.kind==Medium.Steam && (i+tick)%2==0)terrain.Sound.Feed(Bed.Steam,At(i),.071f);
                if((i+tick)%4==0)fx.Cloud(At(i),a.kind);
                return false;
            }
            if(a.kind==Medium.Water)
            {
                if(a.degrees>=100 && a.burn==0){a.kind=Medium.Steam;a.until=now+4;Set(i,a);return true;}
                if(a.degrees<=freezingPoint){a.kind=Medium.Ice;a.Stop();a.drop=false;a.until=now;Set(i,a);return true;}
                foreach(int d in Faces)
                    if(grid.cells[i+d].Rule.flammable)wet[i+d]=now+3;
            }
            if(a.kind==Medium.Ice && a.degrees>0)
            {
                if(a.film){Set(i,default);return true;}
                a.kind=Medium.Water;Set(i,a);return true;
            }
            if(a.kind is Medium.Rock or Medium.Metal or Medium.Glass && a.degrees>=MatterRules.Get(a.kind).melt)
            {
                a.kind=Medium.Lava;Set(i,a);return true;
            }
            if(a.kind==Medium.Sand && a.degrees>=MatterRules.Get(a.kind).melt){a.kind=Medium.Glass;Set(i,a);return true;}
            if(a.kind==Medium.Acid)
            {
                Wake(i);
                if((tick+i)%6==0)
                foreach(int d in Faces)
                {
                    int j=i+d;
                    if(sites[j].fill>0 && sites[j].kind is Medium.Metal or Medium.Wood or Medium.Rock)Set(j,default);
                    else if(!terrain.Corrode(j))continue;
                    terrain.Sound.HitAt(Reaction.Corrode,At(i),.48f);
                    a.fill=(byte)Mathf.Max(0,a.fill-52);Set(i,a);return true;
                }
            }
            if(a.kind==Medium.Lava || a.kind==Medium.Metal && a.degrees>=130)
            {
                foreach(int d in Faces)
                {
                    int j=i+d;
                    if(grid.cells[j].Rule.flammable)fire.Ignite(j);
                    var b=sites[j];if(b.fill==0)continue;
                    if(b.kind is Medium.Water or Medium.Ice)
                    {
                        b.kind=Medium.Steam;b.degrees=110;b.until=now+3;
                        terrain.Sound.HitAt(Reaction.Quench,At(j),.76f);
                        Set(j,b);fx.Cloud(At(j),Medium.Steam);
                        if(a.kind==Medium.Lava)a.kind=Medium.Rock;
                        a.degrees=80;Set(i,a);return true;
                    }
                    if(a.kind==Medium.Lava && b.kind==Medium.Metal && b.degrees<a.degrees-30)
                    {b.degrees=(short)(a.degrees-30);Set(j,b);}
                    if(b.kind==Medium.Sand && a.degrees>=900){b.kind=Medium.Glass;Set(j,b);}
                    Ignite(j,a.degrees);
                }
            }
            return false;
        }

        Vector3 ArcPoint(int i)=>At(i)+Vector3.up*(Size*sites[i].fill/255f-.055f);
        void EffectsTick()
        {
            if(chain.Count>0)
            {
                var p=chain.Dequeue();
                Heat(p,1.6f);
                terrain.Explode(p,1.4f,Aspect.Fire);
                fx.Spray(p,16,4,true);
            }
            if(arcUntil<=now || conductors.Count==0 || tick%2!=0)return;
            bool heard=false;
            for(int n=0;n<Mathf.Min(14,1+conductors.Count/38);n++)
            {
                int i=conductors[Random.Range(0,conductors.Count)];
                if(sites[i].charged<=now)continue;
                int d=Horizontal[Random.Range(0,4)];
                int side=Mathf.Abs(d)==1?SliceStride:1;
                Vector3 start=ArcPoint(i);
                for(int j=0;j<7;j++)
                {
                    int next=i+d;
                    if(sites[next].charged<=now)break;
                    i=next;
                    if(Random.value<.4f && sites[i+side].charged>now)i+=side;
                    if(!heard && tick%8==0)
                    {
                        terrain.Sound.HitAt(Reaction.Flick,start,.27f);
                        heard=true;
                    }
                    fx.Arc(start,ArcPoint(i),j%3==1);
                    start=ArcPoint(i);
                }
            }
        }
    }
}
