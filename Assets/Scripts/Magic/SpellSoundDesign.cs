using System;

namespace Boxsand.Magic
{
    internal sealed partial class SpellLayerMix
    {
        // All offsets are in milliseconds on the DSP clock. Keep transients
        // aligned despite fluctuating render rate or device sample rate.
        void Compose(SpellAudioProfile p)
        {
            variation=(variation+3)%7;
            float pitch=(1-.167f*p.weight)*(1+.012f*(variation-3));
            float speed=1+.33f*p.rush+.26f*p.rapid;
            float g=p.gain*(1+.044f*Math.Min(p.count-1,4))/(1+.155f*pressure);
            float pan=p.pan, mass=Math.Max(0,p.weight);
            Layer color=(Layer)p.element;
            if(p.element==Aspect.Void)voidDuck=Math.Min(1,Math.Max(voidDuck,g));
            switch(p.kind)
            {
                case SoundEvent.Bolt:
                    Play(color,.99f*g,pitch*(1+.16f*p.rush+.2f*p.rapid-.11f*mass),pan,6);
                    Play(Layer.Bolt,.36f*g,pitch*speed,pan);
                    Play(Layer.Mass,.86f*g*mass,pitch,pan,13);
                    Play(Layer.Wake,.45f*g*mass,pitch*.75f,pan,61);
                    Play(Layer.Cut,.52f*g*p.rush,speed,pan,9);
                    Volley(p,g,pitch*speed);
                    break;
                case SoundEvent.Beam:
                    Play(Layer.Beam,.85f*g,pitch*speed,pan);
                    Play(color,.72f*g,pitch*1.24f,pan,17);
                    Play(Layer.Mass,.45f*mass*g,pitch,pan);
                    break;
                case SoundEvent.Field:
                    Play(Layer.Open,.87f*g,pitch*speed,pan);
                    Play(color,.87f*g,pitch*.79f,pan,68);
                    Play(Layer.Mass,.46f*mass*g,pitch,pan,119);
                    break;
                case SoundEvent.Close:
                    Play(Layer.Close,.49f*g,pitch,pan);
                    break;
                case SoundEvent.Blast:
                    // Leave room for the attack of the hit which caused it.
                    Play(Layer.Burst,1.09f*g,pitch,pan,38,true);
                    Play(color,.91f*g,pitch*.78f,pan,54,true);
                    float width=Math.Min(.78f,.22f+.27f*mass);
                    Play(Layer.Wake,g*width,pitch*.75f,pan-width,95);
                    Play(Layer.Wake,g*width,pitch*.82f,pan+width,136);
                    break;
                case SoundEvent.Warp:
                    Play(Layer.Suction,.87f*g,1,pan);
                    Play(color,.57f*g,1.1f,pan,65);
                    Play(Layer.Land,.94f*g,.92f,0,176,true);
                    break;
                case SoundEvent.Matter:
                    Play(color,.47f*g,1,pan);
                    break;
                case SoundEvent.Hit:
                case SoundEvent.Bounce:
                case SoundEvent.Pierce:
                    Play(p.surface,.51f*g,pitch,pan,0,true);
                    Play(color,.63f*g,pitch*(color==Layer.Frost?1.36f:.79f),pan,4,true);
                    Play(Layer.Mass,.41f*g*mass,pitch,pan,19);
                    if(p.kind==SoundEvent.Pierce)Play(Layer.Cut,.8f*g,pitch,pan,22,true);
                    if(p.kind==SoundEvent.Bounce)Play(Layer.Rebound,.71f*g,pitch,pan,14,true);
                    break;
                case SoundEvent.Freeze:
                    Play(Layer.Hold,.94f*g,pitch,pan,0,true);
                    break;
                case SoundEvent.Resume:
                    Play(Layer.Release,.53f*g,1.42f,pan);
                    break;
                case SoundEvent.Capture:
                    Play(Layer.Suction,.78f*g,1.27f,pan,0,true);
                    Play(Layer.Land,.41f*g,1.16f,pan*.4f,128);
                    break;
                case SoundEvent.Release:
                    Play(Layer.Release,.66f*g,pitch,pan);
                    Play(color,.78f*g,pitch,pan,31);
                    Volley(p,g,pitch);
                    break;
                case SoundEvent.Reflect:
                    Play(Layer.Rebound,.58f*g,.77f,pan,0,true);
                    Play(Layer.Release,.74f*g,1.33f,pan,26);
                    break;
                case SoundEvent.Erase:
                    Play(Layer.Suction,.66f*g,1.79f,pan,0,true);
                    break;
                case SoundEvent.Amplify:
                    Play(Layer.Mass,.83f*g,pitch,pan);
                    Play(color,.52f*g,pitch,pan,24);
                    break;
                case SoundEvent.Infuse:
                    Play(Layer.Open,.36f*g,1.8f,pan);
                    break;
                case SoundEvent.Pull:
                    Play(Layer.Suction,.26f*g,.66f,pan);
                    break;
            }
        }

        void Volley(SpellAudioProfile p,float g,float pitch)
        {
            int echoes=Math.Min(4,p.count-1);
            for(int i=0;i<echoes;i++)
            {
                float pan=p.pan+(i%2==0?-.59f:.59f);
                Play((Layer)p.element,.52f*g,pitch*(.73f+i*.117f),pan,24+i*31);
                Play(Layer.Cut,.32f*g,1.4f-i*.12f,pan,19+i*31);
            }
        }
    }
}
