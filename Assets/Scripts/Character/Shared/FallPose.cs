using UnityEngine;

namespace Boxsand
{
    internal static class FallPose
    {
        // Rotate the whole solved skeleton about its support, leaving the motor and camera untouched.
        internal static void Align(Transform hips,Vector3 impulse,Vector3 rest,float weight)
        {
            impulse.y=0;
            if(impulse.sqrMagnitude<.0001f||weight<=0)return;
            var turn=Quaternion.AngleAxis(weight*Vector3.SignedAngle(rest,impulse,Vector3.up),Vector3.up);
            hips.SetLocalPositionAndRotation(turn*hips.localPosition,turn*hips.localRotation);
        }
    }
}
