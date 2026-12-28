using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand
{
    // Angles are relative to the actor. A pose never steers its owner or changes AI sight.
    internal struct GazePose
    {
        internal float Yaw {get;private set;}
        internal float Pitch {get;private set;}

        internal void Track(float yaw,float pitch,float dt)
        {
            Yaw=MoveTowards(Yaw,Clamp(yaw,-78,78),dt*340);
            Pitch=MoveTowards(Pitch,Clamp(pitch,-36,39),dt*220);
        }

        // The head leads small changes. The shoulders take the excess near the neck limit.
        internal static float Chest(float rest,float target,float neckLimit,float torsoLimit)
        {
            float delta=target-rest;
            float share=Max(Abs(delta)-neckLimit,Abs(delta)*.24f);
            return Clamp(rest+Sign(delta)*share,-torsoLimit,torsoLimit);
        }
    }
}
