using System.Collections.Generic;
using Boxsand.Magic;
using Boxsand.Environment;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    internal sealed partial class WildMatter : ITerrainCells
    {
        float ITerrainCells.Pitch=>Step;
        float ITerrainCells.Datum=>-db.anchor.y*Step;
        (Medium? material,bool solid,bool unsafeCell) ITerrainCells.ReadCell(Vector3 at){
            var v=db.Get(db.At(at));
            return (v.Solid||v.Fluid?v.kind:null,v.Solid,v.Fluid||v.flame>0||v.charge>0);
        }
        bool ITerrainCells.WriteCell(Vector3 center,Medium? fill){
            var p=db.At(center);
            if(inFlight.Contains(p))return false;
            if(fill.HasValue){
                if(Occupied(p))return false;
                db.Put(p,Voxel.Stone(fill.Value));
            }else{
                db.Put(p,default);
                Broken(p);
            }
            return true;
        }
        sealed class Source
        {
            public Inscription node;
            public Vector3Int at;
            public Vector3 dir;
            public int remaining,steps;
        }
        readonly List<Source> sources=new();
        readonly List<Vector3Int> buffer=new(),region=new();
        readonly HashSet<Vector3Int> connected=new();
        Vector3Int lastBreak;
        int breakTick=-100;
        int requests=-1,used;
        internal void Contact(Vector3 point,Vector3 forward,Inscription node)
        {
            if(requests!=Time.frameCount){requests=Time.frameCount;used=0;}
            if(++used>18)return;
            var p=db.At(point);
            float r=node.radius;
            if(node.rune==Rune.Build){Build(p,forward,node);return;}
            if(node.rune==Rune.Alter){Alter(p,forward,node);return;}
            if(node.rune is Rune.Flood or Rune.Matter){
                if(node.rune==Rune.Matter && node.pattern is Pattern.Stream or Pattern.Rain){
                    if(sources.Count<24)sources.Add(new Source{node=node,at=p,dir=forward,remaining=node.count*640,steps=Mathf.CeilToInt(node.time*20)});
                    return;
                }
                var m=node.rune==Rune.Flood?Medium.Water:node.medium;
                int amount=node.rune==Rune.Flood?Mathf.RoundToInt(node.FloodLitres*8):node.count*640;
                if(node.rune==Rune.Matter && node.pattern==Pattern.Pool){
                    p=Ground(p,forward);
                    Deposit(p,m,amount,forward,Vector3.zero,false,node.degrees,true);
                }else Deposit(p,m,amount,forward,Vector3.zero,true,node.rune==Rune.Flood?18:node.degrees);
                return;
            }
            r=node.rune is Rune.Blast or Rune.Field?Mathf.Min(5,node.Radius):Mathf.Clamp(node.Radius*7,1,3);
            if(node.aspect==Aspect.Water){
                Deposit(p,Medium.Water,Mathf.RoundToInt(r*r*2000),forward,forward*3,false,18);return;
            }
            if(node.aspect is not (Aspect.Fire or Aspect.Frost or Aspect.Storm or Aspect.Wind))return;
            if(node.aspect==Aspect.Storm){Charge(p,r);return;}
            TouchBodies(point,r,forward,node.aspect);
            Sphere(p,r);
            foreach(var q in region){
                var v=db.Get(q);
                if(node.aspect==Aspect.Frost)Cool(q,v,node.Temperature);
                if(node.aspect==Aspect.Fire){
                    if(v.fixture)Ignite(q,v);
                    else if(v.Solid && !v.protectedFire && v.kind==Medium.Rock && !v.flammable &&
                        (q-p).sqrMagnitude<5 && !db.Get(q+Vector3Int.up).Solid){
                        v.flame=1.8f;v.heat=415;db.Put(q,v);
                    }else Heat(q,v,420);
                }
                if(node.aspect==Aspect.Wind && v.Fluid){v.velocity+=forward*7;db.Put(q,v);}
            }
        }
        void Sphere(Vector3Int p,float radius)
        {
            region.Clear();
            int reach=Mathf.Clamp(Mathf.CeilToInt(radius*Units),1,12);
            for(int z=-reach;z<=reach;z++)for(int y=-reach;y<=reach;y++)for(int x=-reach;x<=reach;x++)
                if(x*x+y*y+z*z<=reach*reach)region.Add(p+new Vector3Int(x,y,z));
        }
        Vector3Int Ground(Vector3Int p,Vector3 dir)
        {
            for(int k=0;k<6 && db.Get(p).Solid;k++)p+=Mathf.Abs(dir.y)>.65f?Vector3Int.up:Vector3Int.RoundToInt(-dir.normalized);
            for(int k=0;k<90&&!db.Get(p+Vector3Int.down).Solid;k++)p+=Vector3Int.down;
            return p;
        }
        internal bool TryBuild(Vector3 point,Vector3 forward,Inscription node)
        {
            if(requests!=Time.frameCount){requests=Time.frameCount;used=0;}
            return ++used<=18&&Build(db.At(point),forward,node);
        }
        bool Build(Vector3Int p,Vector3 forward,Inscription node)
        {
            var lateral=Mathf.Abs(forward.z)>Mathf.Abs(forward.x)?Vector3Int.right:Vector3Int.forward;
            if(node.origin==Origin.Player)p=observer+Vector3Int.RoundToInt(Vector3.ProjectOnPlane(forward,Vector3.up).normalized*(node.radius*Units+3));
            // Stay on the requested column. A shallow uphill hit often lies one
            // cell inside the terrain. Walking backwards can miss the ledge entirely.
            for(int i=0;i<6&&db.Get(p).Solid;i++)p+=Vector3Int.up;
            if(db.Get(p).Solid)return false;
            for(int i=0;i<90&&!db.Get(p+Vector3Int.down).Solid;i++)p+=Vector3Int.down;
            if(!db.Get(p+Vector3Int.down).Solid)return false;
            bool floor=node.structure==Structure.Platform;
            if(floor && node.origin!=Origin.Player)p.y+=Mathf.RoundToInt(node.height*Units);
            int half=node.structure==Structure.Pillar?1:Mathf.RoundToInt(node.radius*Units);
            int depth=floor?half:node.structure==Structure.Pillar?1:0;
            int height=floor?1:Mathf.Max(1,Mathf.RoundToInt(node.height*Units));
            var material=node.structure==Structure.TimberWall?Medium.Wood:Medium.Rock;
            int made=0;
            for(int x=-half;x<=half;x++)for(int z=-depth;z<=depth;z++)
            {
                var column=p+lateral*x+(lateral==Vector3Int.right?Vector3Int.forward:Vector3Int.right)*z;
                int bottom=0;
                if(!floor){
                    while(bottom>-3&&!db.Get(column+Vector3Int.up*(bottom-1)).Solid)bottom--;
                    while(bottom<height&&db.Get(column+Vector3Int.up*bottom).Solid)bottom++;
                    if(!db.Get(column+Vector3Int.up*(bottom-1)).Solid)continue;
                }
                for(int y=bottom;y<height;y++){
                    var q=column+Vector3Int.up*y;
                    var v=db.Get(q);
                    if(v.Solid||v.Fluid||Occupied(q))break;
                    db.Put(q,Voxel.Stone(material));made++;
                }
            }
            if(made==0)return false;
            audio.HitAt(Reaction.Raise,db.Local(p));
            return true;
        }
        bool Occupied(Vector3Int p)
        {
            var d=p-observer;
            return d.y>=0&&d.y<5&&d.x*d.x+d.z*d.z<=2;
        }
        void EmitSources()
        {
            for(int i=sources.Count-1;i>=0;i--){
                var s=sources[i];bool rain=s.node.pattern==Pattern.Rain;
                var at=s.at;
                if(rain){
                    var off=Random.insideUnitCircle*s.node.radius*Units;
                    at+=new Vector3Int(Mathf.RoundToInt(off.x),6,Mathf.RoundToInt(off.y));
                }
                int n=Mathf.CeilToInt((float)s.remaining/s.steps);
                int made=Deposit(at,s.node.medium,n,s.dir,rain?Vector3.down*2:(s.dir+Vector3.up*.75f).normalized*s.node.speed,false,s.node.degrees);
                s.remaining-=made;
                if(--s.steps==0)sources.RemoveAt(i);
            }
        }
        internal int Deposit(Vector3Int p,Medium m,int amount,Vector3 dir,Vector3 speed,bool sphere,int temperature,bool pool=false)
        {
            if(amount<=0)return 0;
            int radius=Mathf.Clamp(Mathf.CeilToInt(Mathf.Pow(.000239f*amount,1f/3)),1,8);
            var aim=p;
            var target=db.Get(aim);
            if(m==Medium.Water&&target.fixture&&target.flame>0)Quench(aim,target);
            for(int j=1;j<=6&&db.Get(p).Solid;j++)p=aim-Vector3Int.RoundToInt(dir.normalized*j);
            if(db.Get(p).Solid)return 0;
            if(sphere){
                for(int axis=0;axis<3;axis++){
                    var step=Vector3Int.zero;step[axis]=1;
                    int lo=0,hi=0,r=radius+(axis==1?1:0);
                    while(lo<r&&!db.Get(p-step*(lo+1)).Solid)lo++;
                    while(hi<r&&!db.Get(p+step*(hi+1)).Solid)hi++;
                    p[axis]+=hi-lo;
                }
            }
            // Flood outward by increasing distance. Never seed across a closed wall.
            int left=amount;
            connected.Clear();buffer.Clear();connected.Add(p);buffer.Add(p);
            int j0=0;
            while(j0<buffer.Count && left>0 && j0<2048)
            {
                int best=j0;float cost=float.PositiveInfinity;
                for(int k=j0;k<buffer.Count;k++){
                    var delta=buffer[k]-p;
                    float value=delta.sqrMagnitude+(pool?delta.y*delta.y*36:0);
                    if(value<cost){cost=value;best=k;}
                }
                (buffer[best],buffer[j0])=(buffer[j0],buffer[best]);
                var q=buffer[j0++];var old=db.Get(q);
                if(old.Solid||old.Fluid&&old.kind!=m)continue;
                bool rigid=m is Medium.Sand or Medium.Metal or Medium.Powder or Medium.Glass or Medium.Rock or Medium.Ice or Medium.Wood;
                int n=Mathf.Min(left,(pool?350:1000)-old.fill);
                if(n>0 && !(rigid&&Occupied(q))){
                    var v=rigid?Voxel.Stone(m):Voxel.Liquid(m,n+old.fill);
                    v.velocity=speed;v.heat=(short)temperature;
                    v.hold=sphere?.22f:0;
                    db.Put(q,v);left-=n;
                    if(m==Medium.Water && temperature<=-10)Cool(q,v,temperature);
                    else if(temperature>=160)Ignite(q,v);
                }
                foreach(var f in Faces)if(connected.Add(q+f))buffer.Add(q+f);
            }
            if(m<=Medium.Acid)audio.HitAt(Reaction.Splash,db.Local(p));
            return amount-left;
        }
        void Cool(Vector3Int p,Voxel v,int temperature)
        {
            if(v.flame>0){v.flame=0;v.heat=(short)temperature;db.Put(p,v);}
            if(!v.Fluid||temperature>-10)return;
            if(v.kind==Medium.Water){
                var ice=Voxel.Stone(Medium.Ice);ice.fill=v.fill;ice.heat=(short)temperature;
                db.Put(p,ice);audio.HitAt(Reaction.Freeze,db.Local(p));
            }
            else if(v.kind==Medium.Lava)db.Put(p,Voxel.Stone(Medium.Rock));
        }
        void Heat(Vector3Int p,Voxel v,int temperature)
        {
            if(v.Solid&&v.kind==Medium.Ice){Melt(p,v);return;}
            if(v.Fluid&&v.kind==Medium.Water && temperature>=100){
                v.kind=Medium.Steam;v.heat=(short)temperature;db.Put(p,v);
                audio.HitAt(Reaction.Quench,db.Local(p));return;
            }
            if(temperature>=MatterRules.Get(v.kind).ignition || v.flammable || v.fixture&&temperature>=200)Ignite(p,v);
        }
        static bool Conductor(Voxel v)=>(v.Solid||v.Fluid)&&MatterRules.Get(v.kind).conductor;
        internal void Charge(Vector3Int p,float radius)
        {
            connected.Clear();buffer.Clear();Sphere(p,radius);
            foreach(var q in region)if(Conductor(db.Get(q)) && connected.Add(q))buffer.Add(q);
            for(int i=0;i<buffer.Count&&i<12000;i++){
                var q=buffer[i];var v=db.Get(q);
                v.charge=3;db.Put(q,v);
                foreach(var f in Faces)if(connected.Add(q+f)&&Conductor(db.Get(q+f)))buffer.Add(q+f);
            }
            if(buffer.Count>0)audio.HitAt(Reaction.Charge,db.Local(p));
        }
        void Alter(Vector3Int p,Vector3 forward,Inscription n)
        {
            if(n.process==Process.Charge){Charge(p,n.radius);return;}
            if(n.process==Process.Release && n.medium<=Medium.Acid){
                ref int quantity=ref db.reservoir[(int)n.medium];
                quantity-=Deposit(p,n.medium,Mathf.Min(quantity,40000),forward,forward*3,true,18);return;
            }
            Sphere(p,n.radius);
            foreach(var q in region)
            {
                var v=db.Get(q);
                if(!v.Solid&&!v.Fluid)continue;
                switch(n.process)
                {
                    case Process.Cool:Cool(q,v,n.degrees);continue;
                    case Process.Heat:Heat(q,v,n.degrees);continue;
                    case Process.Ignite:Ignite(q,v);continue;
                    case Process.Fireproof:v.protectedFire=true;v.flame=0;v.heat=18;break;
                    case Process.Flammable:v.protectedFire=false;v.flammable=true;break;
                    case Process.Absorb:
                        if(v.Fluid&&v.kind==n.medium&&n.medium<=Medium.Acid){db.reservoir[(int)n.medium]+=v.fill;db.Put(q,default);}
                        continue;
                    case Process.Convert:
                        if(v.kind!=n.medium)continue;
                        v=n.product<=Medium.Acid || n.product is Medium.Gas or Medium.Smoke or Medium.Steam
                            ?Voxel.Liquid(n.product,v.Fluid?v.fill:1000):Voxel.Stone(n.product);
                        if(!v.Solid)Broken(q);break;
                    case Process.Shock:if(Conductor(v))v.charge=3;break;
                    case Process.Halt:v.hold=n.time;break;
                    case Process.Gravity:case Process.Invert:v.gravity=n.process==Process.Invert?-1:n.strength;v.gravityTime=n.time;break;
                    case Process.Thicken:v.hold+=.7f;break;
                    case Process.Thin:v.hold=0;break;
                    default:
                        if(!v.Fluid)continue;
                        v.velocity=MatterRules.Adjust(v.velocity,(Vector3)(q-p),forward,n.process,n.strength,MatterRules.Get(v.kind).density);
                        if(n.process==Process.Launch)v.hold=0;break;
                }
                db.Put(q,v);
            }
        }
        internal float WaterDepth(Vector3 foot)
        {
            var cell=db.At(foot+Vector3.up*.035f);
            float depth=0;
            // The same column works for generated lakes and water placed after excavation.
            for(int y=0;y<5;y++,cell.y++){
                var v=db.Get(cell);
                if(v.kind!=Medium.Water||v.fill==0){
                    if(y==0&&v.Solid)continue;
                    break;
                }
                depth=db.Local(cell).y+Step*(v.fill*.001f-.5f)-foot.y;
                if(v.fill<940)break;
            }
            return Mathf.Max(0,depth);
        }
        internal void StepInWater(Vector3 at)
        {
            audio.HitAt(Reaction.Step,at,.34f);
            fx.Ripple(at,.58f);
            fx.Spray(at,4,1.23f);
        }
        internal MatterSample? SampleAt(Vector3 at){
            var v=db.Get(db.At(at));
            return v.Solid||v.Fluid?new MatterSample(v.kind,v.heat,v.velocity,v.charge>0,v.flame>0):null;
        }
        internal bool Sense(Vector3 at,float radius,Inscription n,out Vector3 result)
        {
            result=at;var p=db.At(at);
            if(n.condition==Condition.Destroy)return tick-breakTick<10 && (lastBreak-p).sqrMagnitude<Units*Units*radius*radius;
            if(n.condition==Condition.Absorb)return n.medium<=Medium.Acid&&db.reservoir[(int)n.medium]>=n.count*640;
            Sphere(p,Mathf.Min(radius,3));
            foreach(var q in region){
                var v=db.Get(q);if(!v.Solid&&!v.Fluid)continue;
                bool yes=n.condition switch{
                    Condition.Fire=>v.flame>0,Condition.Cold=>v.heat<=n.degrees,Condition.Hot=>v.heat>=n.degrees,
                    Condition.Freeze=>v.kind==Medium.Ice,Condition.Shock=>v.charge>0,_=>n.medium==v.kind};
                if(yes){result=db.Local(q);return true;}
            }
            return false;
        }
    }
}
