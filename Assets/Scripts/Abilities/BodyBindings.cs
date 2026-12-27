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
        static bool Held=>Mouse.current?.leftButton.isPressed==true||Gamepad.current?.rightTrigger.isPressed==true;
        void SamplePrimary(){
            if(!PrimaryCaptured)return;
            if(awaitingRelease){awaitingRelease=Held;return;}
            if(!wizard.Suspended)pressed|=Mouse.current?.leftButton.wasPressedThisFrame==true||
                Gamepad.current?.rightTrigger.wasPressedThisFrame==true;
        }
        internal bool PrimaryCaptured=>primaryOwner!=null;
        internal string ControlHint=>primaryOwner!=null||movementOwner!=null?
            (primaryOwner??movementOwner).recipe.description:null;

        float IAbilityWorld.Axis(string key){
            if(wizard.Suspended)return 0;
            var pad=Gamepad.current;var mouse=Mouse.current;
            return key switch{
                "x"=>wizard.Axes.x,"z"=>wizard.Axes.y,
                "jump"=>wizard.JumpHeld?1:0,"sprint"=>wizard.SprintHeld?1:0,
                "primary"=>!awaitingRelease&&(pressed||Held)?1:0,
                "secondary"=>mouse?.rightButton.isPressed==true||pad?.leftTrigger.isPressed==true?1:0,
                _=>0
            };
        }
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
            foreach(var t in owner.actors)if(t&&t.TryGetComponent<GoblinAgent>(out var g)&&g.motionSource==owner){
                g.motionSource=null;g.Direct(false);
            }
        }

        void Properties(LuaCast owner,in AbilityCommand c){
            if(c.id==0){
                if(c.op==Op.Rate)wizard.SetFactor(owner,"pace",c.power,c.duration);
                else if(c.op==Op.Velocity)wizard.SetMotion(c.direction);
                else if(c.shape=="stamina")wizard.Vitals.AdjustStamina(c.power);
                else if(c.power>0)wizard.Vitals.Heal(c.power);
                else wizard.Vitals.Damage(-c.power);
                return;
            }
            if(c.id<0){
                var target=Actor(owner,c.id);
                if(!target||!target.TryGetComponent<GoblinAgent>(out var g))return;
                if(c.op==Op.Rate)g.conditions.Set(owner,"time",c.power,c.duration);
                if(c.op==Op.Delta)g.ChangeHealth(Mathf.RoundToInt(c.power*g.conditions.Factor("damage")));
                if(c.op==Op.Velocity){
                    if(g.motionSource==null)g.Direct(true);
                    Claim(ref g.motionSource,owner,true);
                    g.motionCommand=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(c.direction,Vector3.up),7);
                }
                return;
            }
            if(OwnedPlacement(owner,c.id) is Construct p){
                if(c.op==Op.Delta&&c.shape=="hp"){
                    if(c.power<0)p.Damage(-c.power);
                    else p.hp=Mathf.Min(p.maxHp,p.hp+c.power);
                }else p.dynamics.Set(c);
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
        void Integrate(Construct p,float dt){
            ref var m=ref p.dynamics;
            dt=m.Tick(dt);
            if(dt<=0||m.velocity.sqrMagnitude<.000001f&&m.yawRate==0)return;
            var t=p.transform;var pos=t.position;var rot=t.rotation;
            int steps=Mathf.Max(1,Mathf.CeilToInt((m.velocity.magnitude+.05f*Mathf.Abs(m.yawRate))*dt/.14f));
            float step=dt/steps;
            var turn=Quaternion.Euler(0,m.yawRate*step,0);
            m.blocked=false;
            for(int k=0;k<steps;k++){
                var next=pos+m.velocity*step;
                if(!m.free&&Mathf.Abs(m.velocity.y)<.001f){
                    if(!Physics.Raycast(next+Vector3.up*.35f,Vector3.down,out var ground,.88f,1,QueryTriggerInteraction.Ignore)
                        ||ground.normal.y<.62f||ground.collider==p.box){m.blocked=true;break;}
                    next.y=ground.point.y;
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
