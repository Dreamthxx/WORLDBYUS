using System.Collections.Generic;
using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    public sealed partial class VoxelTerrain
    {
        struct Block
        {
            public int source;
            public Cell cell;
            public Cargo cargo;
        }
        sealed class Mass
        {
            public readonly List<Block> cells=new(128);
            public FallingMesh view;
            public Vector3 center,velocity,offset;
            public Vector3Int shift;
            public float held,density,ember;
            public bool fractured;
        }
        const int MaxMovingCells=12288;
        readonly Mass[] masses=new Mass[12];
        readonly Dictionary<int,Mass> moving=new(2048);
        public int MovingBlocks=>moving.Count;
        internal bool InTransit(int index)=>moving.Count!=0 && moving.ContainsKey(index);
        static int Stride(Vector3Int c)=>c.x+c.y*Row+c.z*SliceStride;
        internal bool CanDetach(int count)
        {
            if(count>MaxMovingCells)return true;
            if(moving.Count+count>MaxMovingCells)return false;
            foreach(var m in masses)if(m==null || m.cells.Count==0)return true;
            return false;
        }

        void ClearMotion()
        {
            moving.Clear();
            foreach(var m in masses)
            {
                if(m==null)continue;
                m.view.Hide();m.cells.Clear();
            }
            heat.Clear();thermalWork.Clear();thermalQueued.Clear();
        }

        void Detach(List<int> indices,Vector3Int lo,Vector3Int hi)
        {
            Vector3 center=(Center(lo)+Center(hi))*.5f;
            if(indices.Count>MaxMovingCells)
            {
                // Extreme case: fracture into sampled debris instead of allocating
                // an unbounded collider. Regular islands are deferred when busy.
                sampled=hotSamples=0;
                foreach(int i in indices){SampleCell(i,Aspect.Wind);BreakCell(i);}
                Scatter(center,Vector3.down,2);
                return;
            }
            int slot=0;
            while(masses[slot]!=null && masses[slot].cells.Count!=0)slot++;
            var m=masses[slot]??=new Mass();
            if(m.view==null)
            {
                Material mat=null;
                foreach(var chunk in chunks)if(chunk){mat=chunk.GetComponent<MeshRenderer>().sharedMaterial;break;}
                m.view=new FallingMesh(transform,mat);
            }
            m.velocity=m.offset=Vector3.zero;
            m.shift=Vector3Int.zero;
            m.held=m.ember=m.density=0;m.fractured=false;
            m.center=center;
            foreach(int i in indices)
            {
                var cargo=TakeCargo(i);
                m.cells.Add(new Block{source=i,cell=terrain.cells[i],cargo=cargo});
                moving.Add(i,m);
                m.density+=MatterRules.Get(cargo.kind).density;
                TrackChange(i);
                terrain.cells[i]=default;
            }
            m.density/=indices.Count;
            m.view.Begin();
            foreach(var b in m.cells)
                for(int axis=0;axis<3;axis++)
                for(int side=-1;side<=1;side+=2)
                    if(!moving.TryGetValue(b.source+side*Steps[axis],out var adj) || adj!=m)
                        m.view.Face(Center(Coords(b.source)),b.cell,axis,side);
            m.view.Show();
            Sound.HitAt(m.density<1?Reaction.Timber:Reaction.Rubble,center,.61f);
        }

        void AffectMasses(Vector3 p,float r,Vector3 dir,Process process,float power,float duration)
        {
            foreach(var m in masses)
            {
                if(m==null || m.cells.Count==0)continue;
                bool touched=false;
                for(int k=0;k<m.cells.Count;k++)
                {
                    var b=m.cells[k];
                    if((Center(Coords(b.source))+m.offset-p).sqrMagnitude>r*r)continue;
                    touched=true;
                    if(process==Process.Heat)b.cargo.SetTemperature(power);
                    else if(process==Process.Flammable)b.cargo.combustion=b.cell.combustion=1;
                    else if(process==Process.Fireproof){b.cargo.combustion=b.cell.combustion=-1;b.cargo.fuel=0;}
                    else break;
                    m.cells[k]=b;
                }
                if(!touched)continue;
                if(process==Process.Halt)m.held=Time.time+duration;
                if(process==Process.Launch)m.held=0;
                m.velocity=MatterRules.Adjust(m.velocity,m.center+m.offset-p,dir,process,power,m.density);
            }
        }

        bool Advance(Mass m,int axis,int sign)
        {
            Vector3Int next=m.shift;
            next[axis]+=sign;
            int shift=Stride(next);
            foreach(var b in m.cells)
            {
                int i=b.source+shift;
                if(!InBounds(Coords(b.source)+next))return false;
                if(moving.TryGetValue(i,out var other))
                {
                    if(other==m)continue;
                    float impulse=(m.velocity[axis]-other.velocity[axis])*.5f;
                    if(other.held<=Time.time)other.velocity[axis]+=impulse;
                    return false;
                }
                if(surface.PlayerAt(i))return false;
                if(terrain.cells[i].Solid)
                {
                    float v=m.velocity[axis];
                    StrikeCell(i,b.cargo,v*v*m.density*.72f);
                    m.fractured|=v*v>Mathf.Max(10,b.cell.health*.49f);
                    return false;
                }
                if(surface.sites[i].fill>0 && surface.sites[i].Solid)
                {
                    var cargo=b.cargo;
                    surface.Contact(i,ref cargo);
                    return false;
                }
            }
            int old=Stride(m.shift);
            foreach(var b in m.cells)moving.Remove(b.source+old);
            m.shift=next;
            foreach(var b in m.cells)
            {
                moving.Add(b.source+shift,m);
                surface.SupportMoved(b.source+old);
            }
            return true;
        }

        void Land(Mass m)
        {
            var lo=Coords(m.cells[0].source)+m.shift;
            var hi=lo;
            int shift=Stride(m.shift);
            int broken=0;
            foreach(var b in m.cells)
            {
                int i=b.source+shift;
                moving.Remove(i);
                var pos=Coords(i);
                lo=Vector3Int.Min(lo,pos);hi=Vector3Int.Max(hi,pos);
                if(b.cell.health==0 || m.fractured && (b.source%5==0 || m.cells.Count<4))
                {
                    if(b.cell.health!=0)
                        debris.Spawn(Center(pos),Random.insideUnitSphere*2+Vector3.up*2,b.cargo);
                    broken++;Removed++;
                    continue;
                }
                TrackChange(i);
                terrain.cells[i]=b.cell;
                if(b.cargo.heat>28)Warm(i,b.cargo.heat);
                if(b.cargo.fuel>0)fire.Ignite(i,true,b.cargo.fuel);
            }
            if(broken!=0)
            {
                debris.Dust(m.center+m.offset,broken);
                surface.Notify(m.center+m.offset,Condition.Destroy,broken);
                foreach(var b in m.cells)if(!terrain.cells[b.source+shift].Solid)LostSupport(b.source+shift);
            }
            topologyChanged=true;
            Mark(lo,hi);
            Sound.HitAt(m.density<1?Reaction.Timber:Reaction.Rubble,m.center+m.offset,.87f);
            m.view.Hide();m.cells.Clear();
        }

        void MoveStructures()
        {
            if(moving.Count==0)return;
            foreach(var m in masses)
            {
                if(m==null || m.cells.Count==0)continue;
                bool far=Distant(m.center+m.offset);
                if(far && (Time.frameCount&1)==0)continue;
                float dt=Mathf.Min(.08f,Time.deltaTime*(far?2:1));
                bool emit=Time.time>=m.ember;
                if(emit)m.ember=Time.time+.09f;
                for(int k=0;k<m.cells.Count;k++)
                {
                    var b=m.cells[k];
                    int i=b.source+Stride(m.shift);
                    if(surface.sites[i].fill>0)surface.Contact(i,ref b.cargo);
                    if(b.cargo.fuel>0)
                    {
                        b.cargo.fuel-=dt;
                        if(b.cargo.fuel<=0)b.cell.health=0;
                        if(emit)
                        {
                            var p=Center(Coords(i));
                            fire.Flare(p);
                            Sound.Feed(Bed.Fire,p,.14f);
                        }
                    }
                    m.cells[k]=b;
                }
                if(Time.time<m.held)continue;
                m.velocity.y=Mathf.Clamp(m.velocity.y-dt*9.81f*surface.GravityAt(m.center+m.offset),-15,15);
                m.offset+=m.velocity*dt;
                bool land=false;
                for(int axis=0;axis<3 && !land;axis++)
                {
                    int delta=Mathf.RoundToInt(m.offset[axis]/Size)-m.shift[axis];
                    int sign=delta>0?1:-1;
                    for(int n=0;n<Mathf.Abs(delta);n++)
                    {
                        if(Advance(m,axis,sign))continue;
                        m.offset[axis]=m.shift[axis]*Size;
                        m.velocity[axis]=0;
                        land=axis==1 && sign<0;
                        break;
                    }
                }
                if(land)Land(m);
                else m.view.Move(m.offset);
            }
        }

        void OnDestroy()
        {
            foreach(var m in masses)m?.view?.Dispose();
        }
    }
}
