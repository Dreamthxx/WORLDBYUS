using System;
using System.Threading;
using UnityEngine;

namespace Boxsand.Magic
{
    // One writer (game thread), one reader (DSP thread). No Unity calls, locks,
    // clip creation or collection growth in Render. Pitch follows the device rate.
    internal sealed class SpellAudio
    {
        internal enum Cue { Cast, Stone, Strike, Dash, Pick, Seat, Deny, Count }
        enum Lane { Launch, Contact, Hit, Movement, Grab, Bench, Count }
        struct Request
        {
            public Cue cue;
            public float gain, pan;
        }
        struct Voice
        {
            public float[] data;
            public float at,step, left,right;
        }
        const int Variants=3;
        // Each lane has enough slots to outlive its longest clip at the minimum trigger spacing.
        static readonly int[] Bounds={0,14,23,34,43,48,55};
        readonly float[][] clips=new float[(int)Cue.Count*Variants][];
        // Separate mailboxes prevent one noisy lane from starving a direct
        // hit or a socket click. Only the producer writes the write index.
        const int QueueSize=16;
        readonly Request[] queue=new Request[QueueSize*(int)Lane.Count];
        readonly int[] writer=new int[(int)Lane.Count], reader=new int[(int)Lane.Count];
        readonly Request[] pending=new Request[(int)Lane.Count];
        readonly Voice[] voices=new Voice[Bounds[^1]];
        readonly int[] cooldown=new int[(int)Lane.Count];
        readonly int[] variations=new int[(int)Cue.Count];
        static readonly int[] GapMs={55,64,58,80,42,40};
        readonly int rate;
        readonly float step, slew;
        float pressure;
        float level;
        internal volatile float Gain=1;
        internal readonly WorldMix World;
        readonly SpellLayerMix layers;
        internal readonly CastAudio Spells;

        internal SpellAudio(int sampleRate)
        {
            rate=sampleRate>0?sampleRate:48000;
            World=new WorldMix(rate);
            layers=new SpellLayerMix(rate);
            Spells=new CastAudio(layers);
            step=48000f/rate;
            slew=1f/(rate*.012f);
            for(Cue c=0;c<Cue.Count;c++)
            {
                for(int k=0;k<Variants;k++)
                {
                    var clip=Resources.Load<AudioClip>("BoxsandAudio/"+c+k);
                    if(!clip || clip.channels!=1 || clip.frequency!=48000)
                        throw new InvalidOperationException("Missing mono 48 kHz sample: "+c+k);
                    var data=new float[clip.samples];
                    if(!clip.GetData(data,0))throw new InvalidOperationException("Unreadable sample: "+clip.name);
                    clips[(int)c*Variants+k]=data;
                    Resources.UnloadAsset(clip);
                }
            }
        }

        internal void Pick()=>Post(Cue.Pick,.29f);
        internal void Socket()=>Post(Cue.Seat,.48f);
        internal void Deny()=>Post(Cue.Deny,.37f);
        internal void Post(Cue cue,float strength,float pan=0)
        {
            int lane=(int)Group(cue);
            int next=(writer[lane]+1)%QueueSize;
            if(next==Volatile.Read(ref reader[lane]))return;
            queue[lane*QueueSize+writer[lane]]=new Request {cue=cue,gain=strength,pan=pan};
            Volatile.Write(ref writer[lane],next);
        }

        static Lane Group(Cue cue)=>cue switch {
            Cue.Stone=>Lane.Contact, Cue.Strike=>Lane.Hit,
            Cue.Dash=>Lane.Movement,Cue.Pick=>Lane.Grab,Cue.Seat or Cue.Deny=>Lane.Bench,
            _=>Lane.Launch
        };

        // A volley becomes one weighted contact per family. Keep a pending
        // hit through a short cooldown so a second impact can still resolve.
        void Gather()
        {
            for(int i=0;i<pending.Length;i++)
            {
                int end=Volatile.Read(ref writer[i]);
                ref var p=ref pending[i];
                while(reader[i]!=end)
                {
                    var r=queue[i*QueueSize+reader[i]];
                    Volatile.Write(ref reader[i],(reader[i]+1)%QueueSize);
                    float sum=p.gain+r.gain;
                    if(r.gain>=p.gain)p.cue=r.cue;
                    p.pan=(p.pan*p.gain+r.pan*r.gain)/sum;
                    p.gain=Math.Min(1.15f,Math.Max(p.gain,r.gain)+.065f*Math.Min(p.gain,r.gain));
                }
                if(pending[i].gain<=0||cooldown[i]>0)continue;
                var request=pending[i];
                pending[i]=default;
                cooldown[i]=rate*GapMs[i]/1000;
                int first=Bounds[i],last=Bounds[i+1];
                int count=0,free=-1;
                for(int j=first;j<last;j++)
                {
                    if(voices[j].data==null)free=j;
                    else count++;
                }
                // Keep tails intact. Dense sustained bursts use the existing sound bed.
                if(free<0)continue;
                int cue=(int)request.cue;
                int k=variations[cue];
                variations[cue]=(k+1)%Variants;
                float gain=request.gain;
                if(i<(int)Lane.Grab)
                {
                    gain/=1+.19f*count+.13f*pressure;
                    pressure=Math.Min(12,pressure+request.gain);
                }
                voices[free]=new Voice {
                    data=clips[cue*Variants+k],step=step*(1+.018f*(k-1)),
                    left=gain*(1-Math.Max(0,request.pan)),right=gain*(1+Math.Min(0,request.pan))
                };
            }
        }

        static float Limit(float x)
        {
            float a=Math.Abs(x);
            if(a<=.72f)return x;
            float excess=a-.72f;
            return Math.Sign(x)*(.72f+.26f*excess/(.26f+excess));
        }

        internal void Render(float[] data,int channels)
        {
            Gather();
            int frames=data.Length/channels;
            pressure*=Math.Max(0,1-frames*4.5f/rate);
            for(int i=0;i<cooldown.Length;i++)cooldown[i]-=Math.Min(frames,cooldown[i]);
            Array.Clear(data,0,data.Length);
            for(int j=0;j<voices.Length;j++)
            {
                ref var voice=ref voices[j];
                if(voice.data==null)continue;
                var clip=voice.data;
                for(int k=0;k<data.Length;k+=channels)
                {
                    int pos=(int)voice.at;
                    if(pos>=clip.Length-1){voice.data=null;break;}
                    float sample=clip[pos]+(clip[pos+1]-clip[pos])*(voice.at-pos);
                    voice.at+=voice.step;
                    data[k]+=sample*voice.left;
                    if(channels>1)data[k+1]+=sample*voice.right;
                }
            }
            layers.Add(data,channels);
            World.Add(data,channels,pressure+layers.Pressure);
            float target=Gain;
            for(int k=0;k<data.Length;k+=channels)
            {
                level+=(target-level)*slew;
                data[k]=Limit(data[k]*level);
                if(channels>1)data[k+1]=Limit(data[k+1]*level);
            }
        }
    }
}
