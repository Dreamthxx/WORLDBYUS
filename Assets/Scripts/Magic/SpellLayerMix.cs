using System;
using System.Threading;
using UnityEngine;

namespace Boxsand.Magic
{
    internal enum Layer
    {
        Arcane, Fire, Frost, Storm, Void, Sun, Wind, Water,
        Bolt, Beam, Open, Close, Suction, Land, Mass, Wake, Cut, Rebound, Hold,
        Release, Burst, Wood, Metal, Dust, Rock, Count
    }

    internal sealed partial class SpellLayerMix
    {
        struct Voice
        {
            public float[] pcm;
            public float pos, step, left, right;
            public int delay;
        }
        sealed class BedVoice
        {
            public float[] pcm;
            public volatile float gain, pan, pitch=1;
            public float pos, left, right, speed=1;
        }

        const int Capacity=64;
        readonly SpellAudioProfile[] queue=new SpellAudioProfile[Capacity];
        readonly Voice[] voices=new Voice[48];
        readonly BedVoice[] beds=new BedVoice[FlightAudio.Slots];
        readonly float[][] bank=new float[(int)Layer.Count][];
        readonly long[] ready=new long[FlightAudio.Elements*(int)SoundEvent.Count];
        readonly int rate;
        readonly float step, smooth;
        int read,write,variation;
        long clock;
        float pressure,voidDuck;
        internal float Pressure=>pressure+voidDuck*9;

        internal SpellLayerMix(int rate)
        {
            this.rate=rate;
            step=24000f/rate;
            smooth=1f/(rate*.021f);
            for(int i=0;i<bank.Length;i++)bank[i]=Load(((Layer)i).ToString());
            for(int i=0;i<beds.Length;i++)
            {
                int a=i%FlightAudio.Elements;
                var pcm=i<FlightAudio.Elements?Load(((Aspect)a)+"Loop"):beds[a].pcm;
                beds[i]=new BedVoice {pcm=pcm,pos=pcm.Length*(.037f*i)};
            }
        }

        static float[] Load(string name)
        {
            var clip=Resources.Load<AudioClip>("BoxsandAudio/Spells/"+name);
            if(!clip || clip.channels!=1 || clip.frequency!=24000)
                throw new InvalidOperationException("Missing mono 24 kHz spell audio "+name);
            var data=new float[clip.samples];
            if(!clip.GetData(data,0))throw new InvalidOperationException("Unreadable spell audio "+name);
            Resources.UnloadAsset(clip);
            return data;
        }

        internal void Enqueue(SpellAudioProfile p)
        {
            if(p.element==Aspect.Neutral)p.element=Aspect.Arcane;
            int next=(write+1)%Capacity;
            if(next==Volatile.Read(ref read))return;
            queue[write]=p;
            Volatile.Write(ref write,next);
        }

        internal void Sustain(int slot,float gain,float pan,float pitch)
        {
            var b=beds[slot];
            if(pitch>0)b.pitch=pitch;
            b.pan=pan;
            b.gain=gain;
        }

        // Leave the last twelve slots available for hits and transitions even
        // when a fan or repeated beam is occupying the entire launch budget.
        void Play(Layer layer,float volume,float pitch,float pan,int ms=0,bool priority=false)
        {
            if(volume<.009f)return;
            pan=Math.Max(-1,Math.Min(1,pan));
            int max=priority?voices.Length:voices.Length-12;
            for(int i=0;i<max;i++)
            {
                if(voices[i].pcm!=null)continue;
                voices[i]=new Voice {
                    pcm=bank[(int)layer], delay=rate*ms/1000,
                    step=step*Math.Max(.49f,Math.Min(1.96f,pitch)),
                    left=volume*Math.Min(1,1-pan), right=volume*Math.Min(1,1+pan)
                };
                break;
            }
        }

        void Gather(int frames)
        {
            int end=Volatile.Read(ref write);
            while(read!=end)
            {
                var request=queue[read];
                Volatile.Write(ref read,(read+1)%Capacity);
                int id=(int)request.kind*FlightAudio.Elements+(int)request.element;
                if(ready[id]>clock)continue;
                int gap=request.kind switch {
                    SoundEvent.Blast=>86, SoundEvent.Pull=>200, SoundEvent.Bolt=>34, _=>47
                };
                ready[id]=clock+rate*gap/1000;
                Compose(request);
                pressure=Math.Min(14,pressure+request.gain);
            }
            clock+=frames;
            pressure*=Math.Max(0,1-frames*5f/rate);
            voidDuck*=Math.Max(0,1-frames*3.1f/rate);
        }

        internal void Add(float[] buffer,int channels)
        {
            Gather(buffer.Length/channels);
            for(int i=0;i<voices.Length;i++)
            {
                ref var v=ref voices[i];
                var clip=v.pcm;
                if(clip==null)continue;
                int skip=Math.Min(v.delay,buffer.Length/channels);
                v.delay-=skip;
                for(int k=skip*channels;k<buffer.Length;k+=channels)
                {
                    int j=(int)v.pos;
                    if(j>=clip.Length-1){v.pcm=null;break;}
                    float sample=clip[j]+(clip[j+1]-clip[j])*(v.pos-j);
                    v.pos+=v.step;
                    buffer[k]+=sample*v.left;
                    if(channels>1)buffer[k+1]+=sample*v.right;
                }
            }
            for(int i=0;i<beds.Length;i++)
            {
                var v=beds[i];
                float gain=v.gain;
                if(v.left+v.right+gain<.00003f)continue;
                if(i%FlightAudio.Elements!=(int)Aspect.Void)gain*=1-.49f*voidDuck;
                gain/=1+pressure*.11f;
                float pan=v.pan, pitch=v.pitch;
                float l=gain*(1-Math.Max(0,pan)), r=gain*(1+Math.Min(0,pan));
                var clip=v.pcm;
                for(int k=0;k<buffer.Length;k+=channels)
                {
                    int j=(int)v.pos;
                    int next=j==clip.Length-1?0:j+1;
                    float sample=clip[j]+(clip[next]-clip[j])*(v.pos-j);
                    v.speed+=(pitch-v.speed)*smooth;
                    v.pos+=step*v.speed;
                    if(v.pos>=clip.Length)v.pos-=clip.Length;
                    v.left+=(l-v.left)*smooth;
                    v.right+=(r-v.right)*smooth;
                    buffer[k]+=sample*v.left;
                    if(channels>1)buffer[k+1]+=sample*v.right;
                }
            }
        }
    }
}
