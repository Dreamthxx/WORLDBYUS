using UnityEngine;

namespace Boxsand
{
    // Analytic two-link leg. The stance ankle stays in world space during ground contact.
    public sealed class StrideLeg : MonoBehaviour
    {
        [SerializeField] Transform knee, ankle;
        [SerializeField] int side;
        FootPlant support;
        float thigh, shin;

        void Awake()=>ResetLeg();
        internal void ResetLeg()
        {
            support=default;
            thigh = knee.localPosition.magnitude;
            shin = ankle.localPosition.magnitude;
        }

        public void Place(LocomotionAnimator gait, float phase, float stride, float step)
        {
            var root = gait.transform;
            float motion = gait.Motion;
            float run = gait.Sprint;
            float contact = Mathf.Lerp(.265f,.235f,run);
            float swing = Mathf.InverseLerp(contact,1,phase);
            float reach = stride*.5f*contact;
            float lift = Mathf.Sin(swing*Mathf.PI);
            float fold = lift*(1.3f-.7f*swing);
            float along = phase <= contact ? reach-phase*stride :
                reach*(2*Mathf.SmoothStep(0,1,swing)-1) - (.132f+.047f*run)*Mathf.Sin(swing*2*Mathf.PI)*lift;
            var stand = new Vector3(.154f*side,.092f,-.074f*side);
            var foot = new Vector3(side*.102f,.092f+fold*(.128f+.102f*run),0) + gait.Direction*along;
            foot = Vector3.Lerp(stand,foot,motion);
            // The rear knee takes the load. Carry the rear foot through on alternate steps.
            float stagger=Mathf.Lerp(-side,Mathf.Cos(2*Mathf.PI*(phase-.07f)),Mathf.Clamp01(motion*2.2f));
            float kneel=gait.Crouch*(1-gait.Air)*(1-gait.Buckle);
            var low=new Vector3(.166f*side,.092f+.073f*lift*motion,-.14f+.405f*stagger);
            foot=Vector3.Lerp(foot,low,kneel);
            float pivotLift=gait.Lift(side);
            foot.y+=.092f*pivotLift;
            foot.z-=side*gait.Pivot*.06f*pivotLift;
            bool plant = phase <= contact && step>0 && motion > .18f && gait.Air < .08f && gait.Burst < .08f && gait.Buckle==0;
            foot=support.Place(root,foot,plant,phase<step,.16f,gait.Pivot,pivotLift);
            float pitch = (37*fold - 7*Mathf.Cos(phase*2*Mathf.PI)*lift)*motion;
            pitch=Mathf.Lerp(pitch,Mathf.Max(0,-stagger)*38,kneel);
            var tucked = side < 0 ? new Vector3(-.14f,.4f,.27f) : new Vector3(.128f,.27f,-.085f);
            tucked = Vector3.Lerp(tucked,new Vector3(.165f*side,.112f,-.135f*side),gait.Descent);
            foot = Vector3.Lerp(foot,tucked,gait.Air);
            pitch = Mathf.Lerp(pitch,Mathf.Lerp(side<0 ? 15 : 42,9,gait.Descent),gait.Air);
            foot = Vector3.Lerp(foot,new Vector3(.15f*side,side>0 ? .27f : .12f,0)-side*.48f*gait.Dash,gait.Burst);
            pitch = Mathf.Lerp(pitch,side>0 ? 55 : 0,gait.Burst);
            float toeOut = side*(9+gait.Crouch*4) + gait.Direction.x*motion*22 + gait.Pivot*18*pivotLift;
            var facing = root.rotation*Quaternion.Euler(0,toeOut,0);
            if(gait.Buckle>0){
                var folded=new Vector3(.15f*side,.112f,side<0?-.42f:.16f);
                var fallen=side<0?new Vector3(.48f,.105f,-.25f):new Vector3(.40f,.285f,.17f);
                foot=Vector3.Lerp(foot,Vector3.Lerp(folded,fallen,gait.Topple),gait.Buckle);
                pitch=Mathf.Lerp(pitch,0,gait.Buckle);
                facing=Quaternion.Slerp(facing,root.rotation*Quaternion.Euler(0,-8,79*gait.Topple),gait.Buckle);
            }
            // Roll off the toe and onto the heel without burying the boot in the floor.
            foot.y = Mathf.Max(foot.y,.092f+Mathf.Max(.19f*Mathf.Sin(pitch*Mathf.Deg2Rad),-.0014f*pitch));
            Solve(root.TransformPoint(foot),facing*Vector3.forward);
            ankle.rotation = facing*Quaternion.Euler(pitch,0,0);
        }

        void Solve(Vector3 goal, Vector3 pole)
        {
            var axis = goal-transform.position;
            float length = Mathf.Clamp(axis.magnitude,.1f,thigh+shin-.0001f);
            axis.Normalize();
            float along = (thigh*thigh-shin*shin+length*length)/(2*length);
            var bend = Vector3.ProjectOnPlane(pole,axis).normalized;
            var upLeg = axis*along+bend*Mathf.Sqrt(Mathf.Max(0,thigh*thigh-along*along));
            var lower = axis*length-upLeg;
            var right = Vector3.Cross(pole,axis).normalized;
            transform.rotation = Quaternion.LookRotation(Vector3.Cross(right,-upLeg),-upLeg);
            knee.rotation = Quaternion.LookRotation(Vector3.Cross(right,-lower),-lower);
        }
    }
}
