using UnityEngine;
using static UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static Boxsand.GoblinMove;

namespace Boxsand
{
    internal sealed partial class GoblinAgent
    {
        float nextCharge,nextMend,rushLength,ralliedUntil;
        bool rushStopped;
        Vector3 rootPoint;
        GoblinAgent patient;
        GoblinRite rite;
        const float Release=1.02f;
        internal bool Rallied=>Time.time<ralliedUntil;
        internal Vector3 Mark=>rootPoint;

        bool Link(GoblinAgent ally,float range)
        {
            if(!ally||!ally.isActiveAndEnabled||ally==this||ally.Health<=0||
                (ally.Here-Here).sqrMagnitude>range*range)return false;
            return !Physics.Linecast(Eye,ally.target.Point,out var hit,World,QueryTriggerInteraction.Ignore)
                ||hit.collider==ally.body;
        }

        bool TryMend(float now)
        {
            if(stats.mend<=0||!body.isGrounded)return false;
            nextMend=now+.38f;
            float worst=.86f;
            GoblinAgent chosen=null;
            foreach(var m in pack.members){
                var a=m.actor;
                if(!a||a==this||a.Health<=0||a.Watching)continue;
                float fraction=(float)a.Health/a.MaxHealth;
                if(fraction>=worst||!Link(a,10))continue;
                worst=fraction;chosen=a;
            }
            if(!chosen)return false;
            Change(Mend,1.58f);
            patient=chosen;
            nextMend=now+6;nextAttack=Max(nextAttack,now+1.82f);
            return true;
        }

        bool MarkGround()
        {
            if(!Physics.Raycast(goal+up*.42f,down,out var floor,1.8f,World|1<<4,QueryTriggerInteraction.Ignore)
                ||floor.collider is CharacterController||floor.collider.gameObject.layer==4||floor.normal.y<.63f)return false;
            rootPoint=floor.point;
            return !Physics.Linecast(Eye,rootPoint+up*.26f,World,QueryTriggerInteraction.Ignore);
        }

        void CastRite(float before)
        {
            bool heal=Move==Mend;
            if(heal&&(!patient||patient.Health<=0||!patient.isActiveAndEnabled||patient.Watching)){
                Change(Search,0);return;
            }
            rite??=new GoblinRite();
            var source=Profile.cast.Resolve(Rig,heal?MotionId.Mend:MotionId.Thorns);
            rite.Draw(heal?patient.Here:rootPoint,source,age,heal);
            if(before>=Release||age<Release)return;
            // Revalidate on release. The original patch of soil might now be
            // a hole, or a wall might have been raised during the wind-up.
            if(heal){
                if(!Link(patient,10)){Change(Search,0);return;}
                patient.Vitals.Heal(stats.mend);
                spells.Effects.Rite(patient.target.Point,true);
                return;
            }
            if(!Physics.Raycast(rootPoint+up*.24f,down,out var floor,.46f,World,QueryTriggerInteraction.Ignore)
                ||floor.collider is CharacterController||
                Physics.Linecast(Eye,rootPoint+up*.26f,World,QueryTriggerInteraction.Ignore)){
                Change(Search,0);return;
            }
            spells.Effects.Rite(rootPoint,false);
            var origin=rootPoint+up*.45f;
            int count=Physics.OverlapSphereNonAlloc(origin,1.52f,contacts,World|Player,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){
                var c=contacts[i];
                if(c==body||c is not CharacterController victim)continue;
                var feet=victim.transform.position;
                var radial=Flat(feet-rootPoint);
                if(radial.sqrMagnitude>1.14f*1.14f||Abs(feet.y-rootPoint.y)>.83f)continue;
                if(Physics.Linecast(origin,feet+up*.48f,out var block,World,QueryTriggerInteraction.Ignore)&&block.collider!=c)continue;
                var away=radial.sqrMagnitude>.004f?radial.normalized:Flat(rootPoint-Here).normalized;
                if(c==opponent)HitPlayer(feet+up*.32f,up,away,3,stats.thorns,DamageCause.GoblinRoots);
                else if(c.TryGetComponent<EnemyMotor>(out var ally))ally.ReceiveBlow(stats.thorns,away,false);
            }
        }

        void ChargeStep(float before,float dt)
        {
            const float start=.64f;
            velocity=zero;
            if(rushStopped||age<start||before>=1.31f)return;
            if(before<start){
                spells.Effects.Rite(Here,false);
                foreach(var m in pack.members){
                    var a=m.actor;
                    if(Link(a,9)&&!a.Watching&&!a.Directed)a.ralliedUntil=Time.time+3;
                }
            }
            if(!Physics.Raycast(Here+direction*.79f+up*.54f,down,out var floor,1.62f,World|1<<4,QueryTriggerInteraction.Ignore)
                ||floor.normal.y<.6f||floor.collider.gameObject.layer==4){rushStopped=true;return;}
            // Integrate the same distance at low and high frame rates.
            float Travel(float t)=>rushLength*SmoothStep(0,1,InverseLerp(start,1.31f,t));
            velocity=direction*((Travel(age)-Travel(before))/dt);
        }

        void FinishRush(Vector3 old,CollisionFlags hit)
        {
            if(rushStopped||age<.64f||age>1.4f)return;
            var chest=(up*.60f+direction*.09f)*size;
            var from=old+chest;
            var to=Here+chest;
            int count=Physics.OverlapCapsuleNonAlloc(from,to,body.radius*size,contacts,World|Player,QueryTriggerInteraction.Ignore);
            CharacterController first=null;
            float nearest=float.MaxValue;
            for(int i=0;i<count;i++){
                if(contacts[i]==body||contacts[i] is not CharacterController c)continue;
                var delta=Flat(c.transform.position-old);
                if(Dot(delta,direction)<0||delta.sqrMagnitude>=nearest)continue;
                if(Physics.Linecast(Eye,c.transform.position+up*.6f,out var block,World,QueryTriggerInteraction.Ignore)
                    &&block.collider!=c)continue;
                nearest=delta.sqrMagnitude;first=c;
            }
            if(first==opponent)HitPlayer(to,direction,direction,8,stats.charge,DamageCause.GoblinCharge);
            else if(first&&first.TryGetComponent<EnemyMotor>(out var ally))ally.ReceiveBlow(stats.charge,direction,true);
            if(first||(hit&CollisionFlags.Sides)!=0){
                rushStopped=true;velocity=zero;
                spells.Effects.Rite(Here+direction*.4f,false);
            }
        }
    }
}
