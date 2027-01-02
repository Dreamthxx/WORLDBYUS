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
            internal ToonEntity ink;
            Dictionary<BodyProfile,CharacterView> views;
            internal CharacterView view {get;private set;}
            internal bool Matches(BodyProfile profile)=>profile==null?views==null:views!=null&&views.ContainsKey(profile);
            internal void Dispose(){
                if(views!=null)foreach(var cached in views.Values)cached.Dispose();
                if(root)Object.Destroy(root.gameObject);
            }
            readonly Quaternion[] adjustments=new Quaternion[(int)RigSocket.Count];
            int changed;

            internal Transform RigSocketAt(RigSocket socket)=>view!=null?view.At(socket):pivots[data.plan.roleParts[(int)socket]];
            internal void SetActor(Blueprint plan,Transform player){
                changed=0;
                view=null;
                if(!plan.actor)return;
                views??=new();
                if(!views.TryGetValue(plan.profile,out var next)){
                    next=plan.profile.CreateView(player,pivots[0]);
                    views.Add(plan.profile,next);
                }
                view=next;
                view.Begin(plan.skinOption,plan.copySource,root.position);
            }
            internal void Animate(in AbilityCommand cmd){
                RestorePose();
                view.Play(cmd.count,cmd.speed,cmd.power,cmd.duration,cmd.preset);
                view.Grip=cmd.size/view.profile.Scale;
            }
            internal void Bend(in AbilityCommand cmd){
                int bit=1<<cmd.count;
                if(cmd.direction==Vector3.zero)changed&=~bit;
                else{adjustments[cmd.count]=Quaternion.Euler(cmd.direction);changed|=bit;}
            }
            // A paused solver can leave the previous frame intact. Keep bone offsets additive only once.
            Quaternion[] original;
            int applied;
            internal void RestorePose(){
                if(applied==0)return;
                for(int i=0;i<adjustments.Length;i++)
                    if((applied&(1<<i))!=0)RigSocketAt((RigSocket)i).localRotation=original[i];
                applied=0;
            }
            void Overlay(){
                if(changed==0)return;
                if(view!=null)original??=new Quaternion[adjustments.Length];
                for(int i=0;i<adjustments.Length;i++){
                    if((changed&(1<<i))==0)continue;
                    var bone=RigSocketAt((RigSocket)i);
                    var pose=bone.localRotation;
                    if(view!=null)original[i]=pose;
                    bone.localRotation=pose*adjustments[i];
                }
                if(view!=null)applied=changed;
            }
            internal readonly Transform[] pivots=new Transform[Blueprint.MaxJoints+1];
            internal readonly MeshFilter[] filters=new MeshFilter[Blueprint.MaxJoints+1];
            internal readonly float[] angles=new float[Blueprint.MaxJoints+1];
            struct Slide{
                internal Vector3 start,end,rest;
                internal float age,duration,from,to,elapsed,turnTime,cycles,phase;
            }
            readonly Slide[] slides=new Slide[Blueprint.MaxJoints+1];
            internal void Rest(int index,Vector3 position){
                slides[index]=new Slide{rest=position};
                pivots[index].localPosition=position;
            }
            internal void SlideTo(int i,Vector3 offset,float duration){
                ref var s=ref slides[i];
                s.start=pivots[i].localPosition;s.end=s.rest+offset;
                s.duration=duration;s.age=0;
                if(duration<=0)pivots[i].localPosition=s.end;
            }
            internal readonly MeshRenderer[] renderers=new MeshRenderer[Blueprint.MaxJoints+1];
            MaterialPropertyBlock pigment;
            internal void Tint(Vector3 rgb){
                pigment??=new MaterialPropertyBlock();
                pigment.SetFloat("_Palette",.35f);
                pigment.SetColor("_BaseColor",new Color(rgb.x,rgb.y,rgb.z));
                for(int j=0;j<=data.plan.count;j++)renderers[j].SetPropertyBlock(pigment);
                view?.Tint(pigment);
            }
            internal int id,anchor;
            internal bool held;
            internal bool CanHold=>!placed&&!data.plan.actor&&data.plan.count==0&&data.plan.bounds.size.magnitude<1.6f;
            internal void ReleaseGrip(){
                if(!held)return;
                pivots[0].SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                pivots[0].localScale=Vector3.one;held=false;
            }
            internal float age,duration;
            internal Vector3 offset;
            internal void TurnTo(int index,float angle,float seconds,float cycles=0,float phase=0){
                ref var s=ref slides[index];
                s.from=angles[index];s.to=angle;s.elapsed=0;s.turnTime=seconds;s.cycles=cycles;s.phase=phase*Mathf.Deg2Rad;
                if(seconds<=0)Pose(index,angle);
            }
            internal void Pose(int index,float angle){
                var joint=data.plan.parts[index];
                angles[index]=Mathf.Clamp(angle,joint.low,joint.high);
                pivots[index].localRotation=Quaternion.AngleAxis(angles[index],joint.axis);
            }
            internal void Tick(float dt){
                age+=dt;
                var plan=data.plan;
                RestorePose();
                view?.Sample(dt,root.position);
                for(int i=1;i<=plan.count;i++){
                    var joint=plan.parts[i];
                    ref var s=ref slides[i];
                    if(s.age<s.duration){
                        s.age+=dt;
                        pivots[i].localPosition=Vector3.Lerp(s.start,s.end,Mathf.SmoothStep(0,1,s.age/s.duration));
                    }
                    if(s.elapsed<s.turnTime){
                        s.elapsed+=dt;
                        float t01=Mathf.Clamp01(s.elapsed/s.turnTime);
                        float wave=.5f-.5f*Mathf.Cos(s.phase+t01*s.cycles*2*Mathf.PI);
                        Pose(i,s.cycles>0?Mathf.Lerp(s.from,s.to,wave):Mathf.SmoothStep(s.from,s.to,t01));
                    }
                    if(joint.frequency==0){
                        if(plan.roleParts!=null)Pose(i,angles[i]);
                        continue;
                    }
                    float t=.5f-.5f*Mathf.Cos(age*joint.frequency*2*Mathf.PI+joint.phase*Mathf.Deg2Rad);
                    Pose(i,Mathf.Lerp(joint.low,joint.high,t));
                }
                Overlay();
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
            var plan=preview??cast.Plan(c.model);
            int figures=0,actors=0;
            foreach(var candidate in pool){
                if(candidate.data==null){
                    if(rig==null||candidate.Matches(plan.profile))rig=candidate;
                }else{
                    if(!candidate.placed)figures++;
                    if(candidate.data.plan.actor)actors++;
                }
            }
            if(plan.actor&&actors>=4)throw new System.InvalidOperationException("동시 캐릭터 모델 4개 제한");
            if(!placed&&figures>=12)throw new System.InvalidOperationException("동시 모델 12개 제한");
            if(!paint){
                paint=new Material(Resources.Load<Shader>("EntityCel")){name="Lua palette"};
                paint.SetFloat("_Palette",1);
            }
            if(rig==null){
                rig=new Rig{root=new GameObject("Lua assembly").transform};
                rig.ink=ToonEntity.Palette(rig.root);pool.Add(rig);
            }
            rig.ink.pieces.Clear();
            rig.held=false;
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
                    rig.renderers[i]=node.AddComponent<MeshRenderer>();
                    rig.renderers[i].sharedMaterial=paint;
                }
                var pivot=rig.pivots[i];rig.renderers[i].SetPropertyBlock(null);
                pivot.SetParent(joint.socket.HasValue?rig.RigSocketAt(joint.socket.Value):i==0?rig.root:rig.pivots[joint.parent],false);
                if(i==0)pivot.localScale=Vector3.one;
                rig.Rest(i,joint.socket.HasValue?joint.anchor:i==0?Vector3.zero:joint.pivot-plan.parts[joint.parent].pivot);
                // Mesh vertices are expressed in the common rest coordinate frame.
                var filter=rig.filters[i];
                filter.sharedMesh=rig.data.meshes[i];
                if(filter.sharedMesh)rig.ink.pieces.Add((rig.renderers[i],1,false));
                pivot.gameObject.SetActive(true);rig.Pose(i,0);
                if(i==0)rig.SetActor(plan,world.AvatarRoot);
            }
            rig.Tick(0);rig.root.gameObject.SetActive(true);
            return rig;
        }
        internal void Release(Rig rig){
            if(rig==null||rig.data==null)return;
            rig.RestorePose();
            rig.root.gameObject.SetActive(false);
            rig.view?.root.gameObject.SetActive(false);
            for(int i=0;i<=rig.data.plan.count;i++){
                rig.filters[i].sharedMesh=null;rig.pivots[i].gameObject.SetActive(false);
            }
            rig.data.users--;rig.data=null;rig.owner=null;rig.placed=null;
        }
        Rig Find(LuaCast cast,int id){
            foreach(var r in pool)if(r.data!=null&&r.id==id&&(r.owner==cast||r.placed&&r.placed.serial==cast.serialId))return r;
            return null;
        }
        internal Vector3? ModelMuzzle(LuaCast owner,int id)=>Find(owner,id)?.view?.CastPoint;
        internal Vector3? Position(LuaCast owner,int id)=>Find(owner,id)?.root.position;
        internal bool Change(LuaCast cast,in AbilityCommand c){
            var r=Find(cast,c.id);if(r==null)return false;
            if(c.op==Op.Motion){r.Animate(c);return true;}
            if(c.op==Op.Bone){r.Bend(c);return true;}
            if(c.op==Op.Offset){r.SlideTo(c.count,c.direction,c.duration);return true;}
            if(c.op==Op.Pose){r.TurnTo(c.count,c.power,c.duration,c.speed,c.spin);return true;}
            if(c.op==Op.Shade){r.Tint(c.direction);return true;}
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
        internal void FollowHands(HumanMotor motor,IRigJoints hands,in MotionFrame pose,Vector3 forward){
            bool available=pose.clip?.action is MotionId.Drink or MotionId.Eat;
            foreach(var rig in pool){
                if(rig.data==null||rig.owner==null)continue;
                if(available&&rig.anchor==0&&rig.CanHold&&motor.PosingFor(rig.owner)){
                    CastPresentation.Hold(rig,hands,pose.clip.action,pose.phase,forward);
                    rig.held=true;available=false;
                }else rig.ReleaseGrip();
            }
        }
        internal bool Replaces(Construct decoy){
            foreach(var r in pool)
                if(r.owner!=null&&r.owner.serialId==decoy.serial&&r.anchor==decoy.id&&r.offset.sqrMagnitude<.01f)return true;
            return false;
        }
        internal void Spin(LuaCast cast,int id,Quaternion rotation){
            foreach(var rig in pool){
                if(rig.data==null)continue;
                if(rig.placed?rig.placed.serial==cast.serialId&&rig.id==id:
                    rig.owner==cast&&(rig.id==id||rig.anchor==id))
                    rig.pivots[0].localRotation=rotation;
            }
        }
        internal void Clear(LuaCast cast){foreach(var r in pool)if(r.owner==cast)Release(r);}
        internal void Shift(Vector3 delta){foreach(var r in pool)if(r.owner!=null)r.root.position+=delta;}
        internal void Dispose(){
            foreach(var r in pool)r.Dispose();
            foreach(var e in cache)e.Dispose();
            if(paint)Object.Destroy(paint);
        }
    }
}
