using UnityEngine;

namespace Boxsand
{
    // Keep one per observer/target pair. Only direct sight authorizes attacks.
    internal struct CombatAwareness
    {
        internal enum Contact { Lost, Nearby, Visible }
        const float Retention=1.6f, CloseRange=6f;
        float retainUntil;

        internal Contact Sense(float now, bool engaged, Vector3 eye, Vector3 forward,
            Vector3 target, Vector3 center, float sightRange, int obstacles, out Vector3 estimate)
        {
            estimate=default;
            var focus=target+center;
            var delta=focus-eye;
            var horizontal=new Vector3(delta.x,0,delta.z);
            bool inView=delta.sqrMagnitude<1.6f ||
                Vector3.Dot(forward,horizontal.normalized)>(engaged?-.24f:.37f);
            bool nearby=engaged&&now<retainUntil&&delta.sqrMagnitude<=CloseRange*CloseRange;
            if(delta.sqrMagnitude>=sightRange*sightRange || (!inView&&!nearby) ||
                Physics.Linecast(eye,focus,obstacles,QueryTriggerInteraction.Ignore)){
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
