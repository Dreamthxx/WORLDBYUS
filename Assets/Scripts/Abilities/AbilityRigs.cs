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
            internal GoblinRig actor;
            internal AvatarView avatar;
            SkinnedMeshRenderer skin;
            Vector3 previousPosition;
            float playhead,playSpeed,gaze;
            GoblinMove action;
            readonly Quaternion[] adjustments=new Quaternion[(int)RigSocket.Count];
            int changed;

            internal Transform RigSocketAt(RigSocket socket)=>data.plan.player?avatar.At(socket):data.plan.roleParts!=null?pivots[data.plan.roleParts[(int)socket]]:socket switch{
                RigSocket.LeftShoulder=>actor.arms[0],RigSocket.RightShoulder=>actor.arms[1],
                RigSocket.LeftElbow=>actor.wrists[0],RigSocket.RightElbow=>actor.wrists[1],
                RigSocket.LeftHip=>actor.legs[0],RigSocket.RightHip=>actor.legs[1],
                RigSocket.LeftKnee=>actor.knees[0],RigSocket.RightKnee=>actor.knees[1],
                RigSocket.Head=>actor.head,RigSocket.Chest=>actor.chest,RigSocket.Hips=>actor.hips,
                RigSocket.LeftHand=>actor.hands[0],RigSocket.RightHand=>actor.hands[1],
                RigSocket.LeftFoot=>actor.feet[0],RigSocket.RightFoot=>actor.feet[1],
                RigSocket.LeftEar=>actor.ears[0],RigSocket.RightEar=>actor.ears[1],
                _=>actor.club
            };
            internal void SetActor(Blueprint plan,Transform player){
                changed=0;
                if(!plan.actor)return;
                if(plan.player){
                    avatar??=new AvatarView(player,pivots[0]);
                    avatar.Begin(ink,plan.mirror);
                    return;
                }
                if(actor==null){
                    var host=new GameObject("Lua skin").transform;
                    host.SetParent(pivots[0],false);
                    actor=new GoblinRig(host,GoblinRole.Brawler,pooled:true);
                    skin=host.GetComponent<SkinnedMeshRenderer>();
                }
                actor.root.SetParent(pivots[0],false);
                skin.SetPropertyBlock(null);
                skin.gameObject.layer=pivots[0].gameObject.layer;
                actor.club.localScale=plan.club?Vector3.one:Vector3.one*.0001f;
                actor.root.gameObject.SetActive(true);
                action=GoblinMove.Idle;playSpeed=1;playhead=gaze=0;changed=0;
                previousPosition=root.position;
                actor.ResetPose();
            }
            internal void Animate(in AbilityCommand cmd){
                if(data.plan.player){avatar.live=cmd.count!=0;return;}
                action=(GoblinMove)cmd.count;playhead=cmd.duration;
                playSpeed=cmd.speed;gaze=cmd.power;
            }
            internal void Bend(in AbilityCommand cmd){
                int bit=1<<cmd.count;
                if(cmd.direction==Vector3.zero)changed&=~bit;
                else{adjustments[cmd.count]=Quaternion.Euler(cmd.direction);changed|=bit;}
            }
            void TickActor(float dt){
                var delta=root.position-previousPosition;
                previousPosition=root.position;
                Vector3 velocity=dt>0?Vector3.ClampMagnitude(delta/dt,7):Vector3.zero;
                float step=dt*playSpeed;
                playhead+=step;
                actor.Pose(action,playhead,velocity,gaze,step);
            }
            void Overlay(){
                if(changed!=0)for(int i=0;i<adjustments.Length;i++){
                    if((changed&(1<<i))!=0)RigSocketAt((RigSocket)i).localRotation*=adjustments[i];
                }
            }
            internal readonly Transform[] pivots=new Transform[Blueprint.MaxJoints+1];
            internal readonly MeshFilter[] filters=new MeshFilter[Blueprint.MaxJoints+1];
            internal readonly float[] angles=new float[Blueprint.MaxJoints+1];
            struct Slide{
                internal Vector3 start,end,rest;
                internal float age,duration,from,to,elapsed,turnTime;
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
                if(data.plan.player)avatar.Tint(pigment);
                else if(data.plan.actor)skin.SetPropertyBlock(pigment);
            }
            internal int id,anchor;
            internal float age,duration;
            internal Vector3 offset;
            internal void TurnTo(int index,float angle,float seconds){
                ref var s=ref slides[index];
                s.from=angles[index];s.to=angle;s.elapsed=0;s.turnTime=seconds;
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
                if(plan.player)avatar.Sample();
                else if(plan.actor)TickActor(dt);
                for(int i=1;i<=plan.count;i++){
                    var joint=plan.parts[i];
                    ref var s=ref slides[i];
                    if(s.age<s.duration){
                        s.age+=dt;
                        pivots[i].localPosition=Vector3.Lerp(s.start,s.end,Mathf.SmoothStep(0,1,s.age/s.duration));
                    }
                    if(s.elapsed<s.turnTime){
                        s.elapsed+=dt;
                        Pose(i,Mathf.SmoothStep(s.from,s.to,s.elapsed/s.turnTime));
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
                    if(rig==null||(plan.player?candidate.avatar!=null:plan.actor?candidate.actor!=null:candidate.actor==null&&candidate.avatar==null))rig=candidate;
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
            rig.root.gameObject.SetActive(false);
            if(rig.avatar!=null)rig.avatar.root.gameObject.SetActive(false);
            if(rig.actor!=null)rig.actor.root.gameObject.SetActive(false);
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
            if(c.op==Op.Motion){r.Animate(c);return true;}
            if(c.op==Op.Bone){r.Bend(c);return true;}
            if(c.op==Op.Offset){r.SlideTo(c.count,c.direction,c.duration);return true;}
            if(c.op==Op.Pose){r.TurnTo(c.count,c.power,c.duration);return true;}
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
            foreach(var r in pool){r.actor?.Dispose();if(r.root)Object.Destroy(r.root.gameObject);}
            foreach(var e in cache)e.Dispose();
            if(paint)Object.Destroy(paint);
        }
    }
}
