using UnityEngine;

namespace Boxsand
{
    // Packmates share candidates, never a permission to attack. Lists exist only
    // while the pack has active members and are invalidated on an origin shift.
    internal struct PackSight
    {
        System.Collections.Generic.List<(EntityMotor actor,float distanceSq)> nearby;
        Vector3 center;
        float scanAt;
        internal void Clear(){nearby=null;scanAt=0;}
        internal System.Collections.Generic.List<(EntityMotor actor,float distanceSq)> Around(EntityMotor observer,float now)
        {
            var point=observer.transform.position;
            if(nearby==null||now>=scanAt||(point-center).sqrMagnitude>144){
                nearby??=new(20);
                center=point;
                scanAt=now+.25f;
                observer.Neighbors.Query(center,28,nearby);
            }
            return nearby;
        }
        internal static bool InSight(EntityMotor observer,Vector3 eye,EnemyMotor other,float range,bool engaged)
        {
            var body=other.GetComponent<CharacterController>();
            return body&&CombatAwareness.Visible(eye,observer.transform.forward,body.bounds.center,
                range*observer.Factor("sight")*other.Factor("visibility"),body,engaged?-.24f:.37f);
        }
    }

    // Keep one per observer/target pair. Only direct sight authorizes attacks.
    internal struct CombatAwareness
    {
        internal enum Contact { Lost, Nearby, Visible }
        const float Retention=1.6f, CloseRange=6f;
        float retainUntil;

        internal static bool Audible(Vector3 eye,Vector3 source,float range)
        {
            var point=source+Vector3.up*.15f;
            float d=(point-eye).sqrMagnitude;
            return range>0&&d<=range*range&&(d<=range*range*.55f*.55f||
                !Physics.Linecast(eye,point,out var hit,1,QueryTriggerInteraction.Ignore)||
                hit.collider is CharacterController&&hit.collider.bounds.Contains(point));
        }

        static bool InView(Vector3 forward,Vector3 delta,float minDot)=>
            delta.sqrMagnitude<1.6f||Vector3.Dot(forward,new Vector3(delta.x,0,delta.z).normalized)>minDot;
        static bool Clear(Vector3 eye,Vector3 focus,int obstacles,Collider target)=>
            !Physics.Linecast(eye,focus,out var hit,obstacles,QueryTriggerInteraction.Ignore)||hit.collider==target;

        internal static bool Visible(Vector3 eye,Vector3 forward,Vector3 focus,float range,
            Collider body,float minDot)
        {
            var d=focus-eye;
            if(range<=0||d.sqrMagnitude>=range*range)return false;
            return InView(forward,d,minDot)&&Clear(eye,focus,1,body);
        }

        internal Contact Sense(float now, bool engaged, Vector3 eye, Vector3 forward,
            Vector3 target, Vector3 center, float sightRange, int obstacles, out Vector3 estimate)
        {
            estimate=default;
            var focus=target+center;
            var delta=focus-eye;
            bool inView=InView(forward,delta,engaged?-.24f:.37f);
            bool nearby=engaged&&now<retainUntil&&delta.sqrMagnitude<=CloseRange*CloseRange;
            if(sightRange<=0||delta.sqrMagnitude>=sightRange*sightRange||(!inView&&!nearby)||
                !Clear(eye,focus,obstacles,null)){
                // Crossing a wall or leaving reach breaks continuity. Returning
                // behind the observer later requires a new sight or sound cue.
                retainUntil=0;
                return Contact.Lost;
            }
            if(inView){
                retainUntil=now+Retention;
                estimate=target;
                return Contact.Visible;
            }
            // Coarse direction for turning and searching. This does not refresh
            // the grace period, even if the target stays in the blind spot.
            estimate=new Vector3(Mathf.Round(target.x*2),Mathf.Round(target.y*2),
                Mathf.Round(target.z*2))*.5f;
            return Contact.Nearby;
        }
    }
}
