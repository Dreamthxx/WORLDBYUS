using Boxsand.Magic;
using UnityEngine;

namespace Boxsand.Environment
{
    // Merge activity at simulation cadence. A whole burning wall has one fire
    // layer, weighted toward nearby faces, even if dozens of voxels are active.
    [DefaultExecutionOrder(70)]
    internal sealed class WorldAcoustics : MonoBehaviour
    {
        struct Activity
        {
            public float energy,pan,expires,nearest;
        }
        struct Hit
        {
            public float gain,pan,after;
        }
        readonly Activity[] cells=new Activity[(int)Bed.Count];
        readonly Hit[] hits=new Hit[(int)Reaction.Count];
        readonly float[] hold=new float[(int)Bed.Count];
        readonly float[] direction=new float[(int)Bed.Count];
        static readonly float[] Volume={.76f,.56f,.65f,.5f,.66f,.49f};
        static readonly float[] Gap={.17f,.24f,.31f,.18f,.16f,.26f,.16f,.19f,.23f,.25f,.22f,.48f,.28f,.18f};
        WorldMix output;
        Transform actor,view;
        Vector3 ear,right;
        float nextPublish;
        bool charged,burning;

        internal void Bind(SpellEffects effects,Transform player,Transform cameraRig)
        {
            output=effects.Audio.World;
            actor=player;view=cameraRig;
            Listen();
        }

        void Listen()
        {
            ear=actor.position+Vector3.up;
            right=view.right;
        }
        void Update(){if(actor)Listen();}

        float Weight(Vector3 at,out float pan)
        {
            Vector3 delta=at-ear;
            float d=delta.sqrMagnitude;
            pan=.81f*Vector3.Dot(delta,right)/Mathf.Sqrt(2+d);
            return Mathf.Clamp01(1-d/484f)/(1+d*.018f);
        }

        internal void Feed(Bed bed,Vector3 at,float amount=1)
        {
            ref var a=ref cells[(int)bed];
            float near=Weight(at,out float pan);
            if(near<=0)return;
            float energy=near*near*amount;
            a.nearest=Mathf.Max(a.nearest,near);
            a.energy+=energy;a.pan+=energy*pan;
            a.expires=Time.time+(bed==Bed.Fire?.23f:.145f);
        }

        internal void HitAt(Reaction sound,Vector3 at,float strength=1)
        {
            ref var h=ref hits[(int)sound];
            if(Time.time<h.after)return;
            float gain=strength*Weight(at,out float pan);
            if(gain<=.008f || gain<=h.gain)return;
            h.gain=gain;h.pan=pan;
        }

        void LateUpdate()
        {
            if(output==null)return;
            if(Time.timeScale<=0)
            {
                output.Silence();
                return;
            }
            float now=Time.time;
            for(int i=0;i<hits.Length;i++)
            {
                ref var h=ref hits[i];
                if(h.gain<=.008f)continue;
                output.Play((Reaction)i,h.gain,h.pan);
                h.gain=0;h.after=now+Gap[i];
            }
            if(now<nextPublish)return;
            nextPublish=now+.045f;
            for(int i=0;i<cells.Length;i++)
            {
                ref var a=ref cells[i];
                if(a.energy>0)
                {
                    direction[i]=a.pan/a.energy;
                    hold[i]=Volume[i]*Mathf.Min(a.nearest,Mathf.Sqrt(a.energy/(1+a.energy)));
                    a.nearest=0;
                    a.energy=a.pan=0;
                }
                else if(now>=a.expires)hold[i]=0;
                output.Set((Bed)i,hold[i],direction[i]);
            }
            int fire=(int)Bed.Fire, arc=(int)Bed.Current;
            if(!burning && hold[fire]>.09f)
                output.Play(Reaction.Ignite,hold[fire]*.85f,direction[fire]);
            if(charged && hold[arc]==0)
                output.Play(Reaction.Discharge,.24f,direction[arc]);
            burning=hold[fire]>0;
            charged=hold[arc]>0;
        }

        internal void ResetSound()
        {
            output?.Silence();
            System.Array.Clear(hold,0,hold.Length);
            System.Array.Clear(cells,0,cells.Length);
            System.Array.Clear(hits,0,hits.Length);
            burning=charged=false;
            nextPublish=0;
        }
        void OnDisable()=>ResetSound();
    }
}
