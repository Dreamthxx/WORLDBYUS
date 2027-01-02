using UnityEngine;
namespace Boxsand.Magic
{
    public sealed partial class SpellWorld
    {
        internal System.Func<Vector3,MatterSample?> sampleAt;
        MatterSample? IAbilityWorld.Sample(Vector3 at)=>sampleAt?.Invoke(at);
        static int Identify(LuaCast cast,Collider collider,out string kind){
            if(collider.GetComponentInParent<TrainingTarget>() is TrainingTarget t){
                kind=t.Mobile?"actor":"board";
                return cast.Remember(t);
            }
            if(collider.TryGetComponent<Construct>(out var p)){
                kind="solid";
                return p.serial==cast.serialId?p.id:0;
            }
            kind=collider.gameObject.layer==4?"water":"world";
            return 0;
        }
        bool IAbilityWorld.Trace(LuaCast cast,Vector3 at,Vector3 dir,float range,float radius,out Vector3 hit,out Vector3 normal,out int target,out string kind){
            target=0;kind=null;
            RaycastHit impact;
            bool found=radius>0?Physics.SphereCast(at,radius,dir,out impact,range,SpellMask,QueryTriggerInteraction.Ignore):
                Physics.Raycast(at,dir,out impact,range,SpellMask,QueryTriggerInteraction.Ignore);
            if(found){
                target=Identify(cast,impact.collider,out kind);hit=impact.point;normal=impact.normal;return true;
            }
            hit=normal=Vector3.zero;return false;
        }
        readonly TrainingTarget[] ranked=new TrainingTarget[16];
        readonly float[] distances=new float[16];
        int IAbilityWorld.Target(LuaCast cast,Vector3 at,float range,int nth,bool mobile){
            int count=0;
            foreach(var candidate in TrainingTarget.All){
                if(!candidate||candidate.Defeated||mobile&&(!candidate.Mobile||!candidate.TryGetComponent<EntityMotor>(out var actor)||!actor.isActiveAndEnabled||actor.Vitals.Defeated))continue;
                float d=(candidate.Point-at).sqrMagnitude;
                if(d>range*range||(candidate.Point-player.position).sqrMagnitude>3600)continue;
                int k=count;
                while(k>0&&distances[k-1]>d){
                    if(k<nth){distances[k]=distances[k-1];ranked[k]=ranked[k-1];}
                    k--;
                }
                if(k<nth){distances[k]=d;ranked[k]=candidate;count=Mathf.Min(count+1,nth);}
            }
            return count<nth?0:cast.Remember(ranked[nth-1]);
        }
        bool IAbilityWorld.CanLift(LuaCast cast,int id)=>Actor(cast,id) is TrainingTarget t&&t.TryGetComponent<ILaunchReaction>(out _);
        TrainingTarget Actor(LuaCast cast,int id){
            var t=cast.actors[-id-1];
            return t&&t.isActiveAndEnabled&&!t.Defeated&&(t.Point-player.position).sqrMagnitude<=3600?t:null;
        }
        Vector3? IAbilityWorld.Location(LuaCast cast,int id,bool velocity){
            if(id==0)return velocity?wizard.Travel:player.position;
            if(id>0){
                if(!velocity)return ((IAbilityWorld)this).Position(cast,id);
                if(OwnedPlacement(cast,id) is Construct p)return p.dynamics.Travel;
                var b=Owned(cast,id);if(b)return b.direction*b.speed;
                return ((IAbilityWorld)this).Position(cast,id).HasValue?Vector3.zero:null;
            }
            var actor=Actor(cast,id);
            if(!actor)return null;
            if(!velocity)return actor.Point;
            return actor.TryGetComponent<EntityMotor>(out var g)?g.Travel:Vector3.zero;
        }
        float IAbilityWorld.Measure(LuaCast cast,int id,string key){
            if(id==0)return key switch{
                "hp"=>wizard.Vitals.Health,"mana"=>wizard.Vitals.Mana,"stamina"=>wizard.Vitals.Stamina,"flight"=>wizard.Vitals.Flight,
                "grounded"=>wizard.Grounded?1:0,"dash"=>wizard.DashActive?1:0,"ice"=>wizard.OnIce?1:0,
                "shock"=>wizard.Shocked?1:0,"alive"=>wizard.Vitals.Defeated?0:1,_=>0};
            if(id>0&&OwnedPlacement(cast,id) is Construct p&&key is not ("hp" or "alive"))return p.dynamics.Read(key);
            if(id>0)return key switch{"hp"=>((IAbilityWorld)this).Durability(cast,id),
                "alive"=>((IAbilityWorld)this).Position(cast,id).HasValue?1:0,_=>0};
            var actor=Actor(cast,id);
            if(!actor)return 0;
            if(key=="alive")return 1;
            if(!actor.TryGetComponent<EntityMotor>(out var g))return 0;
            return key switch{"hp"=>g.Vitals.Health,"sees"=>g.Sees?1:0,"grounded"=>g.Grounded?1:0,_=>0};
        }
        static void Propel(SpellBody b,Vector3 impulse){
            float mass=b.physicsSpec.power>0?b.physicsSpec.power:1;
            var v=Vector3.ClampMagnitude(b.direction*b.speed+impulse/mass,65);
            b.speed=v.magnitude;b.direction=v.normalized;
        }
        void ContactSystem(LuaCast cast,in AbilityCommand c){
            if(c.op==Op.Flow){
                var n=c.Spec(Rune.Alter);n.strength=c.direction.magnitude;
                Contact?.Invoke(c.at,c.direction.normalized,n);return;
            }
            if(c.op==Op.Field){
                if((c.count&1)!=0)wizard.Push(FieldMath.Delta(c,player.position,wizard.Travel));
                if((c.count&2)!=0)foreach(var t in TrainingTarget.All){
                    if(!t.Defeated&&t.TryGetComponent<EntityMotor>(out var g)){
                        var delta=FieldMath.Delta(c,t.Point,g.Travel);
                        g.Push(delta);
                        if(g is ILaunchReaction reaction)reaction.Launch(delta.y);
                    }
                }
                if((c.count&4)!=0)foreach(var b in active){
                    if(!b.dead&&!b.Field&&(b.Position-c.at).sqrMagnitude<c.radius*c.radius)
                        Propel(b,FieldMath.Delta(c,b.Position,b.direction*b.speed));
                }
                if((c.count&8)!=0){
                    int n=Physics.OverlapSphereNonAlloc(c.at,c.radius,nearby,~0,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<n;i++){
                        var rb=nearby[i].attachedRigidbody;
                        if(!rb||rb.isKinematic)continue;
                        bool repeat=false;
                        for(int j=0;j<i;j++)if(nearby[j].attachedRigidbody==rb){repeat=true;break;}
                        if(!repeat)rb.AddForce(FieldMath.Delta(c,rb.worldCenterOfMass,rb.linearVelocity),ForceMode.Impulse);
                    }
                }
                return;
            }
            if(c.id==0){wizard.Push(c.direction);return;}
            if(c.id>0){var b=Owned(cast,c.id);if(b)Propel(b,c.direction);return;}
            var actor=Actor(cast,c.id);
            if(!actor||!actor.TryGetComponent<EntityMotor>(out var goblin))return;
            if(c.op==Op.Kick){
                goblin.Push(c.direction);
                if(goblin is ILaunchReaction lift)lift.Launch(c.direction.y);
            }
            else goblin.SetFactor(cast,c.shape,c.power,c.duration);
        }
        static void EndConditions(LuaCast cast){
            foreach(var actor in cast.actors)if(actor&&actor.TryGetComponent<EntityMotor>(out var g))g.conditions.Prune(cast);
        }
    }
}
