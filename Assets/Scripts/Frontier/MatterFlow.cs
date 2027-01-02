using System.Collections.Generic;
using Boxsand.Magic;
using Boxsand.Environment;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    // Queues contain global cell keys, never references into an evictable page.
    // Cells at rest leave the solver until their support, heat or neighbours change.
    internal sealed partial class WildMatter
    {
        readonly WorldStore db;
        readonly WorldAcoustics audio;
        readonly FlowEffects fx;
        readonly ParticleSystem flames;
        readonly Queue<Vector3Int> near=new(),far=new();
        readonly HashSet<Vector3Int> pending=new(),moved=new();
        internal Vector3Int observer;
        int tick,flashes;
        const int NearRadius2=32*32*Units*Units;
        float elapsed;
        internal int Pending=>pending.Count;
        internal int LastWork {get;private set;}
        internal int Hot {get;private set;}
        internal int Removed {get;private set;}
        internal WildMatter(WorldStore storage,WorldAcoustics output,FlowEffects spray,ParticleSystem effects,
            Transform root,Material stone,Material plants)
        {
            db=storage;audio=output;fx=spray;flames=effects;
            bodyRoot=root;bodyStone=stone;bodyPlants=plants;
            db.Wake=Wake;
        }
        void Wake(Vector3Int p)
        {
            if(!pending.Add(p))return;
            if((p-observer).sqrMagnitude<NearRadius2)near.Enqueue(p);
            else far.Enqueue(p);
        }
        internal void Advance(float dt)
        {
            elapsed=Mathf.Min(.16f,elapsed+dt);
            while(elapsed>=.05f){elapsed-=.05f;StepMatter();}
            DebrisTick(dt);
        }
        internal void StepMatter()
        {
            tick++;flashes=0;LastWork=0;Hot=0;moved.Clear();
            EmitSources();
            Solve(near,2200,.05f);
            if((tick&3)==0)Solve(far,520,.2f);
            BurnBodies();
            Supports();
        }
        void Solve(Queue<Vector3Int> q,int budget,float dt)
        {
            int count=Mathf.Min(q.Count,budget);
            for(int i=0;i<count;i++)
            {
                var p=q.Dequeue();pending.Remove(p);
                if(!db.pages.ContainsKey(Chunk(p)))continue;
                bool distant=(p-observer).sqrMagnitude>=NearRadius2;
                if(distant!=(q==far)||moved.Contains(p)){Wake(p);continue;}
                if(!CavernStream.KeepPage(Chunk(p)-Chunk(observer)) && db.pages[Chunk(p)].activeUntil<=Time.time)continue;
                var v=db.Get(p);
                if(!v.Active)continue;
                LastWork++;
                bool refresh=false;
                if(v.charge>0){
                    v.charge=Mathf.Max(0,v.charge-dt);refresh=v.charge==0;
                    if(!distant){
                        audio.Feed(Bed.Current,db.Local(p),.28f);
                        if(flashes<6 && ((tick+p.x+p.z)&7)==0){
                            flashes++;var at=db.Local(p);
                            fx.Arc(at,at+Random.insideUnitSphere*.55f,true);
                        }
                    }
                }
                if(v.fixture&&v.flame>0){
                    // A wick at equilibrium sleeps until a neighbour changes.
                    // Charge still decays, including on metal lamp housings.
                    if(v.charge>0||refresh){db.Put(p,v,refresh,false);if(v.charge>0)Wake(p);}
                    Wick(p,v);
                    continue;
                }
                if(v.flame>0 || v.kind==Medium.Lava){
                    if(Burn(p,ref v,dt,distant))continue;
                    Wake(p);
                }
                if(v.charge>0)Wake(p);
                if(!v.Fluid){db.Put(p,v,refresh,false);continue;}
                if(v.hold>0){v.hold=Mathf.Max(0,v.hold-dt);db.Put(p,v,false,false);Wake(p);continue;}
                if(v.gravityTime>0){v.gravityTime-=dt;Wake(p);}
                if(v.Gas && v.kind!=Medium.Gas){
                    v.fill=(short)Mathf.Max(0,v.fill-32);
                    if(v.fill==0){db.Put(p,default);continue;}
                    Wake(p);
                }
                if(v.kind==Medium.Acid && (tick%4==0)){
                    foreach(var f in Faces){
                        var other=db.Get(p+f);
                        if(!other.Solid||other.kind==Medium.Glass)continue;
                        Damage(p+f,other,50,Aspect.Void,Vector3.up);
                        v.fill=(short)Mathf.Max(0,v.fill-170);break;
                    }
                }
                if(v.fill==0){db.Put(p,default);continue;}
                if(v.kind==Medium.Acid)Wake(p);
                Flow(p,v,dt,refresh);
            }
        }

        void Flow(Vector3Int p,Voxel v,float dt,bool refresh)
        {
            float scale=v.Gas?-.16f:v.gravityTime>0?v.gravity:1;
            var down=scale<0?Vector3Int.up:Vector3Int.down;
            v.velocity.y=Mathf.Clamp(v.velocity.y-13*dt*scale,-12,12);
            v.remainder+=v.velocity*(dt/Step);
            var dest=p;
            for(int pass=0;pass<6;pass++)
            {
                bool advanced=false;
                for(int axis=0;axis<3;axis++)
                {
                    if(Mathf.Abs(v.remainder[axis])<.99f)continue;
                    int sign=v.remainder[axis]>0?1:-1;
                    var next=dest;next[axis]+=sign;
                    var b=db.Get(next);
                    if(b.Solid || b.Fluid){
                        v.velocity[axis]=0;v.remainder[axis]=0;continue;
                    }
                    dest=next;v.remainder[axis]-=sign;advanced=true;
                }
                if(!advanced)break;
            }
            if(dest!=p)
            {
                db.Put(p,default);db.Put(dest,v);moved.Add(dest);
                if(v.Gas)fx.Cloud(db.Local(dest),v.kind);
                else audio.Feed(Bed.Flow,db.Local(dest),.28f);
                return;
            }
            var below=db.Get(p+down);
            if(!below.Solid&&!below.Fluid){
                db.Put(p,v,refresh,false);Wake(p);return;
            }
            if(below.Fluid && below.kind==v.kind && below.fill<1000){
                Send(p+down,below,ref v,1000-below.fill);refresh=true;
                if(v.fill==0){db.Put(p,default);return;}
            }
            if(below.Fluid && !below.Gas && !v.Gas && below.kind!=v.kind &&
                MatterRules.Get(v.kind).density>MatterRules.Get(below.kind).density){
                db.Put(p,below);db.Put(p+down,v);moved.Add(p+down);return;
            }
            if(v.velocity.y*scale< -4){
                if(flashes++<4)fx.Spray(db.Local(p),5,1.8f);
                audio.HitAt(Reaction.Splash,db.Local(p),.55f);
            }
            v.velocity.y=0;v.remainder.y=0;
            v.velocity*=.69f;
            if(v.velocity.sqrMagnitude>.04f)Wake(p);
            else v.velocity=Vector3.zero;
            bool changed=false;
            int start=(tick+p.x*3+p.z)&3;
            for(int j=0;j<4 && v.fill>12;j++)
            {
                var to=p+Faces[2+((start+j)&3)];
                var other=db.Get(to);
                if(other.Solid || other.Fluid&&other.kind!=v.kind || other.hold>0)continue;
                int difference=v.fill-other.fill;
                if(difference<24)continue;
                int transfer=difference/(v.kind==Medium.Lava?8:v.kind==Medium.Oil?4:2);
                if(other.fill==0 && transfer<16)continue;
                Send(to,other,ref v,transfer);changed=true;
            }
            db.Put(p,v,refresh||changed,changed);
        }
        void Send(Vector3Int to,Voxel other,ref Voxel v,int amount)
        {
            int n=Mathf.Min(v.fill,amount);
            if(!other.Fluid){other=v;other.fill=0;}
            other.charge=Mathf.Max(v.charge,other.charge);
            other.heat=(short)((other.heat*other.fill+v.heat*n)/(other.fill+n));
            other.fill+=(short)n;v.fill-=(short)n;
            db.Put(to,other);moved.Add(to);
        }
        void Quench(Vector3Int p,Voxel v)
        {
            v.flame=0;v.heat=22;
            db.Put(p,v);
            var point=db.Local(p);
            audio.HitAt(Reaction.Quench,point);
            if((p-observer).sqrMagnitude<NearRadius2)fx.Cloud(point+Vector3.up*.25f,Medium.Steam);
        }
        void Wick(Vector3Int p,Voxel v)
        {
            // Always resolve cooling first, regardless of face iteration order.
            foreach(var f in Faces){
                var b=db.Get(p+f);
                if(b.kind==Medium.Water&&b.Fluid){Quench(p,v);return;}
                if(b.kind==Medium.Ice&&b.Solid){Melt(p+f,b);Quench(p,v);return;}
            }
            Hot++;
            foreach(var f in Faces){
                // The support below is shielded by the socket. Glass protects lamp sides.
                if(f.y<0||v.kind==Medium.Metal&&f.y==0)continue;
                var q=p+f;
                var other=db.Get(q);
                if(!other.fixture)Ignite(q,other);
            }
        }
        bool Burn(Vector3Int p,ref Voxel v,float dt,bool distant)
        {
            bool molten=v.kind==Medium.Lava;
            Hot++;
            if(!distant){
                audio.Feed(molten?Bed.Lava:Bed.Fire,db.Local(p),.38f);
                if(!molten && flashes<5 && ((tick+p.y+(p.x*7^p.z*13))&3)==0){
                    flashes++;
                    float flicker=Geology.Hash(p.x,p.z,tick+p.y);
                    float drift=Geology.Hash(p.z,p.y,tick-p.x);
                    var here=db.Local(p)+new Vector3(.094f*drift,.25f,.09f*flicker);
                    fx.Cloud(here,Medium.Smoke);
                    var lift=new Vector3(.12f+.18f*drift,.99f+.24f*flicker,.12f*flicker);
                    SurfaceFire.Emit(flames,here,lift+Random.insideUnitSphere*.2f,.68f+.23f*flicker,.45f+.1f*drift);
                }
            }
            foreach(var f in Faces)
            {
                var b=db.Get(p+f);
                if(b.kind==Medium.Water && b.Fluid){
                    if(molten){
                        db.Put(p,Voxel.Stone(Medium.Rock));
                        db.Put(p+f,Voxel.Liquid(Medium.Steam,b.fill));
                    }else{v.flame=0;v.heat=22;db.Put(p,v);}
                    audio.HitAt(Reaction.Quench,db.Local(p));return true;
                }
                if(b.kind==Medium.Ice && b.Solid){Melt(p+f,b);continue;}
                if(v.flame<2.5f||molten)Ignite(p+f,b);
            }
            if(molten)return false;
            v.flame-=dt;
            if(v.flame>0)return false;
            if(v.Solid&&!v.flammable&&MatterRules.Get(v.kind).fuel==0){v.flame=0;v.heat=35;db.Put(p,v);return true;}
            db.Put(p,default);Broken(p);
            if(v.kind is Medium.Powder or Medium.Gas)Blast(db.Local(p),1.65f,Aspect.Fire);
            return true;
        }
        void Ignite(Vector3Int p,Voxel v)
        {
            if(v.flame>0||v.protectedFire||(!v.Solid&&!v.Fluid))return;
            if(v.fixture){
                v.flame=1;v.heat=db.map.Natural(p).heat;
                db.Put(p,v);return;
            }
            if(!v.flammable && MatterRules.Get(v.kind).fuel==0)return;
            v.flame=v.kind is Medium.Powder or Medium.Gas?.18f:3.4f;
            v.heat=430;db.Put(p,v);
        }
        void Melt(Vector3Int p,Voxel v)
        {
            db.Put(p,Voxel.Liquid(Medium.Water,v.fill>0?v.fill:1000));Broken(p);
        }
    }
}
