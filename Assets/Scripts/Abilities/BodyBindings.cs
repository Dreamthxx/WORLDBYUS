using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Boxsand.Magic
{
    public sealed partial class SpellWorld
    {
        // Independent, cast-scoped bindings. A camera can track a projectile
        // without a body link, and a body can move without taking over input.
        LuaCast movementOwner,primaryOwner,viewOwner,linkOwner;
        Construct anchor;
        int viewHandle;
        Vector3 viewOffset,bodyOffset;
        readonly RaycastHit[] rayHits=new RaycastHit[12];
        bool awaitingRelease,pressed;
        internal bool PointerBlocked {get;set;}
        bool Held=>!PointerBlocked&&Mouse.current?.leftButton.isPressed==true||Gamepad.current?.rightTrigger.isPressed==true;
        void SamplePrimary(){
            if(!PrimaryCaptured)return;
            if(awaitingRelease){awaitingRelease=Held;return;}
            if(!wizard.Suspended)pressed|=!PointerBlocked&&Mouse.current?.leftButton.wasPressedThisFrame==true||
                Gamepad.current?.rightTrigger.wasPressedThisFrame==true;
        }
        internal bool PrimaryCaptured=>primaryOwner!=null;
        internal string ControlHint=>primaryOwner!=null||movementOwner!=null?
            (primaryOwner??movementOwner).recipe.description:null;

        float IAbilityWorld.Axis(string key){
            if(wizard.Suspended)return 0;
            var pad=Gamepad.current;var mouse=PointerBlocked?null:Mouse.current;
            return key switch{
                "x"=>wizard.Axes.x,"z"=>wizard.Axes.y,
                "jump"=>wizard.JumpHeld?1:0,"sprint"=>wizard.SprintHeld?1:0,
                "primary"=>!awaitingRelease&&(pressed||Held)?1:0,
                "secondary"=>mouse?.rightButton.isPressed==true||pad?.leftTrigger.isPressed==true?1:0,
                _=>0
            };
        }
        Quaternion IAbilityWorld.ViewYaw=>Quaternion.Euler(0,controller.MoveYaw,0);
        Quaternion IAbilityWorld.Rotation(LuaCast owner,int id){
            if(id==0)return wizard.transform.rotation;
            if(id<0&&Actor(owner,id) is TrainingTarget actor)return actor.transform.rotation;
            if(id>0&&OwnedPlacement(owner,id) is Construct p)return p.transform.rotation;
            if(id>0&&Owned(owner,id) is SpellBody b&&b.direction.sqrMagnitude>.01f)return Quaternion.LookRotation(b.direction);
            return Quaternion.identity;
        }
        internal bool AimRay(Ray ray,float range,out RaycastHit hit){
            if(!anchor)return Physics.Raycast(ray,out hit,range,SpellMask,QueryTriggerInteraction.Ignore);
            int n=Physics.RaycastNonAlloc(ray,rayHits,range,SpellMask,QueryTriggerInteraction.Ignore);
            hit=default;
            for(int i=0;i<n;i++){
                var h=rayHits[i];if(h.collider==anchor.box||h.distance>=range)continue;
                hit=h;range=h.distance;
            }
            return hit.collider;
        }
        static void Claim(ref LuaCast owner,LuaCast next,bool on){
            if(owner!=null&&owner!=next)throw new InvalidOperationException("다른 능력이 이미 제어 중입니다");
            owner=on?next:null;
        }
        void BindControl(LuaCast owner,in AbilityCommand c){
            if(wizard.Piloting)throw new InvalidOperationException("다른 조종을 먼저 해제하세요");
            switch(c.op){
                case Op.Capture:
                    if(c.shape=="primary"){
                        bool first=primaryOwner==null;
                        Claim(ref primaryOwner,owner,c.power>0);
                        if(first||primaryOwner==null){pressed=false;awaitingRelease=primaryOwner!=null&&Held;}
                        controller.Cancel();
                    }else{
                        Claim(ref movementOwner,owner,c.power>0);wizard.MoveCaptured=movementOwner!=null;
                    }
                    break;
                case Op.Focus:
                    Claim(ref viewOwner,owner,true);viewHandle=c.id;viewOffset=c.direction;break;
                case Op.Follow:
                    var p=OwnedPlacement(owner,c.count);
                    if(!p||p.box.isTrigger||(p.transform.position-player.position).sqrMagnitude>36)
                        throw new InvalidOperationException("6m 안의 물리 객체가 필요합니다");
                    Claim(ref linkOwner,owner,true);
                    anchor=p;bodyOffset=c.direction;
                    wizard.LinkBody(true,p.transform.TransformPoint(bodyOffset));break;
                case Op.Detach:if(linkOwner==owner)Unlink();break;
            }
            SyncBindings();
        }
        void Unlink(){
            var p=anchor;anchor=null;linkOwner=null;
            if(!wizard)return;
            var point=player.position;
            if(p){
                var center=p.transform.position;
                float radius=.65f+Mathf.Max(p.box.size.x,p.box.size.z)*.5f;
                point=center+Vector3.up*(p.box.size.y+.12f);
                if(!p.Alive)point=center+Vector3.up*.12f;
                else for(int i=0;i<8;i++){
                    var candidate=center+Quaternion.Euler(0,i*45,0)*p.transform.right*radius;
                    if(!Physics.Raycast(candidate+Vector3.up*.8f,Vector3.down,out var ground,2,1,QueryTriggerInteraction.Ignore)||
                       ground.collider==p.box||ground.normal.y<.6f)continue;
                    candidate=ground.point+Vector3.up*.09f;
                    if(wizard.EmptyAt(candidate)){point=candidate;break;}
                }
            }
            wizard.LinkBody(false,point);
        }
        void SyncBindings(){
            if(linkOwner!=null){
                if(!anchor||!anchor.Alive){Unlink();return;}
                player.position=anchor.transform.TransformPoint(bodyOffset);
                wizard.Moved();
            }
            if(viewOwner!=null){
                var host=(IAbilityWorld)this;
                wizard.ViewAnchor=host.Location(viewOwner,viewHandle,false)+host.Rotation(viewOwner,viewHandle)*viewOffset;
            }
        }
        void ReleaseBindings(LuaCast owner){
            if(linkOwner==owner)Unlink();
            if(viewOwner==owner){viewOwner=null;if(wizard)wizard.ViewAnchor=null;}
            if(primaryOwner==owner){primaryOwner=null;pressed=awaitingRelease=false;}
            if(movementOwner==owner){movementOwner=null;if(wizard)wizard.MoveCaptured=false;}
            foreach(var p in placements)if(p&&p.serial==owner.serialId){
                p.dynamics.velocity=Vector3.zero;p.dynamics.yawRate=0;p.dynamics.forces=default;p.dynamics.remaining=0;
            }
            foreach(var t in owner.actors)if(t&&t.TryGetComponent<EntityMotor>(out var g)&&g.MotionOwner==owner){
                g.ReleaseDrive(owner);
            }
        }

        void Properties(LuaCast owner,in AbilityCommand c){
            if(c.id==0){
                if(c.op==Op.Rate)wizard.SetFactor(owner,"pace",c.power,c.duration);
                else if(c.op==Op.Velocity)wizard.SetMotion(c.direction);
                else if(c.shape=="stamina")wizard.Vitals.AdjustStamina(c.power);
                else wizard.ChangeHealth(c.power);
                return;
            }
            if(c.id<0){
                var target=Actor(owner,c.id);
                if(!target||!target.TryGetComponent<EntityMotor>(out var g))return;
                if(c.op==Op.Rate)g.conditions.Set(owner,"time",c.power,c.duration);
                if(c.op==Op.Delta)g.ChangeHealth(Mathf.RoundToInt(c.power*g.conditions.Factor("damage")));
                if(c.op==Op.Velocity){
                    g.Drive(owner,c.direction);
                }
                return;
            }
            if(OwnedPlacement(owner,c.id) is Construct p){
                if(c.op==Op.Delta&&c.shape=="hp"){
                    if(c.power<0)p.Damage(-c.power);
                    else p.hp=Mathf.Min(p.maxHp,p.hp+c.power);
                }else{
                    p.dynamics.Set(c);
                }
            }else if(Owned(owner,c.id) is SpellBody b){
                if(c.op==Op.Rate){b.rate=c.power;b.rateLeft=c.duration;}
                if(c.op==Op.Velocity){b.speed=c.direction.magnitude;b.direction=c.direction.normalized;}
            }
        }

        // A swept path split into substeps shorter than half the smallest hull.
        // Check ground and clearance without allocating or hitting our own collider.
        bool Free(Construct p,Vector3 position,Quaternion facing){
            Vector3 half=p.box.size*.49f;
            int count=Physics.OverlapBoxNonAlloc(position+p.box.center+Vector3.up*.075f,half,nearby,
                facing,1|(1<<6),QueryTriggerInteraction.Ignore);
            if(count==nearby.Length)return false;
            for(int i=0;i<count;i++)if(nearby[i]!=p.box)return false;
            return Exploring||Vector3.ProjectOnPlane(position,Vector3.up).sqrMagnitude<184;
        }
        // Sweep the footprint, not the centre point. A wide hull must clear the
        // uphill edge, and a solid vehicle must never use itself for support.
        bool Floor(Construct p,Vector3 at,Quaternion rot,float rise,float drop,out float y){
            var half=p.box.size*.49f;
            half.y=.025f;
            int count=Physics.BoxCastNonAlloc(at+Vector3.up*(rise+half.y),half,Vector3.down,
                rayHits,rot,rise+drop,1,QueryTriggerInteraction.Ignore);
            float closest=float.PositiveInfinity;
            for(int i=0;i<count;i++){
                var hit=rayHits[i];
                if(hit.collider==p.box||hit.distance<=0||hit.normal.y<.62f)continue;
                closest=Mathf.Min(closest,hit.distance);
            }
            y=at.y+rise-closest;
            return !float.IsInfinity(closest);
        }
        // A rectangular hull can clear a translation but not a simultaneous turn.
        // Fit each candidate to the support surface before testing its full volume.
        bool FitStep(Construct p,Vector3 pos,Vector3 delta,Quaternion rot,bool walk,out Vector3 next,out bool landed){
            next=pos+delta;
            float stepHeight=Mathf.Clamp(p.box.size.y*.32f,.36f,.88f);
            float drop=walk?stepHeight:Mathf.Max(.01f,-delta.y);
            var flat=new Vector3(next.x,pos.y,next.z);
            float y=0;
            landed=delta.y<=0&&Floor(p,flat,rot,walk?stepHeight:.025f,drop,out y)&&(walk||y>=next.y);
            if(landed)next.y=y;
            return Free(p,next,rot);
        }
        bool SlideStep(Construct p,Vector3 pos,Vector3 delta,Quaternion rot,bool walk,out Vector3 next,out bool landed){
            // Try the larger component first. Never invent sideways travel on a
            // head-on collision, and never step through a gap narrower than the hull.
            var first=delta;var second=delta;
            if(Mathf.Abs(delta.x)>Mathf.Abs(delta.z)){first.z=0;second.x=0;}
            else{first.x=0;second.z=0;}
            if(delta.x!=0&&delta.z!=0&&
               (FitStep(p,pos,first,rot,walk,out next,out landed)||FitStep(p,pos,second,rot,walk,out next,out landed)))return true;
            next=pos;landed=walk;return false;
        }
        void Integrate(Construct p,float dt){
            ref var m=ref p.dynamics;
            dt=m.Tick(dt);
            if(dt<=0||!m.mobile&&m.velocity.sqrMagnitude<.000001f&&m.yawRate==0)return;
            var t=p.transform;var pos=t.position;var rot=t.rotation;
            var velocity=m.velocity;
            velocity.y=m.VerticalSpeed(dt);
            float reach=.5f*new Vector2(p.box.size.x,p.box.size.z).magnitude;
            int steps=Mathf.Max(1,Mathf.CeilToInt((velocity.magnitude+reach*Mathf.Deg2Rad*Mathf.Abs(m.yawRate))*dt/.14f));
            float step=dt/steps;
            var turn=Quaternion.Euler(0,m.yawRate*step,0);
            m.blocked=false;
            for(int k=0;k<steps;k++){
                var next=pos+velocity*step;
                if(!m.free){
                    var facing=rot*turn;
                    bool walk=m.grounded&&velocity.y<=0;
                    var delta=velocity*step;
                    if(!FitStep(p,pos,delta,facing,walk,out next,out bool land)){
                        m.blocked=true;
                        bool turning=m.yawRate!=0;
                        if(turning&&FitStep(p,pos,delta,rot,walk,out next,out land))facing=rot;
                        else if(!SlideStep(p,pos,delta,facing,walk,out next,out land)){
                            if(turning&&SlideStep(p,pos,delta,rot,walk,out next,out land))facing=rot;
                            else if(!FitStep(p,pos,Vector3.up*delta.y,facing,walk,out next,out land)){
                                if(!turning||!FitStep(p,pos,Vector3.up*delta.y,rot,walk,out next,out land)){
                                    if(delta.y>0)m.fallSpeed=0;
                                    break;
                                }
                                facing=rot;
                            }
                        }
                    }
                    m.grounded=land;
                    if(land){m.fallSpeed=0;velocity.y=0;}
                    pos=next;rot=facing;
                    continue;
                }
                if(!Free(p,next,rot*turn)){
                    m.blocked=true;
                    if(m.forces.power>0)m.velocity*=-m.forces.spin;
                    break;
                }
                pos=next;rot*=turn;
            }
            t.SetPositionAndRotation(pos,rot);
        }
    }
}
