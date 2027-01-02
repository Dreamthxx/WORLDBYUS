using System;
using System.Threading;
using UnityEngine;

namespace Boxsand.Magic
{
    // One writer (game thread), one reader (DSP thread). No Unity calls, locks,
    // clip creation or collection growth in Render. Pitch follows the device rate.
    internal sealed class SpellAudio
    {
        internal enum Cue { Cast, Stone, Strike, Dash, Boot, Paw, Hoof, Hop, Roll, Slide, Snarl, Snap, Grunt, Yelp, Rustle, Chop, Hone, Board, Wok, Sizzle, Swing, Lintel, Tread, Count }
        struct Request
        {
            public float gain, pan;
        }
        struct Voice
        {
            public float[] data;
            public float at,step, left,right;
        }
        const int Variants=3;
        // Each lane has enough slots to outlive its longest clip at the minimum trigger spacing.
        static readonly int[] GapMs={55,64,58,80, 80,76,87,118, 410,340,310,108,260,210,195, 320,260,350,390,480,220,500,650};
        readonly int[] bounds=new int[(int)Cue.Count+1];
        readonly float[][] clips=new float[(int)Cue.Count*Variants][];
        // One mailbox per cue keeps bursts of contact sounds from starving hits.
        const int QueueSize=16;
        readonly Request[] queue=new Request[QueueSize*(int)Cue.Count];
        readonly int[] writer=new int[(int)Cue.Count], reader=new int[(int)Cue.Count];
        readonly Request[] pending=new Request[(int)Cue.Count];
        readonly Voice[] voices;
        readonly int[] cooldown=new int[(int)Cue.Count];
        readonly int[] variations=new int[(int)Cue.Count];
        readonly int rate;
        readonly float step, slew;
        float pressure;
        float level;
        internal volatile float Gain=1;
        internal volatile float Beam;
        float hum;
        double phase;
        // A single phase-continuous electrical buzz with short attack and release ramps.
        void AddBeam(float[] data,int channels)
        {
            float target=Beam;
            if(target==0&&hum==0)return;
            double step=2*Math.PI*137/rate;
            for(int i=0;i<data.Length;i+=channels){
                hum+=(target-hum)*slew;
                if(target==0&&hum<.00001f){hum=0;break;}
                phase+=step;
                if(phase>=2*Math.PI)phase-=2*Math.PI;
                float s=(float)(Math.Sin(phase)*.34+Math.Sin(phase*2+.65*Math.Sin(phase))*.46+
                    Math.Sin(phase*5)*.12)*hum;
                data[i]+=s;
                if(channels>1)data[i+1]+=s;
            }
        }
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
                int longest=0;
                for(int k=0;k<Variants;k++)
                {
                    var clip=Resources.Load<AudioClip>("BoxsandAudio/"+c+k);
                    if(!clip || clip.channels!=1 || clip.frequency!=48000)
                        throw new InvalidOperationException("Missing mono 48 kHz sample: "+c+k);
                    var data=new float[clip.samples];
                    if(!clip.GetData(data,0))throw new InvalidOperationException("Unreadable sample: "+clip.name);
                    clips[(int)c*Variants+k]=data;
                    longest=Math.Max(longest,data.Length);
                    Resources.UnloadAsset(clip);
                }
                int i=(int)c;
                bounds[i+1]=bounds[i]+(int)Math.Ceiling(longest/(48*.982*GapMs[i]));
            }
            voices=new Voice[bounds[^1]];
        }

        internal void Post(Cue cue,float strength,float pan=0)
        {
            if(strength<=0)return;
            int lane=(int)cue;
            int next=(writer[lane]+1)%QueueSize;
            if(next==Volatile.Read(ref reader[lane]))return;
            queue[lane*QueueSize+writer[lane]]=new Request {gain=strength,pan=pan};
            Volatile.Write(ref writer[lane],next);
        }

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
                    p.pan=(p.pan*p.gain+r.pan*r.gain)/sum;
                    p.gain=Math.Min(1.15f,Math.Max(p.gain,r.gain)+.065f*Math.Min(p.gain,r.gain));
                }
                if(pending[i].gain<=0||cooldown[i]>0)continue;
                var request=pending[i];
                pending[i]=default;
                cooldown[i]=rate*GapMs[i]/1000;
                int first=bounds[i],last=bounds[i+1];
                int count=0,free=-1;
                for(int j=first;j<last;j++)
                {
                    if(voices[j].data==null)free=j;
                    else count++;
                }
                // Keep tails intact. Dense sustained bursts use the existing sound bed.
                if(free<0)continue;
                int k=variations[i];
                variations[i]=(k+1)%Variants;
                float gain=request.gain/(1+.19f*count+.13f*pressure);
                pressure=Math.Min(12,pressure+request.gain);
                voices[free]=new Voice {
                    data=clips[i*Variants+k],step=step*(1+.018f*(k-1)),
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
            AddBeam(data,channels);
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
