using UnityEngine;

namespace Boxsand
{
    // Lock the horizontal contact point. The rig still owns height, toe roll and swing.
    internal struct FootPlant
    {
        Vector3 anchor;
        bool planted;

        internal Vector3 Place(Transform root,Vector3 foot,bool contact,bool newStep,float reach)
        {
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
