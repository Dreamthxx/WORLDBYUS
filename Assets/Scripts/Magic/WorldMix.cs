using System;
using System.Threading;
using UnityEngine;

namespace Boxsand.Magic
{
    internal enum Bed { Fire, Current, Flow, Steam, Lava, Rain, Count }
    internal enum Reaction { Charge, Flick, Quench, Splash, Step, Freeze, Shatter,
        Rubble, Timber, Corrode, Raise, Ignite, Discharge, Drain, Count }

    // Same audio callback and master as spell hits. Unity objects are accessed only
    // while loading. Loop cursors and voices belong exclusively to the audio thread.
    internal sealed class WorldMix
    {
        sealed class Loop
        {
            public float[] samples;
            public volatile float targetL,targetR;
            public float left,right;
            public double cursor;
        }
        sealed class Trigger
        {
            public float[] a,b;
            public int pending,serial;
            public float left,right;
        }
        struct Tail
        {
            public float[] samples;
            public float left,right,position,step;
        }
        readonly Loop[] loops=new Loop[(int)Bed.Count];
        readonly Trigger[] onsets=new Trigger[(int)Reaction.Count];
        readonly Tail[] tails=new Tail[24];
        readonly float step,slew;
        float mix=1;

        internal WorldMix(int rate)
        {
            step=24000f/rate;
            slew=1f/(rate*.038f);
            for(int i=0;i<loops.Length;i++)loops[i]=new Loop{samples=Load(((Bed)i)+"0")};
            for(int i=0;i<onsets.Length;i++)
            {
                string name=((Reaction)i).ToString();
                onsets[i]=new Trigger{a=Load(name+"0"),b=Load(name+"1")};
            }
        }

        static float[] Load(string name)
        {
            var clip=Resources.Load<AudioClip>("BoxsandAudio/World/"+name);
            if(clip && clip.channels==1 && clip.frequency==24000)
            {
                var pcm=new float[clip.samples];
                bool ok=clip.GetData(pcm,0);
                Resources.UnloadAsset(clip);
                if(ok)return pcm;
            }
            Debug.LogWarning("Missing mono 24 kHz world sound: "+name);
            return new float[2];
        }

        internal void Set(Bed kind,float volume,float pan)
        {
            var layer=loops[(int)kind];
            layer.targetL=volume*(1-Math.Max(0,pan));
            layer.targetR=volume*(1+Math.Min(0,pan));
        }
        internal void Play(Reaction kind,float volume,float pan)
        {
            var t=onsets[(int)kind];
            if(Volatile.Read(ref t.pending)!=0)return;
            t.left=volume*(1-Math.Max(0,pan));
            t.right=volume*(1+Math.Min(0,pan));
            Volatile.Write(ref t.pending,1);
        }
        internal void Silence()
        {
            for(int i=0;i<loops.Length;i++)Set((Bed)i,0,0);
        }
        void TriggerTails()
        {
            foreach(var t in onsets)
            {
                if(Volatile.Read(ref t.pending)==0)continue;
                for(int i=0;i<tails.Length;i++)
                {
                    if(tails[i].samples!=null)continue;
                    int serial=t.serial++;
                    tails[i]=new Tail {samples=(serial&1)==0?t.a:t.b,left=t.left,right=t.right,
                        step=step*(.968f+.016f*(serial%5))};
                    break;
                }
                Volatile.Write(ref t.pending,0);
            }
        }

        internal void Add(float[] buffer,int channels,float pressure)
        {
            TriggerTails();
            int active=0;
            foreach(var l in loops)if(l.targetL+l.targetR>.04f)active++;
            float goal=1/(1+.12f*Math.Max(0,active-1)+.045f*pressure);
            mix+=(goal-mix)*Math.Min(1,buffer.Length/channels*slew*.32f);
            foreach(var l in loops)
            {
                float left=l.targetL*mix,right=l.targetR*mix;
                if(l.left+l.right+left+right<.00004f)continue;
                var clip=l.samples;
                for(int k=0;k<buffer.Length;k+=channels)
                {
                    int j=(int)l.cursor;
                    int next=j+1==clip.Length?0:j+1;
                    float sample=clip[j]+(clip[next]-clip[j])*(float)(l.cursor-j);
                    l.cursor+=step;
                    if(l.cursor>=clip.Length)l.cursor-=clip.Length;
                    l.left+=(left-l.left)*slew;
                    l.right+=(right-l.right)*slew;
                    buffer[k]+=sample*l.left;
                    if(channels>1)buffer[k+1]+=sample*l.right;
                }
            }
            for(int i=0;i<tails.Length;i++)
            {
                ref Tail voice=ref tails[i];
                var clip=voice.samples;
                if(clip==null)continue;
                for(int k=0;k<buffer.Length;k+=channels)
                {
                    int j=(int)voice.position;
                    if(j>=clip.Length-1){voice.samples=null;break;}
                    float sample=clip[j]+(clip[j+1]-clip[j])*(voice.position-j);
                    voice.position+=voice.step;
                    buffer[k]+=sample*voice.left;
                    if(channels>1)buffer[k+1]+=sample*voice.right;
                }
            }
        }
    }
}
