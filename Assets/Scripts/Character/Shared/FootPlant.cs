using UnityEngine;

namespace Boxsand
{
    // Lock the horizontal contact point. The rig still owns height, toe roll and swing.
    internal struct FootPlant
    {
        Vector3 anchor;
        bool planted,pivoting;
        Vector3 turnAnchor;

        internal Vector3 Place(Transform root,Vector3 foot,bool contact,bool newStep,float reach,float pivot=0,float lift=0)
        {
            if(Mathf.Abs(pivot)>.001f){
                if(!pivoting)turnAnchor=root.TransformPoint(foot);
                pivoting=true;
                planted=false;
                // Ease the old contact toward the new heading only as this foot lifts.
                var shift=root.InverseTransformPoint(turnAnchor)-foot;
                shift.y=0;
                shift=Vector3.ClampMagnitude(shift,reach);
                foot+=shift*(1-Mathf.SmoothStep(0,1,lift*2))*Mathf.SmoothStep(0,1,Mathf.Abs(pivot)*3);
                turnAnchor=root.TransformPoint(foot);
                return foot;
            }
            pivoting=false;
            if(!contact){planted=false;return foot;}
            if(planted&&!newStep){
                var delta=root.InverseTransformPoint(anchor)-foot;
                delta.y=0;
                // Drop stale world coordinates after a warp, origin shift or sharp pivot.
                if(delta.sqrMagnitude<=reach*reach)return foot+delta;
            }
            anchor=root.TransformPoint(foot);
            planted=true;
            return foot;
        }
    }
}
