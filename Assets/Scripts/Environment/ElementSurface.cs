using System.Collections.Generic;
using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    // Fixed point volumes. One full site holds eight litres. Only occupied sites
    // belong to rendering buckets, and only disturbed sites enter the solver.
    [DefaultExecutionOrder(45)]
    public sealed partial class ElementSurface : MonoBehaviour
    {
        [SerializeField] LiquidSheet water,ice;
        [SerializeField,Range(-40,0)] int freezingPoint=-10;
        [SerializeField,Range(512,8192)] int stepsPerTick=4096;
        const int Capacity=255, Limit=32000;
        const float Tick=.05f;
        internal struct Site
        {
            public byte fill,drag,burn;
            public bool film,drop;
            public ushort moved;
            public float held;
            public Medium kind;
            public short degrees;
            public sbyte dx,dz,dy,combustion;
            public sbyte rx,ry,rz;
            // Eighths of m/s and hundredths of a cell, packed only once per site.
            public Vector3 Velocity
            {
                get=>new Vector3(dx,dy,dz)*.125f;
                set
                {
                    dx=Pack(value.x*8);dy=Pack(value.y*8);dz=Pack(value.z*8);
                }
            }
            public Vector3 Remainder
            {
                get=>new Vector3(rx,ry,rz)*.01f;
                set {rx=Pack(value.x*100);ry=Pack(value.y*100);rz=Pack(value.z*100);}
            }
            static sbyte Pack(float v)=>(sbyte)Mathf.Clamp(Mathf.RoundToInt(v),-127,127);
            public void Stop(){dx=dy=dz=rx=ry=rz=0;}
            public float charged,until;
            public bool Solid => kind is Medium.Sand or Medium.Glass or Medium.Metal or Medium.Powder or Medium.Ice or Medium.Rock or Medium.Wood;
            public bool Gas => kind is Medium.Gas or Medium.Steam or Medium.Smoke;
            public bool Liquid => kind<=Medium.Acid;
            public bool Conductor => MatterRules.Get(kind).conductor;
        }

        internal readonly Site[] sites=new Site[Row*SliceStride];
        readonly bool[] queued=new bool[Row*SliceStride];
        readonly Queue<int> awake=new(4096);
        readonly List<int> scratch=new(512);
        readonly HashSet<int>[] buckets=new HashSet<int>[Across*Across];
        static readonly int[] Displacement={Row,1,-1,SliceStride,-SliceStride};
        static readonly int[] Horizontal={1,SliceStride,-1,-SliceStride};
        static readonly int[] Faces={1,-1,SliceStride,-SliceStride,Row,-Row};
        TerrainVolume grid;
        internal bool Blocked(int i)=>grid.cells[i].Solid;
        VoxelTerrain terrain;
        SurfaceFire fire;
        FlowEffects fx;
        float clock,now,reverseUntil,gravityScale=1;
        Vector3 listenerPosition;
        bool hasActor;
        int tick;
        Vector3 reverseAt;
        float reverseSquare;
        public int Count {get;private set;}
        public int Frozen {get;private set;}
        public int Threshold=>freezingPoint;
        public int LastSpread {get;private set;}
        public int Pending=>awake.Count;
        public long WaterUnits {get;private set;}
        public void Initialize(VoxelTerrain owner,TerrainVolume source,SurfaceFire flame)
        {
            terrain=owner;grid=source;fire=flame;
            for(int i=0;i<buckets.Length;i++)buckets[i]=new HashSet<int>();
            water.Init(this,false);ice.Init(this,true);
            fx=gameObject.AddComponent<FlowEffects>();
            fx.Init(water.GetComponent<MeshRenderer>().sharedMaterial);
        }

        static int Bucket(Vector3Int p)=>p.x/Edge+p.z/Edge*Across;
        static Vector3Int Grid(Vector3 v)=>Vector3Int.FloorToInt((v-TerrainVolume.Origin)/Size);
        static bool Valid(Vector3Int p)=>p.x>=1&&p.x<Width-1&&p.z>=1&&p.z<Width-1&&p.y>=2&&p.y<Top-1;
        bool Open(int i)=>!grid.cells[i].Solid && Valid(Coords(i)) && !terrain.InTransit(i);
        static Vector3 At(int i)=>Center(Coords(i));
        static bool Water(Medium m)=>m is Medium.Water or Medium.Ice or Medium.Steam;
        static int Id(Vector3Int p)=>Index(p.x,p.y,p.z);
        public void Clear()
        {
            foreach(var bucket in buckets)
            {
                foreach(int i in bucket)sites[i]=default;
                bucket.Clear();
            }
            while(awake.Count>0)queued[awake.Dequeue()]=false;
            WaterUnits=Count=Frozen=LastSpread=0;
            clock=reverseUntil=0;gravityScale=1;
            water.ResetSheets();ice.ResetSheets();fx.Clear();
            ResetReactions();
            sounding.Clear();
            terrain.Sound.ResetSound();
        }

        void Wake(int i)
        {
            if(queued[i] || sites[i].fill==0)return;
            queued[i]=true;
            awake.Enqueue(i);
        }

        void WakeAround(int i)
        {
            Wake(i);
            foreach(int d in Faces)Wake(i+d);
        }

        // All transfers, including phase changes, use the same bookkeeping.
        void Set(int i,Site value)
        {
            var p=Coords(i);
            var old=sites[i];
            TrackSound(i,old,value);
            int b=Bucket(p);
            if(old.fill!=0)
            {
                if(!old.film && Water(old.kind))WaterUnits-=old.fill;
                if(old.kind==Medium.Ice)Frozen--;
                if(!old.Gas)(old.Solid?ice:water).Dirty(p);
            }
            if(value.fill==0)
            {
                if(old.fill>0){buckets[b].Remove(i);Count--;}
                sites[i]=default;
            }
            else
            {
                if(old.fill==0){buckets[b].Add(i);Count++;}
                if(!value.film && Water(value.kind))WaterUnits+=value.fill;
                if(value.kind==Medium.Ice)Frozen++;
                if(!value.Gas)(value.Solid?ice:water).Dirty(p);
                sites[i]=value;
            }
            WakeAround(i);
        }

        bool Move(int i,int j,int request)
        {
            var a=sites[i];var b=sites[j];
            if(request<=0 || a.fill==0 || !Open(j))return false;
            if(b.fill>0 && a.kind!=b.kind)
            {
                if(!b.Gas && !(j==i-Row && a.Liquid && a.kind!=Medium.Oil && b.kind==Medium.Oil) &&
                   !(j==i-Row && a.Solid && b.Liquid))return false;
                if(a.Gas && b.Gas || b.held>now)return false;
                a.moved=b.moved=(ushort)tick;
                Set(i,b);Set(j,a);
                return true;
            }
            if(b.fill!=0 && (a.Solid || b.held>now))return false;
            int n=Mathf.Min(request,Mathf.Min(a.fill,Capacity-b.fill));
            if(n<=0 || b.fill==0 && Count>=Limit && a.fill>n)return false;
            if(b.fill==0){b=a;b.fill=0;}
            else
            {
                b.Velocity=(b.Velocity*b.fill+a.Velocity*n)/(b.fill+n);
                if(b.Gas)b.until=Mathf.Max(a.until,b.until);
                b.charged=Mathf.Max(a.charged,b.charged);
                b.degrees=(short)((b.degrees*b.fill+a.degrees*n)/(b.fill+n));
                if(n>b.fill)b.combustion=a.combustion;
                b.burn=b.combustion<0?(byte)0:(byte)Mathf.Max(a.burn,b.burn);
            }
            if(a.kind==Medium.Water && !a.drop && n>=32 && (i+tick)%5==0)
                terrain.Sound.Feed(Bed.Flow,At(j),n*(Mathf.Abs(j-i)==1 || Mathf.Abs(j-i)==SliceStride ? .00034f : .0016f));
            a.fill-=(byte)n;b.fill+=(byte)n;
            b.moved=(ushort)tick;
            Set(i,a);Set(j,b);
            return true;
        }

        internal bool PlayerAt(int i)=>OccupiedByPlayer(i);
        internal void SupportMoved(int i)
        {
            if(Count>0)WakeAround(i);
        }

        public void TerrainChanged(Vector3Int lo,Vector3Int hi)
        {
            if(Count==0)return;
            lo=Vector3Int.Max(Vector3Int.one,lo-Vector3Int.one);
            hi=Vector3Int.Min(new Vector3Int(Width-2,Top-2,Width-2),hi+Vector3Int.one);
            for(int z=lo.z;z<=hi.z;z++)
            for(int y=lo.y;y<=hi.y;y++)
            for(int x=lo.x;x<=hi.x;x++)
            {
                int i=Index(x,y,z);
                if(sites[i].fill==0)continue;
                (sites[i].Solid?ice:water).Dirty(new Vector3Int(x,y,z));
                if(grid.cells[i].Solid)
                {
                    // Displace trapped water up the new wall or out of either side.
                    for(int d=1;d<Top && sites[i].fill>0;d++)
                    {
                        foreach(int axis in Displacement)
                        {
                            var q=Coords(i)+(Coords(i+axis)-Coords(i))*d;
                            if(Valid(q) && sites[Id(q)].fill==0 && Open(Id(q))){Move(i,Id(q),255);break;}
                        }
                    }
                }
                WakeAround(i);
            }
        }

        void Step(int i)
        {
            if(sites[i].fill==0)return;
            if(grid.cells[i].Solid)return;
            if(hasActor && ((tick+i)&1)!=0 && !sites[i].Gas && sites[i].burn==0 && (At(i)-listenerPosition).sqrMagnitude>18*18){Wake(i);return;}
            if(sites[i].moved==(ushort)tick){Wake(i);return;}
            if(React(i))return;
            if(sites[i].held>now){Wake(i);return;}
            if(sites[i].Gas){Diffuse(i);return;}
            Transport(i);
        }

        static readonly Unity.Profiling.ProfilerMarker solver=new("Boxsand.Matter.Step");
        static readonly Unity.Profiling.ProfilerMarker render=new("Boxsand.Matter.Surfaces");
        internal void SimulateMatter()
        {
            using var scope=solver.Auto();
            tick++;
            hasActor=Actor;
            if(hasActor)listenerPosition=Actor.position;
            ProcessSources();
            terrain.ExchangeHeat();
            int n=Mathf.Min(stepsPerTick,awake.Count);
            while(n-->0)
            {
                int i=awake.Dequeue();
                queued[i]=false;
                Step(i);
            }
            EffectsTick();
            if((tick&1)==0)SurfaceSounds();
        }

        void LateUpdate()
        {
            if(Time.deltaTime<=0)return;
            clock=Mathf.Min(.1f,clock+Time.deltaTime);
            now=Time.time;
            while(clock>=Tick)
            {
                clock-=Tick;
                SimulateMatter();
            }
            using(render.Auto())
            {
                ice.Draw(buckets,3);
                water.Draw(buckets,4);
            }
        }
    }
}
