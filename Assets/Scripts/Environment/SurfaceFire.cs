using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    // Only burning surfaces enter this list. Stone can carry short-lived burning
    // residue, while timber is consumed and can ignite its neighbours.
    public sealed class SurfaceFire : MonoBehaviour
    {
        [SerializeField] ParticleSystem flames, smoke, sparks;
        [SerializeField] Light glow;
        const int Limit=96;
        struct HotSpot { public int index; public float life; }
        readonly HotSpot[] active=new HotSpot[Limit];
        TerrainVolume grid;
        VoxelTerrain terrain;
        float elapsed;
        int replacement;
        public int Count { get; private set; }

        internal bool Touches(Vector3 feet)
        {
            for(int j=0;j<Count;j++){
                var delta=Center(Coords(active[j].index))-feet;
                if(delta.y>=-.35f&&delta.y<.65f&&delta.x*delta.x+delta.z*delta.z<.16f)return true;
            }
            return false;
        }

        public void Initialize(VoxelTerrain owner,TerrainVolume volume)
        {
            terrain=owner;grid=volume;
        }

        public void Clear()
        {
            Count=0;
            elapsed=0;
            flames.Clear();smoke.Clear();sparks.Clear();
            glow.enabled=false;
        }

        public void Douse(Vector3 at,float radius,bool wet=true)
        {
            int before=Count;
            for(int j=Count-1;j>=0;j--)
                if((Center(Coords(active[j].index))-at).sqrMagnitude<=radius*radius)
                    active[j]=active[--Count];
            if(wet && Count<before)terrain.Sound.HitAt(Reaction.Quench,at,.73f);
        }

        public void Scorch(int hole,Vector3 center,bool hot)
        {
            var p=Coords(hole);
            Vector3 direction=((Vector3)p-center).normalized;
            for(int n=1;n<=4;n++)
            {
                Vector3Int q=p+Vector3Int.RoundToInt(direction*n);
                if(q.x<0||q.x>=Width||q.y<0||q.y>=Top||q.z<0||q.z>=Width)return;
                int i=Index(q.x,q.y,q.z);
                if(!grid.cells[i].Solid)continue;
                Ignite(i,hot); return;
            }
        }

        int nextFlare,emitted;
        public void Flare(Vector3 p)
        {
            if(nextFlare!=Time.frameCount){nextFlare=Time.frameCount;emitted=0;}
            if(emitted++>=36)return;
            Emit(flames,p+Vector3.up*.17f,Vector3.up*1.1f,Random.Range(.48f,.88f),.48f);
            if(Random.value<.24f)Emit(smoke,p+Vector3.up*.36f,Vector3.up*1.1f,.7f,1.4f);
        }

        internal float Take(int index)
        {
            for(int j=0;j<Count;j++)
            {
                if(active[j].index!=index)continue;
                float life=active[j].life;
                active[j]=active[--Count];
                return life;
            }
            return 0;
        }

        public void Ignite(int i,bool hot=true,float remaining=0)
        {
            if(!grid.cells[i].Solid || grid.cells[i].kind==Substance.Foundation)return;
            if(grid.cells[i].combustion<0 || terrain.Surface.Damp(i))return;
            for(int k=0;k<Count;k++)if(active[k].index==i)return;
            float seconds=grid.cells[i].Rule.flammable ? Random.Range(1.2f,2.7f) :
                hot ? Random.Range(2.2f,4.7f) : Random.Range(.5f,1.15f);
            int slot=Count;
            if(Count<Limit) Count++;
            else
            {
                // Keep burning fuel alive, recycle short-lived residue for new hits.
                for(int n=0;n<Limit;n++)
                {
                    replacement=(replacement+1)%Limit;
                    if(grid.cells[active[replacement].index].Rule.flammable)continue;
                    slot=replacement;break;
                }
                if(slot==Limit)return;
            }
            active[slot]=new HotSpot {index=i,life=remaining>0?remaining:seconds};
            terrain.Surface.Notify(Center(Coords(i)),Condition.Fire);
        }

        Vector3 Exposed(int i)
        {
            Vector3 normal=Vector3.zero;
            for(int a=0;a<3;a++)
            {
                if(!grid.cells[i+Steps[a]].Solid)normal[a]=1;
                else if(!grid.cells[i-Steps[a]].Solid)normal[a]=-1;
            }
            return normal.normalized;
        }

        internal ParticleSystem CopyFlames(Transform parent)=>Instantiate(flames,parent);
        internal static void Emit(ParticleSystem ps,Vector3 at,Vector3 velocity,float size,float life)
        {
            var particle=new ParticleSystem.EmitParams {position=at,velocity=velocity,startSize=size,startLifetime=life,startColor=new Color(Random.value,1,1,1)};
            ps.Emit(particle,1);
        }

        void Update()
        {
            if(Count==0){glow.enabled=false;return;}
            elapsed+=Time.deltaTime;
            const float tick=1f/15;
            if(elapsed<tick)return;
            float dt=Mathf.Min(.2f,elapsed);
            elapsed-=tick;
            if(elapsed>=tick)elapsed=0;
            else dt=tick;
            Vector3 lightAt=Vector3.zero;
            int visible=0;
            for(int j=Count-1;j>=0;j--)
            {
                int i=active[j].index;
                if(terrain.Surface.Damp(i))
                {
                    terrain.Sound.HitAt(Reaction.Quench,Center(Coords(i)),.56f);
                    active[j]=active[--Count];continue;
                }
                bool wood=grid.cells[i].Rule.flammable;
                active[j].life-=dt;
                if(!grid.cells[i].Solid || active[j].life<=0)
                {
                    active[j]=active[--Count];
                    if(wood)terrain.Consume(i);
                    continue;
                }
                Vector3 normal=Exposed(i);
                if(normal==Vector3.zero)continue;
                if(wood)terrain.Warm(i,420);
                if(wood && Random.value<.16f)
                {
                    int next=i+Steps[Random.Range(0,3)]*(Random.value<.5f ? -1 : 1);
                    if(grid.cells[next].Rule.flammable && Exposed(next)!=Vector3.zero) Ignite(next);
                }
                terrain.Surface.Kindle(i);
                Vector3 at=Center(Coords(i))+normal*.145f;
                terrain.Sound.Feed(Bed.Fire,at,(wood?.73f:.29f)*Mathf.Clamp01(active[j].life*3));
                lightAt+=at;visible++;
                float size=Random.Range(.52f,1.04f)*Mathf.Clamp01(active[j].life*3);
                Emit(flames,at+Vector3.up*size*.09f,Vector3.up*Random.Range(.4f,1.18f)+Random.insideUnitSphere*.24f,size,.49f);
                if(Random.value<.14f)Emit(smoke,at+Vector3.up*.23f,new Vector3(.33f,1.1f,0),size*1.18f,1.65f);
                if(Random.value<.17f)Emit(sparks,at,Random.insideUnitSphere*1.5f+Vector3.up*2,.042f,.6f);
            }
            glow.enabled=visible>0;
            if(visible>0)
            {
                glow.transform.position=lightAt/visible+Vector3.up*.52f;
                glow.intensity=Mathf.Min(5,visible*.45f)*Random.Range(.75f,1.2f);
            }
        }
    }
}
