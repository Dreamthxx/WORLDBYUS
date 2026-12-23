using System.Collections.Generic;
using UnityEngine;
namespace Boxsand.Magic
{
    // Rigs own only their transforms. A model is uploaded once and shared across instances.
    internal sealed class AbilityRigs
    {
        internal sealed class Uploaded
        {
            internal Blueprint plan;
            internal Mesh[] meshes;
            internal int users,lastUsed;
            internal void Dispose(){foreach(var m in meshes)if(m)Object.Destroy(m);}
        }
        internal sealed class Rig
        {
            internal Uploaded data;
            internal LuaCast owner;
            internal Construct placed;
            internal Transform root;
            internal readonly Transform[] pivots=new Transform[9];
            internal readonly MeshFilter[] filters=new MeshFilter[9];
            internal readonly float[] angles=new float[9];
            internal int id,anchor;
            internal float age,duration;
            internal Vector3 offset;
            internal void Pose(int index,float angle){
                var joint=data.plan.parts[index];
                angles[index]=Mathf.Clamp(angle,joint.low,joint.high);
                pivots[index].localRotation=Quaternion.AngleAxis(angles[index],joint.axis);
            }
            internal void Tick(float dt){
                age+=dt;
                var plan=data.plan;
                for(int i=1;i<=plan.count;i++){
                    var joint=plan.parts[i];
                    if(joint.frequency==0)continue;
                    float t=.5f-.5f*Mathf.Cos(age*joint.frequency*2*Mathf.PI+joint.phase*Mathf.Deg2Rad);
                    Pose(i,Mathf.Lerp(joint.low,joint.high,t));
                }
            }
        }
        readonly List<Uploaded> cache=new();
        readonly List<Rig> pool=new();
        Material paint;
        int serial;
        internal void Warm(Blueprint[] plans,int mask){
            if(plans==null)return;
            foreach(var p in plans)if(p!=null&&(mask&(1<<p.number))!=0)Upload(p);
        }
        Uploaded Upload(Blueprint plan){
            Uploaded old=null;
            foreach(var e in cache){
                if(e.plan==plan){e.lastUsed=++serial;return e;}
                if(e.users==0&&(old==null||e.lastUsed<old.lastUsed))old=e;
            }
            if(cache.Count>=20&&old!=null){old.Dispose();cache.Remove(old);}
            var entry=new Uploaded{plan=plan,lastUsed=++serial,meshes=new Mesh[plan.count+1]};
            for(int i=0;i<=plan.count;i++){
                var g=plan.parts[i].geometry;
                if(g.Triangles>0)entry.meshes[i]=g.Bake("Lua model "+plan.number+" / "+i,plan.parts[i].pivot);
            }
            cache.Add(entry);return entry;
        }
        internal Rig Add(SpellWorld world,LuaCast cast,in AbilityCommand c,Construct placed=null,Blueprint preview=null){
            Rig rig=null;
            int figures=0;
            foreach(var candidate in pool){
                if(candidate.data==null)rig=candidate;
                else if(!candidate.placed)figures++;
            }
            if(!placed&&figures>=12)throw new System.InvalidOperationException("동시 모델 12개 제한");
            if(!paint){
                paint=new Material(Resources.Load<Shader>("EntityCel")){name="Lua palette"};
                paint.SetFloat("_Palette",1);
            }
            if(rig==null){rig=new Rig{root=new GameObject("Lua assembly").transform};pool.Add(rig);}
            var plan=preview??cast.Plan(c.model);
            rig.data=Upload(plan);rig.data.users++;
            rig.placed=placed;rig.owner=placed?null:cast;rig.id=c.id;rig.anchor=int.MinValue;rig.age=0;rig.duration=c.duration;
            rig.root.SetParent(placed?placed.transform:world.transform,false);rig.root.localScale=Vector3.one;
            if(placed){rig.root.localPosition=Vector3.zero;rig.root.localRotation=Quaternion.identity;}
            else rig.root.SetPositionAndRotation(c.at,Quaternion.Euler(0,c.spin,0));
            for(int i=0;i<=plan.count;i++){
                var joint=plan.parts[i];
                if(!rig.pivots[i]){
                    var node=new GameObject("Part "+i);
                    rig.pivots[i]=node.transform;
                    rig.filters[i]=node.AddComponent<MeshFilter>();
                    node.AddComponent<MeshRenderer>().sharedMaterial=paint;
                }
                var pivot=rig.pivots[i];
                pivot.SetParent(i==0?rig.root:rig.pivots[joint.parent],false);
                pivot.localPosition=i==0?Vector3.zero:joint.pivot-plan.parts[joint.parent].pivot;
                // Mesh vertices are expressed in the common rest coordinate frame.
                var filter=rig.filters[i];
                filter.sharedMesh=rig.data.meshes[i];
                pivot.gameObject.SetActive(true);rig.Pose(i,0);
            }
            rig.Tick(0);rig.root.gameObject.SetActive(true);
            return rig;
        }
        internal void Release(Rig rig){
            if(rig==null||rig.data==null)return;
            rig.root.gameObject.SetActive(false);
            for(int i=0;i<=rig.data.plan.count;i++){
                rig.filters[i].sharedMesh=null;rig.pivots[i].gameObject.SetActive(false);
            }
            rig.data.users--;rig.data=null;rig.owner=null;rig.placed=null;
        }
        Rig Find(LuaCast cast,int id){
            foreach(var r in pool)if(r.data!=null&&r.id==id&&(r.owner==cast||r.placed&&r.placed.serial==cast.serialId))return r;
            return null;
        }
        internal Vector3? Position(LuaCast owner,int id)=>Find(owner,id)?.root.position;
        internal bool Change(LuaCast cast,in AbilityCommand c){
            var r=Find(cast,c.id);if(r==null)return false;
            if(c.op==Op.Pose){r.Pose(c.count,c.power);return true;}
            if(r.placed)return false;
            switch(c.op){
                case Op.Follow:r.anchor=c.count;r.offset=c.direction;break;
                case Op.Move:r.root.position=c.at;r.anchor=int.MinValue;break;
                case Op.Rotate:r.root.rotation=Quaternion.Euler(c.direction);break;
                case Op.Resize:r.root.localScale=c.size;break;
                case Op.Remove:Release(r);break;
            }
            return true;
        }
        internal void Tick(IAbilityWorld world,float dt){
            foreach(var r in pool){
                if(r.data==null)continue;
                if(r.placed){
                    if(!r.placed.Alive){Release(r);continue;}
                    if(r.placed.projectile!=null){
                        var axis=Vector3.ProjectOnPlane(r.placed.head.forward,Vector3.up);
                        if(axis.sqrMagnitude>.001f)r.root.rotation=Quaternion.LookRotation(axis);
                    }
                }else{
                    if(r.age+dt>=r.duration){Release(r);continue;}
                    if(r.anchor!=int.MinValue){
                        var point=world.Location(r.owner,r.anchor,false);
                        if(!point.HasValue){Release(r);continue;}
                        r.root.position=point.Value+r.offset;
                    }
                }
                r.Tick(dt);
            }
        }
        internal void Clear(LuaCast cast){foreach(var r in pool)if(r.owner==cast)Release(r);}
        internal void Shift(Vector3 delta){foreach(var r in pool)if(r.owner!=null)r.root.position+=delta;}
        internal void Dispose(){
            foreach(var r in pool)if(r.root)Object.Destroy(r.root.gameObject);
            foreach(var e in cache)e.Dispose();
            if(paint)Object.Destroy(paint);
        }
    }
}
