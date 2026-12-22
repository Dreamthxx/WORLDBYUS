using System.Collections.Generic;
using Boxsand.Magic;
using UnityEngine;

namespace Boxsand.Environment
{
    public sealed partial class ElementSurface
    {
        // Charge can travel to another cell or survive a second strike in a
        // disconnected pool. Follow the material, not the last spell position.
        readonly HashSet<int> sounding=new();
        readonly List<int> expired=new(128);

        static bool Audible(Site a)=>a.fill>0 && (a.kind==Medium.Lava || a.charged>0 && a.Conductor);
        void TrackSound(int i,Site old,Site next)
        {
            if(Audible(next))sounding.Add(i);
            else if(Audible(old))sounding.Remove(i);
            if(old.fill>0 && next.fill>0 && old.kind==Medium.Water && next.kind==Medium.Steam)
                terrain.Sound.HitAt(Reaction.Quench,At(i),.53f);
        }

        void SurfaceSounds()
        {
            if(sounding.Count==0)return;
            int stride=1+sounding.Count/256;
            int offset=tick/2%stride;
            expired.Clear();
            foreach(int i in sounding)
            {
                ref var a=ref sites[i];
                bool hot=a.kind==Medium.Lava;
                if(!hot && a.charged<=now)
                {
                    a.charged=0;
                    expired.Add(i);
                    continue;
                }
                if(++offset<stride)continue;
                offset=0;
                terrain.Sound.Feed(hot?Bed.Lava:Bed.Current,At(i),stride*(hot?.12f:.21f));
            }
            foreach(int i in expired)sounding.Remove(i);
        }

        void MaterialArrival(Medium kind,Vector3 at)
        {
            switch(kind)
            {
                case Medium.Water:case Medium.Oil:case Medium.Acid:
                    terrain.Sound.HitAt(Reaction.Splash,at,.68f);break;
                case Medium.Ice:
                    terrain.Sound.HitAt(Reaction.Freeze,at,.71f);break;
                case Medium.Wood:case Medium.Rock:case Medium.Glass:case Medium.Metal:
                    terrain.Sound.HitAt(Reaction.Raise,at,.72f);break;
                case Medium.Sand:case Medium.Powder:
                    terrain.Sound.HitAt(Reaction.Rubble,at,.32f);break;
            }
        }
    }
}
