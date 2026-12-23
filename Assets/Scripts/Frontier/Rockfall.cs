using System.Collections.Generic;
using System.IO;
using Boxsand.Magic;
using Boxsand.Environment;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    internal sealed partial class WildMatter
    {
        struct Chip
        {
            public Vector3 position,velocity;
            public float life,size,fire;
            public Medium kind;
        }
        sealed class Mass
        {
            public List<Vector3Int> keys;
            public float speed,travel;
        }
        readonly List<Chip> chips=new();
        readonly List<Mass> falling=new();
        readonly List<Voxel> payload=new();
        readonly HashSet<Vector3Int> test=new(),seen=new(),inFlight=new(),component=new();
        readonly List<Vector3Int> frontier=new();
        readonly List<(Vector3 point,float radius)> impacts=new();
        readonly Matrix4x4[] poses=new Matrix4x4[1023];
        internal int Debris=>chips.Count;
        internal void Blast(Vector3 at,float radius,Aspect aspect)
        {
            int before=Removed;
            float r=Mathf.Clamp(radius,.8f,5);
            StrikeBodies(at,r,aspect);
            var center=db.At(at);
            Sphere(center,r);
            foreach(var p in region)
            {
                var v=db.Get(p);
                Vector3 d=db.Local(p)-at;
                float f=Mathf.Max(0,1-d.magnitude/r);
                if(f<=0)continue;
                if(v.Fluid){
                    v.velocity=Vector3.ClampMagnitude(v.velocity+(d.normalized+Vector3.up*.35f)*(13*f),14);
                    v.hold=0;db.Put(p,v);
                }
                if(v.Solid)Damage(p,v,Mathf.CeilToInt(250*Mathf.Sqrt(f)),aspect,d.normalized);
            }
            if(Removed!=before){
                impacts.Add((at,r));
                audio.HitAt(Reaction.Rubble,at);
            }
        }
        void Broken(Vector3Int p)
        {
            lastBreak=p;breakTick=tick;Removed++;
            foreach(var f in Faces)test.Add(p+f);
        }
        void Damage(Vector3Int p,Voxel v,int power,Aspect aspect,Vector3 direction)
        {
            if(!v.Solid)return;
            v.health-=(short)Mathf.Max(0,power-MatterRules.Get(v.kind).resistance);
            if(v.health>0){
                if(aspect==Aspect.Fire&&!v.protectedFire){
                    v.flame=Mathf.Max(v.flame,1.3f);v.heat=315;db.Put(p,v);
                }else db.Put(p,v,false,false);
                return;
            }
            db.Put(p,default);Broken(p);
            Scatter(db.Local(p),v,aspect,direction);
        }
        void Scatter(Vector3 at,Voxel v,Aspect aspect,Vector3 direction)
        {
            if((Removed%5)!=0 && v.kind!=Medium.Wood)return;
            float fire=v.flame>0||aspect==Aspect.Fire?2.8f:0;
            var chip=new Chip{position=at,velocity=(direction+Random.insideUnitSphere*.56f+Vector3.up*.72f)*5,
                size=Random.Range(.065f,.21f),life=4,kind=v.kind,fire=fire};
            if(chips.Count<512)chips.Add(chip);
            else if(fire>0)Settle(chip,true);
        }
        void Settle(Chip c,bool coarse)
        {
            if(c.fire<=0)return;
            var p=db.At(c.position);
            if(coarse){
                for(int j=0;j<18;j++){
                    c.velocity+=Vector3.down*1.6f;c.position+=c.velocity*.1f;
                    p=db.At(c.position);if(db.Get(p).Solid)break;
                }
            }
            Ignite(p,db.Get(p));
            foreach(var f in Faces)Ignite(p+f,db.Get(p+f));
        }
        void DebrisTick(float dt)
        {
            for(int i=chips.Count-1;i>=0;i--){
                var c=chips[i];c.life-=dt;
                if(c.fire>0)c.fire-=dt;
                c.velocity.y-=16*dt;
                int n=Mathf.Clamp(Mathf.CeilToInt(dt*c.velocity.magnitude*4),1,12);
                bool stop=c.life<=0;
                for(int k=0;k<n&&!stop;k++){
                    c.position+=c.velocity*(dt/n);
                    var v=db.Get(db.At(c.position));
                    stop=v.Solid;
                    if(v.Fluid&&v.kind==Medium.Water){c.fire=0;c.velocity*=.81f;}
                }
                if(stop){Settle(c,false);chips.RemoveAt(i);continue;}
                if(c.fire>0 && flashes<4 && ((i+tick)&7)==0){
                    flashes++;SurfaceFire.Emit(flames,c.position,Vector3.up*.34f,.24f,.21f);
                }
                chips[i]=c;
            }
        }
        internal void DrawChips(Mesh mesh,Material mat)
        {
            if(chips.Count==0)return;
            for(int i=0;i<chips.Count;i++){
                var c=chips[i];
                poses[i]=Matrix4x4.TRS(c.position,Quaternion.Euler(c.life*261,i*127,c.life*185),new Vector3(1,.72f,.82f)*c.size);
            }
            Graphics.RenderMeshInstanced(new RenderParams(mat),mesh,0,poses,chips.Count);
        }
        internal void Shift(Vector3 delta)
        {
            for(int i=0;i<chips.Count;i++){var c=chips[i];c.position+=delta;chips[i]=c;}
            for(int i=0;i<impacts.Count;i++)impacts[i]=(impacts[i].point+delta,impacts[i].radius);
            ShiftBodies(delta);
        }

        // Follow face connections up to the support budget, including across chunk seams.
        void Supports()
        {
            if(test.Count>0)
            {
                seen.Clear();
                foreach(var start in test)
                {
                    if(inFlight.Contains(start)||!seen.Add(start)||!db.Get(start).Solid)continue;
                    frontier.Clear();frontier.Add(start);component.Clear();component.Add(start);bool fixedBase=false;
                    for(int i=0;i<frontier.Count&&!fixedBase;i++)
                    {
                        var p=frontier[i];
                        foreach(var face in Faces){
                            var q=p+face;
                            var v=db.Get(q);
                            if(!v.Solid||inFlight.Contains(q))continue;
                            if(seen.Add(q)){frontier.Add(q);component.Add(q);}
                            else if(!component.Contains(q)){fixedBase=true;break;}
                        }
                        if(frontier.Count>768)fixedBase=true;
                    }
                    if(fixedBase)continue;
                    if(Detach(frontier))continue;
                    var mass=new Mass{keys=new List<Vector3Int>(frontier)};
                    falling.Add(mass);
                    foreach(var p in mass.keys)inFlight.Add(p);
                }
                test.Clear();
            }
            impacts.Clear();
            for(int i=falling.Count-1;i>=0;i--){
                var m=falling[i];
                m.speed=Mathf.Min(10,m.speed+.78f);m.travel+=m.speed*.05f;
                if(m.travel<Step)continue;
                m.travel-=Step;
                bool land=false;component.Clear();foreach(var p in m.keys)component.Add(p);
                foreach(var p in m.keys){
                    var below=p+Vector3Int.down;
                    if(!db.Get(p).Solid || db.Get(below).Solid&&!component.Contains(below)){land=true;break;}
                }
                foreach(var p in m.keys)inFlight.Remove(p);
                if(land){
                    audio.HitAt(Reaction.Rubble,db.Local(m.keys[0]),m.speed*.11f);
                    falling.RemoveAt(i);continue;
                }
                payload.Clear();
                foreach(var p in m.keys){var cell=db.Get(p);cell.construction&=0xfd;payload.Add(cell);db.Put(p,default);}
                for(int k=0;k<m.keys.Count;k++){
                    var dest=m.keys[k]+Vector3Int.down;
                    var fluid=db.Get(dest);
                    if(fluid.Fluid){
                        var top=dest+Vector3Int.up;
                        while(component.Contains(top+Vector3Int.up))top+=Vector3Int.up;
                        db.Put(top,fluid);
                    }
                    db.Put(dest,payload[k]);m.keys[k]=dest;inFlight.Add(dest);
                }
            }
        }
        static void WriteVec(BinaryWriter w,Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
        static Vector3 ReadVec(BinaryReader r)=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        internal void SaveMotion(BinaryWriter w)
        {
            w.Write(chips.Count);
            foreach(var c in chips){
                WriteVec(w,c.position);WriteVec(w,c.velocity);
                w.Write(c.life);w.Write(c.size);w.Write(c.fire);w.Write((byte)c.kind);
            }
            w.Write(test.Count+inFlight.Count);
            foreach(var p in test){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
            foreach(var p in inFlight){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
            SaveBodies(w);
        }
        internal void LoadMotion(BinaryReader r)
        {
            for(int i=r.ReadInt32();i>0;i--)chips.Add(new Chip{position=ReadVec(r),velocity=ReadVec(r),
                life=r.ReadSingle(),size=r.ReadSingle(),fire=r.ReadSingle(),kind=(Medium)r.ReadByte()});
            for(int i=r.ReadInt32();i>0;i--)test.Add(new Vector3Int(r.ReadInt32(),r.ReadInt32(),r.ReadInt32()));
            if(r.BaseStream.Position<r.BaseStream.Length)LoadBodies(r);
        }
    }
}
