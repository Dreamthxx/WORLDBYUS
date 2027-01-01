using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    // One continuous voice per element and form. Nearby, approaching spells
    // get priority. A small bias prevents rapid switching near the cutoff.
    internal sealed class FlightAudio
    {
        internal const int Elements=8, Slots=Elements*2, Budget=6;
        struct Group
        {
            public float gain, pan, pitch, rank;
            public bool audible;
        }
        readonly Group[] groups=new Group[Slots];
        bool idle=true;

        internal void Stop(SpellLayerMix mix)
        {
            if(idle)return;
            for(int i=0;i<Slots;i++)
            {
                groups[i]=default;
                mix.Sustain(i,0,0,1);
            }
            idle=true;
        }

        internal void Update(List<SpellBody> bodies,Transform actor,Transform listener,bool paused,SpellLayerMix mix)
        {
            if(paused || bodies.Count==0){Stop(mix);return;}
            idle=false;
            Vector3 center=actor.position+Vector3.up*1.3f;
            Vector3 right=listener?listener.right:actor.right;
            for(int i=0;i<Slots;i++)groups[i].rank=0;
            foreach(var body in bodies)
            {
                if(body.dead)continue;
                Vector3 offset=body.Position-center;
                if(offset.sqrMagnitude>48*48)continue;
                bool field=body.Field;
                int slot=(body.ColorKey==Aspect.Neutral?0:(int)body.ColorKey)+(field?Elements:0);
                ref var g=ref groups[slot];
                float d=offset.magnitude;
                Vector3 radial=offset/Mathf.Max(1,d);
                float velocity=field?0:body.speed*(body.node.motion==PathMode.Orbit?.5934f:1);
                float approach=-Vector3.Dot(radial,body.direction)*velocity;
                float dist=Mathf.Max(0,d-body.radius);
                float weight=SpellAudioProfile.Weight(body.radius,field);
                float pass=Mathf.Clamp01(approach/40);
                float gain=(field?.23f:.22f+Mathf.Min(.19f,velocity*.004f))*(1+.22f*weight)*
                    (1+.57f*pass)/Mathf.Sqrt(1+dist*dist*(field?.012f:.029f));
                if(body.frozen>0)gain*=.055f;
                float rank=gain*(g.audible?1.15f:1);
                if(rank<=g.rank)continue;
                g.rank=rank;
                g.gain=gain;
                g.pan=Vector3.Dot(radial,right)*.88f;
                g.pitch=body.frozen>0?.23f:Mathf.Clamp((field?.73f:.95f+velocity*.008f)
                    -.123f*weight+Mathf.Clamp(approach*.0052f,-.22f,.29f),.5f,1.84f);
            }
            for(int i=0;i<Slots;i++)groups[i].audible=false;
            for(int i=0;i<Budget;i++)
            {
                int best=-1;
                float rank=.006f;
                for(int j=0;j<Slots;j++)
                    if(groups[j].rank>rank){best=j;rank=groups[j].rank;}
                if(best<0)break;
                groups[best].audible=true;
                groups[best].rank=0;
            }
            for(int i=0;i<Slots;i++)
            {
                ref var g=ref groups[i];
                mix.Sustain(i,g.audible?g.gain:0,g.pan,g.pitch);
            }
        }
    }
}
