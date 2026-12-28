using UnityEngine;

namespace Boxsand
{
    internal static class HitReaction
    {
        // Contact is visible on the first frame. The last part eases back into the base pose.
        internal static float Weight(float age,float duration)
        {
            if(age<0||age>=duration)return 0;
            float t=age/duration;
            return t<.23f?Mathf.Lerp(.47f,1,t/.23f):Mathf.SmoothStep(1,0,(t-.23f)/.77f);
        }
    }
}
