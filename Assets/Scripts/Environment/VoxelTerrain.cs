using System.Collections.Generic;
using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    [DefaultExecutionOrder(30)]
    public sealed partial class VoxelTerrain : MonoBehaviour
    {
        [SerializeField,Range(1,8)] int chunksPerFrame=3;
        [SerializeField] SurfaceFire fire;
        [SerializeField] FragmentPool debris;
        [SerializeField] VoxelChunk[] chunks;
        readonly TerrainVolume terrain=new();
        readonly SurfaceNets builder=new();
        readonly Queue<int> pending=new();
        readonly bool[] dirty=new bool[Across*Across*Height];
        readonly int[] candidates=new int[48];
        readonly List<int> changed=new();
        Cell[] original;
        readonly System.Collections.BitArray touched=new(Row*SliceStride);
        void TrackChange(int index)
        {
            if(touched[index])return;
            touched[index]=true;
            changed.Add(index);
        }
        const int MaxQueued=96;
        readonly Queue<(Vector3 at,float radius,Aspect aspect)> blasts=new(MaxQueued);
        int budget;
        public int Removed { get; private set; }
        public int Burning => fire.Count;
        internal bool TouchesFire(Vector3 feet)=>fire.Touches(feet);
        public int Pending => pending.Count+blasts.Count;
        public int Rebuilds { get; private set; }
        public int RockCount => debris.Active;

        internal WorldAcoustics Sound {get;private set;}
        internal Layer ImpactLayer(Vector3 point,Vector3 normal)
        {
            for(int i=0;i<3;i++)
            {
                var c=Vector3Int.FloorToInt((point-normal*(.035f+i*.1f)-TerrainVolume.Origin)/Size);
                if((uint)c.x>=Width || (uint)c.y>=Top || (uint)c.z>=Width)break;
                switch(terrain.cells[Index(c.x,c.y,c.z)].kind)
                {
                    case Substance.Timber:return Layer.Wood;
                    case Substance.Soil:return Layer.Dust;
                    case Substance.Stone:case Substance.Foundation:return Layer.Rock;
                }
            }
            return Layer.Dust;
        }

        internal void BindAudio(SpellEffects effects,Transform actor,Transform view)
        {
            if(!Sound)Sound=gameObject.AddComponent<WorldAcoustics>();
            Sound.Bind(effects,actor,view);
        }

        void Awake()
        {
            if(!Sound)Sound=gameObject.AddComponent<WorldAcoustics>();
            original=(Cell[])terrain.cells.Clone();
            fire.Initialize(this,terrain);
            debris.Bind(this,terrain,fire);
            surface.Initialize(this,terrain,fire);
            foreach(var chunk in chunks) if(chunk)chunk.Prepare();
        }

        public void ResetGround()
        {
            if(original==null)return;
            foreach(int i in changed)terrain.cells[i]=original[i];
            changed.Clear();
            touched.SetAll(false);
            ClearMotion();
            surface.Clear();
            breaks.Clear();
            RestartSearch();
            Removed=Rebuilds=Collapsed=0;
            pending.Clear();
            blasts.Clear();
            budget=0;
            System.Array.Clear(dirty,0,dirty.Length);
            foreach(var chunk in chunks) if(chunk)chunk.Restore();
            Sound.ResetSound();
            fire.Clear();
            debris.Clear();
        }

        // Duplicate dirty requests in one frame are coalesced before recooking physics.
        void Mark(Vector3Int lo,Vector3Int hi)
        {
            surface.TerrainChanged(lo,hi);
            lo=Vector3Int.Max(Vector3Int.zero,lo-Vector3Int.one);
            hi=Vector3Int.Min(new Vector3Int(Width-1,Top-1,Width-1),hi+Vector3Int.one);
            for(int z=lo.z/Edge;z<=hi.z/Edge;z++)
            for(int y=lo.y/Edge;y<=hi.y/Edge;y++)
            for(int x=lo.x/Edge;x<=hi.x/Edge;x++)
            {
                int id=Chunk(x,y,z);
                if(dirty[id]||!chunks[id])continue;
                dirty[id]=true;
                pending.Enqueue(id);
            }
        }

        // Damage belongs to a face of the surviving solid, never to an empty cell.
        void BreakCell(int i)
        {
            TrackChange(i);
            fire.Take(i);heat.Remove(i);
            terrain.cells[i]=default;
            Removed++;
            LostSupport(i);
            for(int a=0;a<3;a++)
            for(int side=0;side<2;side++)
            {
                int j=i+(side==0?1:-1)*Steps[a];
                if(!terrain.cells[j].Solid)continue;
                TrackChange(j);
                terrain.cells[j].exposed|=(byte)(1<<(a*2+side));
            }
        }

        public bool Corrode(int i)
        {
            ref var c=ref terrain.cells[i];
            if(!c.Solid || c.kind==Substance.Foundation || budget>=12)return false;
            TrackChange(i);
            int damage=45-c.Rule.resistance/2;
            if(c.health>damage)c.health-=(byte)damage;
            else
            {
                budget++;
                BreakCell(i);
                var p=Coords(i);
                Mark(p,p);
                surface.Notify(Center(p),Condition.Destroy);
            }
            return true;
        }

        public void Consume(int i)
        {
            ref Cell c=ref terrain.cells[i];
            if(!c.Rule.flammable)return;
            TrackChange(i);
            BreakCell(i);
            var p=Coords(i);
            Mark(p,p);
        }

        public void Explode(Vector3 at,float radius,Aspect aspect)
        {
            if(!isActiveAndEnabled)return;
            if(budget>=12 || blasts.Count>0)
            {
                if(blasts.Count<MaxQueued) blasts.Enqueue((at,radius,aspect));
                return;
            }
            Carve(at,radius,aspect);
        }

        void Carve(Vector3 at,float radius,Aspect aspect)
        {
            radius=Mathf.Clamp(radius,.45f,3.6f);
            Vector3 center=(at-TerrainVolume.Origin)/Size-Vector3.one*.5f;
            float r=radius/Size;
            var low=Vector3Int.Max(Vector3Int.zero,Vector3Int.FloorToInt(center-Vector3.one*r));
            var high=Vector3Int.Min(new Vector3Int(Width-1,Top-1,Width-1),Vector3Int.CeilToInt(center+Vector3.one*r));
            if(low.x>high.x || low.y>high.y || low.z>high.z)return;
            surface.Impact(at,radius,aspect);
            budget+=radius>2.8f ? 4 : radius>1.6f ? 2 : 1;
            var min=high;
            var max=low;
            int before=Removed,count=0;
            Vector3 sum=Vector3.zero;
            bool wood=false;
            sampled=hotSamples=0;
            if(aspect==Aspect.Frost) fire.Douse(at,radius);
            for(int z=low.z;z<=high.z;z++)
            for(int y=low.y;y<=high.y;y++)
            for(int x=low.x;x<=high.x;x++)
            {
                int i=Index(x,y,z);
                ref var c=ref terrain.cells[i];
                if(!c.Solid || c.kind==Substance.Foundation)continue;
                Vector3 d=new Vector3(x,y,z)-center;
                if(d.sqrMagnitude>=r*r)continue;
                var rule=c.Rule;
                int damage=Mathf.CeilToInt(320*(1-d.sqrMagnitude/(r*r)))-rule.resistance;
                if(damage<=0)continue;
                TrackChange(i);
                if(damage<c.health)
                {
                    c.health-=(byte)damage;
                    if(aspect==Aspect.Fire && rule.flammable)fire.Ignite(i);
                    continue;
                }
                wood|=c.kind==Substance.Timber;
                SampleCell(i,aspect);
                BreakCell(i);
                sum+=d;
                Vector3Int pos=new(x,y,z);
                min=Vector3Int.Min(min,pos);max=Vector3Int.Max(max,pos);
                // Keep a bounded, spatially varied sample of the cavity's rim.
                if(d.sqrMagnitude<r*r*.47f)continue;
                int pick=count<candidates.Length ? count : Random.Range(0,count+1);
                if(pick<candidates.Length)candidates[pick]=i;
                count++;
            }
            if(Removed==before)return;
            Mark(min,max);
            surface.Notify(at,Condition.Destroy,Removed-before);
            if(aspect==Aspect.Fire || aspect==Aspect.Arcane)
                for(int n=0;n<Mathf.Min(count,candidates.Length);n++)
                    fire.Scorch(candidates[n],center,aspect==Aspect.Fire);
            Sound.HitAt(wood?Reaction.Timber:Reaction.Rubble,at,Mathf.Min(.94f,.3f+.017f*(Removed-before)));
            Scatter(at,-sum.normalized,radius);
        }

        void LateUpdate()
        {
            if(Time.deltaTime<=0)return;
            while(budget<12 && blasts.Count>0)
            {
                var item=blasts.Dequeue();
                Carve(item.at,item.radius,item.aspect);
            }
            budget=0;
            CheckSupports();
            MoveStructures();
            for(int n=0;n<chunksPerFrame && pending.Count>0;n++)
            {
                int id=pending.Dequeue();
                dirty[id]=false;
                chunks[id].Rebuild(terrain,builder);
                Rebuilds++;
            }
        }
    }
}
