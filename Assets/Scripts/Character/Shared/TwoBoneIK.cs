using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Boxsand
{
    internal static class TwoBoneIK
    {
        // Model-space two-link solver shared by the procedural skeleton and Lua.
        internal static Vector3 Solve(Vector3 delta,Vector3 pole,float a,float b,out Vector3 end)
        {
            float d=delta.magnitude;
            Vector3 line=d>.00001f?delta/d:down;
            d=Clamp(d,Max(Min(.025f,a+b-.0001f),Abs(a-b)+.0001f),a+b-.0001f);
            end=line*d;
            float f=(a*a-b*b+d*d)/(2*d);
            Vector3 bend=ProjectOnPlane(pole,line).normalized;
            if(bend.sqrMagnitude<.01f)bend=ProjectOnPlane(Abs(line.y)<.99f?up:forward,line).normalized;
            return line*f+bend*Sqrt(Max(0,a*a-f*f));
        }
    }
}
