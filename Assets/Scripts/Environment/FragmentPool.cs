using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    // The visual shards are pooled. Contacts use the live grid, including
    // holes cut this frame, without waiting for mesh collider cooking.
    public sealed class FragmentPool : MonoBehaviour
    {
        [SerializeField] Transform shard;
        [SerializeField] Material stone,timber;
        [SerializeField] ParticleSystem dust;
        struct Fragment
        {
            public Transform visual;
            public MeshRenderer surface;
            public Vector3 velocity,spin;
            public float held,size,age,ember;
            public Cargo cargo;
            public bool live;
        }
        readonly Fragment[] pool=new Fragment[64];
        VoxelTerrain terrain;
        TerrainVolume grid;
        SurfaceFire fire;
        int cursor;
        public int Active { get; private set; }
        internal void Bind(VoxelTerrain owner,TerrainVolume volume,SurfaceFire flame)
        {terrain=owner;grid=volume;fire=flame;}

        void Awake()
        {
            for(int i=0;i<pool.Length;i++)
            {
                var t=Instantiate(shard,transform);
                t.gameObject.SetActive(false);
                pool[i]=new Fragment{visual=t,surface=t.GetComponent<MeshRenderer>()};
            }
        }

        public void Clear()
        {
            for(int i=0;i<pool.Length;i++)if(pool[i].live)Retire(ref pool[i]);
            cursor=0;dust.Clear();
        }

        void Retire(ref Fragment f)
        {
            f.live=false;f.visual.gameObject.SetActive(false);Active--;
        }

        internal void Dust(Vector3 at,int count)
        {
            var burst=new ParticleSystem.EmitParams {position=at,applyShapeToPosition=true};
            dust.Emit(burst,Mathf.Clamp(count,2,36));
        }

        internal bool Spawn(Vector3 at,Vector3 velocity,Cargo cargo)
        {
            if(Active>=pool.Length)return false;
            while(pool[cursor].live)cursor=(cursor+1)%pool.Length;
            ref Fragment f=ref pool[cursor];
            cursor=(cursor+1)%pool.Length;
            f.live=true;Active++;
            f.age=f.held=f.ember=0;
            f.cargo=cargo;
            f.velocity=Vector3.ClampMagnitude(velocity,15);
            f.spin=Random.insideUnitSphere*620;
            f.size=Size*Mathf.Pow(Mathf.Max(.08f,cargo.fill/255f),1f/3);
            f.surface.sharedMaterial=cargo.kind==Medium.Wood?timber:stone;
            f.visual.SetPositionAndRotation(at,Random.rotation);
            f.visual.localScale=new Vector3(1,.78f,1.16f)*f.size;
            f.visual.gameObject.SetActive(true);
            return true;
        }

        internal void Temper(Vector3 p,float r,int t)=>Affect(p,r,Vector3.zero,Process.Heat,t,0);
        internal void Affect(Vector3 p,float r,Vector3 dir,Process process,float power,float time)
        {
            for(int i=0;i<pool.Length;i++)
            {
                ref var f=ref pool[i];
                if(!f.live)continue;
                Vector3 d=f.visual.position-p;
                if(d.sqrMagnitude>r*r)continue;
                switch(process)
                {
                    case Process.Fireproof:f.cargo.combustion=-1;f.cargo.fuel=0;break;
                    case Process.Flammable:f.cargo.combustion=1;break;
                    case Process.Halt:f.held=Time.time+time;break;
                    case Process.Heat:f.cargo.SetTemperature(power);break;
                    case Process.Charge:
                        if(MatterRules.Get(f.cargo.kind).conductor)f.cargo.charge=Time.time+3;
                        break;
                    default:
                        f.velocity=MatterRules.Adjust(f.velocity,d,dir,process,power,MatterRules.Get(f.cargo.kind).density);
                        if(process==Process.Launch)f.held=0;
                        break;
                }
            }
        }

        internal bool Observe(Vector3 p,float r,Inscription spec,out Vector3 point)
        {
            foreach(var f in pool)
            {
                if(!f.live || (f.visual.position-p).sqrMagnitude>r*r)continue;
                if(spec.condition switch{
                    Condition.Touch=>f.cargo.kind==spec.medium,Condition.Hot=>f.cargo.heat>=spec.degrees,
                    Condition.Cold=>f.cargo.heat<=spec.degrees,Condition.Fire=>f.cargo.fuel>0,_=>false})
                {point=f.visual.position;return true;}
            }
            point=p;return false;
        }

        void Tick(ref Fragment f,float dt)
        {
            Vector3 p=f.visual.position;
            ref var cargo=ref f.cargo;
            ref readonly var rule=ref MatterRules.Get(cargo.kind);
            if(cargo.fuel>0)
            {
                cargo.fuel-=dt;
                if(cargo.fuel<=0){Retire(ref f);return;}
                if(f.ember<=Time.time)
                {
                    f.ember=Time.time+.082f;
                    fire.Flare(p);
                    terrain.Sound.Feed(Bed.Fire,p,.16f);
                }
            }
            else cargo.heat=Mathf.MoveTowards(cargo.heat,20,dt*14);
            if(f.held>Time.time)return;
            f.age+=dt;
            float gravity=terrain.Surface.GravityAt(p);
            f.velocity.y-=9.81f*gravity*dt;
            int n=Mathf.Clamp(Mathf.CeilToInt(f.velocity.magnitude*dt/.075f),1,24);
            for(int s=0;s<n;s++)
            {
                var step=f.velocity*(dt/n);
                for(int axis=0;axis<3;axis++)
                {
                    if(Mathf.Abs(step[axis])<.000001f)continue;
                    Vector3 q=p;
                    q[axis]+=step[axis];
                    Vector3 probe=q;
                    probe[axis]+=Mathf.Sign(step[axis])*f.size*.38f;
                    var cell=VoxelTerrain.GridCell(probe);
                    if(cell.y>=Top-1 && cell.x>=1 && cell.x<Width-1 && cell.z>=1 && cell.z<Width-1)
                    {p=q;continue;}
                    if(!VoxelTerrain.InBounds(cell)){Retire(ref f);return;}
                    int j=Index(cell.x,cell.y,cell.z);
                    bool stone=grid.cells[j].Solid;
                    bool hit=stone || terrain.InTransit(j) || terrain.Surface.Contact(j,ref cargo);
                    if(!hit)
                    {
                        p=q;
                        if(terrain.Surface.sites[j].fill>0 && terrain.Surface.sites[j].Liquid)
                            f.velocity*=.92f;
                        continue;
                    }
                    float speed=Mathf.Abs(f.velocity[axis]);
                    if(stone && cargo.fuel>0 && terrain.Surface.Damp(j))cargo.Quench();
                    if(stone)terrain.StrikeCell(j,cargo,speed*speed*rule.density*f.size);
                    if(speed>3)terrain.Sound.HitAt(cargo.kind==Medium.Wood?Reaction.Timber:Reaction.Rubble,p,.27f);
                    if(cargo.kind==Medium.Glass && speed>3)
                    {Dust(p,3);Retire(ref f);return;}
                    f.velocity[axis]*=-rule.rebound;
                    f.velocity*=1-rule.friction*.5f;
                    f.spin*=.54f;
                    if(axis==1 && step.y<0 && f.velocity.sqrMagnitude<1.25f)
                    {
                        var c=VoxelTerrain.GridCell(p);
                        if(VoxelTerrain.InBounds(c) && terrain.Surface.DepositFragment(Index(c.x,c.y,c.z),cargo))
                        {Retire(ref f);return;}
                    }
                }
            }
            f.visual.position=p;
            f.visual.Rotate(f.spin*dt);
            if(f.age>9 && cargo.fuel<=0)Retire(ref f);
        }

        void Update()
        {
            if(Active==0 || Time.deltaTime<=0)return;
            float dt=Mathf.Min(.05f,Time.deltaTime);
            for(int i=0;i<pool.Length;i++)
            {
                ref var f=ref pool[i];
                if(!f.live)continue;
                if(f.cargo.fuel<=0 && terrain.Distant(f.visual.position))
                {
                    if((Time.frameCount+i)%2!=0)continue;
                    Tick(ref f,dt*2);
                }
                else Tick(ref f,dt);
            }
        }
    }
}
